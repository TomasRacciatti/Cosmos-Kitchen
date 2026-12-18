using System;
using UnityEngine;

namespace EditorTools.ItemIcons
{
    [Serializable]
    internal sealed class IconRenderSettings
    {
        [Header("Shot")]
        public Vector3 objectRotation = new Vector3(0f, 150f, 0f);
        public float cameraElevation = 20f;
        public bool perspective;
        public float fieldOfView = 25f;
        public float zoom = 1f;
        public Vector2 pan;
        public float padding = 0.08f;

        [Header("Look")]
        public Vector2 keyLightAngles = new Vector2(40f, -35f);
        public float keyLightIntensity = 1.1f;
        public float fillLightIntensity = 0.45f;
        public Color ambientColor = new Color(0.45f, 0.45f, 0.5f, 1f);
        public Color tint = Color.white;
        public float outlineWidth = 6f;
        public Color outlineColor = Color.black;

        [Header("Output")]
        public int size = 512;
        public int supersampling = 2;

        public void ResetFraming()
        {
            zoom = 1f;
            pan = Vector2.zero;
        }
    }
}
