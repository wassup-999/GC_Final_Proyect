// ============================================================================
//  ToonWindTreeApplier.cs
//  Asigna los materiales "Toon + viento" a las copas de los árboles medievales.
//  Útil después de regenerar los modelos (menú 1) o al añadir copias a mano.
//
//  Menú: GC/Village/Medieval/6. Aplicar Viento Toon a los Árboles
// ============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GC.Medieval
{
    public static class ToonWindTreeApplier
    {
        private const string MaterialFolder = "Assets/Village/Models/Medieval/Materials";
        private const string PrefabFolder = "Assets/Village/Models/Medieval/Prefabs";

        [MenuItem("GC/Village/Medieval/6. Aplicar Viento Toon a los Árboles", priority = 6)]
        public static void ApplyWindToTrees()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Viento Toon",
                    "Sal del modo Play antes de modificar los árboles.", "OK");
                return;
            }

            Material light = Load("M_Medieval_LeavesLight_Wind");
            Material green = Load("M_Medieval_LeavesGreen_Wind");
            Material pine = Load("M_Medieval_LeavesPine_Wind");
            Material autumn = Load("M_Medieval_LeavesAutumn_Wind");

            int prefabChanges = 0;
            prefabChanges += ApplyToPrefab(PrefabFolder + "/Tree.prefab", light);
            prefabChanges += ApplyToPrefab(PrefabFolder + "/Tree 1.prefab", autumn);
            prefabChanges += ApplyToPrefab(PrefabFolder + "/Tree_Variant.prefab", pine);

            int sceneChanges = ApplyToScene(light, green, pine, autumn);
            AssetDatabase.SaveAssets();

            Debug.Log($"[Viento] Copas actualizadas: {prefabChanges} en prefabs, {sceneChanges} en la escena.");
        }

        private static Material Load(string name)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/" + name + ".mat");
            if (mat == null) Debug.LogWarning($"[Viento] No se encontró el material {name}.");
            return mat;
        }

        private static int ApplyToPrefab(string path, Material canopyMaterial)
        {
            if (canopyMaterial == null) return 0;

            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            int changed = 0;
            foreach (MeshRenderer renderer in contents.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!renderer.name.StartsWith("Canopy")) continue;
                if (renderer.sharedMaterial == canopyMaterial) continue;
                renderer.sharedMaterial = canopyMaterial;
                changed++;
            }
            PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);
            return changed;
        }

        private static int ApplyToScene(Material light, Material green, Material pine, Material autumn)
        {
            Scene scene = SceneManager.GetActiveScene();
            int changed = 0;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.Contains("Tree")) continue;

                    foreach (MeshRenderer renderer in t.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (!renderer.name.StartsWith("Canopy")) continue;
                        Material old = renderer.sharedMaterial;
                        if (old == null) continue;

                        Material target = null;
                        switch (old.name)
                        {
                            case "M_WindTree":
                            case "M_Medieval_LeavesLight":
                            case "Leaves_Light_Wind":
                                target = light;
                                break;
                            case "M_Medieval_LeavesGreen":
                            case "Leaves_Green_Wind":
                                target = green;
                                break;
                            case "M_Medieval_LeavesPine":
                                target = pine;
                                break;
                            case "Leaves_Autumn_Wind":
                            case "M_Medieval_LeavesAutumn_Wind":
                                target = autumn;
                                break;
                        }

                        if (target != null && target != old)
                        {
                            renderer.sharedMaterial = target;
                            EditorUtility.SetDirty(renderer);
                            changed++;
                        }
                    }
                }
            }

            if (changed > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            return changed;
        }
    }
}
