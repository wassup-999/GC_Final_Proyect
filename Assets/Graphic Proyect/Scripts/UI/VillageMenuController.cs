// ============================================================================
//  VillageMenuController.cs
//  Menú principal (UI Toolkit): Comenzar el paseo, Opciones y Salir.
//  Al comenzar hace un fundido a negro y carga la escena de juego.
// ============================================================================
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace GC.UI
{
    [RequireComponent(typeof(UIDocument))]
    [AddComponentMenu("GC/UI/Village Menu Controller")]
    public class VillageMenuController : MonoBehaviour
    {
        [Header("Escena")]
        [SerializeField] private string gameplayScene = "Medieval_Village";

        [Header("Fundido")]
        [SerializeField] private float fadeInDuration = 0.7f;
        [SerializeField] private float fadeOutDuration = 0.4f;
        [SerializeField] private float loadDelay = 0.1f;

        private UIDocument document;
        private VisualElement menuPanel;
        private VisualElement optionsPanel;
        private VisualElement fadeOverlay;
        private Button startButton;
        private Button optionsButton;
        private Button quitButton;
        private Button backButton;
        private bool loading;

        private void Start()
        {
            document = GetComponent<UIDocument>();
            VisualElement root = document != null ? document.rootVisualElement : null;
            if (root == null)
            {
                Debug.LogError("[Menu] No hay rootVisualElement. ¿Falta el UIDocument/PanelSettings?", this);
                return;
            }

            menuPanel = root.Q<VisualElement>("menu-panel");
            optionsPanel = root.Q<VisualElement>("options-panel");
            fadeOverlay = root.Q<VisualElement>("fade-overlay");
            VisualElement menuRoot = root.Q<VisualElement>("menu-root");

            startButton = root.Q<Button>("start-button");
            optionsButton = root.Q<Button>("options-button");
            quitButton = root.Q<Button>("quit-button");
            backButton = root.Q<Button>("options-back");

            if (startButton != null) startButton.clicked += OnStartClicked;
            if (optionsButton != null) optionsButton.clicked += ShowOptions;
            if (quitButton != null) quitButton.clicked += QuitGame;
            if (backButton != null) backButton.clicked += HideOptions;

            MenuOptions.Bind(root);

            Time.timeScale = 1f;
            AudioListener.pause = false;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            // Fundido de entrada desde negro.
            if (fadeOverlay != null)
            {
                fadeOverlay.style.opacity = 1f;
                StartCoroutine(FadeTo(0f, fadeInDuration));
            }

            // Pequeña animación de entrada del panel.
            if (menuRoot != null)
                menuRoot.schedule.Execute(() => menuRoot.AddToClassList("is-ready")).StartingIn(60);
        }

        private void OnDestroy()
        {
            if (startButton != null) startButton.clicked -= OnStartClicked;
            if (optionsButton != null) optionsButton.clicked -= ShowOptions;
            if (quitButton != null) quitButton.clicked -= QuitGame;
            if (backButton != null) backButton.clicked -= HideOptions;
        }

        private void ShowOptions()
        {
            if (loading) return;
            if (menuPanel != null) menuPanel.AddToClassList("hidden");
            if (optionsPanel != null) optionsPanel.RemoveFromClassList("hidden");
        }

        private void HideOptions()
        {
            if (loading) return;
            if (optionsPanel != null) optionsPanel.AddToClassList("hidden");
            if (menuPanel != null) menuPanel.RemoveFromClassList("hidden");
        }

        private void OnStartClicked()
        {
            if (loading) return;
            loading = true;
            if (startButton != null) startButton.SetEnabled(false);
            if (optionsButton != null) optionsButton.SetEnabled(false);
            if (quitButton != null) quitButton.SetEnabled(false);
            StartCoroutine(StartGame());
        }

        private IEnumerator StartGame()
        {
            if (fadeOverlay != null)
                yield return FadeTo(1f, fadeOutDuration);

            yield return new WaitForSecondsRealtime(loadDelay);
            SceneManager.LoadScene(gameplayScene);
        }

        private IEnumerator FadeTo(float target, float duration)
        {
            float start = fadeOverlay.style.opacity.value;
            float time = 0f;
            while (time < duration)
            {
                time += Time.unscaledDeltaTime;
                fadeOverlay.style.opacity = Mathf.Lerp(start, target, time / duration);
                yield return null;
            }
            fadeOverlay.style.opacity = target;
        }

        private void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
