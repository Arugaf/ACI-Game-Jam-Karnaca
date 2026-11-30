using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Proto
{
    /// <summary>
    /// Puzzle 2: Diegetic 5x5 color-to-direction grid mounted on Part_02_Directions.
    /// Layer [RU] (RealityType.A): non-interactive 3D hint board showing 4 cipher pairs (Color -> Direction).
    /// Layer [CN] (RealityType.B): interactive 3D 5x5 grid with a colored center cell and 4 tactile arrow buttons.
    /// </summary>
    public class MiniGame2Directions : MiniGameBase
    {
        [Header("3D Model References")]
        [SerializeField] private Transform partRoot;
        [SerializeField] private Transform focusFace;
        [SerializeField] private AssemblySystem assemblySystem;
        [SerializeField] private Camera mainCamera;
        [SerializeField] private GameObject hintBoardRoot;
        [SerializeField] private TextMeshPro[] hintRowLabels;
        [SerializeField] private GameObject interactiveGridRoot;
        [SerializeField] private Renderer centerIndicatorRenderer;
        [SerializeField] private Transform[] arrowTransforms;
        [SerializeField] private Renderer[] arrowRenderers;
        [SerializeField] private Collider[] arrowColliders;
        [SerializeField] private string[] arrowDirectionIds;

        [Header("Tactile Depth")]
        [SerializeField] private float restZ = 0f;
        [SerializeField] private float hoverZ = -0.007f;

        [Header("UI")]
        [SerializeField] private TextMeshProUGUI instructionText;

        [Header("Colors")]
        [SerializeField] private Color arrowButtonColor = new Color(0.24f, 0.30f, 0.42f, 1f);
        [SerializeField] private Color arrowHoverColor = new Color(0.36f, 0.56f, 0.86f, 1f);
        [SerializeField] private Color arrowErrorColor = new Color(0.86f, 0.22f, 0.22f, 1f);

        private readonly Dictionary<Collider, int> colliderToArrow = new Dictionary<Collider, int>(4);
        private readonly RaycastHit[] raycastHits = new RaycastHit[16];
        private MaterialPropertyBlock propBlock;
        private AssemblyPart partAssemblyPart;
        private AssemblyGroup activeGroup;
        private Rigidbody activeFallbackBody;

        private bool isActive;
        private int currentRound;
        private int hoveredArrowIndex = -1;
        private int errorArrowIndex = -1;
        private float errorFlashTimer;
        private RealityType currentReality = RealityType.A;

        public override int PartIndex => 1;
        public override string DisplayTitle => "Part 2: Color Direction Grid (5×5)";
        public override bool IsWorldSpaceModelPuzzle => true;

        public void Configure3D(
            Transform root,
            Transform face,
            AssemblySystem system,
            Camera cam,
            GameObject hintRoot,
            TextMeshPro[] hintLabels,
            GameObject gridRoot,
            Renderer centerRenderer,
            Transform[] arrows,
            Renderer[] arrowRends,
            Collider[] arrowCols,
            string[] dirIds,
            TextMeshProUGUI instruction,
            float keyRestZ = 0f,
            float keyHoverZ = -0.010f)
        {
            partRoot = root;
            focusFace = face;
            assemblySystem = system;
            partAssemblyPart = root != null ? root.GetComponent<AssemblyPart>() : null;
            mainCamera = cam;
            hintBoardRoot = hintRoot;
            hintRowLabels = hintLabels;
            interactiveGridRoot = gridRoot;
            centerIndicatorRenderer = centerRenderer;
            arrowTransforms = arrows;
            arrowRenderers = arrowRends;
            arrowColliders = arrowCols;
            arrowDirectionIds = dirIds;
            instructionText = instruction;
            restZ = keyRestZ;
            hoverZ = keyHoverZ;
        }

        private void Awake()
        {
            propBlock = new MaterialPropertyBlock();
            colliderToArrow.Clear();
            if (arrowColliders != null)
            {
                for (int i = 0; i < arrowColliders.Length; i++)
                {
                    if (arrowColliders[i] != null)
                        colliderToArrow[arrowColliders[i]] = i;
                }
            }
            SetCollidersEnabled(arrowColliders, false);
            if (hintBoardRoot != null)
                hintBoardRoot.SetActive(false);
            if (interactiveGridRoot != null)
                interactiveGridRoot.SetActive(true);
        }

        public override void OnEnterMiniGame(ProtoPartMetadata part)
        {
            isActive = true;
            hoveredArrowIndex = -1;
            errorArrowIndex = -1;
            errorFlashTimer = 0f;
            SetCollidersEnabled(arrowColliders, true);
            EnterWorldModelFocus(
                partRoot, focusFace, ref partAssemblyPart, ref assemblySystem,
                mainCamera, 1.35f, out activeGroup, out activeFallbackBody);
        }

        public override void OnExitMiniGame()
        {
            isActive = false;
            hoveredArrowIndex = -1;
            errorArrowIndex = -1;
            errorFlashTimer = 0f;
            SetCollidersEnabled(arrowColliders, false);
            if (hintBoardRoot != null)
                hintBoardRoot.SetActive(false);
            if (interactiveGridRoot != null)
                interactiveGridRoot.SetActive(true);
            ExitWorldModelFocus(ref activeGroup, ref activeFallbackBody);
        }

        public override void ResetPuzzle()
        {
            currentRound = 0;
            hoveredArrowIndex = -1;
            errorArrowIndex = -1;
            errorFlashTimer = 0f;
            RefreshVisuals();
        }

        public override void ApplyLayer(RealityType reality)
        {
            currentReality = reality;
            hoveredArrowIndex = -1;
            RefreshVisuals();
        }

        public override void RefreshCipherHints()
        {
            RefreshVisuals();
        }

        public override string GetDebugExplanation()
        {
            if (miniGameConfig == null || cipherDatabase == null)
                return string.Empty;

            IReadOnlyList<ColorDirectionPair> pairs = miniGameConfig.Puzzle2Pairs;
            var sb = new StringBuilder(160);
            sb.Append("Hint (color → arrow): ");
            for (int i = 0; i < pairs.Count; i++)
            {
                CipherEntry cEntry = cipherDatabase.GetById(pairs[i].ColorId);
                CipherEntry dEntry = cipherDatabase.GetById(pairs[i].DirectionId);
                string cName = cEntry != null ? $"{cEntry.MeaningEn} ({cEntry.ActiveCipherText})" : pairs[i].ColorId;
                string dSym = GetArrowSymbolForDirectionId(pairs[i].DirectionId);
                string dCipher = dEntry != null ? dEntry.ActiveCipherText : pairs[i].DirectionId;
                if (i > 0) sb.Append("  |  ");
                sb.Append($"{i + 1}: {cName} → {dSym} ({dCipher})");
            }

            return sb.ToString();
        }

        private void Update()
        {
            if (errorFlashTimer > 0f)
            {
                errorFlashTimer -= Time.deltaTime;
                if (errorFlashTimer <= 0f)
                {
                    errorArrowIndex = -1;
                    RefreshVisuals();
                }
            }

            if (!isActive || mainCamera == null)
                return;

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                if (hoveredArrowIndex != -1)
                {
                    hoveredArrowIndex = -1;
                    RefreshVisuals();
                }
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;

            int newHover = -1;
            if (currentReality == RealityType.B)
            {
                RaycastClosestInMap(mainCamera, mouse.position.ReadValue(), 10f, raycastHits, colliderToArrow, out newHover);
            }

            if (newHover != hoveredArrowIndex)
            {
                hoveredArrowIndex = newHover;
                RefreshVisuals();
            }

            if (mouse.leftButton.wasPressedThisFrame && hoveredArrowIndex >= 0 && currentReality == RealityType.B)
            {
                if (arrowDirectionIds != null && hoveredArrowIndex < arrowDirectionIds.Length)
                    HandleDirectionClick(arrowDirectionIds[hoveredArrowIndex], hoveredArrowIndex);
            }
        }

        private void RefreshVisuals()
        {
            if (miniGameConfig == null || cipherDatabase == null)
                return;

            if (propBlock == null)
                propBlock = new MaterialPropertyBlock();

            bool isRussian = currentReality == RealityType.A;

            if (hintBoardRoot != null)
                hintBoardRoot.SetActive(isRussian);

            if (interactiveGridRoot != null)
                interactiveGridRoot.SetActive(!isRussian);

            IReadOnlyList<ColorDirectionPair> pairs = miniGameConfig.Puzzle2Pairs;

            if (isRussian)
            {
                if (instructionText != null)
                    instructionText.text = "Layer [RU] — HINT: decode the color → direction cipher pairs on the panel, then switch to [CN]";

                if (hintRowLabels != null)
                {
                    for (int i = 0; i < hintRowLabels.Length; i++)
                    {
                        if (hintRowLabels[i] == null)
                            continue;

                        if (i < pairs.Count)
                        {
                            CipherEntry colorEntry = cipherDatabase.GetById(pairs[i].ColorId);
                            CipherEntry dirEntry = cipherDatabase.GetById(pairs[i].DirectionId);
                            string cText = colorEntry != null ? colorEntry.ActiveCipherText : pairs[i].ColorId;
                            string dText = dirEntry != null ? dirEntry.ActiveCipherText : pairs[i].DirectionId;
                            cText = FormatInlineCipherWithQuestionMark(cText, IsCipherDecoded(pairs[i].ColorId));
                            dText = FormatInlineCipherWithQuestionMark(dText, IsCipherDecoded(pairs[i].DirectionId));
                            hintRowLabels[i].text = $"{cText}   →   {dText}";
                        }
                        else
                        {
                            hintRowLabels[i].text = string.Empty;
                        }
                    }
                }
            }
            else
            {
                int safeRound = Mathf.Clamp(currentRound, 0, Mathf.Max(0, pairs.Count - 1));
                if (pairs.Count > 0 && centerIndicatorRenderer != null)
                {
                    CipherEntry colorEntry = cipherDatabase.GetById(pairs[safeRound].ColorId);
                    SetRendererColor(centerIndicatorRenderer, propBlock, colorEntry != null ? colorEntry.SwatchColor : Color.white);
                }

                if (arrowTransforms != null)
                {
                    for (int i = 0; i < arrowTransforms.Length; i++)
                    {
                        bool isErr = i == errorArrowIndex;
                        bool isHov = i == hoveredArrowIndex;

                        if (arrowTransforms[i] != null)
                        {
                            Vector3 lp = arrowTransforms[i].localPosition;
                            lp.z = isHov ? hoverZ : restZ;
                            arrowTransforms[i].localPosition = lp;
                        }

                        if (arrowRenderers != null && i < arrowRenderers.Length && arrowRenderers[i] != null)
                        {
                            Color c = isErr ? arrowErrorColor : (isHov ? arrowHoverColor : arrowButtonColor);
                            SetRendererColor(arrowRenderers[i], propBlock, c);
                        }
                    }
                }

                if (instructionText != null)
                    instructionText.text = $"Layer [CN] — INTERACTIVE: press the 3D arrow matching the center color (step {currentRound + 1} / {pairs.Count})";
            }
        }

        private void HandleDirectionClick(string directionId, int arrowIndex)
        {
            if (currentReality != RealityType.B || miniGameConfig == null)
                return;

            IReadOnlyList<ColorDirectionPair> pairs = miniGameConfig.Puzzle2Pairs;
            if (currentRound < 0 || currentRound >= pairs.Count)
                return;

            if (directionId == pairs[currentRound].DirectionId)
            {
                currentRound++;
                errorArrowIndex = -1;
                errorFlashTimer = 0f;
                if (currentRound >= pairs.Count)
                    NotifySolved();
                else
                    RefreshVisuals();
            }
            else
            {
                errorArrowIndex = arrowIndex;
                errorFlashTimer = 0.25f;
                currentRound = 0;
                RefreshVisuals();
            }
        }

        private static string GetArrowSymbolForDirectionId(string directionId)
        {
            switch (directionId)
            {
                case "dir_up": return "↑";
                case "dir_down": return "↓";
                case "dir_left": return "←";
                case "dir_right": return "→";
                default: return "?";
            }
        }
    }
}
