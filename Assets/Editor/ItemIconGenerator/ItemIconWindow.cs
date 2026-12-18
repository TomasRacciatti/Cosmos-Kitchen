using System;
using System.Collections.Generic;
using System.Linq;
using Cooking;
using Items.Core;
using Planets;
using UnityEditor;
using UnityEngine;

namespace EditorTools.ItemIcons
{
    internal sealed class ItemIconWindow : EditorWindow
    {
        private const int PreviewSize = 256;
        private const int PreviewSupersampling = 2;
        private const int ThumbnailSize = 128;
        private const float ListWidth = 210f;
        private const float PreviewColumnWidth = PreviewSize + 24f;
        private const float DragDegreesPerPixel = 0.5f;
        private const string CustomLabel = "Custom";

        private static readonly int[] OutputSizes = { 128, 256, 512, 1024, 2048 };
        private static readonly string[] OutputSizeLabels = { "128", "256", "512", "1024", "2048" };
        private static readonly int[] SupersamplingValues = { 1, 2, 4 };
        private static readonly GUIContent[] SupersamplingLabels = { new GUIContent("Off"), new GUIContent("2x"), new GUIContent("4x") };
        private static readonly Color DarkBackground = new Color(0.16f, 0.16f, 0.16f);
        private static readonly Color LightBackground = new Color(0.85f, 0.85f, 0.85f);

        // Window state only: a freshly opened window always starts from defaults.
        [SerializeField] private List<ItemIconSession> sessions = new List<ItemIconSession>();
        [SerializeField] private SoItem currentItem;
        [SerializeField] private string outputFolder = "Assets/2D Assets/Ingredients/Generated Icons";
        [SerializeField] private bool subfolderPerItem = true;
        [SerializeField] private bool lightBackground;
        [SerializeField] private string search = string.Empty;

        private readonly List<IngredientGroup> _groups = new List<IngredientGroup>();
        private ItemIconSession _session;
        private IconStudio _studio;
        private VisualSetSlots _slots;
        private Texture2D _preview;
        private SoItem _pendingItem;
        private bool _hasPendingItem;
        private bool _sourceDirty = true;
        private bool _previewDirty;
        private string _status;
        private MessageType _statusType;
        private string _renderWarning;
        private Vector2 _listScroll;
        private Vector2 _contentScroll;
        private Vector2 _previewScroll;
        private GUIStyle _listItemStyle;
        private GUIStyle _headerStyle;

        private sealed class IngredientGroup
        {
            public string Title;
            public readonly List<SoItem> Items = new List<SoItem>();
        }

        private IconRenderSettings Settings => _session.settings;

        private string BaseName => _session.item != null ? _session.item.name
            : _session.modelOverride != null ? _session.modelOverride.name
            : CustomLabel;

        private bool CanAssign => _slots != null && _session.autoAssign;

        [MenuItem("Custom Tools/Item Icon Generator")]
        private static void Open() => GetWindow<ItemIconWindow>("Item Icon Generator");

        private void OnEnable()
        {
            minSize = new Vector2(860f, 520f);
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            RefreshIngredients();
            ShowItem(currentItem);
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            ReleaseStudio();
        }

        private void OnProjectChange()
        {
            RefreshIngredients();
            RefreshSlots();
            Repaint();
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode)
                ReleaseStudio();
            else
                _sourceDirty = true;
            Repaint();
        }

        private void OnGUI()
        {
            EnsureStyles();
            if (Event.current.type == EventType.Layout)
            {
                if (_hasPendingItem) ApplyPendingItem();
                if (_sourceDirty) RebuildSource();
                if (_previewDirty) RenderPreview();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawItemList();
                using (new EditorGUILayout.VerticalScope())
                {
                    _contentScroll = EditorGUILayout.BeginScrollView(_contentScroll);
                    DrawSource();
                    DrawShot();
                    DrawLook();
                    DrawOutput();
                    EditorGUILayout.EndScrollView();
                }
                DrawPreviewColumn();
            }
        }

        private void DrawItemList()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(ListWidth)))
            {
                search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
                _listScroll = EditorGUILayout.BeginScrollView(_listScroll);

                DrawListEntry(null, CustomLabel);
                if (_groups.Count == 0)
                    EditorGUILayout.HelpBox("No Planet Catalog with ingredients found (Create > ScriptableObject > Planet Catalog).", MessageType.Info);

                foreach (IngredientGroup group in _groups)
                {
                    bool titleShown = false;
                    foreach (SoItem item in group.Items)
                    {
                        if (!string.IsNullOrEmpty(search) && item.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (!titleShown)
                        {
                            EditorGUILayout.LabelField(group.Title, EditorStyles.miniBoldLabel);
                            titleShown = true;
                        }
                        DrawListEntry(item, ItemMeshSource.CanRender(item) ? item.name : $"{item.name}  (no mesh)");
                    }
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawListEntry(SoItem item, string label)
        {
            bool isSelected = item == currentItem;
            if (GUILayout.Toggle(isSelected, label, _listItemStyle) && !isSelected) SelectItem(item);
        }

        private void DrawSource()
        {
            EditorGUILayout.LabelField("Source", EditorStyles.boldLabel);
            GUIContent modelLabel = _session.IsCustom
                ? new GUIContent("Model", "The model or prefab to render.")
                : new GUIContent("Model override", "A model or prefab to render instead of the item's mesh (e.g. a chopped or blended version).");

            EditorGUI.BeginChangeCheck();
            _session.modelOverride = (GameObject)EditorGUILayout.ObjectField(modelLabel, _session.modelOverride, typeof(GameObject), false);
            if (EditorGUI.EndChangeCheck())
            {
                if (_session.IsCustom) UpdateFileName();
                _sourceDirty = true;
            }
        }

        private void DrawShot()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Shot", EditorStyles.boldLabel);
            IconRenderSettings settings = Settings;
            EditorGUI.BeginChangeCheck();
            settings.objectRotation = EditorGUILayout.Vector3Field("Object rotation", settings.objectRotation);
            settings.cameraElevation = EditorGUILayout.Slider("Camera elevation", settings.cameraElevation, -89f, 89f);
            settings.perspective = EditorGUILayout.Toggle("Perspective", settings.perspective);
            if (settings.perspective)
                settings.fieldOfView = EditorGUILayout.Slider("Field of view", settings.fieldOfView, 5f, 90f);
            settings.zoom = EditorGUILayout.Slider(new GUIContent("Zoom", "1 = the model fits the frame."), settings.zoom, 0.25f, 3f);
            settings.pan = EditorGUILayout.Vector2Field(new GUIContent("Pan", "Fraction of the frame."), settings.pan);
            settings.padding = EditorGUILayout.Slider(new GUIContent("Padding", "Empty margin around the fitted model."), settings.padding, 0f, 0.5f);
            if (GUILayout.Button("Reset zoom and pan", GUILayout.Width(160f))) settings.ResetFraming();
            if (EditorGUI.EndChangeCheck()) MarkPreviewDirty();
        }

        private void DrawLook()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Look", EditorStyles.boldLabel);
            IconRenderSettings settings = Settings;
            EditorGUI.BeginChangeCheck();
            settings.keyLightAngles = EditorGUILayout.Vector2Field(new GUIContent("Key light (pitch, yaw)", "Relative to the camera."), settings.keyLightAngles);
            settings.keyLightIntensity = EditorGUILayout.Slider("Key light intensity", settings.keyLightIntensity, 0f, 3f);
            settings.fillLightIntensity = EditorGUILayout.Slider("Fill light intensity", settings.fillLightIntensity, 0f, 3f);
            settings.ambientColor = EditorGUILayout.ColorField("Ambient", settings.ambientColor);
            settings.tint = EditorGUILayout.ColorField(
                new GUIContent("Tint", "Multiplies the materials' base colour (_BaseColor / _Color), e.g. to darken cooked states."),
                settings.tint);
            settings.outlineWidth = EditorGUILayout.Slider(new GUIContent("Outline width", "In pixels at the output size."), settings.outlineWidth, 0f, 24f);
            settings.outlineColor = EditorGUILayout.ColorField("Outline colour", settings.outlineColor);
            if (EditorGUI.EndChangeCheck()) MarkPreviewDirty();
        }

        private void DrawOutput()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
            IconRenderSettings settings = Settings;
            EditorGUI.BeginChangeCheck();
            settings.size = EditorGUILayout.IntPopup("Size (px)", settings.size, OutputSizeLabels, OutputSizes);
            settings.supersampling = EditorGUILayout.IntPopup(
                new GUIContent("Supersampling", "Renders bigger and scales down, for smooth edges."),
                settings.supersampling, SupersamplingLabels, SupersamplingValues);
            if (EditorGUI.EndChangeCheck()) MarkPreviewDirty();

            using (new EditorGUILayout.HorizontalScope())
            {
                outputFolder = EditorGUILayout.TextField("Folder", outputFolder);
                if (GUILayout.Button("…", GUILayout.Width(24f))) BrowseFolder();
            }
            subfolderPerItem = EditorGUILayout.Toggle("Subfolder per item", subfolderPerItem);
            using (new EditorGUILayout.HorizontalScope())
            {
                _session.fileName = EditorGUILayout.TextField("File name", _session.fileName);
                if (GUILayout.Button("Auto", GUILayout.Width(44f))) UpdateFileName();
            }
        }

        // Kept out of the settings scroll view so the preview stays visible while tweaking.
        private void DrawPreviewColumn()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(PreviewColumnWidth)))
            {
                _previewScroll = EditorGUILayout.BeginScrollView(_previewScroll);
                EditorGUILayout.LabelField(BaseName, _headerStyle);
                DrawPreview();
                DrawAssign();
                DrawSave();
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawPreview()
        {
            Rect rect = GUILayoutUtility.GetRect(PreviewSize, PreviewSize, GUILayout.Width(PreviewSize), GUILayout.Height(PreviewSize));
            DrawBackground(rect);
            if (_preview != null) GUI.DrawTexture(rect, _preview, ScaleMode.ScaleToFit, true);
            HandlePreviewDrag(rect);

            EditorGUILayout.LabelField("Drag the preview to rotate.", EditorStyles.miniLabel);
            lightBackground = EditorGUILayout.ToggleLeft("Light background", lightBackground);
            if (!string.IsNullOrEmpty(_renderWarning)) EditorGUILayout.HelpBox(_renderWarning, MessageType.Warning);
        }

        private void DrawAssign()
        {
            EditorGUILayout.Space();
            if (_slots == null)
            {
                string reason = _session.IsCustom ? "Custom icons are only saved as a PNG." : "This item has no visual set: the icon is only saved as a PNG.";
                EditorGUILayout.HelpBox(reason, MessageType.Info);
                return;
            }

            EditorGUI.BeginChangeCheck();
            _session.autoAssign = EditorGUILayout.ToggleLeft(new GUIContent("Auto Assign", $"Put the saved sprite into {_slots.Set.name}."), _session.autoAssign);
            if (_session.autoAssign)
            {
                int methodIndex = Mathf.Max(0, Array.IndexOf(VisualSetSlots.Methods, _session.method));
                methodIndex = EditorGUILayout.Popup("Method", methodIndex, VisualSetSlots.MethodLabels);
                _session.method = VisualSetSlots.Methods[methodIndex];
                if (VisualSetSlots.UsesDoneness(_session.method))
                    _session.doneness = EditorGUILayout.Popup("Doneness", _session.doneness, VisualSetSlots.DonenessLabels);
            }
            if (EditorGUI.EndChangeCheck()) UpdateFileName();

            if (!_session.autoAssign) return;
            EditorGUILayout.LabelField($"Currently in {_slots.Set.name}", EditorStyles.miniLabel);
            Rect thumbnail = GUILayoutUtility.GetRect(ThumbnailSize, ThumbnailSize, GUILayout.Width(ThumbnailSize), GUILayout.Height(ThumbnailSize));
            DrawBackground(thumbnail);
            DrawSprite(thumbnail, _slots.GetSprite(_session.method, _session.doneness));
        }

        private void DrawSave()
        {
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(_studio == null || !_studio.HasModel))
            {
                if (GUILayout.Button(CanAssign ? "Save PNG and assign" : "Save PNG", GUILayout.Height(28f))) Save();
            }
            if (!string.IsNullOrEmpty(_status)) EditorGUILayout.HelpBox(_status, _statusType);
            EditorGUILayout.Space();
        }

        // Applied on the next Layout pass: switching items changes which controls exist,
        // and IMGUI errors if that happens in the middle of a click event.
        private void SelectItem(SoItem item)
        {
            _pendingItem = item;
            _hasPendingItem = true;
            Repaint();
        }

        private void ApplyPendingItem()
        {
            _hasPendingItem = false;
            ShowItem(_pendingItem);
            _pendingItem = null;
            GUI.FocusControl(null);
        }

        private void ShowItem(SoItem item)
        {
            currentItem = item;
            _session = sessions.FirstOrDefault(session => session.item == item);
            if (_session == null)
            {
                _session = new ItemIconSession(item);
                sessions.Add(_session);
            }

            RefreshSlots();
            if (string.IsNullOrEmpty(_session.fileName)) UpdateFileName();
            _status = null;
            _sourceDirty = true;
        }

        private void RefreshIngredients()
        {
            _groups.Clear();
            SoPlanetCatalog catalog = AssetDatabase.FindAssets($"t:{nameof(SoPlanetCatalog)}")
                .Select(guid => AssetDatabase.LoadAssetAtPath<SoPlanetCatalog>(AssetDatabase.GUIDToAssetPath(guid)))
                .FirstOrDefault(asset => asset != null);
            if (catalog == null) return;

            var listed = new HashSet<SoItem>();
            foreach (SoPlanet planet in catalog.Planets)
            {
                if (planet == null || planet.Ingredients == null) continue;
                var group = new IngredientGroup { Title = string.IsNullOrEmpty(planet.DisplayName) ? planet.name : planet.DisplayName };
                group.Items.AddRange(planet.Ingredients.Where(item => item != null && listed.Add(item)));
                if (group.Items.Count > 0) _groups.Add(group);
            }
        }

        private void RefreshSlots()
        {
            SoItemVisualSet set = _session?.item != null ? _session.item.VisualSet : null;
            _slots = set != null ? new VisualSetSlots(set) : null;
        }

        private void UpdateFileName()
        {
            string suffix = CanAssign ? VisualSetSlots.GetFileSuffix(_session.method, _session.doneness) : string.Empty;
            _session.fileName = string.IsNullOrEmpty(suffix) ? BaseName : $"{BaseName}_{suffix}";
            GUI.FocusControl(null);
        }

        private void RebuildSource()
        {
            _sourceDirty = false;
            _renderWarning = null;
            DestroyPreview();

            SoItem item = _session.item;
            IIconSource source = _session.modelOverride != null ? new ModelSource(_session.modelOverride)
                : ItemMeshSource.CanRender(item) ? new ItemMeshSource(item)
                : null;

            if (source == null)
            {
                _studio?.ClearModel();
                SetStatus(item != null ? $"'{item.name}' has no mesh. Drop a model into Model override." : "Drop a model or prefab into Model.", MessageType.Info);
                return;
            }

            try
            {
                _studio ??= new IconStudio();
                _studio.SetSource(source);
                _previewDirty = true;
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message, MessageType.Error);
                Debug.LogException(exception);
            }
        }

        private void MarkPreviewDirty()
        {
            _previewDirty = true;
            Repaint();
        }

        private void RenderPreview()
        {
            _previewDirty = false;
            if (_studio == null || !_studio.HasModel) return;

            DestroyPreview();
            try
            {
                float outline = Settings.outlineWidth * PreviewSize / Settings.size;
                _preview = _studio.Render(Settings, PreviewSize, PreviewSupersampling, outline);
                _renderWarning = null;
                IconImageOps.EnsureUsable(_preview.GetPixels32());
            }
            catch (InvalidOperationException exception)
            {
                _renderWarning = exception.Message;
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message, MessageType.Error);
                Debug.LogException(exception);
            }
        }

        private void Save()
        {
            Texture2D icon = null;
            try
            {
                string folder = subfolderPerItem ? $"{outputFolder.Trim().TrimEnd('/')}/{IconExporter.SanitizeFileName(BaseName)}" : outputFolder;
                string path = IconExporter.BuildPath(folder, _session.fileName);
                if (IconExporter.Exists(path) &&
                    !EditorUtility.DisplayDialog("Overwrite icon?", $"{path} already exists. Overwrite it? Everything that uses it will show the new icon.", "Overwrite", "Cancel"))
                    return;

                icon = _studio.Render(Settings, Settings.size, Settings.supersampling, Settings.outlineWidth);
                IconImageOps.EnsureUsable(icon.GetPixels32());
                Sprite sprite = IconExporter.Save(icon, path);

                bool assign = CanAssign;
                if (assign) _slots.Assign(_session.method, _session.doneness, sprite);

                SetStatus(assign
                    ? $"Saved {path} and assigned it to {_slots.Set.name} ({VisualSetSlots.Describe(_session.method, _session.doneness)})."
                    : $"Saved {path}.", MessageType.Info);
                EditorGUIUtility.PingObject(sprite);
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message, MessageType.Error);
                Debug.LogException(exception);
            }
            finally
            {
                if (icon != null) DestroyImmediate(icon);
            }
        }

        private void BrowseFolder()
        {
            string absolute = EditorUtility.OpenFolderPanel("Icon folder", outputFolder, string.Empty);
            if (string.IsNullOrEmpty(absolute)) return;

            string projectRoot = System.IO.Path.GetFullPath(Application.dataPath + "/..").Replace('\\', '/').TrimEnd('/') + "/";
            absolute = absolute.Replace('\\', '/');
            if (!absolute.StartsWith(projectRoot + "Assets", StringComparison.OrdinalIgnoreCase))
            {
                SetStatus("Pick a folder inside this project's Assets folder.", MessageType.Error);
                return;
            }
            outputFolder = absolute.Substring(projectRoot.Length);
            GUI.FocusControl(null);
        }

        private void HandlePreviewDrag(Rect rect)
        {
            Event current = Event.current;
            if (current.type != EventType.MouseDrag || !rect.Contains(current.mousePosition)) return;

            Settings.objectRotation.y -= current.delta.x * DragDegreesPerPixel;
            Settings.cameraElevation = Mathf.Clamp(Settings.cameraElevation + current.delta.y * DragDegreesPerPixel, -89f, 89f);
            current.Use();
            MarkPreviewDirty();
        }

        private void DrawBackground(Rect rect) => EditorGUI.DrawRect(rect, lightBackground ? LightBackground : DarkBackground);

        private static void DrawSprite(Rect rect, Sprite sprite)
        {
            if (sprite == null)
            {
                GUI.Label(rect, "(empty)", EditorStyles.centeredGreyMiniLabel);
                return;
            }

            Texture2D texture = sprite.texture;
            Rect textureRect = sprite.textureRect;
            var uv = new Rect(textureRect.x / texture.width, textureRect.y / texture.height,
                textureRect.width / texture.width, textureRect.height / texture.height);

            float aspect = textureRect.width / textureRect.height;
            Rect fitted = aspect >= 1f
                ? new Rect(rect.x, rect.center.y - rect.height / aspect * 0.5f, rect.width, rect.height / aspect)
                : new Rect(rect.center.x - rect.width * aspect * 0.5f, rect.y, rect.width * aspect, rect.height);
            GUI.DrawTextureWithTexCoords(fitted, texture, uv, true);
        }

        private void SetStatus(string message, MessageType type)
        {
            _status = message;
            _statusType = type;
        }

        private void EnsureStyles()
        {
            _listItemStyle ??= new GUIStyle(EditorStyles.miniButton) { alignment = TextAnchor.MiddleLeft, fixedHeight = 20f };
            _headerStyle ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 16, fixedHeight = 24f };
        }

        private void DestroyPreview()
        {
            if (_preview != null) DestroyImmediate(_preview);
            _preview = null;
        }

        private void ReleaseStudio()
        {
            DestroyPreview();
            _studio?.Dispose();
            _studio = null;
            _sourceDirty = true;
        }
    }
}
