// ============================================================================
//  PauseMenuController.cs
//  Pausa en partida con UI Toolkit. ESC abre/cierra la pausa, detiene el
//  tiempo y permite continuar, ver opciones, volver al menú o salir.
// ============================================================================
using GC.FPS;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace GC.UI
{
    [RequireComponent(typeof(UIDocument))]
    [AddComponentMenu("GC/UI/Pause Menu Controller")]
    public class PauseMenuController : MonoBehaviour
    {
        [Header("Escenas")]
        [SerializeField] private string menuScene = "Menu";

        private UIDocument document;
        private VisualElement root;
        private VisualElement pausePanel;
        private VisualElement pauseOptionsPanel;
        private Button resumeButton;
        private Button optionsButton;
        private Button mainMenuButton;
        private Button quitButton;
        private Button backButton;

        private FirstPersonController controller;
        private bool isOpen;
        private bool switchingScene;

        public bool IsOpen => isOpen;

        private void Start()
        {
            document = GetComponent<UIDocument>();
            root = document != null ? document.rootVisualElement : null;
            if (root == null)
            {
                Debug.LogError("[Pausa] No hay rootVisualElement. ¿Falta el UIDocument/PanelSettings?", this);
                enabled = false;
                return;
            }

            pausePanel = root.Q<VisualElement>("pause-panel");
            pauseOptionsPanel = root.Q<VisualElement>("pause-options-panel");

            resumeButton = root.Q<Button>("resume-button");
            optionsButton = root.Q<Button>("pause-options-button");
            mainMenuButton = root.Q<Button>("main-menu-button");
            quitButton = root.Q<Button>("pause-quit-button");
            backButton = root.Q<Button>("pause-options-back");

            if (resumeButton != null) resumeButton.clicked += Resume;
            if (optionsButton != null) optionsButton.clicked += OpenOptions;
            if (mainMenuButton != null) mainMenuButton.clicked += GoToMainMenu;
            if (quitButton != null) quitButton.clicked += QuitGame;
            if (backButton != null) backButton.clicked += CloseOptions;

            MenuOptions.Bind(root);

            controller = Object.FindFirstObjectByType<FirstPersonController>();
            SetVisible(false);
            Time.timeScale = 1f;
        }

        private void OnDestroy()
        {
            if (resumeButton != null) resumeButton.clicked -= Resume;
            if (optionsButton != null) optionsButton.clicked -= OpenOptions;
            if (mainMenuButton != null) mainMenuButton.clicked -= GoToMainMenu;
            if (quitButton != null) quitButton.clicked -= QuitGame;
            if (backButton != null) backButton.clicked -= CloseOptions;
        }

        private void Update()
        {
            if (switchingScene) return;
            if (Keyboard.current == null) return;

            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (!isOpen) Pause();
                else if (pauseOptionsPanel != null && !pauseOptionsPanel.ClassListContains("hidden"))
                    ShowOptions(false);
                else Resume();
            }
        }

        private void Pause()
        {
            isOpen = true;
            Time.timeScale = 0f;
            SetVisible(true);
            ShowOptions(false);

            if (controller == null)
                controller = Object.FindFirstObjectByType<FirstPersonController>();
            if (controller != null) controller.SetPaused(true);

            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
        }

        private void Resume()
        {
            isOpen = false;
            SetVisible(false);
            Time.timeScale = 1f;

            if (controller != null) controller.SetPaused(false);
            else
            {
                UnityEngine.Cursor.lockState = CursorLockMode.Locked;
                UnityEngine.Cursor.visible = false;
            }
            AudioListener.pause = false;
        }

        private void ShowOptions(bool show)
        {
            if (pausePanel != null)
            {
                if (show) pausePanel.AddToClassList("hidden");
                else pausePanel.RemoveFromClassList("hidden");
            }
            if (pauseOptionsPanel != null)
            {
                if (show) pauseOptionsPanel.RemoveFromClassList("hidden");
                else pauseOptionsPanel.AddToClassList("hidden");
            }
        }

        private void OpenOptions() => ShowOptions(true);

        private void CloseOptions() => ShowOptions(false);

        private void SetVisible(bool visible)
        {
            if (root == null) return;
            root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void GoToMainMenu()
        {
            switchingScene = true;
            Time.timeScale = 1f;
            if (controller != null) controller.SetPaused(false);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            SceneManager.LoadScene(menuScene);
        }

        private void QuitGame()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
