using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace GC.Village
{
    /// <summary>
    /// Genera una villa de tamaño medio en una escena nueva (Village_Toon.unity)
    /// usando los prefabs existentes, el Shader Graph de viento para la vegetación
    /// y los Shader Graphs Toon que ya existen en el proyecto para el resto de
    /// materiales (SG_Flat_Toon y SG_Toon_Textured).
    ///
    /// No modifica GP.unity ni los assets originales de la villa.
    /// </summary>
    public static class ToonVillageBuilder
    {
        const string ScenePath = "Assets/Scenes/Village_Toon.unity";
        const string WindShaderName = "Shader Graphs/WindVegetation";
        const string ToonMaterialsFolder = "Assets/Village/Materials/Toon";
        const string SourceMaterialsFolder = "Assets/Village/Materials";
        const string PrefabsFolder = "Assets/Village/Prefabs";

        // Shader Graphs Toon ya implementados en el proyecto.
        const string FlatToonShaderName = "Shader Graphs/SG_Flat_Toon";
        const string TexturedToonShaderName = "Shader Graphs/SG_Toon_Textured";

        static readonly Dictionary<string, Material> ToonCache = new Dictionary<string, Material>();
        static Shader s_FlatToonShader;
        static Shader s_TexturedToonShader;

        static readonly Vector3 LakeCenter = new Vector3(30f, 0f, -32f);
        static readonly Vector3 FieldCenter = new Vector3(-34f, 0f, 30f);

        [MenuItem("GC/Village/Build Toon Village")]
        public static void Build()
        {
            try
            {
                EditorUtility.DisplayProgressBar("Villa Toon", "Preparando escena...", 0.05f);
                EditorSceneManager.SaveOpenScenes();
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                s_FlatToonShader = Shader.Find(FlatToonShaderName);
                s_TexturedToonShader = Shader.Find(TexturedToonShaderName);

                // Respaldo: si falta alguno, se usa SG_Toon como base.
                if (s_FlatToonShader == null)
                    s_FlatToonShader = Shader.Find("Shader Graphs/SG_Toon");
                if (s_TexturedToonShader == null)
                    s_TexturedToonShader = s_FlatToonShader;

                if (s_FlatToonShader == null || s_TexturedToonShader == null)
                {
                    Debug.LogError($"[VillaToon] No se encontraron los Shader Graphs Toon '{FlatToonShaderName}' / '{TexturedToonShaderName}'.");
                    return;
                }

                EnsureFolder(ToonMaterialsFolder);
                ToonCache.Clear();
                CreateMaterials();

                var root = new GameObject("ToonVillage").transform;

                EditorUtility.DisplayProgressBar("Villa Toon", "Terreno, caminos y plaza...", 0.2f);
                BuildGround(root);
                BuildRoads(root);

                EditorUtility.DisplayProgressBar("Villa Toon", "Lago y puente...", 0.35f);
                BuildLake(root);
                BuildBridge(root);

                EditorUtility.DisplayProgressBar("Villa Toon", "Casas...", 0.5f);
                BuildHouses(root);

                EditorUtility.DisplayProgressBar("Villa Toon", "Iluminación y mobiliario...", 0.62f);
                BuildProps(root);
                BuildLighting(root);

                EditorUtility.DisplayProgressBar("Villa Toon", "Vegetación...", 0.75f);
                BuildVegetation(root);
                BuildField(root);

                EditorUtility.DisplayProgressBar("Villa Toon", "Aplicando materiales Toon...", 0.9f);
                ApplyToonMaterials();

                EditorUtility.DisplayProgressBar("Villa Toon", "Guardando escena...", 0.97f);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AddSceneToBuildSettings();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Selection.activeGameObject = root.gameObject;
                Debug.Log("[VillaToon] Villa generada en " + ScenePath);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // ------------------------------------------------------------------
        //  Materiales
        // ------------------------------------------------------------------
        static void CreateMaterials()
        {
            // Se crean de forma perezosa en TMat, pero forzamos los principales
            // para que el usuario los vea en el proyecto desde el primer momento.
            string[] names =
            {
                "Grass", "Dirt", "Cobble", "Sand", "Water", "Rock",
                "Wood", "Wood_Dark", "Bark", "StoneWall", "Crop", "Soil",
                "Plaster_Cream", "Plaster_Ocher", "Plaster_Rose", "Plaster_White",
                "RoofBrown", "RoofRed", "RoofSlate",
                "Door_Blue", "Door_Green", "Door_Red", "Metal",
                "Flower_Red", "Flower_Yellow", "Flower_Purple", "Flower_White",
                "Hay", "Cloth", "Stone_Round"
            };
            foreach (string n in names)
                TMat(n);
        }

        static Material FindSourceMaterial(string sourceName)
        {
            Material src = AssetDatabase.LoadAssetAtPath<Material>($"{SourceMaterialsFolder}/{sourceName}.mat");
            if (src != null)
                return src;

            // Algunos prefabs usan materiales de otras carpetas del proyecto.
            string[] guids = AssetDatabase.FindAssets($"{sourceName} t:Material");
            Material fallback = null;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/Materials/Toon/"))
                    continue;

                Material candidate = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (candidate == null || candidate.name != sourceName)
                    continue;

                if (path.Contains("Graphic Proyect"))
                    return candidate;

                if (fallback == null)
                    fallback = candidate;
            }
            return fallback;
        }

        static Material TMat(string sourceName)
        {
            if (ToonCache.TryGetValue(sourceName, out Material cached) && cached != null)
                return cached;

            Material src = FindSourceMaterial(sourceName);
            string matName = sourceName + "_Toon";
            string path = $"{ToonMaterialsFolder}/{matName}.mat";

            Texture tex = null;
            Color tint = Color.white;

            if (src != null)
            {
                string texProp = null;
                if (src.HasProperty("_BaseMap") && src.GetTexture("_BaseMap") != null)
                    texProp = "_BaseMap";
                else if (src.HasProperty("_Textura_Base") && src.GetTexture("_Textura_Base") != null)
                    texProp = "_Textura_Base";
                else if (src.HasProperty("_MainTex") && src.GetTexture("_MainTex") != null)
                    texProp = "_MainTex";

                if (texProp != null)
                    tex = src.GetTexture(texProp);

                if (src.HasProperty("_BaseColor"))
                    tint = src.GetColor("_BaseColor");
                else if (src.HasProperty("_Color"))
                    tint = src.GetColor("_Color");
                else if (src.HasProperty("_LightColor"))
                    tint = src.GetColor("_LightColor");
            }
            else
            {
                Debug.LogWarning($"[VillaToon] Material origen no encontrado: {sourceName}");
            }

            // Materiales con textura -> SG_Toon_Textured; planos -> SG_Flat_Toon.
            bool textured = tex != null;
            Shader targetShader = textured ? s_TexturedToonShader : s_FlatToonShader;

            Material dst = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (dst == null)
            {
                dst = new Material(targetShader);
                AssetDatabase.CreateAsset(dst, path);
            }
            else if (dst.shader != targetShader)
            {
                dst.shader = targetShader;
            }

            Color shadow = ShadowTint(tint);

            if (textured)
            {
                if (dst.HasProperty("_BaseMap"))
                    dst.SetTexture("_BaseMap", tex);
                if (dst.HasProperty("_BaseColor"))
                    dst.SetColor("_BaseColor", tint);
                if (dst.HasProperty("_ShadowColor"))
                    dst.SetColor("_ShadowColor", shadow);
                if (dst.HasProperty("_Threshold"))
                    dst.SetFloat("_Threshold", sourceName == "Water" ? 0.35f : 0.5f);
            }
            else
            {
                if (dst.HasProperty("_LightColor"))
                    dst.SetColor("_LightColor", tint);
                if (dst.HasProperty("_ShadowColor"))
                    dst.SetColor("_ShadowColor", shadow);
                if (dst.HasProperty("_Threshold"))
                    dst.SetFloat("_Threshold", 0.5f);
                if (dst.HasProperty("_Smoothness"))
                    dst.SetFloat("_Smoothness", 0.01f);
            }

            EditorUtility.SetDirty(dst);
            ToonCache[sourceName] = dst;
            return dst;
        }

        /// <summary>Sombra toon: versión más oscura y ligeramente fría del color base.</summary>
        static Color ShadowTint(Color baseColor)
        {
            Color shade = baseColor * 0.45f;
            shade.b = Mathf.Min(1f, shade.b + 0.05f);
            shade.a = 1f;
            return shade;
        }

        static void ApplyToonMaterials()
        {
            var toonByName = new Dictionary<string, Material>();
            var renderers = Object.FindObjectsByType<MeshRenderer>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            int touched = 0;
            foreach (MeshRenderer renderer in renderers)
            {
                Material[] mats = renderer.sharedMaterials;
                if (mats == null || mats.Length == 0)
                    continue;

                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material src = mats[i];
                    if (src == null || src.shader == null)
                    {
                        // Huecos en prefabs antiguos (p. ej. el aro del pozo).
                        mats[i] = TMat("StoneWall");
                        changed = true;
                        continue;
                    }
                    if (src.shader.name == WindShaderName)
                        continue;

                    // Los materiales de contorno (outline) de las casas se sustituyen
                    // por el material base del mismo renderer. El outline original
                    // dibuja una cáscara negra que tapaba paredes y tejados.
                    if (src.shader.name.ToLowerInvariant().Contains("outline") ||
                        src.name.ToLowerInvariant().Contains("outline"))
                    {
                        Material baseMat = null;
                        for (int j = i - 1; j >= 0; j--)
                        {
                            Material prev = mats[j];
                            if (prev == null || prev.shader == null)
                                continue;
                            if (prev.shader.name.ToLowerInvariant().Contains("outline") ||
                                prev.name.ToLowerInvariant().Contains("outline"))
                                continue;
                            baseMat = prev;
                            break;
                        }
                        if (baseMat == null && i + 1 < mats.Length)
                        {
                            Material next = mats[i + 1];
                            if (next != null && next.shader != null &&
                                !next.shader.name.ToLowerInvariant().Contains("outline") &&
                                !next.name.ToLowerInvariant().Contains("outline"))
                                baseMat = next;
                        }
                        if (baseMat != null && mats[i] != baseMat)
                        {
                            mats[i] = baseMat;
                            changed = true;
                        }
                        continue;
                    }

                    // Todos los materiales del escenario pasan a los Shader Graphs Toon.
                    // Las ventanas y faroles también, manteniendo su luz puntual.
                    if (!toonByName.TryGetValue(src.name, out Material toon))
                    {
                        toon = TMat(src.name);
                        toonByName[src.name] = toon;
                    }

                    if (toon != null && mats[i] != toon)
                    {
                        mats[i] = toon;
                        changed = true;
                    }
                }

                if (changed)
                {
                    renderer.sharedMaterials = mats;
                    EditorUtility.SetDirty(renderer);
                    touched++;
                }
            }

            Debug.Log($"[VillaToon] Materiales Toon aplicados a {touched} renderers.");
        }

        // ------------------------------------------------------------------
        //  Terreno y caminos
        // ------------------------------------------------------------------
        static void BuildGround(Transform root)
        {
            var ground = Prim(PrimitiveType.Cube, "Ground", root, TMat("Grass"),
                new Vector3(0f, -0.35f, 0f), new Vector3(120f, 0.7f, 120f));
            ground.GetComponent<Renderer>().sharedMaterial = TMat("Grass");
            var bc = ground.GetComponent<BoxCollider>();
            if (bc != null)
            {
                bc.center = Vector3.zero;
                bc.size = Vector3.one;
            }
        }

        static void BuildRoads(Transform root)
        {
            var roads = new GameObject("Roads").transform;
            roads.SetParent(root, false);

            Part("MainRoad", roads, TMat("Dirt"), new Vector3(0f, 0.02f, 0f), new Vector3(6f, 0.08f, 88f));
            Part("CrossRoad", roads, TMat("Dirt"), new Vector3(0f, 0.02f, 0f), new Vector3(88f, 0.08f, 5f));
            Part("Plaza", roads, TMat("Cobble"), new Vector3(0f, 0.05f, 0f), new Vector3(14f, 0.12f, 14f));
            Part("BridgePath", roads, TMat("Dirt"), new Vector3(10.5f, 0.03f, LakeCenter.z), new Vector3(13f, 0.08f, 2.6f));

            // Aceras hacia cada casa de las filas principales.
            foreach (float z in new[] { 30f, -32f })
                Part("HousePath", roads, TMat("Cobble"), new Vector3(-6.4f, 0.055f, z), new Vector3(5.2f, 0.1f, 1.8f));
            foreach (float z in new[] { 28f, -26f })
                Part("HousePath", roads, TMat("Cobble"), new Vector3(6.4f, 0.055f, z), new Vector3(5.2f, 0.1f, 1.8f));

            // Aceras hacia las casas de la calle transversal.
            foreach (float x in new[] { -34f, -18f, 18f, 34f })
            {
                Part("HousePath", roads, TMat("Cobble"), new Vector3(x, 0.055f, 8.2f), new Vector3(1.8f, 0.1f, 11.6f));
                Part("HousePath", roads, TMat("Cobble"), new Vector3(x, 0.055f, -8.2f), new Vector3(1.8f, 0.1f, 11.6f));
            }
        }

        // ------------------------------------------------------------------
        //  Lago y puente
        // ------------------------------------------------------------------
        static void BuildLake(Transform root)
        {
            var lake = new GameObject("Lake").transform;
            lake.SetParent(root, false);
            lake.position = LakeCenter;

            Prim(PrimitiveType.Cylinder, "Shore", lake, TMat("Sand"),
                new Vector3(0f, 0.02f, 0f), new Vector3(30f, 0.02f, 24f));
            Prim(PrimitiveType.Cylinder, "Water", lake, TMat("Water"),
                new Vector3(0f, 0.06f, 0f), new Vector3(27f, 0.03f, 21f));

            var rnd = new System.Random(1207);
            for (int i = 0; i < 20; i++)
            {
                float a = (float)(rnd.NextDouble() * Mathf.PI * 2.0);
                float rx = 14.2f + (float)rnd.NextDouble() * 1.6f;
                float rz = 11.0f + (float)rnd.NextDouble() * 1.4f;
                float s = 0.5f + (float)rnd.NextDouble() * 0.8f;
                Prim(PrimitiveType.Sphere, "Rock", lake, TMat("Rock"),
                    new Vector3(Mathf.Cos(a) * rx, 0.12f * s, Mathf.Sin(a) * rz),
                    new Vector3(s, s * 0.6f, s * 0.85f),
                    new Vector3(0f, (float)rnd.NextDouble() * 360f, 0f));
            }
        }

        static void BuildBridge(Transform root)
        {
            var bridge = new GameObject("WoodenBridge").transform;
            bridge.SetParent(root, false);

            const float deckY = 0.78f;
            const float z = -32f;
            const float width = 3.6f;
            const float xStart = 15.6f;
            const float xEnd = 44.4f;
            const float plank = 0.58f;
            const float gap = 0.62f;

            for (float x = xStart; x <= xEnd; x += gap)
            {
                Part("Plank", bridge, TMat("Wood"),
                    new Vector3(x, deckY, z), new Vector3(plank, 0.14f, width));
            }

            // Largueros bajo el tablero.
            Part("Beam", bridge, TMat("Wood_Dark"), new Vector3((xStart + xEnd) * 0.5f, deckY - 0.14f, z - 1.2f),
                new Vector3(xEnd - xStart, 0.16f, 0.22f));
            Part("Beam", bridge, TMat("Wood_Dark"), new Vector3((xStart + xEnd) * 0.5f, deckY - 0.14f, z + 1.2f),
                new Vector3(xEnd - xStart, 0.16f, 0.22f));

            // Postes y pasamanos.
            for (float x = xStart + 0.6f; x <= xEnd - 0.6f; x += 2.65f)
            {
                Part("Post", bridge, TMat("Wood_Dark"), new Vector3(x, deckY + 0.55f, z - 1.62f),
                    new Vector3(0.14f, 1.1f, 0.14f));
                Part("Post", bridge, TMat("Wood_Dark"), new Vector3(x, deckY + 0.55f, z + 1.62f),
                    new Vector3(0.14f, 1.1f, 0.14f));
            }
            Part("Rail", bridge, TMat("Wood"), new Vector3((xStart + xEnd) * 0.5f, deckY + 1.08f, z - 1.62f),
                new Vector3(xEnd - xStart, 0.12f, 0.14f));
            Part("Rail", bridge, TMat("Wood"), new Vector3((xStart + xEnd) * 0.5f, deckY + 1.08f, z + 1.62f),
                new Vector3(xEnd - xStart, 0.12f, 0.14f));

            // Rampas de acceso.
            var westRamp = Part("Ramp", bridge, TMat("Wood"), new Vector3(14.0f, 0.38f, z),
                new Vector3(4.6f, 0.16f, width));
            westRamp.transform.rotation = Quaternion.Euler(0f, 0f, 10.5f);
            var eastRamp = Part("Ramp", bridge, TMat("Wood"), new Vector3(46.0f, 0.38f, z),
                new Vector3(4.6f, 0.16f, width));
            eastRamp.transform.rotation = Quaternion.Euler(0f, 0f, -10.5f);

            // Pilotes en el agua.
            foreach (float x in new[] { 20f, 30f, 40f })
            {
                Part("Pile", bridge, TMat("Wood_Dark"), new Vector3(x, 0.25f, z - 1.9f),
                    new Vector3(0.24f, 1.4f, 0.24f));
                Part("Pile", bridge, TMat("Wood_Dark"), new Vector3(x, 0.25f, z + 1.9f),
                    new Vector3(0.24f, 1.4f, 0.24f));
            }
        }

        // ------------------------------------------------------------------
        //  Casas
        // ------------------------------------------------------------------
        static void BuildHouses(Transform root)
        {
            var parent = new GameObject("Houses").transform;
            parent.SetParent(root, false);

            SpawnHouse(parent, "House_Farm", -34f, 14f, 180f);
            SpawnHouse(parent, "House_Cottage", -18f, 14f, 180f);
            SpawnHouse(parent, "House_Rose", 18f, 14f, 180f);
            SpawnHouse(parent, "House_Stone", 34f, 14f, 180f);

            SpawnHouse(parent, "House_Manor", -34f, -14f, 0f);
            SpawnHouse(parent, "House_Cabin", -18f, -14f, 0f);
            SpawnHouse(parent, "House_Cottage", 18f, -14f, 0f);
            SpawnHouse(parent, "House_Stone", 34f, -14f, 0f);

            SpawnHouse(parent, "House_Farm", -12f, 30f, 90f);
            SpawnHouse(parent, "House_Stone", -12f, -32f, 90f);
            SpawnHouse(parent, "House_Cabin", 12f, 28f, -90f);
            SpawnHouse(parent, "House_Rose", 12f, -26f, -90f);
        }

        static void SpawnHouse(Transform parent, string prefabName, float x, float z, float yaw)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/{prefabName}.prefab");
            if (prefab == null)
            {
                Debug.LogWarning($"[VillaToon] Prefab no encontrado: {prefabName}");
                return;
            }
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, 0f, z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            GiveRoofVolume(go);

            // Pequeño jardín delantero con arbustos de viento.
            Vector3 front = go.transform.forward;
            Vector3 side = go.transform.right;
            SpawnBush(go.transform, go.transform.position + front * 3.2f + side * 2.0f, 1.0f);
            SpawnBush(go.transform, go.transform.position + front * 3.2f - side * 2.0f, 0.85f);
        }

        /// <summary>
        /// Da más volumen al tejado: lo hace más alto, aumenta un poco el alero
        /// y añade una cresta gruesa en el vértice. También estira los frontones
        /// para que sigan tapando el hueco bajo la cumbrera.
        /// </summary>
        static void GiveRoofVolume(GameObject house)
        {
            Transform roof = house.transform.Find("Roof");
            if (roof == null)
                return;

            const float heightBoost = 1.30f;
            const float eaveBoost = 1.04f;

            Vector3 rs = roof.localScale;
            roof.localScale = new Vector3(rs.x * eaveBoost, rs.y * heightBoost, rs.z * eaveBoost);

            Transform gables = house.transform.Find("Gables");
            if (gables != null)
            {
                Vector3 gs = gables.localScale;
                gables.localScale = new Vector3(gs.x, gs.y * heightBoost, gs.z);
            }

            MeshFilter mf = roof.GetComponent<MeshFilter>();
            Renderer roofRenderer = roof.GetComponent<Renderer>();
            if (mf == null || mf.sharedMesh == null || roofRenderer == null)
                return;

            Bounds lb = mf.sharedMesh.bounds;
            GameObject ridge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ridge.name = "RoofRidge";
            ridge.transform.SetParent(roof, false);
            ridge.transform.localPosition = new Vector3(0f, lb.max.y + 0.03f, lb.center.z);
            ridge.transform.localScale = new Vector3(0.22f, 0.18f, lb.size.z * 0.98f);

            Collider ridgeCollider = ridge.GetComponent<Collider>();
            if (ridgeCollider != null)
                Object.DestroyImmediate(ridgeCollider);

            ridge.GetComponent<Renderer>().sharedMaterial = roofRenderer.sharedMaterial;
        }

        // ------------------------------------------------------------------
        //  Mobiliario e iluminación
        // ------------------------------------------------------------------
        static void BuildProps(Transform root)
        {
            var props = new GameObject("Props").transform;
            props.SetParent(root, false);

            SpawnPrefab("Well", props, new Vector3(0f, 0.06f, 0f), 0f);
            SpawnPrefab("Bench", props, new Vector3(-4.4f, 0.06f, 4.2f), 180f);
            SpawnPrefab("Bench", props, new Vector3(4.4f, 0.06f, -4.2f), 0f);

            // Farolas a lo largo de la calle principal y de la plaza.
            float[] lampZ = { -38f, -26f, -12f, 12f, 26f, 38f };
            for (int i = 0; i < lampZ.Length; i++)
            {
                float x = (i % 2 == 0) ? -4.6f : 4.6f;
                SpawnPrefab("LampPost", props, new Vector3(x, 0f, lampZ[i]), 0f);
            }
            SpawnPrefab("LampPost", props, new Vector3(-8.5f, 0f, 8.5f), 0f);
            SpawnPrefab("LampPost", props, new Vector3(8.5f, 0f, -8.5f), 0f);
        }

        static void BuildLighting(Transform root)
        {
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.52f, 0.58f, 0.68f);

            var camGo = new GameObject("Main Camera");
            camGo.transform.SetParent(root, false);
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 34f, -74f);
            camGo.transform.rotation = Quaternion.Euler(26f, 0f, 0f);

            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 400f;
            camGo.AddComponent<AudioListener>();
        }

        // ------------------------------------------------------------------
        //  Vegetación y huerto
        // ------------------------------------------------------------------
        static void BuildVegetation(Transform root)
        {
            var veg = new GameObject("Vegetation").transform;
            veg.SetParent(root, false);

            GameObject[] treePrefabs =
            {
                AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/Tree_Round_Green.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/Tree_Round_Light.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/Tree_Round_Autumn.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/Tree_Pine.prefab")
            };

            var rnd = new System.Random(4411);
            int placed = 0;
            int guard = 0;
            while (placed < 34 && guard++ < 500)
            {
                float x = -54f + (float)rnd.NextDouble() * 108f;
                float z = -54f + (float)rnd.NextDouble() * 108f;

                if (Mathf.Abs(x) < 7f) continue;                       // calle principal
                if (Mathf.Abs(z) < 6f) continue;                       // calle transversal
                if (Mathf.Abs(x) < 20f && Mathf.Abs(z) < 20f) continue; // plaza
                if (x > 12f && z < -16f && z > -45f) continue;         // lago y puente
                if (x < -24f && z > 22f) continue;                     // huerto

                bool nearHouse = false;
                foreach (var house in HouseSpots)
                {
                    if (Mathf.Abs(x - house.x) < 8f && Mathf.Abs(z - house.z) < 7f)
                    {
                        nearHouse = true;
                        break;
                    }
                }
                if (nearHouse) continue;

                GameObject prefab = treePrefabs[rnd.Next(treePrefabs.Length)];
                if (prefab == null) continue;

                GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                tree.transform.SetParent(veg, false);
                tree.transform.position = new Vector3(x, 0f, z);
                tree.transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
                tree.transform.localScale = Vector3.one * (0.8f + (float)rnd.NextDouble() * 0.45f);
                placed++;
            }

            for (int i = 0; i < 22; i++)
            {
                float x = -48f + (float)rnd.NextDouble() * 96f;
                float z = -48f + (float)rnd.NextDouble() * 96f;
                if (Mathf.Abs(x) < 8f || Mathf.Abs(z) < 6f) continue;
                if (Mathf.Abs(x) < 20f && Mathf.Abs(z) < 20f) continue;
                if (x > 12f && z < -16f && z > -45f) continue;
                SpawnBush(veg, new Vector3(x, 0f, z), 0.7f + (float)rnd.NextDouble() * 0.8f);
            }
        }

        static void SpawnBush(Transform parent, Vector3 position, float scale)
        {
            Material bushMat = AssetDatabase.LoadAssetAtPath<Material>($"{SourceMaterialsFolder}/Wind/Bush_Wind.mat");
            GameObject bush = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bush.name = "Bush";
            bush.transform.SetParent(parent, false);
            bush.transform.position = position + new Vector3(0f, scale * 0.45f, 0f);
            bush.transform.localScale = new Vector3(scale * 1.25f, scale * 0.8f, scale * 1.1f);
            if (bushMat != null)
                bush.GetComponent<Renderer>().sharedMaterial = bushMat;
        }

        static void BuildField(Transform root)
        {
            var field = new GameObject("Field").transform;
            field.SetParent(root, false);
            field.position = FieldCenter;

            Part("Soil", field, TMat("Soil"), Vector3.zero, new Vector3(14f, 0.06f, 10f));
            for (int i = 0; i < 5; i++)
            {
                float z = -3.6f + i * 1.8f;
                Part("Crop", field, TMat("Crop"), new Vector3(0f, 0.16f, z), new Vector3(12.4f, 0.3f, 0.7f));
            }

            FenceLine(field, new Vector3(-7f, 0f, -5f), new Vector3(7f, 0f, -5f));
            FenceLine(field, new Vector3(7f, 0f, -5f), new Vector3(7f, 0f, 5f));
            FenceLine(field, new Vector3(7f, 0f, 5f), new Vector3(-7f, 0f, 5f));
            FenceLine(field, new Vector3(-7f, 0f, -5f), new Vector3(-7f, 0f, -2f));
            FenceLine(field, new Vector3(-7f, 0f, 0f), new Vector3(-7f, 0f, 5f));

            var scarecrow = new GameObject("Scarecrow").transform;
            scarecrow.SetParent(field, false);
            Part("Pole", scarecrow, TMat("Wood"), new Vector3(0f, 1.1f, 0f), new Vector3(0.1f, 2.2f, 0.1f));
            Part("Arms", scarecrow, TMat("Wood"), new Vector3(0f, 1.55f, 0f), new Vector3(1.5f, 0.08f, 0.08f));
            Part("Shirt", scarecrow, TMat("Cloth"), new Vector3(0f, 1.05f, 0f), new Vector3(0.6f, 0.7f, 0.24f));
            Part("Hat", scarecrow, TMat("Hay"), new Vector3(0f, 2.05f, 0f), new Vector3(0.55f, 0.12f, 0.55f));
        }

        static void FenceLine(Transform parent, Vector3 a, Vector3 b)
        {
            Vector3 dir = b - a;
            float length = dir.magnitude;
            if (length < 0.01f) return;

            Vector3 center = (a + b) * 0.5f;
            Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);

            var rail = Part("FenceRail", parent, TMat("Wood_Dark"), center + new Vector3(0f, 0.62f, 0f),
                new Vector3(0.1f, 0.12f, length));
            rail.transform.rotation = rot;

            int posts = Mathf.Max(2, Mathf.RoundToInt(length / 2.2f) + 1);
            for (int i = 0; i < posts; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)(posts - 1));
                Part("FencePost", parent, TMat("Wood_Dark"), p + new Vector3(0f, 0.5f, 0f),
                    new Vector3(0.14f, 1.0f, 0.14f));
            }
        }

        // ------------------------------------------------------------------
        //  Helpers
        // ------------------------------------------------------------------
        static readonly (float x, float z)[] HouseSpots =
        {
            (-34f, 14f), (-18f, 14f), (18f, 14f), (34f, 14f),
            (-34f, -14f), (-18f, -14f), (18f, -14f), (34f, -14f),
            (-12f, 30f), (-12f, -32f), (12f, 28f), (12f, -26f)
        };

        static GameObject SpawnPrefab(string prefabName, Transform parent, Vector3 position, float yaw)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/{prefabName}.prefab");
            if (prefab == null)
            {
                Debug.LogWarning($"[VillaToon] Prefab no encontrado: {prefabName}");
                return null;
            }
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        static GameObject Part(string name, Transform parent, Material mat, Vector3 position, Vector3 scale)
        {
            GameObject go = Prim(PrimitiveType.Cube, name, parent, mat, position, scale);
            return go;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Material mat,
            Vector3 position, Vector3 scale, Vector3? euler = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            if (euler.HasValue)
                go.transform.rotation = Quaternion.Euler(euler.Value);

            var renderer = go.GetComponent<Renderer>();
            if (renderer != null && mat != null)
                renderer.sharedMaterial = mat;
            return go;
        }

        static void AddSceneToBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath))
            {
                if (!scenes.Any(s => s.path == ScenePath && s.enabled))
                {
                    int idx = scenes.FindIndex(s => s.path == ScenePath);
                    scenes[idx] = new EditorBuildSettingsScene(ScenePath, true);
                }
            }
            else
            {
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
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
