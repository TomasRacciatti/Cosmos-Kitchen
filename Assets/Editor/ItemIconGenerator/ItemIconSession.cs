using System;
using Cooking;
using Items.Core;
using UnityEngine;

namespace EditorTools.ItemIcons
{
    // Everything the window edits for one entry of its list. Kept only while the window is open:
    // switching items starts from defaults, coming back restores that item's own state.
    [Serializable]
    internal sealed class ItemIconSession
    {
        public SoItem item;
        public GameObject modelOverride;
        public IconRenderSettings settings = new IconRenderSettings();
        public bool autoAssign = true;
        public CookingMethod method = CookingMethod.None;
        public int doneness;
        public string fileName = string.Empty;

        public ItemIconSession() { }

        public ItemIconSession(SoItem item) => this.item = item;

        public bool IsCustom => item == null;
    }
}
