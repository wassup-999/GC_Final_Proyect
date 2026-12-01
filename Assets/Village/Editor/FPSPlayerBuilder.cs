// ============================================================================
//  FPSPlayerBuilder.cs
//  Crea el prefab del jugador FPS y lo coloca en la escena actual con
//  Cinemachine como cámara principal.
//
//  Menú: GC > Village > FPS
//    1. Crear Prefab del Jugador FPS
//    2. Añadir Jugador FPS a la Escena
// ============================================================================
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GC.FPS.EditorTools
{
    public static class FPSPlayerBuilder
    {
        const string PrefabFolder = "Assets/Village/Prefabs";
        const string PrefabPath = PrefabFolder + "/Player_FPS.prefab";
        const string InputAssetPath = "Assets/InputSystem_Actions.inputactions";

        [MenuItem("GC/Village/FPS/1. Crear Prefab del Jugador FPS", priority = 1)]
        public static void CreatePlayerPrefab()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("FPS", "Sal del modo Play antes de generar el prefab.", "OK");
                return;
            }

            EnsureFolder(PrefabFolder);
            GameObject root = BuildPlayerRoot();
            try
            {
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                Debug.Log("[FPS] Prefab creado en " + PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [MenuItem("GC/Village/FPS/2. Añadir Jugador FPS a la Escena", priority = 2)]
        public static void AddPlayerToScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("FPS", "Sal del modo Play antes de añadir el jugador.", "OK");
                return;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                CreatePlayerPrefab();
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (prefab == null) return;
            }

            // La cámara principal necesita un CinemachineBrain para ser controlada.
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                camGo.transform.position = new Vector3(0f, 18f, -40f);
                camGo.transform.rotation = Quaternion.Euler(18f, 0f, 0f);
                Undo.RegisterCreatedObjectUndo(camGo, "Create Main Camera");
            }

            var brain = cam.GetComponent<CinemachineBrain>();
            if (brain == null)
                brain = Undo.AddComponent<CinemachineBrain>(cam.gameObject);
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.SmartUpdate;

            if (cam.GetComponent<AudioListener>() == null &&
                Object.FindFirstObjectByType<AudioListener>() == null)
                Undo.AddComponent<AudioListener>(cam.gameObject);

            // Punto de aparición: delante de la vista actual, sobre el suelo.
            Vector3 spawn = FindSpawnPoint(cam);

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(player, "Add FPS Player");
            player.name = "Player_FPS";
            player.transform.position = spawn;
            player.transform.rotation = Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f);

            Selection.activeGameObject = player;
            EditorSceneManager.MarkSceneDirty(player.scene);
            Debug.Log("[FPS] Jugador añadido en " + spawn.ToString("F2") + ". Pulsa Play y usa WASD + ratón.");
        }

        // ------------------------------------------------------------------
        static GameObject BuildPlayerRoot()
        {
            var root = new GameObject("Player_FPS");

            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.35f;
            cc.skinWidth = 0.02f;
            cc.minMoveDistance = 0f;

            var head = new GameObject("CameraRoot").transform;
            head.SetParent(root.transform, false);
            head.localPosition = new Vector3(0f, 1.62f, 0f);

            var vcamGo = new GameObject("VCam_FPS");
            vcamGo.transform.SetParent(head, false);
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            vcam.Lens.FieldOfView = 70f;
            vcam.Priority = 100;

            var fps = root.AddComponent<FirstPersonController>();
            var so = new SerializedObject(fps);
            SerializedProperty inputProp = so.FindProperty("inputActions");
            if (inputProp != null)
                inputProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputAssetPath);
            SerializedProperty headProp = so.FindProperty("cameraRoot");
            if (headProp != null)
                headProp.objectReferenceValue = head;
            so.ApplyModifiedPropertiesWithoutUndo();

            return root;
        }

        static Vector3 FindSpawnPoint(Camera cam)
        {
            Vector3 forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();

            Vector3 probe = cam.transform.position + forward * 10f;
            if (Physics.Raycast(probe + Vector3.up * 40f, Vector3.down, out RaycastHit hit,
                    120f, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.point + Vector3.up * 0.05f;
            }

            return new Vector3(cam.transform.position.x, 0.05f, cam.transform.position.z) + forward * 4f;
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
