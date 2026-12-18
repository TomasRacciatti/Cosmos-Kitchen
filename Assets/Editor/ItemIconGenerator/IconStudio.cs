using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EditorTools.ItemIcons
{
    // Renders one model at a time in PreviewRenderUtility's isolated preview scene
    // (never the open scene, never the source assets).
    internal sealed class IconStudio : IDisposable
    {
        private const int MaxRenderSize = 4096;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly PreviewRenderUtility _preview;
        private readonly List<Renderer> _renderers = new List<Renderer>();
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Vector3[] _corners = new Vector3[8];
        private GameObject _pivot;

        public IconStudio()
        {
            _preview = new PreviewRenderUtility();
            Camera camera = _preview.camera;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            foreach (Light light in _preview.lights)
            {
                light.type = LightType.Directional;
                light.color = Color.white;
                light.shadows = LightShadows.None;
            }
        }

        public bool HasModel => _pivot != null;

        public void SetSource(IIconSource source)
        {
            ClearModel();
            if (source == null) return;

            _pivot = new GameObject("Icon Pivot") { hideFlags = HideFlags.HideAndDontSave };
            _preview.AddSingleGO(_pivot);
            try
            {
                GameObject instance = source.CreateInstance(_preview);
                if (instance == null)
                    throw new InvalidOperationException($"Could not instantiate '{source.Name}'.");

                SetHideFlagsRecursively(instance.transform);
                instance.transform.SetParent(_pivot.transform, false);
                instance.transform.localPosition = Vector3.zero;
                Silence(instance);
                CollectRenderers(instance);
                if (_renderers.Count == 0)
                    throw new InvalidOperationException($"'{source.Name}' has no visible mesh renderers.");

                // Centre the visuals on the pivot so rotating the object never swings it off-frame.
                instance.transform.position -= WorldBounds().center;
            }
            catch
            {
                ClearModel();
                throw;
            }
        }

        public Texture2D Render(IconRenderSettings settings, int size, int supersampling, float outlineWidth)
        {
            if (!HasModel) throw new InvalidOperationException("Nothing to render.");

            int factor = Mathf.Clamp(supersampling, 1, 4);
            while (factor > 1 && size * factor > MaxRenderSize) factor--;
            int renderSize = size * factor;

            Quaternion cameraRotation = Quaternion.Euler(settings.cameraElevation, 180f, 0f);
            _pivot.transform.rotation = Quaternion.Euler(settings.objectRotation);
            ApplyTint(settings.tint);
            ApplyLights(settings, cameraRotation);
            _preview.ambientColor = settings.ambientColor;
            FrameCamera(settings, cameraRotation);

            Color32[] pixels = Capture(renderSize);
            pixels = IconImageOps.Downsample(pixels, renderSize, factor);
            pixels = IconImageOps.AddOutline(pixels, size, outlineWidth, settings.outlineColor);

            var icon = new Texture2D(size, size, TextureFormat.RGBA32, false, false)
            {
                name = "Item Icon",
                hideFlags = HideFlags.HideAndDontSave
            };
            icon.SetPixels32(pixels);
            icon.Apply(false, false);
            return icon;
        }

        private Color32[] Capture(int renderSize)
        {
            var descriptor = new RenderTextureDescriptor(renderSize, renderSize, RenderTextureFormat.ARGB32, 24)
            {
                sRGB = true,
                msaaSamples = 1
            };
            RenderTexture target = RenderTexture.GetTemporary(descriptor);
            RenderTexture previous = RenderTexture.active;
            Texture2D readback = null;
            Camera camera = _preview.camera;
            try
            {
                camera.targetTexture = target;
                camera.aspect = 1f;
                _preview.Render(true, false);

                RenderTexture.active = target;
                readback = new Texture2D(renderSize, renderSize, TextureFormat.RGBA32, false, false);
                readback.ReadPixels(new Rect(0, 0, renderSize, renderSize), 0, 0, false);
                return readback.GetPixels32();
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (readback != null) Object.DestroyImmediate(readback);
            }
        }

        // Fits the posed model's extents as seen by the camera, then applies zoom and pan
        // relative to that fit, so the same settings frame any model of any size.
        private void FrameCamera(IconRenderSettings settings, Quaternion cameraRotation)
        {
            Quaternion toView = Quaternion.Inverse(cameraRotation);
            var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            foreach (Renderer renderer in _renderers)
            {
                FillCorners(renderer);
                foreach (Vector3 corner in _corners)
                {
                    Vector3 view = toView * corner;
                    min = Vector3.Min(min, view);
                    max = Vector3.Max(max, view);
                }
            }

            Vector3 center = (min + max) * 0.5f;
            Vector3 half = (max - min) * 0.5f;
            float halfFrame = Mathf.Max(half.x, half.y, 0.001f) * (1f + settings.padding) / Mathf.Max(0.05f, settings.zoom);
            center.x -= settings.pan.x * 2f * halfFrame;
            center.y -= settings.pan.y * 2f * halfFrame;

            Camera camera = _preview.camera;
            camera.orthographic = !settings.perspective;
            float distance;
            if (camera.orthographic)
            {
                camera.orthographicSize = halfFrame;
                distance = half.z + halfFrame + 1f;
            }
            else
            {
                float fov = Mathf.Clamp(settings.fieldOfView, 5f, 90f);
                camera.fieldOfView = fov;
                distance = halfFrame / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) + half.z;
            }

            Vector3 target = cameraRotation * center;
            camera.transform.SetPositionAndRotation(target - cameraRotation * Vector3.forward * distance, cameraRotation);
            camera.nearClipPlane = Mathf.Max(0.001f, (distance - half.z) * 0.5f);
            camera.farClipPlane = distance + half.z * 2f + 1f;
        }

        private void FillCorners(Renderer renderer)
        {
            bool local = renderer is MeshRenderer;
            Bounds bounds = local ? renderer.localBounds : renderer.bounds;
            Matrix4x4 matrix = local ? renderer.localToWorldMatrix : Matrix4x4.identity;
            Vector3 c = bounds.center, e = bounds.extents;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    c.x + ((i & 1) == 0 ? -e.x : e.x),
                    c.y + ((i & 2) == 0 ? -e.y : e.y),
                    c.z + ((i & 4) == 0 ? -e.z : e.z));
                _corners[i] = matrix.MultiplyPoint3x4(corner);
            }
        }

        private void ApplyLights(IconRenderSettings settings, Quaternion cameraRotation)
        {
            Light key = _preview.lights[0];
            key.enabled = true;
            key.intensity = settings.keyLightIntensity;
            key.transform.rotation = cameraRotation * Quaternion.Euler(settings.keyLightAngles.x, settings.keyLightAngles.y, 0f);

            if (_preview.lights.Length < 2) return;
            Light fill = _preview.lights[1];
            fill.enabled = settings.fillLightIntensity > 0f;
            fill.intensity = settings.fillLightIntensity;
            fill.transform.rotation = cameraRotation * Quaternion.Euler(settings.keyLightAngles.x * 0.25f, -settings.keyLightAngles.y, 0f);
        }

        // Property blocks only: the shared materials of the source assets are never touched.
        private void ApplyTint(Color tint)
        {
            foreach (Renderer renderer in _renderers)
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null) continue;
                    _block.Clear();
                    if (material.HasProperty(BaseColorId)) _block.SetColor(BaseColorId, material.GetColor(BaseColorId) * tint);
                    if (material.HasProperty(ColorId)) _block.SetColor(ColorId, material.GetColor(ColorId) * tint);
                    renderer.SetPropertyBlock(_block, i);
                }
            }
        }

        private Bounds WorldBounds()
        {
            Bounds bounds = _renderers[0].bounds;
            for (int i = 1; i < _renderers.Count; i++) bounds.Encapsulate(_renderers[i].bounds);
            return bounds;
        }

        private void CollectRenderers(GameObject instance)
        {
            _renderers.Clear();
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer || renderer is SpriteRenderer)
                    _renderers.Add(renderer);
                else
                    renderer.enabled = false;
            }
        }

        // Models with gameplay parts (cameras, lights, audio, particles) must not leak into the icon.
        private static void Silence(GameObject instance)
        {
            foreach (Camera camera in instance.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            foreach (Light light in instance.GetComponentsInChildren<Light>(true)) light.enabled = false;
            foreach (AudioSource audio in instance.GetComponentsInChildren<AudioSource>(true)) audio.enabled = false;
        }

        private static void SetHideFlagsRecursively(Transform root)
        {
            root.gameObject.hideFlags = HideFlags.HideAndDontSave;
            foreach (Transform child in root) SetHideFlagsRecursively(child);
        }

        public void ClearModel()
        {
            if (_pivot != null) Object.DestroyImmediate(_pivot);
            _pivot = null;
            _renderers.Clear();
        }

        public void Dispose()
        {
            ClearModel();
            _preview.Cleanup();
        }
    }
}
