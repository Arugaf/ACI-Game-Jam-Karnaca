using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Proto
{
    /// <summary>
    /// Puzzle 3: Diegetic 3 concentric 3D discs with notches mounted on Part_03_Discs (Antena).
    /// Layer [RU] (RealityType.A): non-interactive hint showing colored notches on the 3 rings.
    /// Layer [CN] (RealityType.B): colorless notches; perimeter shows color ciphers; click rings to rotate & align.
    /// </summary>
    public class MiniGame3Discs : MiniGameBase
    {
        private static readonly string[] PerimeterPositionNames = { "Top", "Right", "Bottom", "Left" };
        private static readonly string[] RingNames = { "Outer", "Middle", "Inner" };

        [Header("3D Model References")]
        [SerializeField] private Transform partRoot;
        [SerializeField] private Transform focusFace;
        [SerializeField] private AssemblySystem assemblySystem;
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Transform[] ringRotors;
        [SerializeField] private Renderer[] ringRenderers;
        [SerializeField] private Collider[] ringColliders;
        [SerializeField] private Renderer[] ringNotchRenderers;
        [SerializeField] private GameObject perimeterRoot;
        [SerializeField] private TextMeshPro[] perimeterLabels;

        [Header("UI")]
        [SerializeField] private TextMeshProUGUI instructionText;

        [Header("Colors")]
        [SerializeField] private Color[] ringBaseColors =
        {
            new Color(0.15f, 0.22f, 0.34f, 1f),
            new Color(0.20f, 0.29f, 0.44f, 1f),
            new Color(0.26f, 0.37f, 0.54f, 1f)
        };
        [SerializeField] private Color ringHoverTint = new Color(0.36f, 0.56f, 0.86f, 1f);

        private readonly int[] ringPositions = new int[3];
        private readonly Dictionary<Collider, int> colliderToRing = new Dictionary<Collider, int>(3);
        private readonly RaycastHit[] raycastHits = new RaycastHit[16];
        private MaterialPropertyBlock propBlock;
        private AssemblyPart partAssemblyPart;
        private AssemblyGroup activeGroup;
        private Rigidbody activeFallbackBody;

        private bool isActive;
        private int hoveredRing = -1;
        private RealityType currentReality = RealityType.A;

        public override int PartIndex => 2;
        public override string DisplayTitle => "Part 3: Concentric Discs (3 Rings)";
        public override bool IsWorldSpaceModelPuzzle => true;

        public void Configure3D(
            Transform root,
            Transform face,
            AssemblySystem system,
            Camera cam,
            Transform[] rotors,
            Renderer[] rends,
            Collider[] cols,
            Renderer[] notches,
            TextMeshPro[] perimeter,
            TextMeshProUGUI instruction,
            GameObject perimRoot = null)
        {
            partRoot = root;
            focusFace = face;
            assemblySystem = system;
            partAssemblyPart = root != null ? root.GetComponent<AssemblyPart>() : null;
            mainCamera = cam;
            ringRotors = rotors;
            ringRenderers = rends;
            ringColliders = cols;
            ringNotchRenderers = notches;
            perimeterRoot = perimRoot;
            perimeterLabels = perimeter;
            instructionText = instruction;
        }

        private void Awake()
        {
            propBlock = new MaterialPropertyBlock();
            colliderToRing.Clear();
            if (ringColliders != null)
            {
                for (int i = 0; i < ringColliders.Length; i++)
                {
                    if (ringColliders[i] != null)
                        colliderToRing[ringColliders[i]] = i;
                }
            }
            SetCollidersEnabled(ringColliders, false);
            if (perimeterRoot != null)
                perimeterRoot.SetActive(false);
        }

        public override void OnEnterMiniGame(ProtoPartMetadata part)
        {
            isActive = true;
            hoveredRing = -1;
            SetCollidersEnabled(ringColliders, true);
            if (perimeterRoot != null)
                perimeterRoot.SetActive(true);
            EnterWorldModelFocus(
                partRoot, focusFace, ref partAssemblyPart, ref assemblySystem,
                mainCamera, 0.95f, out activeGroup, out activeFallbackBody);
        }

        public override void OnExitMiniGame()
        {
            isActive = false;
            hoveredRing = -1;
            SetCollidersEnabled(ringColliders, false);
            if (perimeterRoot != null)
                perimeterRoot.SetActive(false);
            ExitWorldModelFocus(ref activeGroup, ref activeFallbackBody);
        }

        public override void ResetPuzzle()
        {
            if (miniGameConfig != null)
            {
                IReadOnlyList<int> starts = miniGameConfig.Puzzle3RingStartPositions;
                for (int i = 0; i < ringPositions.Length; i++)
                    ringPositions[i] = i < starts.Count ? ((starts[i] % 4) + 4) % 4 : 0;
            }
            else
            {
                ringPositions[0] = 3;
                ringPositions[1] = 2;
                ringPositions[2] = 0;
            }

            hoveredRing = -1;
            RefreshVisuals();
        }

        public override void ApplyLayer(RealityType reality)
        {
            currentReality = reality;
            hoveredRing = -1;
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

            IReadOnlyList<string> perim = miniGameConfig.Puzzle3PerimeterColorIds;
            IReadOnlyList<string> targets = miniGameConfig.Puzzle3RingTargetColorIds;

            var sb = new StringBuilder(160);
            sb.Append("Hint (align notches): ");
            for (int i = 0; i < targets.Count; i++)
            {
                CipherEntry cEntry = cipherDatabase.GetById(targets[i]);
                string cName = cEntry != null ? cEntry.MeaningEn : targets[i];
                int perimIdx = FindPerimeterIndex(perim, targets[i]);
                string posName = perimIdx >= 0 && perimIdx < PerimeterPositionNames.Length
                    ? PerimeterPositionNames[perimIdx]
                    : "?";

                if (i > 0) sb.Append("  |  ");
                sb.Append($"{RingNames[i]}: {cName} → {posName}");
            }

            return sb.ToString();
        }

        private void Update()
        {
            if (!isActive || mainCamera == null)
                return;

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                if (hoveredRing != -1)
                {
                    hoveredRing = -1;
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
                RaycastClosestInMap(mainCamera, mouse.position.ReadValue(), 10f, raycastHits, colliderToRing, out newHover);
            }

            if (newHover != hoveredRing)
            {
                hoveredRing = newHover;
                RefreshVisuals();
            }

            if (mouse.leftButton.wasPressedThisFrame && hoveredRing >= 0 && currentReality == RealityType.B)
                RotateRing(hoveredRing);
        }

        private void RotateRing(int ringIndex)
        {
            if (currentReality != RealityType.B || ringIndex < 0 || ringIndex >= ringPositions.Length)
                return;

            ringPositions[ringIndex] = (ringPositions[ringIndex] + 1) % 4;
            RefreshVisuals();

            if (IsSolved())
                NotifySolved();
        }

        private bool IsSolved()
        {
            if (miniGameConfig == null)
                return false;

            IReadOnlyList<string> perim = miniGameConfig.Puzzle3PerimeterColorIds;
            IReadOnlyList<string> targets = miniGameConfig.Puzzle3RingTargetColorIds;

            for (int i = 0; i < ringPositions.Length && i < targets.Count; i++)
            {
                int p = ringPositions[i];
                if (p < 0 || p >= perim.Count)
                    return false;
                if (perim[p] != targets[i])
                    return false;
            }

            return true;
        }

        private static int FindPerimeterIndex(IReadOnlyList<string> perim, string colorId)
        {
            for (int i = 0; i < perim.Count; i++)
            {
                if (perim[i] == colorId)
                    return i;
            }

            return -1;
        }

        private void RefreshVisuals()
        {
            if (miniGameConfig == null || cipherDatabase == null)
                return;

            if (propBlock == null)
                propBlock = new MaterialPropertyBlock();

            bool isRussian = currentReality == RealityType.A;

            if (instructionText != null)
            {
                instructionText.text = isRussian
                    ? "Layer [RU] — HINT: memorize the notch colors on the 3D rings, then switch to [CN]"
                    : "Layer [CN] — INTERACTIVE: click the 3D rings to align each notch with its color cipher";
            }

            IReadOnlyList<string> targets = miniGameConfig.Puzzle3RingTargetColorIds;
            IReadOnlyList<string> perim = miniGameConfig.Puzzle3PerimeterColorIds;

            for (int i = 0; i < 3; i++)
            {
                if (ringRotors != null && i < ringRotors.Length && ringRotors[i] != null)
                    ringRotors[i].localRotation = Quaternion.Euler(0f, 0f, -ringPositions[i] * 90f);

                if (ringRenderers != null && i < ringRenderers.Length && ringRenderers[i] != null)
                {
                    Color baseCol = i < ringBaseColors.Length ? ringBaseColors[i] : new Color(0.20f, 0.29f, 0.44f, 1f);
                    Color ringCol = (!isRussian && i == hoveredRing) ? ringHoverTint : baseCol;
                    SetRendererColor(ringRenderers[i], propBlock, ringCol);
                }

                if (ringNotchRenderers != null && i < ringNotchRenderers.Length && ringNotchRenderers[i] != null)
                {
                    if (isRussian && i < targets.Count)
                    {
                        CipherEntry entry = cipherDatabase.GetById(targets[i]);
                        SetRendererColor(ringNotchRenderers[i], propBlock, entry != null ? entry.SwatchColor : Color.white);
                    }
                    else
                    {
                        SetRendererColor(ringNotchRenderers[i], propBlock, Color.white);
                    }
                }
            }

            if (perimeterLabels != null)
            {
                for (int p = 0; p < perimeterLabels.Length; p++)
                {
                    if (perimeterLabels[p] == null)
                        continue;

                    if (isRussian)
                    {
                        perimeterLabels[p].text = "—";
                        perimeterLabels[p].fontSize = 0.24f;
                        perimeterLabels[p].color = new Color(0.50f, 0.56f, 0.68f, 0.7f);
                    }
                    else if (p < perim.Count)
                    {
                        CipherEntry entry = cipherDatabase.GetById(perim[p]);
                        string rawText = entry != null ? entry.ActiveCipherText : perim[p];
                        perimeterLabels[p].text = FormatSingleCipherWithQuestionMark(rawText, IsCipherDecoded(perim[p]));
                        perimeterLabels[p].fontSize = entry != null && entry.ExclusiveLayer == LayerMode.Chinese ? 0.36f : 0.24f;
                        perimeterLabels[p].color = Color.white;
                    }
                }
            }
        }
    }
}
