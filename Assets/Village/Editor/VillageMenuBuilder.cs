// ============================================================================
//  VillageMenuBuilder.cs
//  Genera los assets del menú (tema, PanelSettings, panorama 360º y escena
//  "Menu") y añade la UI de pausa a la escena de juego.
//
//  Menús:  GC > Village > UI > ...
// ============================================================================
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace GC.UI.EditorTools
{
    public static class VillageMenuBuilder
    {
        private const string MenuFolder = "Assets/Village/UI/Menu";
        private const string ThemePath = MenuFolder + "/UnityDefaultRuntimeTheme.tss";
        private const string PanelSettingsPath = MenuFolder + "/VillageMenuPanelSettings.asset";
        private const string PanoramaPath = MenuFolder + "/VillagePanorama.cubemap";
        private const string SkyboxPath = MenuFolder + "/VillagePanorama_Skybox.mat";
        private const string MenuUxmlPath = MenuFolder + "/VillageMenu.uxml";
        private const string PauseUxmlPath = MenuFolder + "/PauseMenu.uxml";
        private const string MenuScenePath = "Assets/Scenes/Menu.unity";
        private const string GameplayScenePath = "Assets/Scenes/Medieval_Village.unity";

        // ====================================================================
        [MenuItem("GC/Village/UI/1. Crear Panorama y Escena de Menú", priority = 20)]
        public static void BuildMenuScene()
        {
            AssetDatabase.Refresh();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            if (theme == null)
            {
                Debug.LogError("[Menú] No se encontró el tema en " + ThemePath +
                               ". Comprueba que Unity haya importado el .tss.");
                return;
            }

            PanelSettings panelSettings = CreateOrLoadPanelSettings(theme);
            Material skybox = CreatePanoramaMaterial();
            if (skybox == null) return;

            // --- Escena del menú ------------------------------------------
            Scene menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = skybox;
            RenderSettings.fog = false;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 3f, 0f);
            camGo.transform.rotation = Quaternion.Euler(-2f, 0f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 500f;
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<MenuCameraPan>();

            var uiGo = new GameObject("Menu UI");
            var doc = uiGo.AddComponent<UIDocument>();
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(MenuUxmlPath);
            uiGo.AddComponent<VillageMenuController>();
            AssignPanelSettings(doc, panelSettings);

            EditorSceneManager.MarkSceneDirty(menuScene);
            EditorSceneManager.SaveScene(menuScene, MenuScenePath);

            // La asignación inicial puede perderse al crear la escena: se
            // reabre, se vuelve a enlazar el PanelSettings y se guarda.
            menuScene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            var savedDoc = GameObject.Find("Menu UI") != null
                ? GameObject.Find("Menu UI").GetComponent<UIDocument>()
                : null;
            AssignPanelSettings(savedDoc, panelSettings);
            EditorSceneManager.MarkSceneDirty(menuScene);
            EditorSceneManager.SaveScene(menuScene);

            AddSceneToBuildSettings(MenuScenePath, 0);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Menú] Escena creada en " + MenuScenePath + " y añadida como índice 0.");
        }

        // ====================================================================
        [MenuItem("GC/Village/UI/2. Añadir Menú de Pausa a la Escena de Juego", priority = 21)]
        public static void BuildPauseUI()
        {
            AssetDatabase.Refresh();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            PanelSettings panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            VisualTreeAsset pauseTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(PauseUxmlPath);
            if (panelSettings == null || pauseTree == null)
            {
                Debug.LogError("[Pausa] Faltan PanelSettings o PauseMenu.uxml. Ejecuta antes el paso 1.");
                return;
            }

            Scene gameplay = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);

            GameObject existing = GameObject.Find("Pause UI");
            if (existing != null) Object.DestroyImmediate(existing);

            var uiGo = new GameObject("Pause UI");
            var doc = uiGo.AddComponent<UIDocument>();
            doc.visualTreeAsset = pauseTree;
            doc.sortingOrder = 10;
            uiGo.AddComponent<PauseMenuController>();
            AssignPanelSettings(doc, panelSettings);

            EditorSceneManager.MarkSceneDirty(gameplay);
            EditorSceneManager.SaveScene(gameplay);

            // Deja abierta la escena del menú para probar el flujo completo.
            if (System.IO.File.Exists(MenuScenePath))
                EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);

            Debug.Log("[Pausa] UI añadida a " + GameplayScenePath + ".");
        }

        // ====================================================================
        private static PanelSettings CreateOrLoadPanelSettings(ThemeStyleSheet theme)
        {
            PanelSettings settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            }

            settings.themeStyleSheet = theme;
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;
            settings.clearColor = false;
            settings.clearDepthStencil = false;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return settings;
        }

        // ====================================================================
        private static Material CreatePanoramaMaterial()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return null;

            // Necesitamos la aldea cargada para capturar el panorama.
            Scene village = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);

            var captureGo = new GameObject("__PanoramaCapture");
            captureGo.hideFlags = HideFlags.HideAndDontSave;
            var capture = captureGo.AddComponent<Camera>();
            capture.transform.position = new Vector3(0f, 5.5f, -16f);
            capture.transform.rotation = Quaternion.Euler(-1f, 0f, 0f);
            capture.fieldOfView = 90f;
            capture.nearClipPlane = 0.05f;
            capture.farClipPlane = 500f;
            capture.clearFlags = CameraClearFlags.Skybox;
            capture.cullingMask = ~0;
            capture.allowHDR = false;
            capture.allowMSAA = true;
            capture.enabled = false;

            var cubemap = new Cubemap(512, TextureFormat.RGBA32, true) { name = "VillagePanorama" };

            bool ok;
            try
            {
                EditorUtility.DisplayProgressBar("Menú del pueblo", "Capturando panorama 360º...", 0.4f);
                ok = capture.RenderToCubemap(cubemap);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                Object.DestroyImmediate(captureGo);
            }

            if (!ok)
            {
                Debug.LogError("[Menú] RenderToCubemap falló. ¿La escena Medieval_Village está correcta?");
                return null;
            }

            AssetDatabase.DeleteAsset(PanoramaPath);
            AssetDatabase.CreateAsset(cubemap, PanoramaPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(PanoramaPath, ImportAssetOptions.ForceUpdate);

            Cubemap savedCube = AssetDatabase.LoadAssetAtPath<Cubemap>(PanoramaPath);
            Shader shader = Shader.Find("Skybox/Cubemap");
            if (shader == null) shader = Shader.Find("Skybox/Procedural");

            AssetDatabase.DeleteAsset(SkyboxPath);
            var material = new Material(shader) { name = "VillagePanorama_Skybox" };
            if (savedCube != null) material.SetTexture("_Tex", savedCube);
            AssetDatabase.CreateAsset(material, SkyboxPath);
            AssetDatabase.SaveAssets();

            // Devuelve el material ya como asset persistente.
            return AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);
        }

        // ====================================================================
        private static void AssignPanelSettings(UIDocument doc, PanelSettings settings)
        {
            if (doc == null || settings == null) return;

            doc.panelSettings = settings;

            // Al crear la escena el setter puede perder la referencia; la
            // forzamos también a nivel serializado para que quede guardada.
            var serialized = new SerializedObject(doc);
            SerializedProperty property = serialized.FindProperty("m_PanelSettings");
            if (property != null)
            {
                property.objectReferenceValue = settings;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ====================================================================
        private static void AddSceneToBuildSettings(string scenePath, int index)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == scenePath);
            index = Mathf.Clamp(index, 0, scenes.Count);
            scenes.Insert(index, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
