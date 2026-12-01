// ============================================================================
//  VillageBuilder.cs  -  Genera una villa low-poly completa dentro de Unity.
//  Menu:  Village > Build Village In Current Scene
//  Crea: materiales, mallas, prefabs y la escena montada (casas, caminos,
//  plaza, pozo, farolas, arboles, estanque, huerto, vallas, flores, rocas...).
//  Compatible con Built-in RP y URP (detecta el shader automaticamente).
// ============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace VillageKit
{
    public static class VillageBuilder
    {
        const string Root = "Assets/Village";
        const float ManorZ = 38f;
        const float ManorDepth = 7f;

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();
        static readonly List<HouseInfo> houses = new List<HouseInfo>();
        static readonly Vector3 PondCenter = new Vector3(-24f, 0f, -28f);
        static readonly Vector3 FieldCenter = new Vector3(24f, 0f, -30f);
        static readonly string[] FlowerMats = { "Flower_Red", "Flower_Yellow", "Flower_Purple", "Flower_White" };
        static readonly string[] TexProps = { "_BaseMap", "_MainTex", "_BaseColorMap" };

        class HouseInfo { public Vector3 pos; public float w, d; public bool north; }

        class HouseSpec
        {
            public string name, wall, roof, door;
            public float w, d, h, rh;
            public bool flowers, chimney;
            public GameObject prefab;
        }

        // ------------------------------------------------------------------
        [MenuItem("Village/Build Village In Current Scene")]
        public static void BuildVillage()
        {
            try
            {
                EditorUtility.DisplayProgressBar("Village", "Preparando...", 0.05f);
                Random.InitState(1234);
                mats.Clear(); meshCache.Clear(); houses.Clear();

                var old = GameObject.Find("Village");
                if (old != null) Object.DestroyImmediate(old);

                PrepareFolders();
                ConfigureTextures();
                CreateMaterials();

                var root = new GameObject("Village").transform;

                EditorUtility.DisplayProgressBar("Village", "Terreno y caminos...", 0.2f);
                BuildGround(root);
                BuildRoads(root);

                EditorUtility.DisplayProgressBar("Village", "Prefabs...", 0.35f);
                var well = BuildWell();
                var lamp = BuildLamp();
                var bench = BuildBench();
                var treeG = BuildRoundTree("Tree_Round_Green", "Leaves_Green");
                var treeL = BuildRoundTree("Tree_Round_Light", "Leaves_Light");
                var treeA = BuildRoundTree("Tree_Round_Autumn", "Leaves_Autumn");
                var pine = BuildPine("Tree_Pine");

                EditorUtility.DisplayProgressBar("Village", "Casas...", 0.5f);
                BuildHouses(root);

                EditorUtility.DisplayProgressBar("Village", "Plaza y mobiliario...", 0.65f);
                var props = NewGroup("Props", root);
                Spawn(well, props, new Vector3(0f, 0.06f, 0f), 0f, 1f);
                Spawn(bench, props, new Vector3(-3.2f, 0.06f, 3.6f), 180f, 1f);
                Spawn(bench, props, new Vector3(3.2f, 0.06f, -3.6f), 0f, 1f);
                float[] lampX = { -30f, -16f, -4f, 4f, 16f, 30f };
                for (int i = 0; i < lampX.Length; i++)
                    Spawn(lamp, props, new Vector3(lampX[i], 0f, (i % 2 == 0) ? 2.8f : -2.8f), 0f, 1f);

                EditorUtility.DisplayProgressBar("Village", "Estanque y huerto...", 0.75f);
                BuildPond(root);
                BuildField(root);

                EditorUtility.DisplayProgressBar("Village", "Vegetacion...", 0.88f);
                BuildVegetation(root, new[] { treeG, treeL, treeA }, pine);

                SetupEnvironment(root);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                Selection.activeGameObject = root.gameObject;
                Debug.Log("[Village] Villa generada correctamente. Prefabs en " + Root + "/Prefabs");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // ------------------------------------------------------------------
        //  Carpetas / texturas / materiales
        // ------------------------------------------------------------------
        static void PrepareFolders()
        {
            foreach (var f in new[] { "Meshes", "Materials", "Prefabs" })
            {
                if (AssetDatabase.IsValidFolder(Root + "/" + f)) AssetDatabase.DeleteAsset(Root + "/" + f);
                AssetDatabase.CreateFolder(Root, f);
            }
        }

        static void ConfigureTextures()
        {
            foreach (var n in new[] { "window", "door" })
            {
                string path = Root + "/Textures/" + n + ".png";
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp != null && imp.wrapMode != TextureWrapMode.Clamp)
                {
                    imp.wrapMode = TextureWrapMode.Clamp;
                    imp.SaveAndReimport();
                }
            }
        }

        static Shader PickShader()
        {
            Shader s = null;
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (rp != null)
            {
                string n = rp.GetType().Name;
                if (n.Contains("Universal")) s = Shader.Find("Universal Render Pipeline/Lit");
                else if (n.Contains("HD")) s = Shader.Find("HDRP/Lit");
            }
            if (s == null) s = Shader.Find("Standard");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
            return s;
        }

        static Material MakeMat(string name, string tex, Color tint, float scale = 1f, float smooth = 0.08f, Color? emission = null)
        {
            var m = new Material(PickShader());
            m.name = name;
            foreach (var p in new[] { "_BaseColor", "_Color" })
                if (m.HasProperty(p)) m.SetColor(p, tint);
            if (tex != null)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + tex + ".png");
                if (t != null)
                {
                    foreach (var p in TexProps)
                        if (m.HasProperty(p))
                        {
                            m.SetTexture(p, t);
                            m.SetTextureScale(p, new Vector2(scale, scale));
                        }
                }
                else Debug.LogWarning("[Village] Falta la textura: " + tex);
            }
            foreach (var p in new[] { "_Smoothness", "_Glossiness" })
                if (m.HasProperty(p)) m.SetFloat(p, smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                m.SetColor("_EmissionColor", emission.Value);
            }
            AssetDatabase.CreateAsset(m, Root + "/Materials/" + name + ".mat");
            mats[name] = m;
            return m;
        }

        static Material M(string name)
        {
            Material m;
            if (!mats.TryGetValue(name, out m)) throw new Exception("Material no definido: " + name);
            return m;
        }

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

        static void CreateMaterials()
        {
            // Suelo y caminos
            MakeMat("Grass", "grass", Color.white, 1f, 0f);
            MakeMat("Dirt", "dirt", Color.white, 1f, 0f);
            MakeMat("Cobble", "cobble", Color.white, 1f, 0.05f);
            MakeMat("Soil", "dirt", C(0.55f, 0.42f, 0.35f), 1f, 0f);
            MakeMat("Sand", "dirt", C(1f, 0.92f, 0.65f), 1f, 0f);
            // Paredes
            MakeMat("Plaster_Cream", "plaster", C(1f, 0.93f, 0.76f));
            MakeMat("Plaster_Ocher", "plaster", C(0.96f, 0.76f, 0.46f));
            MakeMat("Plaster_White", "plaster", C(0.97f, 0.97f, 0.95f));
            MakeMat("Plaster_Rose", "plaster", C(0.95f, 0.70f, 0.66f));
            MakeMat("StoneWall", "stonewall", Color.white, 1f, 0.05f);
            MakeMat("Stone_Round", "stonewall", Color.white, 3f, 0.05f);
            MakeMat("Wood", "wood", Color.white);
            MakeMat("Wood_Dark", "wood", C(0.55f, 0.45f, 0.4f));
            // Tejados
            MakeMat("RoofRed", "roof", C(0.85f, 0.33f, 0.2f));
            MakeMat("RoofSlate", "roof", C(0.42f, 0.48f, 0.6f));
            MakeMat("RoofBrown", "roof", C(0.55f, 0.37f, 0.24f));
            // Puertas / ventanas
            MakeMat("Door_Blue", "door", C(0.3f, 0.5f, 0.82f));
            MakeMat("Door_Red", "door", C(0.72f, 0.2f, 0.18f));
            MakeMat("Door_Green", "door", C(0.25f, 0.52f, 0.3f));
            MakeMat("Window", "window", Color.white, 1f, 0.7f);
            // Vegetacion
            MakeMat("Bark", "bark", Color.white);
            MakeMat("Leaves_Green", "leaves", C(0.30f, 0.62f, 0.20f), 2f, 0.02f);
            MakeMat("Leaves_Light", "leaves", C(0.55f, 0.80f, 0.25f), 2f, 0.02f);
            MakeMat("Leaves_Autumn", "leaves", C(0.92f, 0.52f, 0.14f), 2f, 0.02f);
            MakeMat("Pine", "leaves", C(0.14f, 0.40f, 0.24f), 1f, 0.02f);
            MakeMat("Bush", "leaves", C(0.22f, 0.50f, 0.18f), 2f, 0.02f);
            MakeMat("Crop", "leaves", C(0.45f, 0.78f, 0.22f), 1f, 0.02f);
            // Agua y piedra suelta
            MakeMat("Water", "water", C(0.9f, 0.95f, 1f), 1f, 0.9f);
            MakeMat("Rock", "stonewall", C(0.85f, 0.85f, 0.9f), 2f, 0.05f);
            // Solo color
            MakeMat("Metal", null, C(0.13f, 0.13f, 0.15f), 1f, 0.45f);
            MakeMat("Lantern", null, C(1f, 0.92f, 0.65f), 1f, 0.3f, C(1.4f, 1.0f, 0.45f));
            MakeMat("Hay", null, C(0.9f, 0.76f, 0.35f), 1f, 0f);
            MakeMat("Cloth", null, C(0.75f, 0.2f, 0.2f), 1f, 0f);
            MakeMat("Flower_Red", null, C(0.9f, 0.15f, 0.2f), 1f, 0.1f);
            MakeMat("Flower_Yellow", null, C(1f, 0.85f, 0.15f), 1f, 0.1f);
            MakeMat("Flower_Purple", null, C(0.6f, 0.3f, 0.85f), 1f, 0.1f);
            MakeMat("Flower_White", null, C(0.97f, 0.97f, 0.97f), 1f, 0.1f);
        }

        // ------------------------------------------------------------------
        //  Generador de mallas con UV a escala de mundo
        // ------------------------------------------------------------------
        class MB
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> t = new List<int>();

            // Quad a,b,c,d en orden perimetral. a->b = eje V, b->c = eje U.
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float du, float dv, Vector3 hint)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, dv));
                uv.Add(new Vector2(du, dv)); uv.Add(new Vector2(du, 0f));
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), hint) >= 0f)
                    t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                else
                    t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 hint)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c);
                uv.Add(ua); uv.Add(ub); uv.Add(uc);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), hint) >= 0f)
                    t.AddRange(new[] { i, i + 1, i + 2 });
                else
                    t.AddRange(new[] { i, i + 2, i + 1 });
            }

            public Mesh Build()
            {
                var m = new Mesh();
                m.SetVertices(v);
                m.SetUVs(0, uv);
                m.SetTriangles(t, 0);
                m.RecalculateNormals();
                m.RecalculateTangents();
                m.RecalculateBounds();
                return m;
            }
        }

        static string F(float f)
        {
            return f.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', 'p').Replace('-', 'n');
        }

        static Mesh Cached(string key, Func<Mesh> make)
        {
            Mesh m;
            if (meshCache.TryGetValue(key, out m)) return m;
            m = make();
            m.name = key;
            AssetDatabase.CreateAsset(m, Root + "/Meshes/" + key + ".asset");
            meshCache[key] = m;
            return m;
        }

        // Caja con pivote en el centro de la base. tile <= 0 => UV normalizada 0..1 por cara.
        static Mesh BoxMesh(Vector3 s, float tile)
        {
            string key = "box_" + F(s.x) + "_" + F(s.y) + "_" + F(s.z) + "_t" + F(tile);
            return Cached(key, () =>
            {
                var mb = new MB();
                float x0 = -s.x / 2f, x1 = s.x / 2f, y0 = 0f, y1 = s.y, z0 = -s.z / 2f, z1 = s.z / 2f;
                Func<float, float> U = len => tile > 0f ? len * tile : 1f;
                mb.Quad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), U(s.x), U(s.y), Vector3.forward);
                mb.Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), U(s.x), U(s.y), Vector3.back);
                mb.Quad(new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), U(s.z), U(s.y), Vector3.right);
                mb.Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), U(s.z), U(s.y), Vector3.left);
                mb.Quad(new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), U(s.x), U(s.z), Vector3.up);
                mb.Quad(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y0, z0), U(s.x), U(s.z), Vector3.down);
                return mb.Build();
            });
        }

        // Prisma de n lados (troncos, postes)
        static Mesh CylMesh(float r, float h, int n, float tile)
        {
            string key = "cyl_" + F(r) + "_" + F(h) + "_" + n + "_t" + F(tile);
            return Cached(key, () =>
            {
                var mb = new MB();
                float seg = 2f * Mathf.PI * r / n * tile;
                for (int i = 0; i < n; i++)
                {
                    float a0 = 2f * Mathf.PI * i / n, a1 = 2f * Mathf.PI * (i + 1) / n;
                    var p0 = new Vector3(Mathf.Cos(a0) * r, 0f, Mathf.Sin(a0) * r);
                    var p1 = new Vector3(Mathf.Cos(a1) * r, 0f, Mathf.Sin(a1) * r);
                    var up = new Vector3(0f, h, 0f);
                    mb.Quad(p0, p0 + up, p1 + up, p1, seg, h * tile, new Vector3(p0.x + p1.x, 0f, p0.z + p1.z));
                }
                return mb.Build();
            });
        }

        static Mesh ConeMesh(float r, float h, int n)
        {
            string key = "cone_" + F(r) + "_" + F(h) + "_" + n;
            return Cached(key, () =>
            {
                var mb = new MB();
                var apex = new Vector3(0f, h, 0f);
                for (int i = 0; i < n; i++)
                {
                    float a0 = 2f * Mathf.PI * i / n, a1 = 2f * Mathf.PI * (i + 1) / n;
                    var p0 = new Vector3(Mathf.Cos(a0) * r, 0f, Mathf.Sin(a0) * r);
                    var p1 = new Vector3(Mathf.Cos(a1) * r, 0f, Mathf.Sin(a1) * r);
                    mb.Tri(p0, p1, apex, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f),
                        new Vector3(p0.x + p1.x, 0.4f, p0.z + p1.z));
                    mb.Tri(Vector3.zero, p1, p0, new Vector2(0.5f, 0.5f), new Vector2(1f, 0f), new Vector2(0f, 0f), Vector3.down);
                }
                return mb.Build();
            });
        }

        // Tejado a dos aguas (solo las dos vertientes, doble cara). Pivote: centro, a la altura del alero.
        static Mesh RoofMesh(float w, float d, float rh, float ov, float tile)
        {
            string key = "roof_" + F(w) + "_" + F(d) + "_" + F(rh) + "_" + F(ov);
            return Cached(key, () =>
            {
                var mb = new MB();
                float hx = w / 2f + ov, hz = d / 2f + ov;
                float slope = Mathf.Sqrt(hx * hx + rh * rh);
                float du = 2f * hz * tile, dv = slope * tile;

                var hintL = new Vector3(-rh, hx, 0f);
                var a = new Vector3(-hx, 0f, -hz); var b = new Vector3(0f, rh, -hz);
                var c = new Vector3(0f, rh, hz); var dd = new Vector3(-hx, 0f, hz);
                mb.Quad(a, b, c, dd, du, dv, hintL);
                mb.Quad(a, b, c, dd, du, dv, -hintL);

                var hintR = new Vector3(rh, hx, 0f);
                a = new Vector3(hx, 0f, hz); b = new Vector3(0f, rh, hz);
                c = new Vector3(0f, rh, -hz); dd = new Vector3(hx, 0f, -hz);
                mb.Quad(a, b, c, dd, du, dv, hintR);
                mb.Quad(a, b, c, dd, du, dv, -hintR);
                return mb.Build();
            });
        }

        // Triangulos de fachada bajo el tejado (usan el material de la pared)
        static Mesh GableMesh(float w, float d, float rh, float tile)
        {
            string key = "gable_" + F(w) + "_" + F(d) + "_" + F(rh) + "_t" + F(tile);
            return Cached(key, () =>
            {
                var mb = new MB();
                float z = d / 2f;
                var ua = new Vector2(0f, 0f); var ub = new Vector2(w * tile, 0f); var uc = new Vector2(w / 2f * tile, rh * tile);
                mb.Tri(new Vector3(-w / 2f, 0f, z), new Vector3(w / 2f, 0f, z), new Vector3(0f, rh, z), ua, ub, uc, Vector3.forward);
                mb.Tri(new Vector3(w / 2f, 0f, -z), new Vector3(-w / 2f, 0f, -z), new Vector3(0f, rh, -z), ua, ub, uc, Vector3.back);
                return mb.Build();
            });
        }

        // ------------------------------------------------------------------
        //  Helpers de GameObjects
        // ------------------------------------------------------------------
        static Transform NewGroup(string name, Transform parent)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            return g;
        }

        static GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 euler = default(Vector3))
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject Prim(PrimitiveType pt, string name, Transform parent, Material mat, Vector3 pos, Vector3 scale, Vector3 euler = default(Vector3))
        {
            var go = GameObject.CreatePrimitive(pt);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject SavePrefab(GameObject go, string name)
        {
            string path = Root + "/Prefabs/" + name + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static GameObject Spawn(GameObject prefab, Transform parent, Vector3 pos, float yaw, float scale)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.localPosition = pos;
            inst.transform.localEulerAngles = new Vector3(0f, yaw, 0f);
            inst.transform.localScale = Vector3.one * scale;
            return inst;
        }

        // ------------------------------------------------------------------
        //  Terreno y caminos
        // ------------------------------------------------------------------
        static void BuildGround(Transform root)
        {
            var g = Part("Ground", root, BoxMesh(new Vector3(90f, 0.5f, 90f), 0.25f), M("Grass"), new Vector3(0f, -0.5f, 0f));
            var bc = g.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.25f, 0f);
            bc.size = new Vector3(90f, 0.5f, 90f);
        }

        static void BuildRoads(Transform root)
        {
            var r = NewGroup("Roads", root);
            Part("MainRoad", r, BoxMesh(new Vector3(90f, 0.04f, 4f), 0.33f), M("Dirt"), Vector3.zero);
            Part("Plaza", r, BoxMesh(new Vector3(10f, 0.06f, 10f), 0.5f), M("Cobble"), Vector3.zero);
            float manorFront = ManorZ - ManorDepth / 2f - 0.15f;
            float len = manorFront - 5f;
            Part("SideRoad", r, BoxMesh(new Vector3(3f, 0.04f, len), 0.33f), M("Dirt"), new Vector3(0f, 0f, 5f + len / 2f));
        }

        // ------------------------------------------------------------------
        //  Casas
        // ------------------------------------------------------------------
        static void Window(Transform parent, Vector3 pos, float yaw, bool flowerBox, int seed)
        {
            var wg = NewGroup("Window", parent);
            wg.localPosition = pos;
            wg.localEulerAngles = new Vector3(0f, yaw, 0f);
            Part("Glass", wg, BoxMesh(new Vector3(1.0f, 1.1f, 0.08f), 0f), M("Window"), new Vector3(0f, 0f, 0.04f));
            Part("Sill", wg, BoxMesh(new Vector3(1.25f, 0.08f, 0.24f), 0.5f), M("Wood_Dark"), new Vector3(0f, -0.08f, 0.12f));
            if (flowerBox)
            {
                Part("FlowerBox", wg, BoxMesh(new Vector3(0.95f, 0.16f, 0.2f), 0.5f), M("Wood"), new Vector3(0f, -0.02f, 0.2f));
                for (int i = 0; i < 4; i++)
                {
                    string fm = FlowerMats[(seed + i) % FlowerMats.Length];
                    Prim(PrimitiveType.Sphere, "Flower", wg, M(fm), new Vector3(-0.36f + i * 0.24f, 0.2f, 0.2f), Vector3.one * 0.2f);
                }
            }
        }

        static GameObject BuildHouse(HouseSpec s)
        {
            var go = new GameObject(s.name);
            var t = go.transform;
            const float ov = 0.45f;
            const float baseY = 0.3f;
            float wallTile = (s.wall == "StoneWall" || s.wall == "Wood") ? 0.5f : 0.33f;

            Part("Foundation", t, BoxMesh(new Vector3(s.w + 0.3f, 0.35f, s.d + 0.3f), 0.5f), M("StoneWall"), Vector3.zero);
            Part("Walls", t, BoxMesh(new Vector3(s.w, s.h, s.d), wallTile), M(s.wall), new Vector3(0f, baseY, 0f));
            Part("Gables", t, GableMesh(s.w, s.d, s.rh, wallTile), M(s.wall), new Vector3(0f, baseY + s.h, 0f));
            Part("Roof", t, RoofMesh(s.w, s.d, s.rh, ov, 0.5f), M(s.roof), new Vector3(0f, baseY + s.h, 0f));

            // Puerta
            var dg = NewGroup("Door", t);
            dg.localPosition = new Vector3(0f, 0.35f, s.d / 2f);
            Part("Frame", dg, BoxMesh(new Vector3(1.3f, 2.2f, 0.08f), 0.5f), M("Wood_Dark"), new Vector3(0f, 0f, 0.04f));
            Part("Leaf", dg, BoxMesh(new Vector3(1.0f, 2.05f, 0.1f), 0f), M(s.door), new Vector3(0f, 0f, 0.06f));
            Prim(PrimitiveType.Sphere, "Knob", dg, M("Metal"), new Vector3(0.34f, 1.0f, 0.14f), Vector3.one * 0.09f);

            // Ventanas
            float wx = s.w / 2f - 1.25f;
            int seed = Mathf.Abs(s.name.GetHashCode()) % 4;
            Window(t, new Vector3(-wx, 1.25f, s.d / 2f), 0f, s.flowers, seed);
            Window(t, new Vector3(wx, 1.25f, s.d / 2f), 0f, s.flowers, seed + 1);
            Window(t, new Vector3(s.w / 2f, 1.25f, 0f), 90f, false, 0);
            Window(t, new Vector3(-s.w / 2f, 1.25f, 0f), -90f, false, 0);
            Window(t, new Vector3(0f, 1.25f, -s.d / 2f), 180f, false, 0);
            if (s.h > 3.2f)
            {
                float uy = baseY + s.h - 1.5f;
                Window(t, new Vector3(-wx, uy, s.d / 2f), 0f, false, 0);
                Window(t, new Vector3(0f, uy, s.d / 2f), 0f, false, 0);
                Window(t, new Vector3(wx, uy, s.d / 2f), 0f, false, 0);
            }

            // Chimenea
            if (s.chimney)
            {
                float ch = s.rh + 1.0f;
                Part("Chimney", t, BoxMesh(new Vector3(0.7f, ch, 0.7f), 0.5f), M("StoneWall"), new Vector3(s.w / 4f, baseY + s.h - 0.3f, -s.d / 4f));
                Part("ChimneyCap", t, BoxMesh(new Vector3(0.9f, 0.12f, 0.9f), 0.5f), M("Metal"), new Vector3(s.w / 4f, baseY + s.h - 0.3f + ch, -s.d / 4f));
            }

            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, (baseY + s.h + s.rh) / 2f, 0f);
            bc.size = new Vector3(s.w + 0.3f, baseY + s.h + s.rh, s.d + 0.3f);

            return SavePrefab(go, s.name);
        }

        static HouseSpec Spec(string name, float w, float d, float h, float rh, string wall, string roof, string door, bool flowers, bool chimney)
        {
            var s = new HouseSpec { name = name, w = w, d = d, h = h, rh = rh, wall = wall, roof = roof, door = door, flowers = flowers, chimney = chimney };
            s.prefab = BuildHouse(s);
            return s;
        }

        static void BuildHouses(Transform root)
        {
            var parent = NewGroup("Houses", root);
            var cottage = Spec("House_Cottage", 6f, 5f, 2.6f, 2.0f, "Plaster_Cream", "RoofRed", "Door_Blue", true, true);
            var stone = Spec("House_Stone", 7f, 5.5f, 2.8f, 2.2f, "StoneWall", "RoofSlate", "Door_Red", false, true);
            var cabin = Spec("House_Cabin", 5.5f, 5f, 2.5f, 1.8f, "Wood", "RoofBrown", "Door_Green", false, true);
            var farm = Spec("House_Farm", 8f, 6f, 3.2f, 2.4f, "Plaster_Ocher", "RoofRed", "Door_Green", true, true);
            var rose = Spec("House_Rose", 6.5f, 5f, 2.7f, 2.0f, "Plaster_Rose", "RoofSlate", "Door_Blue", true, true);
            var manor = Spec("House_Manor", 10f, ManorDepth, 3.8f, 3.0f, "Plaster_White", "RoofRed", "Door_Red", true, true);

            // Norte (z > 0, miran hacia -z)
            Place(parent, farm, -24f, 11f, true);
            Place(parent, cottage, -12f, 11f, true);
            Place(parent, rose, 12f, 11f, true);
            Place(parent, stone, 24f, 11f, true);
            // Sur (z < 0, miran hacia +z)
            Place(parent, cabin, -20f, -11f, false);
            Place(parent, stone, -10f, -11f, false);
            Place(parent, cottage, 10f, -11f, false);
            Place(parent, farm, 22f, -11f, false);
            // Casa grande al final del camino secundario
            Spawn(manor.prefab, parent, new Vector3(0f, 0f, ManorZ), 180f, 1f);
            houses.Add(new HouseInfo { pos = new Vector3(0f, 0f, ManorZ), w = manor.w, d = manor.d, north = true });
            var manorFlowers = NewGroup("ManorGarden", parent);
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                FlowerPatch(manorFlowers, new Vector3(sx * 7.2f, 0f, ManorZ - 2.5f));
                Bush(manorFlowers, new Vector3(sx * 4.6f, 0f, ManorZ - ManorDepth / 2f - 0.7f), 1.1f);
            }
        }

        static void Place(Transform parent, HouseSpec s, float x, float z, bool north)
        {
            Spawn(s.prefab, parent, new Vector3(x, 0f, z), north ? 180f : 0f, 1f);
            houses.Add(new HouseInfo { pos = new Vector3(x, 0f, z), w = s.w, d = s.d, north = north });

            float dir = north ? -1f : 1f;                    // hacia la calle
            float frontZ = z + dir * (s.d / 2f + 0.15f);
            float roadEdge = north ? 2f : -2f;
            float len = Mathf.Abs(frontZ - roadEdge);
            Part("Path", parent, BoxMesh(new Vector3(1.6f, 0.05f, len), 0.5f), M("Cobble"), new Vector3(x, 0f, (frontZ + roadEdge) / 2f));

            // Vallas con hueco para el camino
            float fz = frontZ + dir * 3f;
            Fence(parent, new Vector3(x - 3.2f, 0f, fz), new Vector3(x - 1.2f, 0f, fz));
            Fence(parent, new Vector3(x + 1.2f, 0f, fz), new Vector3(x + 3.2f, 0f, fz));

            // Arbustos en la fachada y flores en los laterales
            Bush(parent, new Vector3(x - (s.w / 2f - 0.2f), 0f, frontZ + dir * 0.5f), 1.0f);
            Bush(parent, new Vector3(x + (s.w / 2f - 0.2f), 0f, frontZ + dir * 0.5f), 1.0f);
            FlowerPatch(parent, new Vector3(x - (s.w / 2f + 1.0f), 0f, z));
            FlowerPatch(parent, new Vector3(x + (s.w / 2f + 1.0f), 0f, z));
        }

        // ------------------------------------------------------------------
        //  Props: valla, pozo, farola, banco, arbustos, flores, rocas
        // ------------------------------------------------------------------
        static void Fence(Transform parent, Vector3 a, Vector3 b)
        {
            var fg = NewGroup("Fence", parent);
            Vector3 dir = b - a;
            float L = dir.magnitude;
            int posts = Mathf.Max(2, Mathf.RoundToInt(L / 1.2f) + 1);
            Vector3 step = dir / (posts - 1);
            for (int i = 0; i < posts; i++)
                Part("Post", fg, BoxMesh(new Vector3(0.12f, 1.0f, 0.12f), 0.5f), M("Wood"), a + step * i);
            float yaw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
            Vector3 mid = (a + b) / 2f;
            foreach (float hgt in new[] { 0.3f, 0.7f })
                Part("Rail", fg, BoxMesh(new Vector3(L, 0.08f, 0.05f), 0.5f), M("Wood"), mid + Vector3.up * hgt, new Vector3(0f, yaw, 0f));
        }

        static void Bush(Transform parent, Vector3 pos, float size)
        {
            Prim(PrimitiveType.Sphere, "Bush", parent, M("Bush"), pos + Vector3.up * (0.38f * size), new Vector3(1.1f, 0.85f, 1.1f) * size,
                new Vector3(0f, Random.Range(0f, 360f), 0f));
        }

        static void FlowerPatch(Transform parent, Vector3 pos)
        {
            var g = NewGroup("Flowers", parent);
            g.localPosition = pos;
            string fm = FlowerMats[Random.Range(0, FlowerMats.Length)];
            for (int i = 0; i < 9; i++)
            {
                var off = new Vector3(Random.Range(-0.6f, 0.6f), 0.12f, Random.Range(-0.6f, 0.6f));
                Prim(PrimitiveType.Sphere, "Flower", g, M(i % 3 == 0 ? FlowerMats[Random.Range(0, FlowerMats.Length)] : fm), off, Vector3.one * 0.18f);
                Prim(PrimitiveType.Sphere, "Leaf", g, M("Bush"), off + Vector3.down * 0.08f, new Vector3(0.22f, 0.12f, 0.22f));
            }
        }

        static GameObject BuildWell()
        {
            var go = new GameObject("Well");
            var t = go.transform;
            Prim(PrimitiveType.Cylinder, "Ring", t, M("Stone_Round"), new Vector3(0f, 0.45f, 0f), new Vector3(2.2f, 0.45f, 2.2f));
            Prim(PrimitiveType.Cylinder, "Water", t, M("Water"), new Vector3(0f, 0.8f, 0f), new Vector3(1.7f, 0.02f, 1.7f));
            Part("PostL", t, BoxMesh(new Vector3(0.16f, 2.0f, 0.16f), 0.5f), M("Wood"), new Vector3(-1.0f, 0.5f, 0f));
            Part("PostR", t, BoxMesh(new Vector3(0.16f, 2.0f, 0.16f), 0.5f), M("Wood"), new Vector3(1.0f, 0.5f, 0f));
            Part("Beam", t, BoxMesh(new Vector3(2.3f, 0.12f, 0.12f), 0.5f), M("Wood_Dark"), new Vector3(0f, 2.05f, 0f));
            Part("Roof", t, RoofMesh(2.0f, 1.4f, 0.8f, 0.3f, 0.5f), M("RoofBrown"), new Vector3(0f, 2.5f, 0f));
            Prim(PrimitiveType.Cylinder, "Rope", t, M("Wood_Dark"), new Vector3(0f, 1.7f, 0f), new Vector3(0.03f, 0.35f, 0.03f));
            Prim(PrimitiveType.Cylinder, "Bucket", t, M("Wood_Dark"), new Vector3(0f, 1.25f, 0f), new Vector3(0.3f, 0.15f, 0.3f));
            var bc = go.AddComponent<CapsuleCollider>();
            bc.center = new Vector3(0f, 1f, 0f); bc.radius = 1.1f; bc.height = 2f;
            return SavePrefab(go, "Well");
        }

        static GameObject BuildLamp()
        {
            var go = new GameObject("LampPost");
            var t = go.transform;
            Part("Pole", t, CylMesh(0.07f, 3.2f, 8, 0.5f), M("Metal"), Vector3.zero);
            Part("Base", t, CylMesh(0.14f, 0.35f, 8, 0.5f), M("Metal"), Vector3.zero);
            Part("Lantern", t, BoxMesh(new Vector3(0.32f, 0.45f, 0.32f), 0.5f), M("Lantern"), new Vector3(0f, 3.2f, 0f));
            Part("Cap", t, ConeMesh(0.32f, 0.28f, 4), M("Metal"), new Vector3(0f, 3.65f, 0f), new Vector3(0f, 45f, 0f));
            var lg = new GameObject("Light");
            lg.transform.SetParent(t, false);
            lg.transform.localPosition = new Vector3(0f, 3.4f, 0f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 8f;
            l.intensity = 1.5f;
            l.color = new Color(1f, 0.82f, 0.5f);
            l.shadows = LightShadows.None;
            return SavePrefab(go, "LampPost");
        }

        static GameObject BuildBench()
        {
            var go = new GameObject("Bench");
            var t = go.transform;
            Part("Seat", t, BoxMesh(new Vector3(1.7f, 0.08f, 0.5f), 0.5f), M("Wood"), new Vector3(0f, 0.45f, 0f));
            Part("Back", t, BoxMesh(new Vector3(1.7f, 0.45f, 0.06f), 0.5f), M("Wood"), new Vector3(0f, 0.6f, -0.22f));
            Part("LegL", t, BoxMesh(new Vector3(0.1f, 0.45f, 0.45f), 0.5f), M("Wood_Dark"), new Vector3(-0.7f, 0f, 0f));
            Part("LegR", t, BoxMesh(new Vector3(0.1f, 0.45f, 0.45f), 0.5f), M("Wood_Dark"), new Vector3(0.7f, 0f, 0f));
            return SavePrefab(go, "Bench");
        }

        // ------------------------------------------------------------------
        //  Arboles
        // ------------------------------------------------------------------
        static GameObject BuildRoundTree(string name, string leaf)
        {
            var go = new GameObject(name);
            var t = go.transform;
            Part("Trunk", t, CylMesh(0.28f, 2.6f, 8, 0.5f), M("Bark"), Vector3.zero);
            Prim(PrimitiveType.Sphere, "Leaves_A", t, M(leaf), new Vector3(0f, 3.4f, 0f), Vector3.one * 3.2f);
            Prim(PrimitiveType.Sphere, "Leaves_B", t, M(leaf), new Vector3(1.0f, 2.9f, 0.4f), Vector3.one * 2.2f);
            Prim(PrimitiveType.Sphere, "Leaves_C", t, M(leaf), new Vector3(-0.9f, 3.0f, -0.5f), Vector3.one * 2.4f);
            Prim(PrimitiveType.Sphere, "Leaves_D", t, M(leaf), new Vector3(0.2f, 4.2f, -0.3f), Vector3.one * 2.0f);
            return SavePrefab(go, name);
        }

        static GameObject BuildPine(string name)
        {
            var go = new GameObject(name);
            var t = go.transform;
            Part("Trunk", t, CylMesh(0.22f, 1.8f, 8, 0.5f), M("Bark"), Vector3.zero);
            Part("Cone1", t, ConeMesh(1.7f, 2.4f, 9), M("Pine"), new Vector3(0f, 1.0f, 0f));
            Part("Cone2", t, ConeMesh(1.35f, 2.2f, 9), M("Pine"), new Vector3(0f, 2.3f, 0f), new Vector3(0f, 20f, 0f));
            Part("Cone3", t, ConeMesh(0.95f, 2.0f, 9), M("Pine"), new Vector3(0f, 3.6f, 0f), new Vector3(0f, 40f, 0f));
            return SavePrefab(go, name);
        }

        // ------------------------------------------------------------------
        //  Estanque, huerto, vegetacion
        // ------------------------------------------------------------------
        static void BuildPond(Transform root)
        {
            var p = NewGroup("Pond", root);
            p.localPosition = PondCenter;
            Prim(PrimitiveType.Cylinder, "Shore", p, M("Sand"), new Vector3(0f, 0.005f, 0f), new Vector3(15f, 0.005f, 15f));
            Prim(PrimitiveType.Cylinder, "Water", p, M("Water"), new Vector3(0f, 0.02f, 0f), new Vector3(12f, 0.015f, 12f));
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * Mathf.PI * 2f + Random.Range(-0.1f, 0.1f);
                float r = Random.Range(6.2f, 6.9f);
                float s = Random.Range(0.5f, 1.0f);
                Prim(PrimitiveType.Sphere, "Rock", p, M("Rock"), new Vector3(Mathf.Cos(a) * r, 0.12f * s, Mathf.Sin(a) * r),
                    new Vector3(s, s * 0.55f, s * 0.8f), new Vector3(0f, Random.Range(0f, 360f), 0f));
            }
        }

        static void BuildField(Transform root)
        {
            var f = NewGroup("Field", root);
            f.localPosition = FieldCenter;
            Part("Soil", f, BoxMesh(new Vector3(11.4f, 0.03f, 9.4f), 0.33f), M("Soil"), Vector3.zero);
            for (int i = 0; i < 6; i++)
            {
                float z = -3.75f + i * 1.5f;
                Part("Row", f, BoxMesh(new Vector3(10f, 0.2f, 0.8f), 0.33f), M("Soil"), new Vector3(0f, 0.03f, z));
                Part("Crop", f, BoxMesh(new Vector3(9.8f, 0.32f, 0.45f), 0.5f), M("Crop"), new Vector3(0f, 0.2f, z));
            }
            var fp = new Vector3(0f, 0f, 0f);
            Vector3 a = new Vector3(-6f, 0f, -5f), b = new Vector3(6f, 0f, -5f), c = new Vector3(6f, 0f, 5f), d = new Vector3(-6f, 0f, 5f);
            Fence(f, a, b); Fence(f, b, c); Fence(f, c, d); Fence(f, d, a);

            // Espantapajaros
            var s = NewGroup("Scarecrow", f);
            s.localPosition = new Vector3(0f, 0.2f, 0f);
            Part("Pole", s, BoxMesh(new Vector3(0.1f, 2.2f, 0.1f), 0.5f), M("Wood"), fp);
            Part("Arms", s, BoxMesh(new Vector3(1.4f, 0.08f, 0.08f), 0.5f), M("Wood"), new Vector3(0f, 1.5f, 0f));
            Part("Shirt", s, BoxMesh(new Vector3(0.55f, 0.65f, 0.22f), 0.5f), M("Cloth"), new Vector3(0f, 1.0f, 0f));
            Prim(PrimitiveType.Sphere, "Head", s, M("Hay"), new Vector3(0f, 2.0f, 0f), Vector3.one * 0.34f);
            Part("Hat", s, ConeMesh(0.3f, 0.35f, 8), M("Wood_Dark"), new Vector3(0f, 2.12f, 0f));
        }

        static bool Free(float x, float z, float margin)
        {
            if (Mathf.Abs(x) > 42f || Mathf.Abs(z) > 42f) return false;
            if (Mathf.Abs(z) < 3.5f + margin) return false;                                   // calle principal
            if (Mathf.Abs(x) < 7f + margin && Mathf.Abs(z) < 7f + margin) return false;        // plaza
            if (z > 0f && Mathf.Abs(x) < 3f + margin) return false;                            // camino secundario
            foreach (var h in houses)
            {
                float hw = Mathf.Max(h.w / 2f + 3f, 5.5f) + margin;
                if (Mathf.Abs(x - h.pos.x) > hw) continue;
                if (h.north && z > 0f && z < h.pos.z + h.d / 2f + 3f + margin) return false;
                if (!h.north && z < 0f && z > h.pos.z - h.d / 2f - 3f - margin) return false;
            }
            if (new Vector2(x - PondCenter.x, z - PondCenter.z).magnitude < 9.5f + margin) return false;
            if (Mathf.Abs(x - FieldCenter.x) < 8f + margin && Mathf.Abs(z - FieldCenter.z) < 7f + margin) return false;
            return true;
        }

        static void BuildVegetation(Transform root, GameObject[] roundTrees, GameObject pine)
        {
            var trees = NewGroup("Trees", root);
            var placed = new List<Vector2>();
            int count = 0, tries = 0;
            while (count < 70 && tries < 6000)
            {
                tries++;
                float x = Random.Range(-42f, 42f), z = Random.Range(-42f, 42f);
                if (!Free(x, z, 1.0f)) continue;
                bool close = false;
                foreach (var p in placed) if ((p - new Vector2(x, z)).sqrMagnitude < 12f) { close = true; break; }
                if (close) continue;
                placed.Add(new Vector2(x, z));
                GameObject prefab = Random.value < 0.45f ? pine : roundTrees[Random.value < 0.15f ? 2 : Random.Range(0, 2)];
                Spawn(prefab, trees, new Vector3(x, 0f, z), Random.Range(0f, 360f), Random.Range(0.8f, 1.3f));
                count++;
            }

            var bushes = NewGroup("Bushes", root);
            for (int i = 0, n = 0; i < 400 && n < 30; i++)
            {
                float x = Random.Range(-42f, 42f), z = Random.Range(-42f, 42f);
                if (!Free(x, z, 0.5f)) continue;
                Bush(bushes, new Vector3(x, 0f, z), Random.Range(0.8f, 1.5f));
                n++;
            }

            var rocks = NewGroup("Rocks", root);
            for (int i = 0, n = 0; i < 400 && n < 18; i++)
            {
                float x = Random.Range(-42f, 42f), z = Random.Range(-42f, 42f);
                if (!Free(x, z, 0.5f)) continue;
                float s = Random.Range(0.5f, 1.3f);
                Prim(PrimitiveType.Sphere, "Rock", rocks, M("Rock"), new Vector3(x, 0.15f * s, z), new Vector3(s, s * 0.6f, s * 0.8f),
                    new Vector3(0f, Random.Range(0f, 360f), 0f));
                n++;
            }

            var flowers = NewGroup("WildFlowers", root);
            for (int i = 0, n = 0; i < 400 && n < 14; i++)
            {
                float x = Random.Range(-42f, 42f), z = Random.Range(-42f, 42f);
                if (!Free(x, z, 0.5f)) continue;
                FlowerPatch(flowers, new Vector3(x, 0f, z));
                n++;
            }
        }

        // ------------------------------------------------------------------
        //  Luz y camara
        // ------------------------------------------------------------------
        static void SetupEnvironment(Transform root)
        {
            var sun = RenderSettings.sun;
            if (sun == null)
            {
                var lg = new GameObject("Village Sun");
                lg.transform.SetParent(root, false);
                sun = lg.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;
                RenderSettings.sun = sun;
            }
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            sun.color = new Color(1f, 0.96f, 0.88f);

            var cam = Camera.main;
            if (cam != null)
            {
                cam.transform.position = new Vector3(0f, 26f, -52f);
                cam.transform.rotation = Quaternion.Euler(27f, 0f, 0f);
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, 300f);
            }
        }
    }
}
