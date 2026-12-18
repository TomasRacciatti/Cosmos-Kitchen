using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace EditorTools.ItemIcons
{
    internal static class IconExporter
    {
        public static string BuildPath(string folder, string fileName)
        {
            folder = (folder ?? string.Empty).Trim().Replace('\\', '/').TrimEnd('/');
            if (folder != "Assets" && !folder.StartsWith("Assets/", StringComparison.Ordinal))
                throw new InvalidOperationException("The output folder must be inside Assets.");

            fileName = SanitizeFileName(fileName);
            if (string.IsNullOrEmpty(fileName))
                throw new InvalidOperationException("Enter a file name.");

            return $"{folder}/{fileName}.png";
        }

        public static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return string.Empty;
            name = name.Trim();
            foreach (char invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_');
            return name.Replace(' ', '_');
        }

        public static bool Exists(string assetPath) => File.Exists(Path.GetFullPath(assetPath));

        public static Sprite Save(Texture2D icon, string assetPath)
        {
            byte[] png = icon.EncodeToPNG();
            if (png == null || png.Length == 0) throw new InvalidOperationException("PNG encoding failed.");

            EnsureFolder(Path.GetDirectoryName(assetPath)?.Replace('\\', '/'));
            File.WriteAllBytes(Path.GetFullPath(assetPath), png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer))
                throw new InvalidOperationException($"Unity did not import '{assetPath}' as a texture.");

            // Same settings as the hand-made icons (sprite, alpha is transparency, sRGB, no mipmaps).
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, Mathf.NextPowerOfTwo(icon.width));
            importer.SaveAndReimport();

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null) throw new InvalidOperationException($"'{assetPath}' was saved but did not import as a sprite.");
            return sprite;
        }

        private static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
