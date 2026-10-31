using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Unhyeongung.Placement
{
    // Copies only visual geometry: prefab scripts, colliders and physics never run.
    public sealed class TargetModelHighlight : MonoBehaviour
    {
        readonly List<Mesh> bakedMeshes = new List<Mesh>();
        Material material;

        public void Initialize(GameObject prefab, Material template)
        {
            material = new Material(template) { name = "Mint target silhouette" };
            var mint = new Color(0.25f, 1f, 0.76f, 0.32f);
            material.SetColor("_BaseColor", mint);
            material.SetFloat("_Surface", 1);
            material.SetFloat("_Blend", 0);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0);
            material.SetFloat("_AlphaClip", 0);
            material.SetTexture("_BaseMap", null);
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            CopyGeometry(prefab.transform, transform, true);
        }

        void CopyGeometry(Transform source, Transform parent, bool root)
        {
            var node = new GameObject(source.name) { layer = 2 }; // Ignore Raycast
            node.transform.SetParent(parent, false);
            node.transform.localPosition = root ? Vector3.zero : source.localPosition;
            node.transform.localRotation = root ? Quaternion.identity : source.localRotation;
            node.transform.localScale = source.localScale;
            node.SetActive(source.gameObject.activeSelf);
            foreach (var renderer in source.GetComponents<Renderer>())
            {
                Mesh mesh = null;
                if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
                {
                    mesh = new Mesh();
                    skinned.BakeMesh(mesh);
                    bakedMeshes.Add(mesh);
                }
                else if (renderer is MeshRenderer && source.TryGetComponent<MeshFilter>(out var filter))
                    mesh = filter.sharedMesh;
                if (mesh == null) continue;
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                var copy = node.AddComponent<MeshRenderer>();
                var materials = new Material[mesh.subMeshCount];
                for (int i = 0; i < materials.Length; ++i) materials[i] = material;
                copy.sharedMaterials = materials;
                copy.enabled = renderer.enabled;
                copy.shadowCastingMode = ShadowCastingMode.Off;
                copy.receiveShadows = false;
                copy.lightProbeUsage = LightProbeUsage.Off;
                copy.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            foreach (Transform child in source) CopyGeometry(child, node.transform, false);
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
            foreach (var mesh in bakedMeshes) Destroy(mesh);
        }
    }
}
