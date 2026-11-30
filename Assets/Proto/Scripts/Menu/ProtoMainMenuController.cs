using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Proto
{
    public class ProtoMainMenuController : MonoBehaviour
    {
        [Header("Scene")]
        [SerializeField] private string gameplaySceneName = "Proto_Greybox";

        [Header("Buttons")]
        [SerializeField] private Button playButton;
        [SerializeField] private Button musicToggleButton;
        [SerializeField] private Image musicButtonImage;
        [SerializeField] private TextMeshProUGUI musicButtonLabel;
        [SerializeField] private Button exitButton;

        [Header("Music Button Colors")]
        [SerializeField] private Color musicOnColor = new Color(0.055f, 0.169f, 0.149f, 0.95f);
        [SerializeField] private Color musicOffColor = new Color(0.18f, 0.08f, 0.09f, 0.92f);

        [Header("Pip-Boy Theme & Glitch")]
        [SerializeField] private ProtoPipBoyGlitchOverlay glitchOverlay;
        [SerializeField] private ProtoUiThemeController themeController;

        public void Configure(
            string targetSceneName,
            Button playBtn,
            Button musicBtn,
            Image musicImg,
            TextMeshProUGUI musicLbl,
            Button exitBtn,
            ProtoPipBoyGlitchOverlay crtGlitch = null,
            ProtoUiThemeController themeCtrl = null)
        {
            gameplaySceneName = targetSceneName;
            playButton = playBtn;
            musicToggleButton = musicBtn;
            musicButtonImage = musicImg;
            musicButtonLabel = musicLbl;
            exitButton = exitBtn;
            glitchOverlay = crtGlitch;
            themeController = themeCtrl;
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            bool enabledState = ProtoMusicManager.Instance == null || ProtoMusicManager.Instance.IsMusicEnabled;
            RefreshMusicVisual(enabledState);
        }

        private void OnEnable()
        {
            if (playButton != null)
                playButton.onClick.AddListener(HandlePlayClicked);

            if (musicToggleButton != null)
                musicToggleButton.onClick.AddListener(HandleMusicToggleClicked);

            if (exitButton != null)
                exitButton.onClick.AddListener(HandleExitClicked);

            if (ProtoMusicManager.Instance != null)
                ProtoMusicManager.Instance.MusicEnabledChanged += HandleMusicEnabledChanged;
        }

        private void OnDisable()
        {
            if (playButton != null)
                playButton.onClick.RemoveListener(HandlePlayClicked);

            if (musicToggleButton != null)
                musicToggleButton.onClick.RemoveListener(HandleMusicToggleClicked);

            if (exitButton != null)
                exitButton.onClick.RemoveListener(HandleExitClicked);

            if (ProtoMusicManager.Instance != null)
                ProtoMusicManager.Instance.MusicEnabledChanged -= HandleMusicEnabledChanged;
        }

        private void HandlePlayClicked()
        {
            if (string.IsNullOrEmpty(gameplaySceneName))
                return;

            SceneManager.LoadScene(gameplaySceneName);
        }

        private void HandleMusicToggleClicked()
        {
            if (ProtoMusicManager.Instance != null)
            {
                ProtoMusicManager.Instance.ToggleMusic();
                RefreshMusicVisual(ProtoMusicManager.Instance.IsMusicEnabled);
            }

            if (glitchOverlay != null)
                glitchOverlay.TriggerGlitch(0.16f, 0.55f);
        }

        private void HandleMusicEnabledChanged(bool isEnabled)
        {
            RefreshMusicVisual(isEnabled);
        }

        private void RefreshMusicVisual(bool isEnabled)
        {
            if (musicButtonLabel != null)
                musicButtonLabel.text = isEnabled ? "MUSIC: ON" : "MUSIC: OFF";

            if (musicButtonImage != null)
            {
                Color onCol = (themeController != null && themeController.CurrentPalette != null)
                    ? themeController.CurrentPalette.buttonFill
                    : musicOnColor;
                Color offCol = (themeController != null && themeController.CurrentPalette != null)
                    ? themeController.CurrentPalette.dangerFill
                    : musicOffColor;
                musicButtonImage.color = isEnabled ? onCol : offCol;
            }
        }

        private void HandleExitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
