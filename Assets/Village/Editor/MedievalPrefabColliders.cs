// ============================================================================
//  MedievalPrefabColliders.cs
//  Añade colliders a los prefabs de la aldea medieval según lo que representa
//  cada modelo:
//    - Caminos / plaza ................ MeshCollider (superficie exacta)
//    - Casas, iglesia y villas ........ BoxCollider por volumen
//    - Puente, valla y pozo ........... BoxCollider por pieza
//    - Árbol .......................... CapsuleCollider en el tronco
//    - Arbusto ........................ SphereCollider
//    - Campo, lago y flores ........... sin collider (decorativos / pisables)
//
//  Menú: GC/Village/Medieval/4. Añadir Colliders a los Prefabs
// ============================================================================
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GC.Medieval
{
    public static class MedievalPrefabColliders
    {
        private const string PrefabFolder = "Assets/Village/Models/Medieval/Prefabs";
        private const string OutlineSuffix = "_Outline";

        [MenuItem("GC/Village/Medieval/4. Añadir Colliders a los Prefabs", priority = 4)]
        public static void AddCollidersToPrefabs()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Colliders",
                    "Sal del modo Play antes de modificar los prefabs.", "OK");
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder });
            var report = new StringBuilder();
            int total = 0;
            int prefabs = 0;

            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    EditorUtility.DisplayProgressBar("Colliders de la aldea",
                        path, (float)i / Mathf.Max(1, guids.Length));

                    GameObject contents = PrefabUtility.LoadPrefabContents(path);
                    if (contents == null) continue;

                    try
                    {
                        RemoveColliders(contents);
                        int added = BuildFor(contents);
                        if (added > 0)
                        {
                            PrefabUtility.SaveAsPrefabAsset(contents, path);
                            total += added;
                            prefabs++;
                            report.AppendLine($"  {contents.name}: {added}");
                        }
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(contents);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            Debug.Log($"[Medieval] Colliders creados: {total} en {prefabs} prefabs.\n{report}");
        }

        // ------------------------------------------------------------------
        //  Reglas por tipo de modelo
        // ------------------------------------------------------------------
        private static int BuildFor(GameObject root)
        {
            string name = root.name;

            if (name.StartsWith("Path_")) return AddMeshColliders(root);

            if (name.StartsWith("House_") || name.StartsWith("Church_") || name.StartsWith("Villa_"))
                return AddGroupBoxes(root);

            if (name == "Fence" || name == "Bridge_Wooden_Medieval" || name == "Well_Medieval")
                return AddPartBoxes(root);

            if (name == "Tree") return AddTreeCapsule(root);
            if (name == "Bush") return AddBushSphere(root);

            // Campo, lago y flores: sin collider (se pisan o son decoración).
            return 0;
        }

        /// <summary>Caminos: MeshCollider exacto sobre la malla principal.</summary>
        private static int AddMeshColliders(GameObject root)
        {
            int added = 0;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                if (IsOutline(filter.gameObject)) continue;
                if (filter.GetComponent<Collider>() != null) continue;

                var mc = filter.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = filter.sharedMesh;
                mc.convex = false;
                added++;
            }
            return added;
        }

        /// <summary>
        /// Edificios: una caja por grupo de primer nivel (Body, Nave, Tower...).
        /// Basta para bloquear al jugador y evita cientos de colliders.
        /// </summary>
        private static int AddGroupBoxes(GameObject root)
        {
            int added = 0;
            foreach (Transform child in root.transform)
            {
                if (!TryGetLocalBounds(child, child.gameObject, out Bounds bounds)) continue;
                if (AddBox(child.gameObject, bounds)) added++;
            }

            // Prefabs sin grupos: una única caja en la raíz.
            if (added == 0 && TryGetLocalBounds(root.transform, root, out Bounds rootBounds))
            {
                if (AddBox(root, rootBounds)) added++;
            }
            return added;
        }

        /// <summary>Puente, valla y pozo: una caja por pieza de malla.</summary>
        private static int AddPartBoxes(GameObject root)
        {
            int added = 0;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                if (IsOutline(filter.gameObject)) continue;
                if (filter.GetComponent<Collider>() != null) continue;

                Bounds meshBounds = filter.sharedMesh.bounds;
                if (meshBounds.size.x <= 0.0001f &&
                    meshBounds.size.y <= 0.0001f &&
                    meshBounds.size.z <= 0.0001f) continue;

                if (AddBox(filter.gameObject, meshBounds)) added++;
            }
            return added;
        }

        /// <summary>Árbol: cápsula ajustada al tronco (la copa no colisiona).</summary>
        private static int AddTreeCapsule(GameObject root)
        {
            Transform trunk = null;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.StartsWith("Trunk"))
                {
                    trunk = child;
                    break;
                }
            }

            if (trunk == null ||
                !TryGetLocalBounds(root.transform, trunk.gameObject, out Bounds b))
                return 0;

            float radius = Mathf.Max(b.extents.x, b.extents.z) * 0.95f;
            float height = Mathf.Max(b.size.y, radius * 2f);

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.center = b.center;
            capsule.radius = Mathf.Max(0.05f, radius);
            capsule.height = height;
            return 1;
        }

        /// <summary>Arbusto: esfera suave para que no se atraviese del todo.</summary>
        private static int AddBushSphere(GameObject root)
        {
            if (!TryGetLocalBounds(root.transform, root, out Bounds b)) return 0;

            var sphere = root.AddComponent<SphereCollider>();
            sphere.center = b.center;
            sphere.radius = Mathf.Max(0.1f, Mathf.Min(b.extents.x, b.extents.z) * 0.8f);
            return 1;
        }

        // ------------------------------------------------------------------
        //  Instancias sueltas de la escena (copias sin vínculo al prefab)
        // ------------------------------------------------------------------
        [MenuItem("GC/Village/Medieval/5. Aplicar Colliders a Objetos Sueltos de la Escena", priority = 5)]
        public static void ApplyCollidersToLooseSceneObjects()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Colliders",
                    "Sal del modo Play antes de modificar la escena.", "OK");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            var report = new StringBuilder();
            int total = 0;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    GameObject go = t.gameObject;
                    if (!IsKnownModel(go.name)) continue;
                    if (PrefabUtility.GetPrefabInstanceStatus(go) != PrefabInstanceStatus.NotAPrefab) continue;
                    if (go.GetComponentInChildren<Collider>(true) != null)
                        RemoveColliders(go);

                    int added = BuildFor(go);
                    if (added > 0)
                    {
                        total += added;
                        report.AppendLine($"  {go.name}: {added}");
                        EditorUtility.SetDirty(go);
                    }
                }
            }

            if (total > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            Debug.Log($"[Medieval] Colliders en objetos sueltos de la escena: {total}.\n{report}");
        }

        private static bool IsKnownModel(string name)
        {
            return name == "Tree"
                || name == "Bush"
                || name == "Fence"
                || name == "Well_Medieval"
                || name == "Bridge_Wooden_Medieval"
                || name.StartsWith("House_")
                || name.StartsWith("Church_")
                || name.StartsWith("Villa_")
                || name.StartsWith("Path_");
        }

        // ------------------------------------------------------------------
        //  Utilidades
        // ------------------------------------------------------------------
        private static bool AddBox(GameObject go, Bounds localBounds)
        {
            if (localBounds.size.sqrMagnitude <= 0.000001f) return false;

            var box = go.AddComponent<BoxCollider>();
            box.center = localBounds.center;
            box.size = localBounds.size;
            return true;
        }

        private static void RemoveColliders(GameObject root)
        {
            var colliders = root.GetComponentsInChildren<Collider>(true);
            foreach (Collider collider in colliders)
                Object.DestroyImmediate(collider);
        }

        private static bool IsOutline(GameObject go)
        {
            return go.name.EndsWith(OutlineSuffix);
        }

        /// <summary>
        /// Bounds combinados de todos los renderers de un objeto (sin contornos)
        /// expresados en el espacio local de <paramref name="space"/>.
        /// </summary>
        private static bool TryGetLocalBounds(Transform space, GameObject target, out Bounds bounds)
        {
            bounds = default;
            bool hasAny = false;

            foreach (MeshRenderer renderer in target.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.name.EndsWith(OutlineSuffix)) continue;
                if (!hasAny)
                {
                    bounds = new Bounds(space.InverseTransformPoint(renderer.bounds.center), Vector3.zero);
                    hasAny = true;
                }

                Bounds wb = renderer.bounds;
                Vector3 c = wb.center;
                Vector3 e = wb.extents;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = c + new Vector3(
                        (i & 1) == 0 ? -e.x : e.x,
                        (i & 2) == 0 ? -e.y : e.y,
                        (i & 4) == 0 ? -e.z : e.z);
                    bounds.Encapsulate(space.InverseTransformPoint(corner));
                }
            }
            return hasAny;
        }
    }
}
