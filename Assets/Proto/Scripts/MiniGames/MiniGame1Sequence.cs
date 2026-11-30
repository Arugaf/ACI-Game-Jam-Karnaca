using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Proto
{
    /// <summary>
    /// Puzzle 1: Diegetic 5x5 tactile 3D keypad mounted directly on Part_01_Sequence.
    /// Layer [К] (RealityType.B): non-interactive hint showing cipher symbols 1..6 on the physical keys.
    /// Layer [Р] (RealityType.A): interactive 3D keys with hover pop-out, press-in depression, and error flash.
    /// </summary>
    public class MiniGame1Sequence : MiniGameBase
    {
        [Header("Keypad Depth")]
        [SerializeField] private float restZ = 0f;
        [SerializeField] private float hoverZ = -0.010f;
        [SerializeField] private float pressedZ = 0.006f;

        [Header("3D Model References")]
        [SerializeField] private Transform partRoot;
        [SerializeField] private AssemblySystem assemblySystem;
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Transform[] buttonTransforms;
        [SerializeField] private Renderer[] buttonRenderers;
        [SerializeField] private Collider[] buttonColliders;
        [SerializeField] private TextMeshPro[] buttonLabels;

        [Header("UI")]
        [SerializeField] private TextMeshProUGUI instructionText;

        [Header("Tactile Materials")]
        [SerializeField] private Material matIdle;
        [SerializeField] private Material matHover;
        [SerializeField] private Material matConfirmed;
        [SerializeField] private Material matError;
        [SerializeField] private Material matHintActive;
        [SerializeField] private Material matHintInactive;

        private readonly Dictionary<Collider, int> colliderToIndex = new Dictionary<Collider, int>(25);
        private readonly RaycastHit[] raycastHits = new RaycastHit[16];

        private AssemblyPart partAssemblyPart;
        private AssemblyGroup activeGroup;
        private Rigidbody activeFallbackBody;

        private bool isActive;
        private int currentStep;
        private int hoveredIndex = -1;
        private int errorCellIndex = -1;
        private float errorFlashTimer;
        private bool debugExplainVisible;
        private RealityType currentReality = RealityType.A;

        public override int PartIndex => 0;
        public override string DisplayTitle => "Part 1: Sequence Grid (5×5)";
        public override bool IsWorldSpaceModelPuzzle => true;

        public void Configure3D(
            Transform root,
            AssemblySystem system,
            Camera cam,
            Transform[] transforms,
            Renderer[] renderers,
            Collider[] colliders,
            TextMeshPro[] labels,
            TextMeshProUGUI instruction,
            Material idle,
            Material hover,
            Material confirmed,
            Material error,
            Material hintActive,
            Material hintInactive,
            float keyRestZ = 0f,
            float keyHoverZ = -0.010f,
            float keyPressedZ = 0.006f)
        {
            partRoot = root;
            assemblySystem = system;
            partAssemblyPart = root != null ? root.GetComponent<AssemblyPart>() : null;
            mainCamera = cam;
            buttonTransforms = transforms;
            buttonRenderers = renderers;
            buttonColliders = colliders;
            buttonLabels = labels;
            instructionText = instruction;
            matIdle = idle;
            matHover = hover;
            matConfirmed = confirmed;
            matError = error;
            matHintActive = hintActive;
            matHintInactive = hintInactive;
            restZ = keyRestZ;
            hoverZ = keyHoverZ;
            pressedZ = keyPressedZ;
        }

        private void Awake()
        {
            colliderToIndex.Clear();
            if (buttonColliders != null)
            {
                for (int i = 0; i < buttonColliders.Length; i++)
                {
                    if (buttonColliders[i] != null)
                    {
                        colliderToIndex[buttonColliders[i]] = i;
                        buttonColliders[i].enabled = false;
                    }
                }
            }
        }

        private AssemblyGroup ResolveActiveGroup()
        {
            if (partRoot == null)
                return null;

            if (partAssemblyPart == null)
                partAssemblyPart = partRoot.GetComponent<AssemblyPart>();

            if (assemblySystem == null)
                assemblySystem = FindAnyObjectByType<AssemblySystem>();

            if (assemblySystem != null && partAssemblyPart != null)
            {
                AssemblyGroup resolved = assemblySystem.GetGroup(partAssemblyPart);
                if (resolved != null)
                    return resolved;
            }

            return partRoot.GetComponentInParent<AssemblyGroup>();
        }

        public override void OnEnterMiniGame(ProtoPartMetadata part)
        {
            isActive = true;
            hoveredIndex = -1;
            errorCellIndex = -1;
            errorFlashTimer = 0f;
            debugExplainVisible = false;

            if (buttonColliders != null)
            {
                for (int i = 0; i < buttonColliders.Length; i++)
                {
                    if (buttonColliders[i] != null)
                        buttonColliders[i].enabled = true;
                }
            }

            activeGroup = ResolveActiveGroup();
            activeFallbackBody = null;
            Rigidbody targetBody = null;

            if (activeGroup != null)
            {
                activeGroup.Cache();
                targetBody = activeGroup.Body;
                if (activeGroup.ZeroGravity != null)
                {
                    activeGroup.ZeroGravity.SetGrabbed(true);
                }
                else if (targetBody != null)
                {
                    targetBody.linearVelocity = Vector3.zero;
                    targetBody.angularVelocity = Vector3.zero;
                    targetBody.isKinematic = true;
                }
            }
            else if (partRoot != null)
            {
                activeFallbackBody = partRoot.GetComponentInParent<Rigidbody>();
                targetBody = activeFallbackBody;
                if (activeFallbackBody != null)
                {
                    activeFallbackBody.linearVelocity = Vector3.zero;
                    activeFallbackBody.angularVelocity = Vector3.zero;
                    activeFallbackBody.isKinematic = true;
                }
            }

            if (partRoot != null && mainCamera != null)
            {
                Transform camT = mainCamera.transform;
                Transform moveRoot = activeGroup != null ? activeGroup.transform : partRoot;

                Vector3 targetPartPos = camT.position + camT.forward * 1.35f;
                // TextMeshPro & -Z keypad face point toward camera when looking away from camera
                Quaternion targetPartRot = Quaternion.LookRotation(targetPartPos - camT.position, camT.up);

                Quaternion deltaRotation = targetPartRot * Quaternion.Inverse(partRoot.rotation);
                Quaternion newRootRotation = deltaRotation * moveRoot.rotation;
                Vector3 newRootPosition = targetPartPos + deltaRotation * (moveRoot.position - partRoot.position);

                moveRoot.SetPositionAndRotation(newRootPosition, newRootRotation);
                if (targetBody != null)
                {
                    targetBody.position = newRootPosition;
                    targetBody.rotation = newRootRotation;
                }
                Physics.SyncTransforms();
            }
        }

        public override void OnExitMiniGame()
        {
            isActive = false;
            hoveredIndex = -1;
            errorCellIndex = -1;
            errorFlashTimer = 0f;
            debugExplainVisible = false;

            if (buttonColliders != null)
            {
                for (int i = 0; i < buttonColliders.Length; i++)
                {
                    if (buttonColliders[i] != null)
                        buttonColliders[i].enabled = false;
                }
            }

            if (activeGroup != null)
            {
                Rigidbody body = activeGroup.Body;
                if (body != null)
                {
                    body.position = activeGroup.transform.position;
                    body.rotation = activeGroup.transform.rotation;
                }

                if (activeGroup.ZeroGravity != null)
                {
                    activeGroup.ZeroGravity.SetGrabbed(false);
                }
                else if (body != null)
                {
                    body.isKinematic = false;
                    body.ResetInertiaTensor();
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                    body.WakeUp();
                }
            }
            else if (activeFallbackBody != null)
            {
                activeFallbackBody.isKinematic = false;
                activeFallbackBody.linearVelocity = Vector3.zero;
                activeFallbackBody.angularVelocity = Vector3.zero;
                activeFallbackBody.WakeUp();
            }

            activeGroup = null;
            activeFallbackBody = null;
        }

        public override void ResetPuzzle()
        {
            currentStep = 0;
            hoveredIndex = -1;
            RefreshVisuals();
        }

        public override void ApplyLayer(RealityType reality)
        {
            currentReality = reality;
            hoveredIndex = -1;
            RefreshVisuals();
        }

        public override void RefreshCipherHints()
        {
            RefreshVisuals();
        }

        public override void SetDebugExplainVisible(bool visible)
        {
            debugExplainVisible = visible;
            RefreshVisuals();
        }

        public override string GetDebugExplanation()
        {
            if (miniGameConfig == null || cipherDatabase == null)
                return string.Empty;

            IReadOnlyList<int> seq = miniGameConfig.Puzzle1SequenceCellIndices;
            var sb = new StringBuilder(160);
            sb.Append("Hint (order 1→6): ");
            for (int i = 0; i < seq.Count; i++)
            {
                int idx = seq[i];
                int row = idx / 5 + 1;
                int col = idx % 5 + 1;
                CipherEntry entry = cipherDatabase.GetById($"num_{i + 1}");
                string glyph = entry != null ? entry.ActiveCipherText : (i + 1).ToString();
                if (i > 0) sb.Append("  |  ");
                sb.Append($"{i + 1}({glyph}): r{row},c{col}");
            }

            return sb.ToString();
        }

        private void Update()
        {
            if (!isActive || mainCamera == null)
                return;

            if (errorFlashTimer > 0f)
            {
                errorFlashTimer -= Time.deltaTime;
                if (errorFlashTimer <= 0f)
                {
                    errorCellIndex = -1;
                    RefreshVisuals();
                }
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                if (hoveredIndex != -1)
                {
                    hoveredIndex = -1;
                    RefreshVisuals();
                }
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;

            int newHover = -1;
            RaycastClosestInMap(mainCamera, mouse.position.ReadValue(), 10f, raycastHits, colliderToIndex, out newHover);

            if (newHover != hoveredIndex)
            {
                hoveredIndex = newHover;
                RefreshVisuals();
            }

            if (mouse.leftButton.wasPressedThisFrame && hoveredIndex >= 0 && currentReality == RealityType.A)
            {
                HandleCellClick(hoveredIndex);
            }
        }

        private void HandleCellClick(int cellIndex)
        {
            if (miniGameConfig == null)
                return;

            IReadOnlyList<int> sequence = miniGameConfig.Puzzle1SequenceCellIndices;
            if (currentStep < 0 || currentStep >= sequence.Count)
                return;

            if (cellIndex == sequence[currentStep])
            {
                currentStep++;
                errorCellIndex = -1;
                errorFlashTimer = 0f;
                RefreshVisuals();

                if (currentStep >= sequence.Count)
                    NotifySolved();
            }
            else
            {
                errorCellIndex = cellIndex;
                errorFlashTimer = 0.45f;
                currentStep = 0;
                RefreshVisuals();
            }
        }

        private void RefreshVisuals()
        {
            if (miniGameConfig == null || cipherDatabase == null || buttonTransforms == null)
                return;

            IReadOnlyList<int> sequence = miniGameConfig.Puzzle1SequenceCellIndices;
            bool isRussian = currentReality == RealityType.A;

            if (instructionText != null)
            {
                instructionText.text = isRussian
                    ? $"Layer [RU] — INTERACTIVE: press 3D keys on the cube 1 → 6 (progress: {currentStep} / {sequence.Count})"
                    : "Layer [CN] — HINT: locate ciphers 1–6 on the cube keys, then switch to [RU]";
            }

            for (int i = 0; i < buttonTransforms.Length; i++)
            {
                int seqStep = FindSequenceStep(sequence, i);
                bool confirmed = isRussian && seqStep >= 0 && seqStep < currentStep;
                bool isError = isRussian && i == errorCellIndex;
                bool isHovered = isRussian && !confirmed && i == hoveredIndex;

                float targetZ = confirmed ? pressedZ : (isHovered ? hoverZ : restZ);
                Vector3 lp = buttonTransforms[i].localPosition;
                lp.z = targetZ;
                buttonTransforms[i].localPosition = lp;

                Material targetMat;
                if (isRussian)
                {
                    if (isError) targetMat = matError;
                    else if (confirmed) targetMat = matConfirmed;
                    else if (isHovered) targetMat = matHover;
                    else targetMat = matIdle;
                }
                else
                {
                    targetMat = seqStep >= 0 ? matHintActive : matHintInactive;
                }

                if (buttonRenderers[i] != null && targetMat != null)
                    buttonRenderers[i].sharedMaterial = targetMat;

                TextMeshPro lbl = buttonLabels[i];
                if (lbl == null)
                    continue;

                lbl.enableAutoSizing = true;
                lbl.fontSizeMin = 1.2f;
                lbl.fontSizeMax = 6.8f;
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                lbl.fontStyle = FontStyles.Bold;

                if (isRussian)
                {
                    if (confirmed)
                    {
                        lbl.text = (seqStep + 1).ToString();
                        lbl.color = Color.white;
                    }
                    else if (debugExplainVisible && seqStep >= 0)
                    {
                        lbl.text = $"({seqStep + 1})";
                        lbl.color = new Color(1f, 0.90f, 0.45f, 1f);
                    }
                    else
                    {
                        lbl.text = string.Empty;
                    }
                }
                else
                {
                    if (seqStep >= 0)
                    {
                        string cipherId = $"num_{seqStep + 1}";
                        CipherEntry entry = cipherDatabase.GetById(cipherId);
                        string rawText = entry != null ? entry.ActiveCipherText : (seqStep + 1).ToString();
                        lbl.text = FormatSingleCipherWithQuestionMark(rawText, IsCipherDecoded(cipherId));
                        lbl.color = new Color(1f, 0.92f, 0.65f, 1f);
                    }
                    else
                    {
                        lbl.text = string.Empty;
                    }
                }
            }
        }

        private static int FindSequenceStep(IReadOnlyList<int> sequence, int cellIndex)
        {
            for (int i = 0; i < sequence.Count; i++)
            {
                if (sequence[i] == cellIndex)
                    return i;
            }

            return -1;
        }
    }
}
