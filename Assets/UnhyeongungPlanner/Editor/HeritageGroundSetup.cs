using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.Universal;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unhyeongung.Placement.Editor
{
    public static class HeritageGroundSetup
    {
        public static string ConnectAuthoredGround()
        {
            var target = SceneManager.GetActiveScene();
            if (Application.isPlaying || target.path != HeritageBuildingBuilder.TargetScene)
                throw new InvalidOperationException("Open the planner scene in Edit mode.");
            if (target.GetRootGameObjects().Any(g => g.name == "Heritage Ground")) return "Authored ground already connected.";
            var source = EditorSceneManager.OpenScene(HeritageBuildingBuilder.SourceScene, OpenSceneMode.Additive);
            try
            {
                var ground = source.GetRootGameObjects().Single(g => g.name == "Cube");
                var sourceMaterial = ground.GetComponent<Renderer>().sharedMaterial;
                if (sourceMaterial == null || sourceMaterial.shader.name != "Standard" ||
                    AssetDatabase.GetAssetPath(sourceMaterial) != "Resources/unity_builtin_extra")
                    throw new InvalidOperationException("The inspected source ground material changed.");
                const string materialPath = "Assets/UnhyeongungPlanner/Materials/HeritageGround.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    new StandardUpgrader("Standard").Convert(sourceMaterial, material);
                    StandardUpgrader.UpdateStandardMaterialKeywords(material);
                    material.SetColor("_BaseColor", sourceMaterial.GetColor("_Color"));
                    BaseShaderGUI.SetMaterialKeywords(material, LitGUI.SetMaterialKeywords);
                    material.name = "Heritage Ground";
                    AssetDatabase.CreateAsset(material, materialPath);
                    AssetDatabase.SaveAssetIfDirty(material);
                }
                var clone = UnityEngine.Object.Instantiate(ground);
                clone.name = "Heritage Ground";
                SceneManager.MoveGameObjectToScene(clone, target);
                clone.GetComponent<Renderer>().sharedMaterial = material;
                // Retain the author's ground pose/size. It is visual support, not an asserted furniture target.
            }
            finally
            {
                EditorSceneManager.CloseScene(source, true);
                SceneManager.SetActiveScene(target);
            }
            EditorSceneManager.MarkSceneDirty(target);
            EditorSceneManager.SaveScene(target);
            return "Connected the source Demo ground with its original position and dimensions.";
        }
    }
}
