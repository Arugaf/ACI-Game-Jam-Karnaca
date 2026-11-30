using System.Collections.Generic;
using UnityEngine;

namespace Proto
{
    /// <summary>
    /// Highlights compatible AssemblySocket markers in two stages while an object is held:
    /// Stage 1 for compatible free sockets on other groups, Stage 2 when approaching snap distance.
    /// </summary>
    public sealed class ProtoSocketHighlighter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private AssemblyInteractionController interactionController;
        [SerializeField] private AssemblySystem assemblySystem;

        [Header("Stage 1: Compatible Free Sockets")]
        [SerializeField] private Color stage1Color = new Color(0.2f, 0.85f, 1f, 1f);
        [SerializeField] private float stage1PulseSpeed = 3.2f;
        [SerializeField] private float stage1MinEmission = 0.6f;
        [SerializeField] private float stage1MaxEmission = 1.8f;
        [SerializeField] private float stage1ScaleAmplitude = 0.14f;

        [Header("Stage 2: Proximity to Snap")]
        [SerializeField] private Color stage2Color = new Color(0.25f, 1f, 0.55f, 1f);
        [SerializeField] private float stage2PulseSpeed = 7.5f;
        [SerializeField] private float stage2MinEmission = 2.0f;
        [SerializeField] private float stage2MaxEmission = 4.2f;
        [SerializeField] private float stage2ScaleAmplitude = 0.28f;
        [SerializeField] private float proximityMultiplier = 1.35f;

        private struct SocketEntry
        {
            public AssemblySocket socket;
            public Renderer rend;
            public Transform markerTransform;
            public Vector3 baseScale;
            public MaterialPropertyBlock propBlock;
            public AssemblyPart ownerPart;
            public int state; // 0 = hidden, 1 = stage1, 2 = stage2
        }

        private SocketEntry[] entries;
        private int baseColorId;
        private int emissionColorId;

        private AssemblyPart selectedPart;
        private AssemblyGroup heldGroup;
        private bool subscribed;

        public void Configure(AssemblyInteractionController controller, AssemblySystem system)
        {
            if (Application.isPlaying && isActiveAndEnabled)
            {
                UnsubscribeEvents();
            }

            interactionController = controller;
            assemblySystem = system;

            if (Application.isPlaying && isActiveAndEnabled)
            {
                SubscribeEvents();
            }
        }

        private void Awake()
        {
            baseColorId = Shader.PropertyToID("_BaseColor");
            emissionColorId = Shader.PropertyToID("_EmissionColor");

            if (interactionController == null)
            {
                interactionController = FindAnyObjectByType<AssemblyInteractionController>();
            }

            if (assemblySystem == null)
            {
                assemblySystem = FindAnyObjectByType<AssemblySystem>();
            }

            CacheSockets();
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            HideAllMarkers();
        }

        private void Update()
        {
            if (entries == null || entries.Length == 0)
            {
                return;
            }

            if (interactionController == null ||
                assemblySystem == null ||
                !interactionController.IsHoldingObject ||
                selectedPart == null ||
                heldGroup == null)
            {
                HideAllMarkers();
                return;
            }

            int count = entries.Length;
            for (int i = 0; i < count; i++)
            {
                entries[i].state = 0;
            }

            for (int i = 0; i < count; i++)
            {
                AssemblySocket socketA = entries[i].socket;
                AssemblyPart partA = entries[i].ownerPart;
                if (socketA == null || partA == null || socketA.IsOccupied)
                {
                    continue;
                }

                if (assemblySystem.GetGroup(partA) != heldGroup)
                {
                    continue;
                }

                for (int j = 0; j < count; j++)
                {
                    if (i == j)
                    {
                        continue;
                    }

                    AssemblySocket socketB = entries[j].socket;
                    AssemblyPart partB = entries[j].ownerPart;
                    if (socketB == null || partB == null || partB == partA || socketB.IsOccupied)
                    {
                        continue;
                    }

                    if (assemblySystem.GetGroup(partB) == heldGroup)
                    {
                        continue;
                    }

                    if (!socketA.IsCompatibleWith(socketB))
                    {
                        continue;
                    }

                    float dist = Vector3.Distance(socketA.Position, socketB.Position);
                    float threshold = Mathf.Min(socketA.SnapDistance, socketB.SnapDistance) * proximityMultiplier;
                    int targetState = dist <= threshold ? 2 : 1;

                    entries[i].state = Mathf.Max(entries[i].state, targetState);
                    entries[j].state = Mathf.Max(entries[j].state, targetState);
                }
            }

            float time = Time.unscaledTime;

            float pulse1 = 0.5f + 0.5f * Mathf.Sin(time * stage1PulseSpeed);
            float emission1 = Mathf.Lerp(stage1MinEmission, stage1MaxEmission, pulse1);
            float scale1 = 1f + stage1ScaleAmplitude * pulse1;
            Color emissionColor1 = stage1Color * emission1;

            float pulse2 = 0.5f + 0.5f * Mathf.Sin(time * stage2PulseSpeed);
            float emission2 = Mathf.Lerp(stage2MinEmission, stage2MaxEmission, pulse2);
            float scale2 = 1f + stage2ScaleAmplitude * pulse2;
            Color emissionColor2 = stage2Color * emission2;

            for (int i = 0; i < count; i++)
            {
                Renderer rend = entries[i].rend;
                if (rend == null)
                {
                    continue;
                }

                int state = entries[i].state;
                if (state == 0)
                {
                    if (rend.enabled)
                    {
                        rend.enabled = false;
                    }
                    continue;
                }

                if (!rend.enabled)
                {
                    rend.enabled = true;
                }

                bool isStage2 = state == 2;
                Color baseColor = isStage2 ? stage2Color : stage1Color;
                Color emissionColor = isStage2 ? emissionColor2 : emissionColor1;
                float scaleFactor = isStage2 ? scale2 : scale1;

                entries[i].markerTransform.localScale = entries[i].baseScale * scaleFactor;

                MaterialPropertyBlock propBlock = entries[i].propBlock;
                propBlock.SetColor(baseColorId, baseColor);
                propBlock.SetColor(emissionColorId, emissionColor);
                rend.SetPropertyBlock(propBlock);
            }
        }

        private void CacheSockets()
        {
            AssemblySocket[] sockets = FindObjectsByType<AssemblySocket>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            List<SocketEntry> list = new List<SocketEntry>(sockets.Length);

            for (int i = 0; i < sockets.Length; i++)
            {
                AssemblySocket socket = sockets[i];
                if (socket == null)
                {
                    continue;
                }

                Transform markerTransform = socket.transform.Find("Marker");
                if (markerTransform == null)
                {
                    continue;
                }

                MeshRenderer rend = markerTransform.GetComponent<MeshRenderer>();
                if (rend == null)
                {
                    continue;
                }

                AssemblyPart ownerPart = socket.GetComponentInParent<AssemblyPart>(true);
                if (ownerPart == null)
                {
                    continue;
                }

                rend.enabled = false;

                list.Add(new SocketEntry
                {
                    socket = socket,
                    rend = rend,
                    markerTransform = markerTransform,
                    baseScale = markerTransform.localScale,
                    propBlock = new MaterialPropertyBlock(),
                    ownerPart = ownerPart,
                    state = 0
                });
            }

            entries = list.ToArray();
        }

        private void SubscribeEvents()
        {
            if (subscribed)
            {
                return;
            }

            if (interactionController != null)
            {
                interactionController.PartSelected += HandlePartSelected;
            }

            if (assemblySystem != null)
            {
                assemblySystem.ConnectionCreated += HandleConnectionChanged;
                assemblySystem.ConnectionBroken += HandleConnectionChanged;
            }

            subscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!subscribed)
            {
                return;
            }

            if (interactionController != null)
            {
                interactionController.PartSelected -= HandlePartSelected;
            }

            if (assemblySystem != null)
            {
                assemblySystem.ConnectionCreated -= HandleConnectionChanged;
                assemblySystem.ConnectionBroken -= HandleConnectionChanged;
            }

            subscribed = false;
        }

        private void HandlePartSelected(AssemblyPart part)
        {
            selectedPart = part;
            heldGroup = (assemblySystem != null && part != null)
                ? assemblySystem.GetGroup(part)
                : null;
        }

        private void HandleConnectionChanged(AssemblyConnection connection)
        {
            heldGroup = (assemblySystem != null && selectedPart != null)
                ? assemblySystem.GetGroup(selectedPart)
                : null;
        }

        private void HideAllMarkers()
        {
            if (entries == null)
            {
                return;
            }

            for (int i = 0; i < entries.Length; i++)
            {
                entries[i].state = 0;
                if (entries[i].rend != null && entries[i].rend.enabled)
                {
                    entries[i].rend.enabled = false;
                }
            }
        }
    }
}
