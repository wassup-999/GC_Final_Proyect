// ============================================================================
//  MedievalModelsBuilder.cs
//  Genera modelos 3D procedurales de aldea medieval listos para el Shader Graph
//  Toon + Outline del proyecto:
//    - Casas medievales (entramado de madera, piedra, alargada, esquina)
//    - Villas / casonas
//    - Pozo de piedra con tejadillo
//    - Iglesia con torre-campanario y ábside
//    - Lago con orilla, rocas, juncos y embarcadero
//    - Puente de madera arqueado
//    - Caminos / senderos modulares (recto, curva, cruce, plaza, final)
//
//  Menú: GC/Village/Medieval/...
//  Todo se guarda en Assets/Village/Models/Medieval (no toca assets previos).
// ============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GC.Medieval
{
    public static class MedievalModelsBuilder
    {
        const string BaseFolder = "Assets/Village/Models/Medieval";
        const string MeshFolder = BaseFolder + "/Meshes";
        const string MatFolder = BaseFolder + "/Materials";
        const string PrefabFolder = BaseFolder + "/Prefabs";
        const string ScenePath = "Assets/Scenes/Medieval_Village.unity";
        const string Version = "v1_";

        const string ToonShaderName = "Shader Graphs/Toon";
        const string OutlineShaderName = "Shader Graphs/SG_Toon_Outline";

        static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();
        static Dictionary<string, Material> s_toonIndex;
        static Material s_outline;
        static Material s_window;
        static Material s_stained;
        static Material s_plank;
        static Material s_leafGreen;
        static Material s_leafLight;
        static Material s_leafPine;

        // ------------------------------------------------------------------
        //  Menús
        // ------------------------------------------------------------------
        [MenuItem("GC/Village/Medieval/1. Generar Modelos (Toon + Outline)", priority = 1)]
        public static void BuildAllModels()
        {
            if (!BeginBuild()) return;
            try
            {
                EditorUtility.DisplayProgressBar("Modelos Medievales", "Preparando carpetas y materiales...", 0.05f);
                EnsureFolders();
                InitMaterials();

                EditorUtility.DisplayProgressBar("Modelos Medievales", "Casas medievales...", 0.2f);
                BuildHousePrefabs();

                EditorUtility.DisplayProgressBar("Modelos Medievales", "Villas y casonas...", 0.4f);
                BuildVillaPrefabs();

                EditorUtility.DisplayProgressBar("Modelos Medievales", "Iglesia y pozo...", 0.55f);
                BuildChurchPrefab();
                BuildWellPrefab();

                EditorUtility.DisplayProgressBar("Modelos Medievales", "Lago y puente...", 0.7f);
                BuildLakePrefab();
                BuildBridgePrefab();

                EditorUtility.DisplayProgressBar("Modelos Medievales", "Caminos y senderos...", 0.85f);
                BuildPathPrefabs();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[Medieval] Modelos generados en " + PrefabFolder);
                Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "/Church_Medieval.prefab");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("GC/Village/Medieval/2. Montar Escena de Ejemplo", priority = 2)]
        public static void BuildShowcaseScene()
        {
            if (!BeginBuild()) return;
            EnsureFolders();
            InitMaterials();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "/House_Medieval_Timber.prefab") == null)
            {
                Debug.LogWarning("[Medieval] Primero genera los modelos (menú 1).");
                return;
            }
            try
            {
                EditorUtility.DisplayProgressBar("Aldea Medieval", "Creando escena...", 0.1f);
                EditorSceneManager.SaveOpenScenes();
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                PopulateScene(scene);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("GC/Village/Medieval/3. Aplicar Toon + Outline a la Selección", priority = 3)]
        public static void ApplyOutlineToSelection()
        {
            s_outline = CreateOutlineMaterial();
            if (s_outline == null) return;
            InitMaterials();
            int count = 0;
            foreach (GameObject go in Selection.gameObjects)
            {
                foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.sharedMaterial == null || r.sharedMaterial == s_outline || r.sharedMaterial.shader == s_outline.shader) continue;
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    if (r.transform.Find(r.name + "_Outline") != null) continue;

                    Mesh shell = OutlineMesh(mf.sharedMesh);
                    if (shell == null) continue;
                    var ol = new GameObject(r.name + "_Outline");
                    ol.transform.SetParent(r.transform, false);
                    ol.AddComponent<MeshFilter>().sharedMesh = shell;
                    ol.AddComponent<MeshRenderer>().sharedMaterial = s_outline;
                    ol.layer = r.gameObject.layer;
                    EditorUtility.SetDirty(r);
                    count++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Medieval] Toon + Outline (contorno constante) aplicado a {count} renderers.");
        }

        static bool BeginBuild()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Medieval", "Sal del modo Play antes de generar.", "OK");
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------
        //  Carpetas y materiales
        // ------------------------------------------------------------------
        static void EnsureFolders()
        {
            EnsureFolder(BaseFolder);
            EnsureFolder(MeshFolder);
            EnsureFolder(MatFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder("Assets/Scenes");
        }

        static void InitMaterials()
        {
            MatCache.Clear();
            s_toonIndex = null;
            s_outline = CreateOutlineMaterial();
            s_window = CreateSimpleToon("M_Medieval_Window", new Color(0.16f, 0.32f, 0.42f));
            s_stained = CreateSimpleToon("M_Medieval_StainedGlass", new Color(0.22f, 0.14f, 0.40f));
            s_plank = Mat("Wood_Toon");
            s_leafGreen = CreateSimpleToon("M_Medieval_LeavesGreen", new Color(0.30f, 0.52f, 0.24f));
            s_leafLight = CreateSimpleToon("M_Medieval_LeavesLight", new Color(0.46f, 0.66f, 0.30f));
            s_leafPine = CreateSimpleToon("M_Medieval_LeavesPine", new Color(0.18f, 0.36f, 0.24f));
        }

        static void BuildToonIndex()
        {
            if (s_toonIndex != null) return;
            s_toonIndex = new Dictionary<string, Material>();
            foreach (string guid in AssetDatabase.FindAssets("t:Material"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.Replace('\\', '/').Contains("Graphic Proyect")) continue;
                Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == null) continue;
                if (m.shader.name != ToonShaderName) continue;
                if (!s_toonIndex.ContainsKey(m.name)) s_toonIndex.Add(m.name, m);
            }
        }

        static Material Mat(string toonName)
        {
            if (MatCache.TryGetValue(toonName, out Material cached) && cached != null)
                return cached;

            BuildToonIndex();
            if (s_toonIndex.TryGetValue(toonName, out Material m) && m != null)
            {
                MatCache[toonName] = m;
                return m;
            }

            // Respaldo: cualquier material con ese nombre.
            foreach (string guid in AssetDatabase.FindAssets(toonName + " t:Material"))
            {
                Material candidate = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (candidate != null && candidate.name == toonName)
                {
                    MatCache[toonName] = candidate;
                    return candidate;
                }
            }
            Debug.LogWarning("[Medieval] Material Toon no encontrado: " + toonName + ". Se usa un color plano.");
            Material fallback = CreateSimpleToon("M_Medieval_" + toonName, new Color(0.7f, 0.7f, 0.7f));
            MatCache[toonName] = fallback;
            return fallback;
        }

        static Material CreateSimpleToon(string fileName, Color color)
        {
            EnsureFolder(MatFolder);
            string path = MatFolder + "/" + fileName + ".mat";
            Shader sh = Shader.Find(ToonShaderName);
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != sh)
            {
                m.shader = sh;
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", color * 0.45f);
            if (m.HasProperty("_Threshold")) m.SetFloat("_Threshold", 0.5f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material CreateOutlineMaterial()
        {
            EnsureFolder(MatFolder);
            string path = MatFolder + "/M_Medieval_Outline.mat";
            Shader sh = Shader.Find(OutlineShaderName);
            if (sh == null) return null;
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != sh) m.shader = sh;
            if (m.HasProperty("_Outline_Color")) m.SetColor("_Outline_Color", Color.black);
            // El shader escala la POSICION en espacio de objeto por este valor, así que 1 = sin
            // escalar. El grosor real del contorno se hornea en la malla de contorno (constante
            // en metros), de modo que no depende del tamaño del objeto.
            if (m.HasProperty("_Outline_Size")) m.SetFloat("_Outline_Size", 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------
        //  Constructor de mallas con UV a escala de mundo
        // ------------------------------------------------------------------
        class MB
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> t = new List<int>();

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

            public void Disk(Vector3 center, float radius, int sides, bool up)
            {
                Vector3 hint = up ? Vector3.up : Vector3.down;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = 2f * Mathf.PI * i / sides;
                    float a1 = 2f * Mathf.PI * (i + 1) / sides;
                    var p0 = center + new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                    var p1 = center + new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                    Tri(center, p0, p1, new Vector2(0.5f, 0.5f), new Vector2(0.5f + Mathf.Cos(a0) * 0.5f, 0.5f + Mathf.Sin(a0) * 0.5f),
                        new Vector2(0.5f + Mathf.Cos(a1) * 0.5f, 0.5f + Mathf.Sin(a1) * 0.5f), hint);
                }
            }

            public Mesh Build(string name, bool outline)
            {
                var m = new Mesh { name = name };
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
            return f.ToString("0.###", CultureInfo.InvariantCulture).Replace('.', 'p').Replace('-', 'n');
        }

        static Mesh Cached(string key, Func<Mesh> make)
        {
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            EnsureFolder(MeshFolder);
            string path = MeshFolder + "/" + Version + key + ".asset";
            Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m == null)
            {
                m = make();
                m.name = key;
                AssetDatabase.CreateAsset(m, path);
            }
            MeshCache[key] = m;
            return m;
        }

        // ------------------------------------------------------------------
        //  Malla de contorno (inverted hull)
        //  Se desplaza cada vértice a lo largo de su normal media una cantidad
        //  fija en metros. El shader SG_Toon_Outline se usa con _Outline_Size = 1,
        //  por lo que el grosor es constante e independiente del tamaño del objeto.
        // ------------------------------------------------------------------
        static readonly Dictionary<Mesh, Mesh> OutlineCache = new Dictionary<Mesh, Mesh>();

        const float OutlineWidth = 0.1f;

        static Mesh OutlineMesh(Mesh src)
        {
            if (src == null) return null;
            if (src != null && OutlineCache.TryGetValue(src, out Mesh cached) && cached != null) return cached;

            string assetPath = AssetDatabase.GetAssetPath(src);
            bool isAsset = !string.IsNullOrEmpty(assetPath);

            Mesh outline;
            if (isAsset)
            {
                string path = MeshFolder + "/" + src.name + "_ol_" + F(OutlineWidth) + ".asset";
                outline = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (outline == null)
                {
                    outline = BuildOutlineMesh(src, OutlineWidth);
                    outline.name = src.name + "_outline";
                    AssetDatabase.CreateAsset(outline, path);
                }
            }
            else
            {
                outline = BuildOutlineMesh(src, OutlineWidth);
                outline.name = src.name + "_outline";
            }
            OutlineCache[src] = outline;
            return outline;
        }

        static Mesh BuildOutlineMesh(Mesh src, float width)
        {
            Vector3[] sv = src.vertices;
            int[] tris = src.GetTriangles(0);
            var weld = new Dictionary<Vector3Int, int>();
            var weldedPos = new List<Vector3>();
            var weldedNrm = new List<Vector3>();
            var remap = new int[sv.Length];
            const float q = 1000f;

            for (int i = 0; i < sv.Length; i++)
            {
                var key = new Vector3Int(
                    Mathf.RoundToInt(sv[i].x * q),
                    Mathf.RoundToInt(sv[i].y * q),
                    Mathf.RoundToInt(sv[i].z * q));
                if (!weld.TryGetValue(key, out int idx))
                {
                    idx = weldedPos.Count;
                    weld.Add(key, idx);
                    weldedPos.Add(sv[i]);
                    weldedNrm.Add(Vector3.zero);
                }
                remap[i] = idx;
            }

            for (int i = 0; i < tris.Length; i += 3)
            {
                int a = remap[tris[i]], b = remap[tris[i + 1]], c = remap[tris[i + 2]];
                Vector3 fn = Vector3.Cross(weldedPos[b] - weldedPos[a], weldedPos[c] - weldedPos[a]);
                if (fn.sqrMagnitude < 1e-10f) continue;
                weldedNrm[a] += fn;
                weldedNrm[b] += fn;
                weldedNrm[c] += fn;
            }

            var verts = new Vector3[sv.Length];
            var normals = new Vector3[sv.Length];
            for (int i = 0; i < sv.Length; i++)
            {
                Vector3 n = weldedNrm[remap[i]];
                n = n.sqrMagnitude > 1e-10f ? n.normalized : Vector3.up;
                normals[i] = n;
                verts[i] = sv[i] + n * width;
            }

            var m = new Mesh();
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        // Caja con pivote en el centro de la base (y=0).
        static Mesh BoxBase(Vector3 s, float tile, bool outline = true)
        {
            return Cached("box_" + F(s.x) + "_" + F(s.y) + "_" + F(s.z) + "_t" + F(tile) + (outline ? "_o" : ""), () =>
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
                return mb.Build("box", outline);
            });
        }

        // Caja con pivote en el centro geométrico.
        static Mesh BoxCentered(Vector3 s, float tile, bool outline = true)
        {
            return Cached("boxc_" + F(s.x) + "_" + F(s.y) + "_" + F(s.z) + "_t" + F(tile) + (outline ? "_o" : ""), () =>
            {
                var mb = new MB();
                float x0 = -s.x / 2f, x1 = s.x / 2f, y0 = -s.y / 2f, y1 = s.y / 2f, z0 = -s.z / 2f, z1 = s.z / 2f;
                Func<float, float> U = len => tile > 0f ? len * tile : 1f;
                mb.Quad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), U(s.x), U(s.y), Vector3.forward);
                mb.Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), U(s.x), U(s.y), Vector3.back);
                mb.Quad(new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), U(s.z), U(s.y), Vector3.right);
                mb.Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), U(s.z), U(s.y), Vector3.left);
                mb.Quad(new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), U(s.x), U(s.z), Vector3.up);
                mb.Quad(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y0, z0), U(s.x), U(s.z), Vector3.down);
                return mb.Build("boxc", outline);
            });
        }

        // Prisma de n lados con tapas opcionales.
        static Mesh CylMesh(float r, float h, int n, float tile, bool caps = true, bool outline = true)
        {
            return Cached("cyl_" + F(r) + "_" + F(h) + "_" + n + "_t" + F(tile) + (caps ? "_c" : "") + (outline ? "_o" : ""), () =>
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
                if (caps)
                {
                    mb.Disk(new Vector3(0f, h, 0f), r, n, true);
                    mb.Disk(Vector3.zero, r, n, false);
                }
                return mb.Build("cyl", outline);
            });
        }

        static Mesh ConeMesh(float r, float h, int n, bool outline = true)
        {
            return Cached("cone_" + F(r) + "_" + F(h) + "_" + n + (outline ? "_o" : ""), () =>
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
                return mb.Build("cone", outline);
            });
        }

        // Tejado a dos aguas con espesor (cerrado), cumbrera a lo largo de Z.
        // Pivote en el centro del alero.
        static Mesh RoofMesh(float w, float d, float rh, float ov, float tile, bool outline = true)
        {
            return Cached("roof2_" + F(w) + "_" + F(d) + "_" + F(rh) + "_" + F(ov) + "_t" + F(tile) + (outline ? "_o" : ""), () =>
            {
                var mb = new MB();
                float hx = w / 2f + ov, hz = d / 2f + ov;
                float slope = Mathf.Sqrt(hx * hx + rh * rh);
                float du = 2f * hz * tile, dv = slope * tile;

                var hintL = new Vector3(-rh, hx, 0f).normalized;
                AddSlab(mb, new Vector3(-hx, 0f, -hz), new Vector3(0f, rh, -hz),
                    new Vector3(0f, rh, hz), new Vector3(-hx, 0f, hz), hintL, 0.18f, du, dv);

                var hintR = new Vector3(rh, hx, 0f).normalized;
                AddSlab(mb, new Vector3(hx, 0f, hz), new Vector3(0f, rh, hz),
                    new Vector3(0f, rh, -hz), new Vector3(hx, 0f, -hz), hintR, 0.18f, du, dv);

                return mb.Build("roof", outline);
            });
        }

        // Losa delgada: cara superior, cara inferior y cuatro cantos.
        static void AddSlab(MB mb, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector3 n, float thickness, float du, float dv)
        {
            Vector3 t = -n * thickness;
            Vector3 q0 = p0 + t, q1 = p1 + t, q2 = p2 + t, q3 = p3 + t;
            Vector3 center = (p0 + p1 + p2 + p3) * 0.25f;

            mb.Quad(p0, p1, p2, p3, du, dv, n);
            mb.Quad(q0, q3, q2, q1, du, dv, -n);

            SlabEdge(mb, p0, p1, q1, q0, center, n, du, thickness);
            SlabEdge(mb, p1, p2, q2, q1, center, n, du, thickness);
            SlabEdge(mb, p2, p3, q3, q2, center, n, du, thickness);
            SlabEdge(mb, p3, p0, q0, q3, center, n, du, thickness);
        }

        static void SlabEdge(MB mb, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Vector3 center, Vector3 n, float du, float thickness)
        {
            Vector3 mid = (a + b) * 0.5f;
            Vector3 outDir = mid - center;
            outDir -= Vector3.Dot(outDir, n) * n;
            if (outDir.sqrMagnitude < 1e-6f) outDir = Vector3.Cross(b - a, n);
            mb.Quad(a, b, c, d, du, thickness, outDir.normalized);
        }

        static Mesh GableMesh(float w, float d, float rh, float tile, bool outline = true)
        {
            return Cached("gable_" + F(w) + "_" + F(d) + "_" + F(rh) + "_t" + F(tile) + (outline ? "_o" : ""), () =>
            {
                var mb = new MB();
                float z = d / 2f;
                var ua = new Vector2(0f, 0f); var ub = new Vector2(w * tile, 0f); var uc = new Vector2(w / 2f * tile, rh * tile);
                mb.Tri(new Vector3(-w / 2f, 0f, z), new Vector3(w / 2f, 0f, z), new Vector3(0f, rh, z), ua, ub, uc, Vector3.forward);
                mb.Tri(new Vector3(w / 2f, 0f, -z), new Vector3(-w / 2f, 0f, -z), new Vector3(0f, rh, -z), ua, ub, uc, Vector3.back);
                return mb.Build("gable", outline);
            });
        }

        // Segmento de sendero curvo (arco en el plano XZ).
        static Mesh ArcPathMesh(float radius, float width, float angleDeg, int segments, float tile)
        {
            return Cached("arc_" + F(radius) + "_" + F(width) + "_" + F(angleDeg) + "_" + segments, () =>
            {
                var mb = new MB();
                float r0 = radius - width / 2f, r1 = radius + width / 2f;
                for (int i = 0; i < segments; i++)
                {
                    float a0 = Mathf.Deg2Rad * angleDeg * i / segments;
                    float a1 = Mathf.Deg2Rad * angleDeg * (i + 1) / segments;
                    var p0 = new Vector3(Mathf.Cos(a0) * r0, 0f, Mathf.Sin(a0) * r0);
                    var p1 = new Vector3(Mathf.Cos(a0) * r1, 0f, Mathf.Sin(a0) * r1);
                    var p2 = new Vector3(Mathf.Cos(a1) * r1, 0f, Mathf.Sin(a1) * r1);
                    var p3 = new Vector3(Mathf.Cos(a1) * r0, 0f, Mathf.Sin(a1) * r0);
                    mb.Quad(p0, p1, p2, p3, width * tile, radius * Mathf.Deg2Rad * angleDeg / segments * tile, Vector3.up);
                }
                return mb.Build("arc", false);
            });
        }

        // ------------------------------------------------------------------
        //  Helpers de GameObjects y prefabs
        // ------------------------------------------------------------------
        static Transform Group(string name, Transform parent, Vector3 pos)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.localPosition = pos;
            return g;
        }

        static GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 euler = default(Vector3), bool outline = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;

            // Contorno: hijo con la misma malla desplazada por normales y el shader de outline.
            if (outline && s_outline != null)
            {
                Mesh shell = OutlineMesh(mesh);
                if (shell != null)
                {
                    var ol = new GameObject(name + "_Outline");
                    ol.transform.SetParent(go.transform, false);
                    ol.AddComponent<MeshFilter>().sharedMesh = shell;
                    ol.AddComponent<MeshRenderer>().sharedMaterial = s_outline;
                    ol.layer = go.layer;
                }
            }
            return go;
        }

        static GameObject FinishPrefab(GameObject root, string prefabName)
        {
            EnsureFolder(PrefabFolder);
            string path = PrefabFolder + "/" + prefabName + ".prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------
        //  Casas medievales
        // ------------------------------------------------------------------
        static void BuildHousePrefabs()
        {
            MakeHouse("House_Medieval_Timber", 6.4f, 5.2f, 2.6f, 2.2f, 2.4f,
                Mat("Plaster_Cream_Toon"), Mat("RoofRed_Toon"), Mat("Door_Blue_Toon"), true, true, true);
            MakeHouse("House_Medieval_Stone", 7.2f, 5.8f, 3.0f, 2.0f, 2.6f,
                Mat("StoneWall_Toon"), Mat("RoofSlate_Toon"), Mat("Door_Green_Toon"), false, true, false);
            MakeHouse("House_Medieval_Ochre", 5.8f, 4.8f, 2.4f, 2.0f, 2.6f,
                Mat("Plaster_Ocher_Toon"), Mat("RoofBrown_Toon"), Mat("Door_Red_Toon"), true, true, true);
            MakeHouse("House_Medieval_Long", 10.5f, 5.0f, 2.8f, 2.0f, 2.6f,
                Mat("Plaster_White_Toon"), Mat("RoofRed_Toon"), Mat("Door_Blue_Toon"), true, true, true);
            MakeHouse("House_Medieval_Rose", 6.0f, 5.0f, 2.5f, 2.1f, 2.8f,
                Mat("Plaster_Rose_Toon"), Mat("RoofSlate_Toon"), Mat("Door_Green_Toon"), true, false, true);
        }

        static void MakeHouse(string name, float w, float d, float h1, float h2, float rh,
            Material wall, Material roof, Material door, bool jetty, bool chimney, bool timber)
        {
            var root = new GameObject(name).transform;
            var body = Group("Body", root, Vector3.zero);

            // Cimiento de piedra.
            Part("Foundation", body, BoxBase(new Vector3(w + 0.45f, 0.5f, d + 0.45f), 0.45f), Mat("StoneWall_Toon"), Vector3.zero);

            // Planta baja.
            Part("Walls_Ground", body, BoxBase(new Vector3(w, h1, d), 0.5f), wall, new Vector3(0f, 0.5f, 0f));

            float eave = 0.5f + h1;
            float ww = w, dd = d;

            if (h2 > 0.01f)
            {
                if (jetty)
                {
                    // Vuelo del piso superior (típico entramado medieval).
                    Part("JettyBeam", body, BoxCentered(new Vector3(w + 0.55f, 0.24f, d + 0.55f), 0.5f),
                        Mat("Wood_Dark_Toon"), new Vector3(0f, eave + 0.02f, 0f));
                    ww = w + 0.55f;
                    dd = d + 0.55f;
                    eave += 0.14f;
                }
                Part("Walls_Upper", body, BoxBase(new Vector3(ww, h2, dd), 0.5f), wall, new Vector3(0f, eave, 0f));
                eave += h2;
            }

            // Tejado y frontones.
            Part("Roof", body, RoofMesh(ww, dd, rh, 0.42f, 0.62f), roof, new Vector3(0f, eave, 0f));
            Part("Gables", body, GableMesh(ww, dd, rh, 0.5f), wall, new Vector3(0f, eave, 0f), default, false);
            Part("RidgeBeam", body, BoxCentered(new Vector3(0.2f, 0.18f, dd + 0.7f), 0.5f),
                Mat("Wood_Dark_Toon"), new Vector3(0f, eave + rh * 0.99f, 0f));

            if (chimney)
            {
                Part("Chimney", body, BoxBase(new Vector3(0.62f, 1.9f, 0.62f), 0.5f),
                    Mat("StoneWall_Toon"), new Vector3(ww * 0.27f, eave + rh * 0.28f, -dd * 0.2f));
                Part("ChimneyCap", body, BoxCentered(new Vector3(0.78f, 0.14f, 0.78f), 0.5f),
                    Mat("Metal_Toon"), new Vector3(ww * 0.27f, eave + rh * 0.28f + 1.97f, -dd * 0.2f));
            }

            // Puerta y escalón.
            float front = dd / 2f;
            Part("DoorFrame_Top", body, BoxCentered(new Vector3(1.4f, 0.18f, 0.2f), 0.5f),
                Mat("Wood_Dark_Toon"), new Vector3(0f, 0.5f + 2.15f, front + 0.03f));
            Part("DoorLeaf", body, BoxBase(new Vector3(1.1f, 2.05f, 0.12f), 0.5f), door, new Vector3(0f, 0.52f, front + 0.04f));
            Part("DoorHandle", body, BoxCentered(new Vector3(0.09f, 0.09f, 0.12f), 0f), Mat("Metal_Toon"),
                new Vector3(0.38f, 1.55f, front + 0.12f));
            Part("DoorStep", body, BoxBase(new Vector3(1.9f, 0.16f, 0.9f), 0.5f), Mat("Stone_Round_Toon"),
                new Vector3(0f, 0f, front + 0.42f));

            // Ventanas: frente y laterales.
            float yGround = 0.5f + h1 * 0.55f;
            float yUpper = 0.5f + h1 + (h2 > 0.01f ? h2 * 0.5f : 0f);
            Window(body, new Vector3(-w * 0.3f, yGround, front + 0.02f), 0f, true);
            if (h2 > 0.01f) Window(body, new Vector3(w * 0.3f, yUpper, dd / 2f + 0.03f), 0f, true);
            Window(body, new Vector3(w / 2f + 0.02f, yGround, 0f), 90f, false);
            Window(body, new Vector3(-w / 2f - 0.02f, yGround, 0f), -90f, false);
            if (h2 > 0.01f)
            {
                Window(body, new Vector3(ww / 2f + 0.03f, yUpper, -dd * 0.18f), 90f, false);
                Window(body, new Vector3(-ww / 2f - 0.03f, yUpper, -dd * 0.18f), -90f, false);
            }
            Window(body, new Vector3(0f, yUpper + 0.25f, -dd / 2f - 0.02f), 180f, false);

            if (timber)
            {
                TimberFrame(body, ww, dd, 0.55f, eave - 0.1f);
                if (h2 > 0.01f) TimberFrame(body, ww, dd, 0.5f + h1 + 0.1f, eave - 0.12f);
            }

            // Flores en la fachada.
            FlowerBox(body, new Vector3(-w * 0.3f, yGround - 0.62f, front + 0.14f), Mat("Flower_Red_Toon"));
            if (h2 > 0.01f) FlowerBox(body, new Vector3(w * 0.3f, yUpper - 0.62f, dd / 2f + 0.15f), Mat("Flower_Yellow_Toon"));

            FinishPrefab(root.gameObject, name);
        }

        static void Window(Transform parent, Vector3 pos, float yaw, bool shutters)
        {
            var g = Group("Window", parent, pos);
            g.localEulerAngles = new Vector3(0f, yaw, 0f);

            Part("Glass", g, BoxCentered(new Vector3(0.8f, 1.0f, 0.07f), 0f), s_window, Vector3.zero, default, false);
            Part("FrameTop", g, BoxCentered(new Vector3(0.98f, 0.1f, 0.13f), 0f), Mat("Wood_Dark_Toon"), new Vector3(0f, 0.53f, 0.01f));
            Part("FrameBottom", g, BoxCentered(new Vector3(0.98f, 0.1f, 0.13f), 0f), Mat("Wood_Dark_Toon"), new Vector3(0f, -0.53f, 0.01f));
            Part("FrameLeft", g, BoxCentered(new Vector3(0.1f, 1.1f, 0.13f), 0f), Mat("Wood_Dark_Toon"), new Vector3(-0.45f, 0f, 0.01f));
            Part("FrameRight", g, BoxCentered(new Vector3(0.1f, 1.1f, 0.13f), 0f), Mat("Wood_Dark_Toon"), new Vector3(0.45f, 0f, 0.01f));
            Part("Mullion", g, BoxCentered(new Vector3(0.06f, 1.0f, 0.1f), 0f), Mat("Wood_Dark_Toon"), new Vector3(0f, 0f, 0.02f));
            Part("Sill", g, BoxCentered(new Vector3(1.06f, 0.1f, 0.28f), 0.5f), Mat("Wood_Dark_Toon"), new Vector3(0f, -0.59f, 0.06f));

            if (shutters)
            {
                Part("ShutterL", g, BoxCentered(new Vector3(0.4f, 1.02f, 0.06f), 0.5f), Mat("Wood_Dark_Toon"), new Vector3(-0.68f, 0f, 0.03f));
                Part("ShutterR", g, BoxCentered(new Vector3(0.4f, 1.02f, 0.06f), 0.5f), Mat("Wood_Dark_Toon"), new Vector3(0.68f, 0f, 0.03f));
            }
        }

        static void FlowerBox(Transform parent, Vector3 pos, Material flower)
        {
            var g = Group("FlowerBox", parent, pos);
            Part("Box", g, BoxCentered(new Vector3(1.05f, 0.22f, 0.3f), 0.5f), Mat("Wood_Toon"), Vector3.zero);
            Part("Flower", g, BoxCentered(new Vector3(0.95f, 0.18f, 0.24f), 0f), flower, new Vector3(0f, 0.16f, 0f));
            Part("Leaf", g, BoxCentered(new Vector3(0.98f, 0.12f, 0.22f), 0f), Mat("Leaves_Green_Wind"), new Vector3(0f, 0.06f, 0f), default, false);
        }

        static void TimberFrame(Transform parent, float w, float d, float y0, float y1)
        {
            if (y1 - y0 < 0.3f) return;
            float h = y1 - y0;
            float cy = (y0 + y1) * 0.5f;
            var g = Group("TimberFrame", parent, Vector3.zero);
            float fz = d / 2f + 0.035f;

            // Vigas horizontales (frente y dorso).
            foreach (float z in new[] { fz, -fz })
            {
                Part("Beam_H", g, BoxCentered(new Vector3(w + 0.12f, 0.17f, 0.1f), 0.5f), Mat("Wood_Dark_Toon"), new Vector3(0f, y0 + 0.1f, z));
                Part("Beam_H", g, BoxCentered(new Vector3(w + 0.12f, 0.17f, 0.1f), 0.5f), Mat("Wood_Dark_Toon"), new Vector3(0f, y1 - 0.08f, z));
                foreach (float x in new[] { -w / 2f + 0.1f, -w / 6f, w / 6f, w / 2f - 0.1f })
                    Part("Beam_V", g, BoxCentered(new Vector3(0.14f, h, 0.1f), 0.5f), Mat("Wood_Dark_Toon"), new Vector3(x, cy, z));
                // Diagonales decorativas.
                Part("Brace", g, BoxCentered(new Vector3(0.12f, h * 0.62f, 0.1f), 0.5f), Mat("Wood_Dark_Toon"),
                    new Vector3(-w / 2f + 0.62f, cy - h * 0.12f, z), new Vector3(0f, 0f, 38f));
                Part("Brace", g, BoxCentered(new Vector3(0.12f, h * 0.62f, 0.1f), 0.5f), Mat("Wood_Dark_Toon"),
                    new Vector3(w / 2f - 0.62f, cy - h * 0.12f, z), new Vector3(0f, 0f, -38f));
            }

            // Vigas laterales.
            float sx = w / 2f + 0.035f;
            foreach (float x in new[] { sx, -sx })
            {
                Part("Beam_H_Side", g, BoxCentered(new Vector3(0.1f, 0.17f, d + 0.1f), 0.5f), Mat("Wood_Dark_Toon"), new Vector3(x, y0 + 0.1f, 0f));
                Part("Beam_H_Side", g, BoxCentered(new Vector3(0.1f, 0.17f, d + 0.1f), 0.5f), Mat("Wood_Dark_Toon"), new Vector3(x, y1 - 0.08f, 0f));
                foreach (float z in new[] { -d / 2f + 0.12f, 0f, d / 2f - 0.12f })
                    Part("Beam_V_Side", g, BoxCentered(new Vector3(0.1f, h, 0.14f), 0.5f), Mat("Wood_Dark_Toon"), new Vector3(x, cy, z));
            }
        }

        // ------------------------------------------------------------------
        //  Villas / casonas
        // ------------------------------------------------------------------
        static void BuildVillaPrefabs()
        {
            MakeVilla("Villa_Medieval", Mat("Plaster_Cream_Toon"), Mat("RoofSlate_Toon"), Mat("Door_Red_Toon"));
            MakeVilla("Villa_Medieval_Ochre", Mat("Plaster_Ocher_Toon"), Mat("RoofBrown_Toon"), Mat("Door_Blue_Toon"));
        }

        static void MakeVilla(string name, Material wall, Material roof, Material door)
        {
            var root = new GameObject(name).transform;
            var body = Group("Body", root, Vector3.zero);

            const float w = 10.5f, d = 7.5f, h1 = 3.2f, h2 = 3.0f, rh = 3.0f;
            const float eave = 0.6f + h1 + 0.35f + h2;

            Part("Foundation", body, BoxBase(new Vector3(w + 0.7f, 0.6f, d + 0.7f), 0.45f), Mat("StoneWall_Toon"), Vector3.zero);
            Part("Walls_Ground", body, BoxBase(new Vector3(w, h1, d), 0.5f), wall, new Vector3(0f, 0.6f, 0f));

            Part("FloorBand", body, BoxCentered(new Vector3(w + 0.55f, 0.28f, d + 0.55f), 0.5f),
                Mat("Wood_Dark_Toon"), new Vector3(0f, 0.6f + h1 + 0.12f, 0f));

            Part("Walls_Upper", body, BoxBase(new Vector3(w + 0.3f, h2, d + 0.3f), 0.5f), wall,
                new Vector3(0f, 0.6f + h1 + 0.3f, 0f));

            Part("Roof", body, RoofMesh(w + 0.3f, d + 0.3f, rh, 0.6f, 0.6f), roof, new Vector3(0f, eave, 0f));
            Part("Gables", body, GableMesh(w + 0.3f, d + 0.3f, rh, 0.5f), wall, new Vector3(0f, eave, 0f), default, false);
            Part("RidgeBeam", body, BoxCentered(new Vector3(0.22f, 0.2f, d + 1.0f), 0.5f),
                Mat("Wood_Dark_Toon"), new Vector3(0f, eave + rh * 0.99f, 0f));

            // Entrada principal.
            float front = d / 2f + 0.15f;
            Part("DoorLeaf", body, BoxBase(new Vector3(1.5f, 2.5f, 0.16f), 0.5f), door, new Vector3(0f, 0.62f, front));
            Part("DoorLintel", body, BoxCentered(new Vector3(2.1f, 0.25f, 0.3f), 0.5f), Mat("Stone_Round_Toon"),
                new Vector3(0f, 3.15f, front));
            Part("DoorStep", body, BoxBase(new Vector3(2.6f, 0.2f, 1.3f), 0.5f), Mat("Stone_Round_Toon"),
                new Vector3(0f, 0f, front + 0.6f));

            // Balcón de madera sobre la entrada.
            Part("BalconyFloor", body, BoxCentered(new Vector3(6.4f, 0.22f, 1.8f), 0.5f), Mat("Wood_Toon"),
                new Vector3(0f, 0.6f + h1 + 0.26f, d / 2f + 0.8f));
            for (int i = 0; i < 7; i++)
                Part("BalconyPost", body, BoxCentered(new Vector3(0.1f, 0.95f, 0.1f), 0f), Mat("Wood_Dark_Toon"),
                    new Vector3(-2.9f + i * 0.97f, 0.6f + h1 + 0.78f, d / 2f + 1.62f));
            Part("BalconyRail", body, BoxCentered(new Vector3(6.3f, 0.1f, 0.12f), 0.5f), Mat("Wood_Toon"),
                new Vector3(0f, 0.6f + h1 + 1.25f, d / 2f + 1.62f));
            Part("BalconyDoor", body, BoxBase(new Vector3(1.3f, 2.1f, 0.12f), 0.5f), door,
                new Vector3(0f, 0.6f + h1 + 0.26f, d / 2f + 0.02f));

            // Ventanas.
            for (int i = -1; i <= 1; i++)
            {
                if (i == 0) continue;
                Window(body, new Vector3(i * 3.2f, 0.6f + h1 * 0.55f, d / 2f + 0.02f), 0f, true);
                Window(body, new Vector3(i * 3.2f, 0.6f + h1 + 0.35f + h2 * 0.48f, d / 2f + 0.17f), 0f, true);
                Window(body, new Vector3(i * 3.2f, 0.6f + h1 * 0.55f, -d / 2f - 0.02f), 180f, false);
            }
            Window(body, new Vector3(w / 2f + 0.02f, 0.6f + h1 * 0.55f, 0f), 90f, false);
            Window(body, new Vector3(-w / 2f - 0.02f, 0.6f + h1 * 0.55f, 0f), -90f, false);
            Window(body, new Vector3(w / 2f + 0.17f, 0.6f + h1 + 0.35f + h2 * 0.48f, 0f), 90f, false);

            // Torre esquinera.
            var turret = Group("Turret", body, new Vector3(-w / 2f - 0.4f, 0f, d / 2f - 0.6f));
            Part("TurretBody", turret, CylMesh(1.55f, 8.6f, 12, 0.5f), wall, new Vector3(0f, 0.2f, 0f));
            Part("TurretBand", turret, CylMesh(1.72f, 0.3f, 12, 0.5f), Mat("Stone_Round_Toon"), new Vector3(0f, 8.7f, 0f));
            Part("TurretRoof", turret, ConeMesh(2.0f, 3.2f, 12), roof, new Vector3(0f, 9.0f, 0f));
            Window(turret, new Vector3(0f, 5.6f, 1.56f), 0f, false);
            Window(turret, new Vector3(1.56f, 5.6f, 0f), 90f, false);

            // Chimeneas.
            Part("Chimney", body, BoxBase(new Vector3(0.7f, 2.1f, 0.7f), 0.5f), Mat("StoneWall_Toon"),
                new Vector3(w * 0.3f, eave + rh * 0.3f, -d * 0.2f));
            Part("ChimneyCap", body, BoxCentered(new Vector3(0.88f, 0.16f, 0.88f), 0.5f), Mat("Metal_Toon"),
                new Vector3(w * 0.3f, eave + rh * 0.3f + 2.17f, -d * 0.2f));

            TimberFrame(body, w, d, 0.7f, 0.6f + h1 - 0.1f);
            TimberFrame(body, w + 0.3f, d + 0.3f, 0.6f + h1 + 0.35f, eave - 0.1f);

            FinishPrefab(root.gameObject, name);
        }

        // ------------------------------------------------------------------
        //  Iglesia
        // ------------------------------------------------------------------
        static void BuildChurchPrefab()
        {
            var root = new GameObject("Church_Medieval").transform;
            Material stone = Mat("StoneWall_Toon");
            Material slate = Mat("RoofSlate_Toon");
            Material dark = Mat("Wood_Dark_Toon");

            var nave = Group("Nave", root, Vector3.zero);
            const float nw = 9f, nd = 14f, nh = 5.6f, nrh = 3.4f;

            Part("Foundation", nave, BoxBase(new Vector3(nw + 0.8f, 0.55f, nd + 0.8f), 0.4f), Mat("Stone_Round_Toon"), Vector3.zero);
            Part("Walls", nave, BoxBase(new Vector3(nw, nh, nd), 0.4f), stone, new Vector3(0f, 0.4f, 0f));
            Part("Roof", nave, RoofMesh(nw, nd, nrh, 0.55f, 0.55f), slate, new Vector3(0f, 0.4f + nh, 0f));
            Part("Gables", nave, GableMesh(nw, nd, nrh, 0.5f), stone, new Vector3(0f, 0.4f + nh, 0f), default, false);
            Part("RidgeBeam", nave, BoxCentered(new Vector3(0.22f, 0.2f, nd + 0.9f), 0.5f), dark,
                new Vector3(0f, 0.4f + nh + nrh * 0.99f, 0f));

            // Ventanales laterales y contrafuertes.
            for (int i = 0; i < 4; i++)
            {
                float z = -4.6f + i * 3.05f;
                Part("SideWindow", nave, BoxCentered(new Vector3(0.18f, 2.0f, 1.1f), 0f), s_stained,
                    new Vector3(nw / 2f + 0.02f, 3.0f, z), default, false);
                Part("SideWindow", nave, BoxCentered(new Vector3(0.18f, 2.0f, 1.1f), 0f), s_stained,
                    new Vector3(-nw / 2f - 0.02f, 3.0f, z), default, false);
                Part("Buttress", nave, BoxBase(new Vector3(0.65f, 4.8f, 0.7f), 0.4f), Mat("Stone_Round_Toon"),
                    new Vector3(nw / 2f + 0.28f, 0.4f, z + 1.5f));
                Part("Buttress", nave, BoxBase(new Vector3(0.65f, 4.8f, 0.7f), 0.4f), Mat("Stone_Round_Toon"),
                    new Vector3(-nw / 2f - 0.28f, 0.4f, z + 1.5f));
            }

            // Ábside semicircular.
            var apse = Group("Apse", root, new Vector3(0f, 0f, -nd / 2f - 1.6f));
            Part("ApseBody", apse, CylMesh(3.6f, nh, 12, 0.45f), stone, new Vector3(0f, 0.4f, 0f));
            Part("ApseRoof", apse, ConeMesh(3.95f, 2.8f, 12), slate, new Vector3(0f, 0.4f + nh, 0f));
            Part("ApseWindow", apse, BoxCentered(new Vector3(1.1f, 1.9f, 0.18f), 0f), s_stained,
                new Vector3(0f, 3.2f, 3.6f), default, false);

            // Torre campanario en la fachada.
            var tower = Group("Tower", root, new Vector3(0f, 0f, nd / 2f + 1.1f));
            Part("TowerBody", tower, BoxBase(new Vector3(4.6f, 11.5f, 4.6f), 0.4f), stone, Vector3.zero);
            Part("TowerBand", tower, BoxCentered(new Vector3(5.1f, 0.3f, 5.1f), 0.4f), Mat("Stone_Round_Toon"),
                new Vector3(0f, 9.2f, 0f));
            Part("TowerTop", tower, BoxCentered(new Vector3(5.0f, 0.5f, 5.0f), 0.4f), Mat("Stone_Round_Toon"),
                new Vector3(0f, 11.55f, 0f));
            Part("Spire", tower, ConeMesh(3.6f, 4.6f, 4), slate, new Vector3(0f, 11.8f, 0f), new Vector3(0f, 45f, 0f));
            Part("CrossV", tower, BoxCentered(new Vector3(0.14f, 1.2f, 0.14f), 0f), Mat("Metal_Toon"),
                new Vector3(0f, 16.8f, 0f));
            Part("CrossH", tower, BoxCentered(new Vector3(0.75f, 0.14f, 0.14f), 0f), Mat("Metal_Toon"),
                new Vector3(0f, 16.95f, 0f));

            // Campanas (aberturas oscuras en las cuatro caras).
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
            {
                var g = Group("BellOpening", tower, Vector3.zero);
                g.localEulerAngles = new Vector3(0f, yaw, 0f);
                Part("Opening", g, BoxCentered(new Vector3(1.5f, 2.1f, 0.22f), 0f), Mat("Wood_Dark_Toon"),
                    new Vector3(0f, 8.0f, 2.31f), default, false);
                Part("Bell", g, CylMesh(0.32f, 0.7f, 8, 0f), Mat("Metal_Toon"),
                    new Vector3(0f, 7.6f, 2.2f), default, false);
            }

            // Portada con arco y rosetón.
            Part("DoorFrame", tower, BoxCentered(new Vector3(2.6f, 3.0f, 0.28f), 0.5f), Mat("Stone_Round_Toon"),
                new Vector3(0f, 1.7f, 2.34f));
            Part("Door", tower, BoxBase(new Vector3(1.8f, 2.6f, 0.18f), 0.5f), Mat("Door_Red_Toon"),
                new Vector3(0f, 0.05f, 2.46f));
            Part("Pediment", tower, GableMesh(3.4f, 0.4f, 1.2f, 0.5f), Mat("Stone_Round_Toon"),
                new Vector3(0f, 3.2f, 2.32f), default, false);
            Part("RoseRing", tower, CylMesh(1.45f, 0.16f, 16, 0f), Mat("Stone_Round_Toon"),
                new Vector3(0f, 5.6f, 2.33f), new Vector3(90f, 0f, 0f));
            Part("RoseWindow", tower, CylMesh(1.15f, 0.14f, 16, 0f), s_stained,
                new Vector3(0f, 5.6f, 2.37f), new Vector3(90f, 0f, 0f), false);
            for (int i = 0; i < 4; i++)
                Part("RoseSpoke", tower, BoxCentered(new Vector3(0.08f, 2.05f, 0.08f), 0f), Mat("Stone_Round_Toon"),
                    new Vector3(0f, 5.6f, 2.44f), new Vector3(0f, 0f, 45f * i), false);
            Part("TowerButtressL", tower, BoxBase(new Vector3(0.7f, 8.5f, 0.7f), 0.4f), Mat("Stone_Round_Toon"),
                new Vector3(-2.4f, 0f, 2.4f));
            Part("TowerButtressR", tower, BoxBase(new Vector3(0.7f, 8.5f, 0.7f), 0.4f), Mat("Stone_Round_Toon"),
                new Vector3(2.4f, 0f, 2.4f));

            // Escalinata de acceso.
            for (int i = 0; i < 3; i++)
                Part("Step", tower, BoxBase(new Vector3(4.2f - i * 0.35f, 0.18f, 1.4f - i * 0.25f), 0.5f),
                    Mat("Stone_Round_Toon"), new Vector3(0f, i * 0.18f, 3.0f + (2 - i) * 0.25f));

            FinishPrefab(root.gameObject, "Church_Medieval");
        }

        // ------------------------------------------------------------------
        //  Pozo
        // ------------------------------------------------------------------
        static void BuildWellPrefab()
        {
            var root = new GameObject("Well_Medieval").transform;
            var g = Group("Well", root, Vector3.zero);

            Part("StoneRing", g, CylMesh(1.32f, 0.9f, 16, 0.55f), Mat("StoneWall_Toon"), Vector3.zero);
            Part("InnerDark", g, CylMesh(1.02f, 0.04f, 16, 0f, true, false), Mat("Wood_Dark_Toon"),
                new Vector3(0f, 0.885f, 0f), default, false);
            Part("Water", g, CylMesh(0.94f, 0.035f, 16, 0f, true, false), Mat("Water_Toon"),
                new Vector3(0f, 0.9f, 0f), default, false);

            // Postes y tejadillo.
            foreach (float x in new[] { -1.02f, 1.02f })
                foreach (float z in new[] { -1.02f, 1.02f })
                    Part("Post", g, BoxBase(new Vector3(0.18f, 2.15f, 0.18f), 0.5f), Mat("Wood_Toon"),
                        new Vector3(x, 0f, z));
            Part("Beam", g, BoxCentered(new Vector3(2.5f, 0.16f, 0.16f), 0.5f), Mat("Wood_Dark_Toon"),
                new Vector3(0f, 2.05f, 0f));
            Part("Roof", g, RoofMesh(2.55f, 2.55f, 0.75f, 0.22f, 0.6f), Mat("RoofBrown_Toon"),
                new Vector3(0f, 2.15f, 0f));
            Part("RoofRidge", g, BoxCentered(new Vector3(0.16f, 0.14f, 2.85f), 0.5f), Mat("Wood_Dark_Toon"),
                new Vector3(0f, 2.9f, 0f));

            // Cuerda, cubo y manivela.
            Part("Rope", g, CylMesh(0.035f, 0.95f, 6, 0f, false, false), Mat("Hay_Toon"),
                new Vector3(0f, 1.1f, 0f), default, false);
            Part("Bucket", g, CylMesh(0.3f, 0.42f, 8, 0.5f), Mat("Wood_Dark_Toon"), new Vector3(0f, 0.72f, 0f));
            Part("Crank", g, BoxCentered(new Vector3(0.5f, 0.09f, 0.09f), 0.5f), Mat("Metal_Toon"),
                new Vector3(1.1f, 1.78f, 0f));
            Part("CrankHandle", g, BoxCentered(new Vector3(0.09f, 0.36f, 0.09f), 0f), Mat("Wood_Dark_Toon"),
                new Vector3(1.32f, 1.68f, 0f));

            FinishPrefab(root.gameObject, "Well_Medieval");
        }

        // ------------------------------------------------------------------
        //  Lago
        // ------------------------------------------------------------------
        static void BuildLakePrefab()
        {
            var root = new GameObject("Lake_Medieval").transform;
            var g = Group("Lake", root, Vector3.zero);

            Part("Shore", g, CylMesh(12.5f, 0.06f, 32, 0.25f, true, false), Mat("Sand_Toon"),
                Vector3.zero, default, false);
            Part("Water", g, CylMesh(11.1f, 0.05f, 32, 0.3f, true, false), Mat("Water_Toon"),
                new Vector3(0f, 0.075f, 0f), default, false);

            var rnd = new System.Random(9173);

            // Rocas en la orilla.
            for (int i = 0; i < 22; i++)
            {
                float a = (float)(rnd.NextDouble() * Mathf.PI * 2.0);
                float rr = 11.6f + (float)rnd.NextDouble() * 1.9f;
                float s = 0.55f + (float)rnd.NextDouble() * 0.8f;
                Part("Rock", g, CylMesh(0.55f, 0.7f, 6, 0.6f), Mat("Rock_Toon"),
                    new Vector3(Mathf.Cos(a) * rr, 0.05f, Mathf.Sin(a) * rr),
                    new Vector3((float)rnd.NextDouble() * 18f, (float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 18f))
                    .transform.localScale = new Vector3(s, s * (0.7f + (float)rnd.NextDouble() * 0.6f), s * 0.9f);
            }

            // Juncos.
            for (int i = 0; i < 46; i++)
            {
                float a = (float)(rnd.NextDouble() * Mathf.PI * 2.0);
                float rr = 10.4f + (float)rnd.NextDouble() * 1.5f;
                Part("Reed", g, CylMesh(0.025f, 0.8f + (float)rnd.NextDouble() * 0.7f, 5, 0f, false, false),
                    Mat("Crop_Toon"), new Vector3(Mathf.Cos(a) * rr, 0.05f, Mathf.Sin(a) * rr),
                    new Vector3((float)rnd.NextDouble() * 10f, (float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 10f), false);
            }

            // Embarcadero de madera.
            var dock = Group("Dock", g, new Vector3(0f, 0f, 9.4f));
            for (int i = 0; i < 9; i++)
                Part("Plank", dock, BoxCentered(new Vector3(2.4f, 0.1f, 0.5f), 0.5f), Mat("Wood_Toon"),
                    new Vector3(0f, 0.36f, i * 0.52f));
            foreach (float x in new[] { -1.05f, 1.05f })
                foreach (float z in new[] { 0.3f, 2.2f, 4.1f })
                    Part("DockPost", dock, BoxBase(new Vector3(0.18f, 1.0f, 0.18f), 0.5f), Mat("Wood_Dark_Toon"),
                        new Vector3(x, -0.5f, z));

            FinishPrefab(root.gameObject, "Lake_Medieval");
        }

        // ------------------------------------------------------------------
        //  Puente de madera
        // ------------------------------------------------------------------
        static void BuildBridgePrefab()
        {
            var root = new GameObject("Bridge_Wooden_Medieval").transform;
            var g = Group("Bridge", root, Vector3.zero);

            const float length = 12f;
            const float width = 3.4f;
            const float rise = 0.9f;
            const int n = 20;

            for (int i = 0; i < n; i++)
            {
                float t0 = i / (float)n, t1 = (i + 1) / (float)n;
                float tm = (t0 + t1) * 0.5f;
                float x = -length / 2f + length * tm;
                float y = 0.06f + rise * Mathf.Sin(Mathf.PI * tm);
                float slope = Mathf.Atan(rise * Mathf.PI / length * Mathf.Cos(Mathf.PI * tm)) * Mathf.Rad2Deg;
                Part("Plank", g, BoxCentered(new Vector3(length / n * 0.94f, 0.14f, width), 0.55f), Mat("Wood_Toon"),
                    new Vector3(x, y, 0f), new Vector3(0f, 0f, slope));
            }

            // Largueros laterales.
            for (int i = 0; i < n; i++)
            {
                float tm = (i + 0.5f) / n;
                float x = -length / 2f + length * tm;
                float y = 0.06f + rise * Mathf.Sin(Mathf.PI * tm) - 0.15f;
                float slope = Mathf.Atan(rise * Mathf.PI / length * Mathf.Cos(Mathf.PI * tm)) * Mathf.Rad2Deg;
                foreach (float z in new[] { -width / 2f + 0.15f, width / 2f - 0.15f })
                    Part("Stringer", g, BoxCentered(new Vector3(length / n + 0.03f, 0.18f, 0.2f), 0.5f),
                        Mat("Wood_Dark_Toon"), new Vector3(x, y, z), new Vector3(0f, 0f, slope));
            }

            // Barandillas y postes.
            const int posts = 7;
            for (int i = 0; i < posts; i++)
            {
                float tm = 0.07f + 0.86f * i / (posts - 1);
                float x = -length / 2f + length * tm;
                float y = 0.06f + rise * Mathf.Sin(Mathf.PI * tm);
                foreach (float z in new[] { -width / 2f + 0.08f, width / 2f - 0.08f })
                    Part("Post", g, BoxCentered(new Vector3(0.14f, 1.15f, 0.14f), 0.5f), Mat("Wood_Dark_Toon"),
                        new Vector3(x, y + 0.55f, z));
            }
            for (int i = 0; i < n; i++)
            {
                float tm = (i + 0.5f) / n;
                float x = -length / 2f + length * tm;
                float y = 0.06f + rise * Mathf.Sin(Mathf.PI * tm);
                float slope = Mathf.Atan(rise * Mathf.PI / length * Mathf.Cos(Mathf.PI * tm)) * Mathf.Rad2Deg;
                foreach (float z in new[] { -width / 2f + 0.08f, width / 2f - 0.08f })
                    Part("Rail", g, BoxCentered(new Vector3(length / n + 0.04f, 0.1f, 0.12f), 0.5f),
                        Mat("Wood_Toon"), new Vector3(x, y + 1.08f, z), new Vector3(0f, 0f, slope));
            }

            // Pilotes.
            foreach (float x in new[] { -3.4f, 0f, 3.4f })
                foreach (float z in new[] { -width / 2f + 0.2f, width / 2f - 0.2f })
                    Part("Pile", g, BoxBase(new Vector3(0.26f, 1.5f, 0.26f), 0.5f), Mat("Wood_Dark_Toon"),
                        new Vector3(x, -1.1f, z));

            // Rampas de acceso.
            Part("RampL", g, BoxCentered(new Vector3(1.8f, 0.12f, width), 0.5f), Mat("Wood_Toon"),
                new Vector3(-length / 2f - 0.8f, 0.02f, 0f), new Vector3(0f, 0f, 4f));
            Part("RampR", g, BoxCentered(new Vector3(1.8f, 0.12f, width), 0.5f), Mat("Wood_Toon"),
                new Vector3(length / 2f + 0.8f, 0.02f, 0f), new Vector3(0f, 0f, -4f));

            FinishPrefab(root.gameObject, "Bridge_Wooden_Medieval");
        }

        // ------------------------------------------------------------------
        //  Caminos y senderos
        // ------------------------------------------------------------------
        static void BuildPathPrefabs()
        {
            Material dirt = Mat("Dirt_Toon");
            Material cobble = Mat("Cobble_Toon");

            // Rectos.
            MakeStraightPath("Path_Straight_Dirt", dirt, 6f, 3.2f);
            MakeStraightPath("Path_Straight_Cobble", cobble, 6f, 3.2f);
            MakeStraightPath("Path_Straight_Long", dirt, 12f, 3.4f);

            // Curvas de 90 grados.
            MakeCurvePath("Path_Curve_Dirt", dirt);
            MakeCurvePath("Path_Curve_Cobble", cobble);

            // Cruce, plaza y remate.
            var cross = new GameObject("Path_Cross").transform;
            Part("NS", cross, BoxBase(new Vector3(3.2f, 0.07f, 8f), 0.55f), dirt, Vector3.zero);
            Part("EW", cross, BoxBase(new Vector3(8f, 0.07f, 3.2f), 0.55f), dirt, new Vector3(0f, 0.004f, 0f));
            FinishPrefab(cross.gameObject, "Path_Cross");

            var plaza = new GameObject("Path_Plaza").transform;
            Part("Plaza", plaza, BoxBase(new Vector3(10f, 0.09f, 10f), 0.5f), cobble, Vector3.zero);
            FinishPrefab(plaza.gameObject, "Path_Plaza");

            var end = new GameObject("Path_End").transform;
            Part("End", end, CylMesh(2.0f, 0.07f, 16, 0.55f), dirt, Vector3.zero, default, false);
            FinishPrefab(end.gameObject, "Path_End");
        }

        static void MakeStraightPath(string name, Material mat, float length, float width)
        {
            var root = new GameObject(name).transform;
            Part("Path", root, BoxBase(new Vector3(width, 0.07f, length), 0.55f), mat, Vector3.zero);
            FinishPrefab(root.gameObject, name);
        }

        static void MakeCurvePath(string name, Material mat)
        {
            var root = new GameObject(name).transform;
            Part("Path", root, ArcPathMesh(7f, 3.2f, 90f, 14, 0.55f), mat, new Vector3(0f, 0.02f, 0f), default, false);
            FinishPrefab(root.gameObject, name);
        }

        // ------------------------------------------------------------------
        //  Escena de ejemplo
        // ------------------------------------------------------------------
        static void PopulateScene(Scene scene)
        {
            var root = new GameObject("MedievalVillage").transform;
            Material grass = Mat("Grass_Toon");
            Material dirt = Mat("Dirt_Toon");
            Material cobble = Mat("Cobble_Toon");
            Material water = Mat("Water_Toon");

            // Terreno.
            var ground = ScenePrim("Ground", PrimitiveType.Cube, root, grass, new Vector3(0f, -0.4f, 0f), new Vector3(500f, 0.8f, 500f));
            ground.isStatic = true;

            // Río y lago.
            ScenePrim("River", PrimitiveType.Cube, root, water, new Vector3(10f, 0.02f, -32f), new Vector3(190f, 0.12f, 10f), removeCollider: true);
            SpawnPrefab("Lake_Medieval", root, new Vector3(36f, 0f, -32f), 0f);

            // Caminos principales.
            ScenePrim("Road_Main", PrimitiveType.Cube, root, dirt, new Vector3(0f, 0.03f, 12f), new Vector3(5f, 0.1f, 74f), removeCollider: true);
            ScenePrim("Road_Cross", PrimitiveType.Cube, root, dirt, new Vector3(0f, 0.03f, 0f), new Vector3(100f, 0.1f, 4.5f), removeCollider: true);
            ScenePrim("Plaza", PrimitiveType.Cube, root, cobble, new Vector3(0f, 0.055f, 0f), new Vector3(13f, 0.12f, 13f), removeCollider: true);

            var paths = new GameObject("Senderos").transform;
            paths.SetParent(root, false);
            Ribbon(paths, new[] { new Vector3(2.6f, 0f, 16f), new Vector3(12f, 0f, 19f), new Vector3(26f, 0f, 16.8f) }, 2.8f, dirt);
            Ribbon(paths, new[] { new Vector3(-2.6f, 0f, 14f), new Vector3(-14f, 0f, 15f), new Vector3(-24f, 0f, 14f) }, 2.6f, dirt);
            Ribbon(paths, new[] { new Vector3(2.6f, 0f, -20f), new Vector3(14f, 0f, -22f), new Vector3(23f, 0f, -22f) }, 2.6f, dirt);
            Ribbon(paths, new[] { new Vector3(0f, 0f, -40f), new Vector3(0f, 0f, -47f) }, 3.2f, dirt);

            // Puente sobre el río (el puente se construye a lo largo de X, se gira 90).
            SpawnPrefab("Bridge_Wooden_Medieval", root, new Vector3(0f, 0.02f, -32f), 90f);

            // Casas.
            var houses = new GameObject("Casas").transform;
            houses.SetParent(root, false);
            SpawnPrefab("House_Medieval_Timber", houses, new Vector3(-8.6f, 0f, 8f), 90f);
            SpawnPrefab("House_Medieval_Ochre", houses, new Vector3(-8.6f, 0f, 21f), 90f);
            SpawnPrefab("House_Medieval_Rose", houses, new Vector3(-8.6f, 0f, 34f), 90f);
            SpawnPrefab("House_Medieval_Stone", houses, new Vector3(-8.6f, 0f, -12f), 90f);
            SpawnPrefab("House_Medieval_Timber", houses, new Vector3(-8.6f, 0f, -24f), 90f);

            SpawnPrefab("House_Medieval_Stone", houses, new Vector3(8.6f, 0f, 8f), -90f);
            SpawnPrefab("House_Medieval_Long", houses, new Vector3(8.6f, 0f, 21f), -90f);
            SpawnPrefab("House_Medieval_Timber", houses, new Vector3(8.6f, 0f, 35f), -90f);
            SpawnPrefab("House_Medieval_Rose", houses, new Vector3(8.6f, 0f, -13f), -90f);

            SpawnPrefab("House_Medieval_Ochre", houses, new Vector3(-18f, 0f, -8f), 0f);
            SpawnPrefab("House_Medieval_Stone", houses, new Vector3(18f, 0f, 4f), 180f);
            SpawnPrefab("House_Medieval_Long", houses, new Vector3(19f, 0f, -16f), 180f);

            // Villas.
            var villas = new GameObject("Villas").transform;
            villas.SetParent(root, false);
            SpawnPrefab("Villa_Medieval", villas, new Vector3(-26f, 0f, 20f), 90f);
            SpawnPrefab("Villa_Medieval_Ochre", villas, new Vector3(26f, 0f, -4f), -90f);

            // Iglesia.
            SpawnPrefab("Church_Medieval", root, new Vector3(26f, 0.12f, 26f), 180f);

            // Pozo y mobiliario de la plaza.
            SpawnPrefab("Well_Medieval", root, new Vector3(0f, 0.06f, 0f), 25f);
            ScenePrim("MarketStone", PrimitiveType.Cube, root, cobble, new Vector3(-4.5f, 0.08f, -4.5f), new Vector3(2.2f, 0.16f, 1.2f), removeCollider: true);

            // Árboles.
            var trees = new GameObject("Arboles").transform;
            trees.SetParent(root, false);
            Vector3[] treePos =
            {
                new Vector3(-42f, 0f, -42f), new Vector3(-38f, 0f, 4f), new Vector3(-46f, 0f, 30f),
                new Vector3(-18f, 0f, 44f), new Vector3(10f, 0f, 46f), new Vector3(46f, 0f, 44f),
                new Vector3(46f, 0f, 6f), new Vector3(47f, 0f, -8f), new Vector3(-40f, 0f, -18f),
                new Vector3(-8f, 0f, -44f), new Vector3(16f, 0f, -46f), new Vector3(20f, 0f, -20f)
            };
            for (int i = 0; i < treePos.Length; i++)
                MakeTree(trees, treePos[i], 0.85f + (i % 4) * 0.12f, i % 3 == 0);

            // Iluminación.
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.52f, 0.6f, 0.72f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.74f, 0.82f, 0.9f);
            RenderSettings.fogStartDistance = 110f;
            RenderSettings.fogEndDistance = 380f;

            // Cámara.
            var camGo = new GameObject("Main Camera");
            camGo.transform.SetParent(root, false);
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(-4f, 17f, -54f);
            camGo.transform.rotation = Quaternion.LookRotation(new Vector3(4f, 3f, 6f) - camGo.transform.position);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 500f;
            camGo.AddComponent<AudioListener>();

            // Guardar.
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = root.gameObject;
            Debug.Log("[Medieval] Escena generada en " + ScenePath);
        }

        // ------------------------------------------------------------------
        //  Helpers de escena
        // ------------------------------------------------------------------
        static GameObject SpawnPrefab(string prefabName, Transform parent, Vector3 pos, float yaw)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "/" + prefabName + ".prefab");
            if (prefab == null)
            {
                Debug.LogWarning("[Medieval] Prefab no encontrado: " + prefabName);
                return null;
            }
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        static GameObject ScenePrim(string name, PrimitiveType type, Transform parent, Material mat,
            Vector3 pos, Vector3 scale, bool removeCollider = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (removeCollider)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) Object.DestroyImmediate(c);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            MeshRenderer r = go.GetComponent<MeshRenderer>();
            if (r != null) r.sharedMaterial = mat;
            return go;
        }

        static void Ribbon(Transform parent, Vector3[] points, float width, Material mat)
        {
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector3 a = points[i], b = points[i + 1];
                Vector3 d = b - a;
                float len = d.magnitude;
                if (len < 0.01f) continue;
                GameObject seg = ScenePrim("Sendero", PrimitiveType.Cube, parent, mat,
                    (a + b) * 0.5f + new Vector3(0f, 0.035f, 0f), new Vector3(width, 0.08f, len + 0.35f), true);
                seg.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
        }

        static void MakeTree(Transform parent, Vector3 pos, float scale, bool pine)
        {
            var root = Group("Tree", parent, pos);
            root.localScale = Vector3.one * scale;
            Part("Trunk", root, CylMesh(0.24f, 2.6f, 7, 0.6f), Mat("Bark_Toon"), Vector3.zero);

            if (pine)
            {
                Part("Canopy1", root, ConeMesh(2.0f, 2.6f, 8), s_leafPine, new Vector3(0f, 1.7f, 0f));
                Part("Canopy2", root, ConeMesh(1.5f, 2.3f, 8), s_leafPine, new Vector3(0f, 3.2f, 0f));
                Part("Canopy3", root, ConeMesh(0.95f, 2.0f, 8), s_leafPine, new Vector3(0f, 4.6f, 0f));
            }
            else
            {
                Part("Canopy1", root, ConeMesh(2.15f, 2.7f, 8), s_leafGreen, new Vector3(0f, 1.9f, 0f));
                Part("Canopy2", root, ConeMesh(1.55f, 2.1f, 8), s_leafLight, new Vector3(0f, 3.35f, 0f));
            }
        }

        // ------------------------------------------------------------------
        //  Utilidades
        // ------------------------------------------------------------------
        static void AddSceneToBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath))
            {
                int idx = scenes.FindIndex(s => s.path == ScenePath);
                if (!scenes[idx].enabled)
                    scenes[idx] = new EditorBuildSettingsScene(ScenePath, true);
            }
            else
            {
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int idx = path.LastIndexOf('/');
            string parent = path.Substring(0, idx);
            string leaf = path.Substring(idx + 1);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
