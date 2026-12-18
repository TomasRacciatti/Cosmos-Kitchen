using System.Collections.Generic;
using Cooking;
using UnityEditor;
using UnityEngine;

namespace EditorTools.ItemIcons
{
    // Reads and writes the sprite slots of an SoItemVisualSet through SerializedObject,
    // so assignments are undoable and the runtime class stays untouched.
    // Slot 0 = the default (raw) sprite, slot n = variants[n - 1].
    internal sealed class VisualSetSlots
    {
        public const int DonenessCount = 4;
        public static readonly string[] DonenessLabels = { "Rare", "Medium", "Well Done", "Burnt" };

        private readonly SerializedObject _serialized;

        public VisualSetSlots(SoItemVisualSet set)
        {
            Set = set;
            _serialized = new SerializedObject(set);
        }

        public SoItemVisualSet Set { get; }

        public static bool IsDefault(int slot) => slot <= 0;

        public string[] GetSlotLabels()
        {
            _serialized.Update();
            SerializedProperty variants = _serialized.FindProperty("variants");
            var labels = new List<string> { "Default (raw)" };
            for (int i = 0; i < variants.arraySize; i++)
                labels.Add($"{i + 1}. {GetVariantLabel(variants.GetArrayElementAtIndex(i))}");
            return labels.ToArray();
        }

        public string GetFileSuffix(int slot, int doneness, bool allDoneness)
        {
            if (IsDefault(slot)) return string.Empty;
            SerializedProperty variant = GetVariant(slot);
            if (variant == null) return string.Empty;

            string method = GetVariantLabel(variant).Replace(" ", string.Empty);
            return allDoneness ? method : $"{method}_{DonenessLabels[Mathf.Clamp(doneness, 0, DonenessCount - 1)].Replace(" ", string.Empty)}";
        }

        public Sprite GetSprite(int slot, int doneness)
        {
            _serialized.Update();
            if (IsDefault(slot)) return _serialized.FindProperty("defaultSprite").objectReferenceValue as Sprite;

            SerializedProperty sprites = GetVariant(slot)?.FindPropertyRelative("donenessSprites");
            if (sprites == null || doneness < 0 || doneness >= sprites.arraySize) return null;
            return sprites.GetArrayElementAtIndex(doneness).objectReferenceValue as Sprite;
        }

        public void Assign(int slot, int doneness, bool allDoneness, Sprite sprite)
        {
            _serialized.Update();
            if (IsDefault(slot))
            {
                _serialized.FindProperty("defaultSprite").objectReferenceValue = sprite;
            }
            else
            {
                SerializedProperty sprites = GetVariant(slot)?.FindPropertyRelative("donenessSprites");
                if (sprites == null) return;
                if (sprites.arraySize < DonenessCount) sprites.arraySize = DonenessCount;

                for (int i = 0; i < DonenessCount; i++)
                    if (allDoneness || i == doneness)
                        sprites.GetArrayElementAtIndex(i).objectReferenceValue = sprite;
            }

            _serialized.ApplyModifiedProperties();
            AssetDatabase.SaveAssetIfDirty(Set);
        }

        private SerializedProperty GetVariant(int slot)
        {
            SerializedProperty variants = _serialized.FindProperty("variants");
            int index = slot - 1;
            return index >= 0 && index < variants.arraySize ? variants.GetArrayElementAtIndex(index) : null;
        }

        private static string GetVariantLabel(SerializedProperty variant)
        {
            string method = EnumName(variant.FindPropertyRelative("currentMethod"));
            return variant.FindPropertyRelative("usesPreviousMethod").boolValue
                ? $"{method} after {EnumName(variant.FindPropertyRelative("previousMethod"))}"
                : method;
        }

        private static string EnumName(SerializedProperty property)
        {
            int index = property.enumValueIndex;
            return index >= 0 && index < property.enumDisplayNames.Length ? property.enumDisplayNames[index] : "?";
        }
    }
}
