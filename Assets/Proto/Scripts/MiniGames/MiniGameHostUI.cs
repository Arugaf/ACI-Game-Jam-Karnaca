using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Proto
{
    /// <summary>
    /// Hosts active mini-game overlays (both 3D model-mounted and 2D UI),
    /// handles [Р] <-> [К] layer switching, dictionary access, debug "Объяснить", reset-on-exit, and repair completion.
    /// </summary>
    public class MiniGameHostUI : MonoBehaviour
    {
        [Header("Systems")]
        [SerializeField] private RealityManager realityManager;
        [SerializeField] private ProtoInputRouter inputRouter;
        [SerializeField] private DictionaryBoardController dictionaryBoard;

        [Header("UI Elements")]
        [SerializeField] private GameObject overlayRoot;
        [SerializeField] private Image backdropImage;
        [SerializeField] private Image windowBgImage;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI layerBadgeText;
        [SerializeField] private Image layerBadgeBg;
        [SerializeField] private Button switchLayerButton;
        [SerializeField] private TextMeshProUGUI switchLayerLabel;
        [SerializeField] private Image switchLayerImage;
        [SerializeField] private Button explainButton;
        [SerializeField] private Button openDictionaryButton;
        [SerializeField] private Button exitButton;
        [SerializeField] private GameObject explainBannerRoot;
        [SerializeField] private TextMeshProUGUI explainBannerText;
        [SerializeField] private MiniGameBase[] miniGames;

        [Header("Colors")]
        [SerializeField] private Color russianBadgeColor = new Color(0.14f, 0.36f, 0.68f, 1f);
        [SerializeField] private Color chineseBadgeColor = new Color(0.72f, 0.20f, 0.16f, 1f);
        [SerializeField] private Color uiBackdropColor = new Color(0.02f, 0.04f, 0.08f, 0.78f);
        [SerializeField] private Color uiWindowColor = new Color(0.07f, 0.10f, 0.16f, 0.98f);

        private ProtoPartMetadata activePart;
        private MiniGameBase activeMiniGame;
        private bool explainVisible;

        public event Action<ProtoPartMetadata> PartRepaired;
        public bool IsOpen => overlayRoot != null && overlayRoot.activeSelf;

        public void Configure(
            RealityManager manager,
            ProtoInputRouter router,
            DictionaryBoardController dictionary,
            GameObject root,
            Image backdrop,
            Image windowBg,
            TextMeshProUGUI title,
            TextMeshProUGUI badge,
            Image badgeBg,
            Button switchBtn,
            TextMeshProUGUI switchLbl,
            Image switchImg,
            Button explainBtn,
            Button dictBtn,
            Button exitBtn,
            GameObject explainRoot,
            TextMeshProUGUI explainText,
            MiniGameBase[] games)
        {
            realityManager = manager;
            inputRouter = router;
            dictionaryBoard = dictionary;
            overlayRoot = root;
            backdropImage = backdrop;
            windowBgImage = windowBg;
            titleText = title;
            layerBadgeText = badge;
            layerBadgeBg = badgeBg;
            switchLayerButton = switchBtn;
            switchLayerLabel = switchLbl;
            switchLayerImage = switchImg;
            explainButton = explainBtn;
            openDictionaryButton = dictBtn;
            exitButton = exitBtn;
            explainBannerRoot = explainRoot;
            explainBannerText = explainText;
            miniGames = games;
        }

        private void Awake()
        {
            if (overlayRoot != null)
                overlayRoot.SetActive(false);

            if (explainBannerRoot != null)
                explainBannerRoot.SetActive(false);

            if (miniGames != null)
            {
                for (int i = 0; i < miniGames.Length; i++)
                {
                    if (miniGames[i] != null)
                        miniGames[i].gameObject.SetActive(false);
                }
            }
        }

        private void OnEnable()
        {
            if (realityManager != null)
            {
                realityManager.RealityChanged += HandleRealityChanged;
                HandleRealityChanged(realityManager.CurrentReality);
            }

            if (switchLayerButton != null)
                switchLayerButton.onClick.AddListener(HandleSwitchLayerClick);

            if (explainButton != null)
                explainButton.onClick.AddListener(HandleExplainClick);

            if (openDictionaryButton != null)
                openDictionaryButton.onClick.AddListener(HandleOpenDictionaryClick);

            if (exitButton != null)
                exitButton.onClick.AddListener(CloseAndReset);
        }

        private void OnDisable()
        {
            if (realityManager != null)
                realityManager.RealityChanged -= HandleRealityChanged;

            if (switchLayerButton != null)
                switchLayerButton.onClick.RemoveListener(HandleSwitchLayerClick);

            if (explainButton != null)
                explainButton.onClick.RemoveListener(HandleExplainClick);

            if (openDictionaryButton != null)
                openDictionaryButton.onClick.RemoveListener(HandleOpenDictionaryClick);

            if (exitButton != null)
                exitButton.onClick.RemoveListener(CloseAndReset);

            UnbindActiveMiniGame();
        }

        public bool OpenForPart(ProtoPartMetadata part)
        {
            if (part == null || miniGames == null)
                return false;

            MiniGameBase targetGame = null;
            for (int i = 0; i < miniGames.Length; i++)
            {
                if (miniGames[i] != null && miniGames[i].PartIndex == part.PartIndex)
                {
                    targetGame = miniGames[i];
                    break;
                }
            }

            if (targetGame == null)
                return false;

            UnbindActiveMiniGame();

            for (int i = 0; i < miniGames.Length; i++)
            {
                if (miniGames[i] != null)
                    miniGames[i].gameObject.SetActive(miniGames[i] == targetGame);
            }

            activePart = part;
            activeMiniGame = targetGame;
            activeMiniGame.Solved += HandleSolved;

            explainVisible = false;
            if (explainBannerRoot != null)
                explainBannerRoot.SetActive(false);

            bool is3D = activeMiniGame.IsWorldSpaceModelPuzzle;
            if (backdropImage != null)
            {
                backdropImage.color = is3D ? new Color(0f, 0f, 0f, 0f) : uiBackdropColor;
                backdropImage.raycastTarget = !is3D;
            }

            if (windowBgImage != null)
            {
                windowBgImage.color = is3D ? new Color(0f, 0f, 0f, 0f) : uiWindowColor;
                windowBgImage.raycastTarget = !is3D;
            }

            if (titleText != null)
                titleText.text = activeMiniGame.DisplayTitle;

            if (overlayRoot != null)
                overlayRoot.SetActive(true);

            if (inputRouter != null)
                inputRouter.SetMode(ProtoControlMode.MiniGame);

            activeMiniGame.OnEnterMiniGame(part);
            activeMiniGame.ResetPuzzle();

            if (realityManager != null)
                HandleRealityChanged(realityManager.CurrentReality);

            return true;
        }

        public void CloseAndReset()
        {
            if (activeMiniGame != null)
            {
                activeMiniGame.ResetPuzzle();
                activeMiniGame.OnExitMiniGame();
            }

            UnbindActiveMiniGame();

            explainVisible = false;
            if (explainBannerRoot != null)
                explainBannerRoot.SetActive(false);

            if (overlayRoot != null)
                overlayRoot.SetActive(false);

            activePart = null;

            if (inputRouter != null)
                inputRouter.SetMode(ProtoControlMode.Explore);
        }

        private void HandleSolved()
        {
            ProtoPartMetadata repairedPart = activePart;
            if (repairedPart != null)
                repairedPart.SetRepaired(true);

            if (activeMiniGame != null)
                activeMiniGame.OnExitMiniGame();

            UnbindActiveMiniGame();

            explainVisible = false;
            if (explainBannerRoot != null)
                explainBannerRoot.SetActive(false);

            if (overlayRoot != null)
                overlayRoot.SetActive(false);

            activePart = null;

            if (inputRouter != null)
                inputRouter.SetMode(ProtoControlMode.Explore);

            if (repairedPart != null)
                PartRepaired?.Invoke(repairedPart);
        }

        private void HandleExplainClick()
        {
            if (activeMiniGame == null)
                return;

            explainVisible = !explainVisible;
            if (explainBannerRoot != null)
                explainBannerRoot.SetActive(explainVisible);

            if (explainBannerText != null && explainVisible)
                explainBannerText.text = activeMiniGame.GetDebugExplanation();

            activeMiniGame.SetDebugExplainVisible(explainVisible);
        }

        private void HandleSwitchLayerClick()
        {
            realityManager?.ToggleReality();
        }

        private void HandleOpenDictionaryClick()
        {
            dictionaryBoard?.Open();
        }

        private void HandleRealityChanged(RealityType reality)
        {
            bool isRu = reality == RealityType.A;

            if (layerBadgeText != null)
                layerBadgeText.text = isRu ? "Layer: [RU]" : "Layer: [CN]";

            if (layerBadgeBg != null)
                layerBadgeBg.color = isRu ? russianBadgeColor : chineseBadgeColor;

            if (switchLayerLabel != null)
                switchLayerLabel.text = isRu ? "Switch to [CN]" : "Switch to [RU]";

            if (switchLayerImage != null)
                switchLayerImage.color = isRu ? chineseBadgeColor : russianBadgeColor;

            if (IsOpen && activeMiniGame != null)
                activeMiniGame.ApplyLayer(reality);
        }

        private void UnbindActiveMiniGame()
        {
            if (activeMiniGame == null)
                return;

            activeMiniGame.Solved -= HandleSolved;
            activeMiniGame.gameObject.SetActive(false);
            activeMiniGame = null;
        }
    }
}
