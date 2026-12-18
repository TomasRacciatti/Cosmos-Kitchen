using System;
using System.Collections.Generic;
using System.Linq;
using Items.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EditorTools.ItemIcons
{
    internal sealed class ItemIconWindow : EditorWindow
    {
        private const string SettingsPrefsKey = "CosmosKitchen.ItemIconGenerator.Settings";
        private const string FolderPrefsKey = "CosmosKitchen.ItemIconGenerator.Folder";
        private const int PreviewSize = 256;
        private const int PreviewSupersampling = 2;
        private const int ThumbnailSize = 128;
        private const float ListWidth = 210f;
        private const float PreviewColumnWidth = PreviewSize + 24f;
        private const float DragDegreesPerPixel = 0.5f;

        private static readonly int[] OutputSizes = { 128, 256, 512, 1024, 2048 };
        private static readonly string[] OutputSizeLabels = { "128", "256", "512", "1024", "2048" };
        private static readonly int[] SupersamplingValues = { 1, 2, 4 };
        private static readonly GUIContent[] SupersamplingLabels = { new GUIContent("Off"), new GUIContent("2x"), new GUIContent("4x") };
        private static readonly Color DarkBackground = new Color(0.16f, 0.16f, 0.16f);
        private static readonly Color LightBackground = new Color(0.85f, 0.85f, 0.85f);

        [SerializeField] private IconRenderSettings settings = new IconRenderSettings();
        [SerializeField] private SoItem selectedItem;
        [SerializeField] private GameObject modelOverride;
        [SerializeField] private string outputFolder = "Assets/2D Assets/Ingredients/Generated Icons";
        [SerializeField] private bool subfolderPerItem = true;
        [SerializeField] private string fileName = string.Empty;
        [SerializeField] private bool assignToVisualSet = true;
        [SerializeField] private int slot;
        [SerializeField] private int doneness;
        [SerializeField] private bool allDoneness;
        [SerializeField] private bool lightBackground;
        [SerializeField] private string search = string.Empty;

        private readonly List<SoItem> _items = new List<SoItem>();
        private IconStudio _studio;
        private VisualSetSlots _slots;
        private string[] _slotLabels = Array.Empty<string>();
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

        [MenuItem("Custom Tools/Item Icon Generator")]
        private static void Open() => GetWindow<ItemIconWindow>("Item Icon Generator");

        private void OnEnable()
        {
            minSize = new Vector2(860f, 520f);
            if (EditorPrefs.HasKey(SettingsPrefsKey))
                JsonUtility.FromJsonOverwrite(EditorPrefs.GetString(SettingsPrefsKey), settings);
            outputFolder = EditorPrefs.GetString(FolderPrefsKey, outputFolder);

            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            RefreshItems();
            RefreshSlots();
            _sourceDirty = true;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorPrefs.SetString(SettingsPrefsKey, JsonUtility.ToJson(settings));
            EditorPrefs.SetString(FolderPrefsKey, outputFolder);
            ReleaseStudio();
        }

        private void OnProjectChange()
        {
            RefreshItems();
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
                    DrawTarget();
                    EditorGUILayout.EndScrollView();
                }
                DrawPreviewColumn();
            }
        }

        // Kept out of the settings scroll view so the preview stays visible while tweaking.
        private void DrawPreviewColumn()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(PreviewColumnWidth)))
            {
                _previewScroll = EditorGUILayout.BeginScrollView(_previewScroll);
                EditorGUILayout.LabelField(selectedItem != null ? selectedItem.name : modelOverride != null ? modelOverride.name : "Pick an item", _headerStyle);
                DrawPreview();
                DrawSave();
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawItemList()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(ListWidth)))
            {
                search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
                _listScroll = EditorGUILayout.BeginScrollView(_listScroll);
                foreach (SoItem item in _items)
                {
                    if (item == null) continue;
                    if (!string.IsNullOrEmpty(search) && item.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;

                    string label = ItemMeshSource.CanRender(item) ? item.name : $"{item.name}  (no mesh)";
                    bool isSelected = item == selectedItem;
                    if (GUILayout.Toggle(isSelected, label, _listItemStyle) && !isSelected) SelectItem(item);
                }
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawSource()
        {
            EditorGUILayout.LabelField("Source", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            var item = (SoItem)EditorGUILayout.ObjectField("Item", selectedItem, typeof(SoItem), false);
            if (EditorGUI.EndChangeCheck()) SelectItem(item);

            EditorGUI.BeginChangeCheck();
            modelOverride = (GameObject)EditorGUILayout.ObjectField(
                new GUIContent("Model override", "A model or prefab to render instead of the item's mesh (e.g. a chopped or blended version)."),
                modelOverride, typeof(GameObject), false);
            if (EditorGUI.EndChangeCheck())
            {
                if (selectedItem == null) UpdateFileName();
                _sourceDirty = true;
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

            if (_slots == null) return;
            EditorGUILayout.Space();
            string slotLabel = _slotLabels[Mathf.Clamp(slot, 0, _slotLabels.Length - 1)];
            string donenessLabel = VisualSetSlots.IsDefault(slot) ? string.Empty : $", {VisualSetSlots.DonenessLabels[Mathf.Clamp(doneness, 0, VisualSetSlots.DonenessCount - 1)]}";
            EditorGUILayout.LabelField($"Currently in {slotLabel}{donenessLabel}", EditorStyles.miniLabel);
            Rect thumbnail = GUILayoutUtility.GetRect(ThumbnailSize, ThumbnailSize, GUILayout.Width(ThumbnailSize), GUILayout.Height(ThumbnailSize));
            DrawBackground(thumbnail);
            DrawSprite(thumbnail, _slots.GetSprite(slot, doneness));
        }

        private void DrawShot()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Shot", EditorStyles.boldLabel);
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
                fileName = EditorGUILayout.TextField("File name", fileName);
                if (GUILayout.Button("Auto", GUILayout.Width(44f))) UpdateFileName();
            }
        }

        private void DrawTarget()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Visual set slot", EditorStyles.boldLabel);
            if (_slots == null)
            {
                EditorGUILayout.HelpBox("This item has no visual set: the icon is only saved as a PNG.", MessageType.Info);
                return;
            }

            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Visual set", _slots.Set, typeof(Object), false);

            assignToVisualSet = EditorGUILayout.Toggle("Assign on save", assignToVisualSet);
            EditorGUI.BeginChangeCheck();
            slot = EditorGUILayout.Popup("Slot", Mathf.Clamp(slot, 0, _slotLabels.Length - 1), _slotLabels);
            if (!VisualSetSlots.IsDefault(slot))
            {
                allDoneness = EditorGUILayout.Toggle(new GUIContent("All doneness levels", "Use the same icon for Rare to Burnt (e.g. Chop)."), allDoneness);
                using (new EditorGUI.DisabledScope(allDoneness))
                    doneness = EditorGUILayout.Popup("Doneness", doneness, VisualSetSlots.DonenessLabels);
            }
            if (EditorGUI.EndChangeCheck()) UpdateFileName();
        }

        private void DrawSave()
        {
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(_studio == null || !_studio.HasModel))
            {
                string label = assignToVisualSet && _slots != null ? "Save PNG and assign" : "Save PNG";
                if (GUILayout.Button(label, GUILayout.Height(28f))) Save();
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
            SoItem item = _pendingItem;
            _pendingItem = null;
            selectedItem = item;
            modelOverride = null;
            slot = 0;
            doneness = 0;
            allDoneness = false;
            RefreshSlots();
            UpdateFileName();
            _sourceDirty = true;
            GUI.FocusControl(null);
        }

        private void RefreshItems()
        {
            _items.Clear();
            _items.AddRange(AssetDatabase.FindAssets($"t:{nameof(SoItem)}")
                .Select(guid => AssetDatabase.LoadAssetAtPath<SoItem>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(item => item != null)
                .OrderBy(item => item.name, StringComparer.OrdinalIgnoreCase));
        }

        private void RefreshSlots()
        {
            _slots = selectedItem != null && selectedItem.VisualSet != null ? new VisualSetSlots(selectedItem.VisualSet) : null;
            _slotLabels = _slots?.GetSlotLabels() ?? Array.Empty<string>();
            slot = Mathf.Clamp(slot, 0, Mathf.Max(0, _slotLabels.Length - 1));
        }

        private string BaseName => selectedItem != null ? selectedItem.name : modelOverride != null ? modelOverride.name : "Icon";

        private void UpdateFileName()
        {
            string suffix = _slots?.GetFileSuffix(slot, doneness, allDoneness) ?? string.Empty;
            fileName = string.IsNullOrEmpty(suffix) ? BaseName : $"{BaseName}_{suffix}";
            GUI.FocusControl(null);
        }

        private void RebuildSource()
        {
            _sourceDirty = false;
            _status = null;
            _renderWarning = null;
            DestroyPreview();

            IIconSource source = modelOverride != null ? new ModelSource(modelOverride)
                : ItemMeshSource.CanRender(selectedItem) ? new ItemMeshSource(selectedItem)
                : null;

            if (source == null)
            {
                _studio?.ClearModel();
                if (selectedItem != null) SetStatus($"'{selectedItem.name}' has no mesh. Drop a model into Model override.", MessageType.Info);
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
                float outline = settings.outlineWidth * PreviewSize / settings.size;
                _preview = _studio.Render(settings, PreviewSize, PreviewSupersampling, outline);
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
                string path = IconExporter.BuildPath(folder, fileName);
                if (IconExporter.Exists(path) &&
                    !EditorUtility.DisplayDialog("Overwrite icon?", $"{path} already exists. Overwrite it? Everything that uses it will show the new icon.", "Overwrite", "Cancel"))
                    return;

                icon = _studio.Render(settings, settings.size, settings.supersampling, settings.outlineWidth);
                IconImageOps.EnsureUsable(icon.GetPixels32());
                Sprite sprite = IconExporter.Save(icon, path);

                bool assign = assignToVisualSet && _slots != null;
                if (assign) _slots.Assign(slot, doneness, allDoneness, sprite);

                SetStatus(assign ? $"Saved {path} and assigned it to {_slotLabels[slot]}." : $"Saved {path}.", MessageType.Info);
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

            settings.objectRotation.y -= current.delta.x * DragDegreesPerPixel;
            settings.cameraElevation = Mathf.Clamp(settings.cameraElevation + current.delta.y * DragDegreesPerPixel, -89f, 89f);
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
