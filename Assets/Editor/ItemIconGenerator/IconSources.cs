using Items.Core;
using UnityEditor;
using UnityEngine;

namespace EditorTools.ItemIcons
{
    internal interface IIconSource
    {
        string Name { get; }
        GameObject CreateInstance(PreviewRenderUtility preview);
    }

    internal sealed class ItemMeshSource : IIconSource
    {
        private readonly SoItem _item;

        public ItemMeshSource(SoItem item) => _item = item;

        public string Name => _item.name;

        public static bool CanRender(SoItem item) => item != null && item.Mesh != null;

        public GameObject CreateInstance(PreviewRenderUtility preview)
        {
            var instance = new GameObject(_item.name, typeof(MeshFilter), typeof(MeshRenderer));
            instance.GetComponent<MeshFilter>().sharedMesh = _item.Mesh;
            if (_item.Materials is { Length: > 0 })
                instance.GetComponent<MeshRenderer>().sharedMaterials = _item.Materials;
            preview.AddSingleGO(instance);
            return instance;
        }
    }

    internal sealed class ModelSource : IIconSource
    {
        private readonly GameObject _model;

        public ModelSource(GameObject model) => _model = model;

        public string Name => _model.name;

        public GameObject CreateInstance(PreviewRenderUtility preview) => preview.InstantiatePrefabInScene(_model);
    }
}
