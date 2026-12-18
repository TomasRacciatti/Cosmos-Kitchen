using System;
using System.Linq;
using Cooking;
using UnityEditor;
using UnityEngine;

namespace EditorTools.ItemIcons
{
    // Reads and writes the sprites of an SoItemVisualSet through SerializedObject,
    // so assignments are undoable and the runtime class stays untouched.
    // Raw (None) = the default sprite; instant methods (no doneness) fill all four elements;
    // doneness 1-3 and ruined (4) go to elements 0-3 of the method's variant.
    internal sealed class VisualSetSlots
    {
        public const int DonenessCount = 4;
        public static readonly string[] DonenessLabels = { "1", "2", "3", "4 (Ruined)" };
        private static readonly string[] DonenessFileSuffixes = { "1", "2", "3", "Ruined" };

        public static readonly CookingMethod[] Methods = (CookingMethod[])Enum.GetValues(typeof(CookingMethod));
        public static readonly string[] MethodLabels = Methods
            .Select(method => method == CookingMethod.None ? "Raw (default sprite)" : ObjectNames.NicifyVariableName(method.ToString()))
            .ToArray();

        private readonly SerializedObject _serialized;

        public VisualSetSlots(SoItemVisualSet set)
        {
            Set = set;
            _serialized = new SerializedObject(set);
        }

        public SoItemVisualSet Set { get; }

        public static bool UsesDoneness(CookingMethod method) => CookingUtil.SupportsDoneness(method);

        public static string GetFileSuffix(CookingMethod method, int doneness)
        {
            if (method == CookingMethod.None) return string.Empty;
            return UsesDoneness(method)
                ? $"{method}_{DonenessFileSuffixes[Mathf.Clamp(doneness, 0, DonenessCount - 1)]}"
                : method.ToString();
        }

        public static string Describe(CookingMethod method, int doneness)
        {
            string label = MethodLabels[Array.IndexOf(Methods, method)];
            return UsesDoneness(method) ? $"{label}, doneness {DonenessLabels[Mathf.Clamp(doneness, 0, DonenessCount - 1)]}" : label;
        }

        public Sprite GetSprite(CookingMethod method, int doneness)
        {
            _serialized.Update();
            if (method == CookingMethod.None) return _serialized.FindProperty("defaultSprite").objectReferenceValue as Sprite;

            SerializedProperty sprites = FindVariant(method)?.FindPropertyRelative("donenessSprites");
            int index = UsesDoneness(method) ? doneness : 0;
            if (sprites == null || index < 0 || index >= sprites.arraySize) return null;
            return sprites.GetArrayElementAtIndex(index).objectReferenceValue as Sprite;
        }

        public void Assign(CookingMethod method, int doneness, Sprite sprite)
        {
            _serialized.Update();
            if (method == CookingMethod.None)
            {
                _serialized.FindProperty("defaultSprite").objectReferenceValue = sprite;
            }
            else
            {
                SerializedProperty sprites = (FindVariant(method) ?? AddVariant(method)).FindPropertyRelative("donenessSprites");
                if (sprites.arraySize < DonenessCount) sprites.arraySize = DonenessCount;

                bool all = !UsesDoneness(method);
                for (int i = 0; i < DonenessCount; i++)
                    if (all || i == doneness)
                        sprites.GetArrayElementAtIndex(i).objectReferenceValue = sprite;
            }

            _serialized.ApplyModifiedProperties();
            AssetDatabase.SaveAssetIfDirty(Set);
        }

        // Only the plain variant of a method; "X after Y" variants are left to the Inspector.
        private SerializedProperty FindVariant(CookingMethod method)
        {
            SerializedProperty variants = _serialized.FindProperty("variants");
            for (int i = 0; i < variants.arraySize; i++)
            {
                SerializedProperty variant = variants.GetArrayElementAtIndex(i);
                if (variant.FindPropertyRelative("currentMethod").intValue == (int)method &&
                    !variant.FindPropertyRelative("usesPreviousMethod").boolValue)
                    return variant;
            }
            return null;
        }

        private SerializedProperty AddVariant(CookingMethod method)
        {
            SerializedProperty variants = _serialized.FindProperty("variants");
            variants.arraySize++;
            // A new array element is a copy of the previous last one, so every field is reset.
            SerializedProperty variant = variants.GetArrayElementAtIndex(variants.arraySize - 1);
            variant.FindPropertyRelative("currentMethod").intValue = (int)method;
            variant.FindPropertyRelative("usesPreviousMethod").boolValue = false;
            variant.FindPropertyRelative("previousMethod").intValue = (int)CookingMethod.None;
            SerializedProperty sprites = variant.FindPropertyRelative("donenessSprites");
            sprites.arraySize = DonenessCount;
            for (int i = 0; i < DonenessCount; i++) sprites.GetArrayElementAtIndex(i).objectReferenceValue = null;
            return variant;
        }
    }
}
