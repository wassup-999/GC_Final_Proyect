using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GC.Vegetation
{
    /// <summary>
    /// Aplica el Shader Graph de viento a los materiales de árboles y arbustos.
    /// Es idempotente: se puede volver a ejecutar tras regenerar la villa.
    /// </summary>
    public static class VegetationWindSetup
    {
        const string GraphPath = "Assets/Graphic Proyect/Shader Graphs/WindVegetation.shadergraph";
        const string WindMaterialsFolder = "Assets/Village/Materials/Wind";
        const string LeavesTexturePath = "Assets/Village/Textures/leaves.png";

        const string GreenPrefab = "Assets/Village/Prefabs/Tree_Round_Green.prefab";
        const string LightPrefab = "Assets/Village/Prefabs/Tree_Round_Light.prefab";
        const string AutumnPrefab = "Assets/Village/Prefabs/Tree_Round_Autumn.prefab";
        const string PinePrefab = "Assets/Village/Prefabs/Tree_Pine.prefab";

        [MenuItem("GC/Vegetation/Apply Wind Materials")]
        public static void ApplyWindMaterials()
        {
            AssetDatabase.ImportAsset(GraphPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.Refresh();

            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(GraphPath);
            if (shader == null)
            {
                Debug.LogError($"[GC] No se pudo cargar el Shader Graph en '{GraphPath}'.");
                return;
            }

            if (!shader.isSupported)
            {
                Debug.LogError($"[GC] El shader '{shader.name}' no es compatible con la plataforma actual.");
                return;
            }

            Texture2D leaves = AssetDatabase.LoadAssetAtPath<Texture2D>(LeavesTexturePath);
            if (leaves == null)
                Debug.LogWarning($"[GC] No se encontró la textura '{LeavesTexturePath}'. Los materiales quedarán sin Base Map.");

            EnsureFolder(WindMaterialsFolder);

            Material green = CreateMaterial("Leaves_Green_Wind", shader, leaves,
                new Color(0.30f, 0.62f, 0.20f, 1f), new Vector2(2f, 2f),
                strength: 0.34f, speed: 1.00f, direction: 28f, scale: 1.20f, turbulence: 0.35f);

            Material light = CreateMaterial("Leaves_Light_Wind", shader, leaves,
                new Color(0.55f, 0.80f, 0.25f, 1f), new Vector2(2f, 2f),
                strength: 0.34f, speed: 1.00f, direction: 28f, scale: 1.20f, turbulence: 0.35f);

            Material autumn = CreateMaterial("Leaves_Autumn_Wind", shader, leaves,
                new Color(0.92f, 0.52f, 0.14f, 1f), new Vector2(2f, 2f),
                strength: 0.38f, speed: 1.05f, direction: 32f, scale: 1.30f, turbulence: 0.40f);

            Material pine = CreateMaterial("Pine_Wind", shader, leaves,
                new Color(0.14f, 0.40f, 0.24f, 1f), new Vector2(1f, 1f),
                strength: 0.22f, speed: 0.80f, direction: 30f, scale: 1.00f, turbulence: 0.25f);

            Material bush = CreateMaterial("Bush_Wind", shader, leaves,
                new Color(0.22f, 0.50f, 0.18f, 1f), new Vector2(2f, 2f),
                strength: 0.20f, speed: 1.35f, direction: 20f, scale: 2.00f, turbulence: 0.45f);

            AssignToPrefab(GreenPrefab, "Leaves_Green", green);
            AssignToPrefab(LightPrefab, "Leaves_Light", light);
            AssignToPrefab(AutumnPrefab, "Leaves_Autumn", autumn);
            AssignToPrefab(PinePrefab, "Pine", pine);

            AssignToScene(new Dictionary<string, Material>
            {
                { "Leaves_Green", green },
                { "Leaves_Light", light },
                { "Leaves_Autumn", autumn },
                { "Pine", pine },
                { "Bush", bush }
            });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Scene scene = SceneManager.GetActiveScene();
            if (scene.IsValid() && scene.isLoaded)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveOpenScenes();
            }

            Debug.Log("[GC] Materiales de viento aplicados a árboles y arbustos.");
        }

        static Material CreateMaterial(
            string name,
            Shader shader,
            Texture2D baseMap,
            Color tint,
            Vector2 tiling,
            float strength,
            float speed,
            float direction,
            float scale,
            float turbulence)
        {
            string path = $"{WindMaterialsFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            if (baseMap != null)
            {
                material.SetTexture("_BaseMap", baseMap);
                material.SetTextureScale("_BaseMap", tiling);
            }

            material.SetColor("_BaseColor", tint);
            material.SetFloat("_WindStrength", strength);
            material.SetFloat("_WindSpeed", speed);
            material.SetFloat("_WindDirection", direction);
            material.SetFloat("_WindScale", scale);
            material.SetFloat("_WindTurbulence", turbulence);

            EditorUtility.SetDirty(material);
            return material;
        }

        static void AssignToPrefab(string prefabPath, string materialName, Material replacement)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null)
            {
                Debug.LogWarning($"[GC] No se pudo abrir el prefab '{prefabPath}'.");
                return;
            }

            try
            {
                bool changed = false;
                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (renderer.sharedMaterial != null && renderer.sharedMaterial.name == materialName)
                    {
                        renderer.sharedMaterial = replacement;
                        changed = true;
                    }
                }

                if (changed)
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void AssignToScene(Dictionary<string, Material> replacements)
        {
            MeshRenderer[] renderers = Object.FindObjectsByType<MeshRenderer>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            int applied = 0;
            foreach (MeshRenderer renderer in renderers)
            {
                // Los árboles son instancias de prefab: ya se actualizan al editar el prefab.
                if (PrefabUtility.IsPartOfPrefabInstance(renderer.gameObject))
                    continue;

                Material current = renderer.sharedMaterial;
                if (current == null || !replacements.TryGetValue(current.name, out Material replacement))
                    continue;

                Undo.RecordObject(renderer, "Apply Wind Material");
                renderer.sharedMaterial = replacement;
                EditorUtility.SetDirty(renderer);
                applied++;
            }

            Debug.Log($"[GC] Materiales de viento asignados a {applied} renderers de escena.");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            string parent = path.Substring(0, path.LastIndexOf('/'));
            string leaf = path.Substring(path.LastIndexOf('/') + 1);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
