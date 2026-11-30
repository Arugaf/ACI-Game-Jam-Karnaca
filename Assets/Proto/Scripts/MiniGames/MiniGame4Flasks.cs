using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Proto
{
    /// <summary>
    /// Puzzle 4: Diegetic 3D flasks with colored liquids (levels 1..6) mounted on Part_04_Flasks.
    /// Layer [RU] (RealityType.A): non-interactive 3D hint board showing encrypted color & level per flask.
    /// Layer [CN] (RealityType.B): interactive 3D canisters + flasks (LMB = +1 unit, RMB or "−" = -1 unit).
    /// </summary>
    public class MiniGame4Flasks : MiniGameBase
    {
        private static readonly string[] CanisterColorIds = { "col_yellow", "col_blue", "col_green" };

        [Header("3D Model References")]
        [SerializeField] private Transform partRoot;
        [SerializeField] private Transform focusFace;
        [SerializeField] private AssemblySystem assemblySystem;
        [SerializeField] private Camera mainCamera;
        [SerializeField] private GameObject hintBoardRoot;
        [SerializeField] private TextMeshPro[] hintFlaskLabels;
        [SerializeField] private GameObject interactiveRackRoot;
        [SerializeField] private Collider[] canisterColliders;
        [SerializeField] private Renderer[] canisterOutlineRenderers;
        [SerializeField] private Collider[] flaskColliders;
        [SerializeField] private Transform[] flaskLiquidPivots;
        [SerializeField] private Renderer[] flaskLiquidRenderers;
        [SerializeField] private TextMeshPro[] flaskLevelLabels;
        [SerializeField] private Collider[] drainButtonColliders;

        [Header("UI")]
        [SerializeField] private TextMeshProUGUI instructionText;

        private readonly string[] flaskColorIds = new string[3];
        private readonly int[] flaskLevels = new int[3];
        private readonly Dictionary<Collider, int> colliderToCanister = new Dictionary<Collider, int>(3);
        private readonly Dictionary<Collider, int> colliderToFlask = new Dictionary<Collider, int>(3);
        private readonly Dictionary<Collider, int> colliderToDrain = new Dictionary<Collider, int>(3);
        private readonly RaycastHit[] raycastHits = new RaycastHit[16];

        private MaterialPropertyBlock propBlock;
        private AssemblyPart partAssemblyPart;
        private AssemblyGroup activeGroup;
        private Rigidbody activeFallbackBody;

        private bool isActive;
        private string selectedColorId = "col_yellow";
        private RealityType currentReality = RealityType.A;

        public override int PartIndex => 3;
        public override string DisplayTitle => "Part 4: Three Liquid Flasks (1–6)";
        public override bool IsWorldSpaceModelPuzzle => true;

        public void Configure3D(
            Transform root,
            Transform face,
            AssemblySystem system,
            Camera cam,
            GameObject hintRoot,
            TextMeshPro[] hintLabels,
            GameObject rackRoot,
            Collider[] canisters,
            Renderer[] outlines,
            Collider[] flasks,
            Transform[] liquidPivots,
            Renderer[] liquidRenderers,
            TextMeshPro[] levelLabels,
            Collider[] drainCols,
            TextMeshProUGUI instruction)
        {
            partRoot = root;
            focusFace = face;
            assemblySystem = system;
            partAssemblyPart = root != null ? root.GetComponent<AssemblyPart>() : null;
            mainCamera = cam;
            hintBoardRoot = hintRoot;
            hintFlaskLabels = hintLabels;
            interactiveRackRoot = rackRoot;
            canisterColliders = canisters;
            canisterOutlineRenderers = outlines;
            flaskColliders = flasks;
            flaskLiquidPivots = liquidPivots;
            flaskLiquidRenderers = liquidRenderers;
            flaskLevelLabels = levelLabels;
            drainButtonColliders = drainCols;
            instructionText = instruction;
        }

        private void Awake()
        {
            propBlock = new MaterialPropertyBlock();
            MapColliders(canisterColliders, colliderToCanister);
            MapColliders(flaskColliders, colliderToFlask);
            MapColliders(drainButtonColliders, colliderToDrain);
            SetAllCollidersEnabled(false);
            if (hintBoardRoot != null)
                hintBoardRoot.SetActive(false);
            if (interactiveRackRoot != null)
                interactiveRackRoot.SetActive(true);
        }

        private static void MapColliders(Collider[] cols, Dictionary<Collider, int> map)
        {
            map.Clear();
            if (cols == null)
                return;

            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null)
                    map[cols[i]] = i;
            }
        }

        private void SetAllCollidersEnabled(bool enabled)
        {
            SetCollidersEnabled(canisterColliders, enabled);
            SetCollidersEnabled(flaskColliders, enabled);
            SetCollidersEnabled(drainButtonColliders, enabled);
        }

        public override void OnEnterMiniGame(ProtoPartMetadata part)
        {
            isActive = true;
            SetAllCollidersEnabled(true);
            EnterWorldModelFocus(
                partRoot, focusFace, ref partAssemblyPart, ref assemblySystem,
                mainCamera, 0.85f, out activeGroup, out activeFallbackBody);
        }

        public override void OnExitMiniGame()
        {
            isActive = false;
            SetAllCollidersEnabled(false);
            if (hintBoardRoot != null)
                hintBoardRoot.SetActive(false);
            if (interactiveRackRoot != null)
                interactiveRackRoot.SetActive(true);
            ExitWorldModelFocus(ref activeGroup, ref activeFallbackBody);
        }

        public override void ResetPuzzle()
        {
            selectedColorId = CanisterColorIds[0];
            for (int i = 0; i < 3; i++)
            {
                flaskColorIds[i] = string.Empty;
                flaskLevels[i] = 0;
            }

            RefreshVisuals();
        }

        public override void ApplyLayer(RealityType reality)
        {
            currentReality = reality;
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

            IReadOnlyList<FlaskTarget> targets = miniGameConfig.Puzzle4FlaskTargets;
            var sb = new StringBuilder(160);
            sb.Append("Hint (flasks): ");
            for (int i = 0; i < targets.Count; i++)
            {
                CipherEntry cEntry = cipherDatabase.GetById(targets[i].ColorId);
                CipherEntry nEntry = cipherDatabase.GetById(targets[i].NumberId);
                string cName = cEntry != null ? cEntry.MeaningEn : targets[i].ColorId;
                int val = nEntry != null ? nEntry.NumberValue : 0;
                if (i > 0) sb.Append("  |  ");
                sb.Append($"Flask {i + 1}: {cName}, {val}/6");
            }

            return sb.ToString();
        }

        private void Update()
        {
            if (!isActive || mainCamera == null || currentReality != RealityType.B)
                return;

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;

            bool lmb = mouse.leftButton.wasPressedThisFrame;
            bool rmb = mouse.rightButton.wasPressedThisFrame;
            if (!lmb && !rmb)
                return;

            Ray ray = mainCamera.ScreenPointToRay(mouse.position.ReadValue());
            int hitCount = Physics.RaycastNonAlloc(ray, raycastHits, 10f);
            if (hitCount <= 0)
                return;

            int bestKind = 0; // 1 = canister, 2 = flask, 3 = drain
            int bestIndex = -1;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = raycastHits[i].collider;
                if (col == null || raycastHits[i].distance >= bestDistance)
                    continue;

                if (colliderToCanister.TryGetValue(col, out int canisterIdx))
                {
                    bestKind = 1;
                    bestIndex = canisterIdx;
                    bestDistance = raycastHits[i].distance;
                }
                else if (colliderToFlask.TryGetValue(col, out int flaskIdx))
                {
                    bestKind = 2;
                    bestIndex = flaskIdx;
                    bestDistance = raycastHits[i].distance;
                }
                else if (colliderToDrain.TryGetValue(col, out int drainIdx))
                {
                    bestKind = 3;
                    bestIndex = drainIdx;
                    bestDistance = raycastHits[i].distance;
                }
            }

            if (bestIndex < 0)
                return;

            if (lmb)
            {
                if (bestKind == 1 && bestIndex < CanisterColorIds.Length)
                    SelectCanister(CanisterColorIds[bestIndex]);
                else if (bestKind == 2)
                    PourIntoFlask(bestIndex);
                else if (bestKind == 3)
                    DrainFromFlask(bestIndex);
            }
            else if (rmb && bestKind == 2)
            {
                DrainFromFlask(bestIndex);
            }
        }

        public void SelectCanister(string colorId)
        {
            if (currentReality != RealityType.B)
                return;

            selectedColorId = colorId;
            RefreshVisuals();
        }

        public void PourIntoFlask(int flaskIndex)
        {
            if (currentReality != RealityType.B || flaskIndex < 0 || flaskIndex >= 3)
                return;

            if (flaskColorIds[flaskIndex] != selectedColorId)
            {
                flaskColorIds[flaskIndex] = selectedColorId;
                flaskLevels[flaskIndex] = 1;
            }
            else if (flaskLevels[flaskIndex] < 6)
            {
                flaskLevels[flaskIndex]++;
            }

            RefreshVisuals();

            if (IsSolved())
                NotifySolved();
        }

        public void DrainFromFlask(int flaskIndex)
        {
            if (currentReality != RealityType.B || flaskIndex < 0 || flaskIndex >= 3)
                return;

            if (flaskLevels[flaskIndex] > 0)
            {
                flaskLevels[flaskIndex]--;
                if (flaskLevels[flaskIndex] == 0)
                    flaskColorIds[flaskIndex] = string.Empty;
            }

            RefreshVisuals();

            if (IsSolved())
                NotifySolved();
        }

        private bool IsSolved()
        {
            if (miniGameConfig == null || cipherDatabase == null)
                return false;

            IReadOnlyList<FlaskTarget> targets = miniGameConfig.Puzzle4FlaskTargets;
            for (int i = 0; i < 3 && i < targets.Count; i++)
            {
                CipherEntry numEntry = cipherDatabase.GetById(targets[i].NumberId);
                int targetLevel = numEntry != null ? numEntry.NumberValue : 0;

                if (flaskColorIds[i] != targets[i].ColorId || flaskLevels[i] != targetLevel)
                    return false;
            }

            return true;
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

            if (interactiveRackRoot != null)
                interactiveRackRoot.SetActive(!isRussian);

            if (instructionText != null)
            {
                instructionText.text = isRussian
                    ? "Layer [RU] — HINT: decode the target color and level (1–6) on the 3D flasks board, then switch to [CN]"
                    : "Layer [CN] — INTERACTIVE: pick a 3D canister; LMB on flask (+1), RMB or '−' (−1)";
            }

            if (isRussian)
            {
                IReadOnlyList<FlaskTarget> targets = miniGameConfig.Puzzle4FlaskTargets;
                if (hintFlaskLabels != null)
                {
                    for (int i = 0; i < hintFlaskLabels.Length && i < targets.Count; i++)
                    {
                        if (hintFlaskLabels[i] == null)
                            continue;

                        CipherEntry cEntry = cipherDatabase.GetById(targets[i].ColorId);
                        CipherEntry nEntry = cipherDatabase.GetById(targets[i].NumberId);
                        string cCipher = cEntry != null ? cEntry.ActiveCipherText : targets[i].ColorId;
                        string nCipher = nEntry != null ? nEntry.ActiveCipherText : targets[i].NumberId;
                        cCipher = FormatInlineCipherWithQuestionMark(cCipher, IsCipherDecoded(targets[i].ColorId), "#B84200");
                        nCipher = FormatInlineCipherWithQuestionMark(nCipher, IsCipherDecoded(targets[i].NumberId), "#B84200");
                        hintFlaskLabels[i].color = Color.black;
                        hintFlaskLabels[i].text = $"{cCipher} = {nCipher}";
                    }
                }
            }
            else
            {
                if (canisterOutlineRenderers != null)
                {
                    for (int i = 0; i < canisterOutlineRenderers.Length && i < CanisterColorIds.Length; i++)
                    {
                        if (canisterOutlineRenderers[i] != null)
                        {
                            bool selected = CanisterColorIds[i] == selectedColorId;
                            SetRendererColor(
                                canisterOutlineRenderers[i],
                                propBlock,
                                selected ? Color.white : new Color(0.22f, 0.26f, 0.34f, 1f));
                        }
                    }
                }

                for (int i = 0; i < 3; i++)
                {
                    if (flaskLiquidPivots != null && i < flaskLiquidPivots.Length && flaskLiquidPivots[i] != null)
                    {
                        bool hasLiquid = flaskLevels[i] > 0;
                        flaskLiquidPivots[i].gameObject.SetActive(hasLiquid);
                        if (hasLiquid)
                            flaskLiquidPivots[i].localScale = new Vector3(1f, flaskLevels[i] / 6f, 1f);
                    }

                    if (flaskLiquidRenderers != null && i < flaskLiquidRenderers.Length && flaskLiquidRenderers[i] != null)
                    {
                        CipherEntry cEntry = !string.IsNullOrEmpty(flaskColorIds[i])
                            ? cipherDatabase.GetById(flaskColorIds[i])
                            : null;
                        SetRendererColor(flaskLiquidRenderers[i], propBlock, cEntry != null ? cEntry.SwatchColor : Color.clear);
                    }

                    if (flaskLevelLabels != null && i < flaskLevelLabels.Length && flaskLevelLabels[i] != null)
                    {
                        flaskLevelLabels[i].color = Color.black;
                        flaskLevelLabels[i].text = $"{flaskLevels[i]} / 6";
                    }
                }
            }
        }
    }
}
