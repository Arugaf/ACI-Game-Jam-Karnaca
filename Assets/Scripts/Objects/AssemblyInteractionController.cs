using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Dedicated assembly interaction controller.
/// Use this instead of the old ObjectInteractionController while testing
/// the new assembly system. Controls: LMB drag, RMB rotate, Alt+LMB assemble,
/// Ctrl+LMB pull apart. Assembly attempts exist only while Alt is held.
/// </summary>
public sealed class AssemblyInteractionController : MonoBehaviour {
    [SerializeField] private Camera playerCamera;
    [SerializeField] private AssemblySystem assemblySystem;
    [SerializeField] private CursorController cursorController;

    [Header("Drag")] [SerializeField, Min(0.01f)]
    private float minDistance = 1.5f;

    [SerializeField, Min(0.01f)] private float maxDistance = 8f;
    [SerializeField, Min(0.001f)] private float scrollSensitivity = 0.5f;
    [SerializeField] private float rotationSensitivity = 0.2f;

    [Header("Release Inertia")] [SerializeField]
    private bool enableReleaseInertia = true;

    [SerializeField, Min(0f)] private float linearInertiaMultiplier = 0.85f;
    [SerializeField, Min(0f)] private float angularInertiaMultiplier = 0.65f;
    [SerializeField, Min(0f)] private float maxReleaseLinearSpeed = 5.5f;
    [SerializeField, Min(0f)] private float maxReleaseAngularSpeed = 3.5f;

    [Header("Separation")] [SerializeField, Min(0.01f)]
    private float separationThreshold = 0.4f;

    [SerializeField, Min(0f)] private float separationImpulse = 3f;

    [SerializeField, Min(0f)] private float disconnectionDelay = 0.15f;

    [Header("Pull Vibration")] [SerializeField, Min(0f)]
    private float maxPullVibrationPosition = 0.015f;

    [SerializeField, Min(0f)] private float maxPullVibrationAngle = 2f;
    [SerializeField, Min(0f)] private float pullVibrationFrequency = 24f;

    [Header("Assembly Audio")] [SerializeField]
    private EventAudioPlayer connectionSuccessAudio;

    [SerializeField] private EventAudioPlayer connectionFailureAudio;

    [SerializeField] private EventAudioPlayer disconnectionSuccessAudio;

    [SerializeField] private EventAudioPlayer disconnectionAttemptLoopAudio;

    private AssemblyGroup selectedGroup;
    private AssemblyPart selectedPart;
    private AssemblyConnection selectedConnection;
    private bool dragging;
    private bool rotating;
    private bool pulling;
    private bool disconnectionPending;
    private float disconnectionDelayRemaining;
    private AssemblyConnection pendingDisconnection;
    private Vector3 pendingDisconnectionDirection;
    private Vector3 pendingDisconnectionPoint;
    private Vector3 pullVibrationBaseLocalPosition;
    private Quaternion pullVibrationBaseLocalRotation;
    private Vector3 pullVibrationPositionAxis;
    private Vector3 pullVibrationRotationAxis;
    private float pullVibrationPhase;
    private bool pullVibrationActive;
    private float dragDistance;
    private Vector2 screenOffset;
    private Vector2 pullStartPointer;
    private Vector3 pullStartWorld;
    private float pullPlaneDepth;
    private Vector3 requestedPosition;
    private Quaternion requestedRotation;
    private Vector3 rotationPivotWorld;
    private Vector3 rotationRootOffsetFromPivotInLocal;
    private bool hasRequestedPose;
    private Vector3 trackedLinearVelocity;
    private Vector3 trackedAngularVelocity;
    private Vector3 lastTrackedPosition;
    private Quaternion lastTrackedRotation;
    private bool hasLastTrackedPose;
    private bool didSnapThisHold;
    private AssemblyGroup hoveredGroup;
    private AssemblyPart hoveredPart;

    [Header("Double click")] [SerializeField, Min(0.05f)]
    private float doubleClickInterval = 0.3f;

    [SerializeField, Min(0.05f)] private float centerMoveDuration = 0.4f;
    [SerializeField, Min(0f)] private float clickMovementThreshold = 10f;
    [SerializeField, Min(0.01f)] private float doubleClickRelocationDepth = 1.5f;
    [SerializeField] private bool useImpulseRelocation = false;
    [SerializeField, Min(0f)] private float doubleClickPushSpeed = 3.2f;
    [SerializeField, Min(0f)] private float doubleClickPushAngularSpeed = 1.1f;

    [Header("Automatic obstruction relocation")] [SerializeField, Min(0.01f)]
    private float obstructionDetectionRadius = 1.5f;

    [SerializeField, Min(0.01f)] private float displacedObjectDistance = 3f;
    [SerializeField, Min(0f)] private float placementPadding = 0.15f;
    [SerializeField, Range(0f, 0.45f)] private float viewportMargin = 0.08f;
    [SerializeField, Min(1)] private int placementColumns = 5;
    [SerializeField, Min(1)] private int placementRows = 3;

    private AssemblyGroup lastClickedGroup;
    private AssemblyGroup lastCenteredGroup;
    private float lastClickTime = -1f;
    private Vector2 lastClickPointer;
    private AssemblyGroup currentClickGroup;
    private Vector2 currentClickStartPointer;
    private bool currentClickMoved;
    private bool centering;
    private bool centeringIsRelocation;
    private float centeringStartTime;
    private Vector3 centeringStartPosition;
    private Quaternion centeringStartRotation;
    private Vector3 centeringTargetPosition;

    private readonly List<DisplacementPlan> activeDisplacements =
        new List<DisplacementPlan>();

    public event Action<AssemblyPart> PartSelected;
    public event Action<AssemblyPart> PartCentered;
    public event Action<AssemblyGroup> GroupRelocated;

    public AssemblySystem AssemblySystem => assemblySystem;

    public bool IsHoldingObject =>
        isActiveAndEnabled &&
        selectedGroup != null &&
        (dragging || rotating || pulling || centering || didSnapThisHold || disconnectionPending);

    private struct DisplacementPlan {
        public AssemblyGroup Group;
        public Vector3 StartPosition;
        public Vector3 TargetPosition;
        public Quaternion Rotation;
    }

    private void Awake() {
        if (playerCamera == null) playerCamera = Camera.main;
        if (assemblySystem == null) assemblySystem = FindAnyObjectByType<AssemblySystem>();
        if (cursorController == null) cursorController = FindAnyObjectByType<CursorController>();
    }

    private void Update() {
        if (disconnectionPending) {
            disconnectionDelayRemaining -= Time.deltaTime;
            if (disconnectionDelayRemaining <= 0f)
                CompletePendingDisconnection();

            if (disconnectionPending) {
                Mouse pendingMouse = Mouse.current;
                if (pendingMouse != null)
                    UpdateCursorInteractionState(pendingMouse);
                return;
            }
        }

        Mouse mouse = Mouse.current;
        Keyboard keyboard = Keyboard.current;
        if (mouse == null || keyboard == null || playerCamera == null || assemblySystem == null)
            return;

        if (centering) {
            UpdateCursorInteractionState(mouse);
            return;
        }

        bool alt = keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed;
        bool ctrl = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;

        if (mouse.leftButton.wasPressedThisFrame) {
            if (ctrl) {
                InvalidateLastClick();
                BeginPull(mouse);
            }
            else if (!TryHandleDoubleClick(mouse, alt)) {
                BeginDrag(mouse, alt);
            }
        }

        if (mouse.leftButton.isPressed && dragging && !currentClickMoved &&
            Vector2.Distance(Pointer(mouse), currentClickStartPointer) > clickMovementThreshold) {
            currentClickMoved = true;
            InvalidateLastClick();
        }

        // A successful snap ends the old drag operation: its pointer offset
        // and depth belong to the inserted part, not to the newly merged root.
        // Keep the merged group grabbed, though, so Ctrl+LMB can still detach
        // a connection without releasing the mouse button.
        if (mouse.leftButton.isPressed && didSnapThisHold &&
            ctrl && !pulling && selectedGroup != null) {
            BeginPull(mouse);
        }

        if (mouse.leftButton.isPressed && dragging) {
            if (ctrl) {
                dragging = false;
                BeginPull(mouse);
            }
            else {
                UpdateDrag(mouse);
                if (alt && !didSnapThisHold) {
                    TrySnapSelectedGroup();
                    if (didSnapThisHold)
                        dragging = false;
                }
            }
        }

        if (mouse.leftButton.isPressed && pulling)
            UpdatePull(mouse);

        if (mouse.leftButton.wasReleasedThisFrame) {
            bool wasSimpleClick =
                dragging && !currentClickMoved && currentClickGroup != null &&
                !didSnapThisHold && !pulling;
            bool applyLinearInertia =
                dragging && currentClickMoved && !didSnapThisHold && !pulling;

            if (wasSimpleClick) {
                lastClickedGroup = currentClickGroup;
                lastClickTime = Time.unscaledTime;
                lastClickPointer = Pointer(mouse);
            }
            else {
                InvalidateLastClick();
            }

            currentClickGroup = null;
            dragging = false;
            pulling = false;
            didSnapThisHold = false;
            StopDisconnectionAttemptAudio();
            StopPullVibration();
            ReleaseSelected(applyLinearInertia);
        }

        if (mouse.rightButton.wasPressedThisFrame) {
            InvalidateLastClick();
            BeginRotate(mouse);
        }

        if (mouse.rightButton.isPressed && rotating)
            UpdateRotate(mouse);

        if (mouse.rightButton.wasReleasedThisFrame) {
            bool applyAngularInertia = rotating;
            rotating = false;
            ReleaseSelected(applyAngularInertia);
        }

        UpdateHoverHighlight(mouse, alt, ctrl);
        UpdateCursorInteractionState(mouse);
    }

    private void FixedUpdate() {
        if (centering) {
            if (selectedGroup == null || selectedGroup.Body == null) {
                FinishCentering(false);
                return;
            }

            float elapsed = Time.unscaledTime - centeringStartTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, centerMoveDuration));
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            Rigidbody body = selectedGroup.Body;
            body.MovePosition(Vector3.Lerp(
                centeringStartPosition, centeringTargetPosition, smoothT));
            body.MoveRotation(centeringStartRotation);

            for (int i = 0; i < activeDisplacements.Count; i++) {
                DisplacementPlan plan = activeDisplacements[i];
                if (plan.Group == null || plan.Group.Body == null)
                    continue;

                Rigidbody displacedBody = plan.Group.Body;
                displacedBody.MovePosition(Vector3.Lerp(
                    plan.StartPosition, plan.TargetPosition, smoothT));
                displacedBody.MoveRotation(plan.Rotation);
            }

            if (t >= 1f) {
                body.position = centeringTargetPosition;
                body.rotation = centeringStartRotation;

                for (int i = 0; i < activeDisplacements.Count; i++) {
                    DisplacementPlan plan = activeDisplacements[i];
                    if (plan.Group == null || plan.Group.Body == null)
                        continue;
                    plan.Group.Body.position = plan.TargetPosition;
                    plan.Group.Body.rotation = plan.Rotation;
                }

                FinishCentering(true);
            }

            return;
        }

        if (!hasRequestedPose || selectedGroup == null || selectedGroup.Body == null)
            return;

        Rigidbody requestedBody = selectedGroup.Body;
        if (!requestedBody.isKinematic) return;

        float dt = Time.fixedDeltaTime;
        if (hasLastTrackedPose && dt > 0.0001f) {
            if (dragging) {
                Vector3 instantLinear = (requestedPosition - lastTrackedPosition) / dt;
                trackedLinearVelocity = Vector3.Lerp(trackedLinearVelocity, instantLinear, 0.45f);
            }

            if (rotating) {
                Quaternion deltaRot = requestedRotation * Quaternion.Inverse(lastTrackedRotation);
                deltaRot.ToAngleAxis(out float angleDeg, out Vector3 axis);
                if (angleDeg > 180f) angleDeg -= 360f;
                Vector3 instantAngular = (axis.sqrMagnitude > 0.0001f && Mathf.Abs(angleDeg) > 0.001f)
                    ? axis.normalized * (angleDeg * Mathf.Deg2Rad / dt)
                    : Vector3.zero;
                trackedAngularVelocity = Vector3.Lerp(trackedAngularVelocity, instantAngular, 0.45f);
            }
        }

        lastTrackedPosition = requestedPosition;
        lastTrackedRotation = requestedRotation;
        hasLastTrackedPose = true;

        requestedBody.MovePosition(requestedPosition);
        requestedBody.MoveRotation(requestedRotation);
    }

    private static string DescribeGroup(AssemblyGroup group) {
        if (group == null) return "<null>";

        Rigidbody body = group.Body;
        AssemblyPart rootPart = group.RootPart;
        return
            $"Group='{group.name}' InstanceID={group.GetEntityId()} " +
            $"RootPart='{(rootPart != null ? rootPart.name : "<none>")}' " +
            $"TransformRoot='{group.transform.root.name}' " +
            $"Position={group.transform.position} Rotation={group.transform.rotation.eulerAngles} " +
            $"Body='{(body != null ? body.name : "<null>")}' " +
            $"BodyPosition={(body != null ? body.position.ToString() : "<null>")} " +
            $"Kinematic={(body != null && body.isKinematic)} " +
            $"Mass={(body != null ? body.mass.ToString("F3") : "<null>")}";
    }

    private void BeginDrag(Mouse mouse, bool alt) {
        if (IsPointerOverUI()) return;
        if (!TryGetHit(mouse, out RaycastHit hit)) return;
        AssemblyGroup group = assemblySystem.GetGroupFromCollider(hit.collider);
        if (group == null || group.Body == null) return;

        AssemblyPart hitPart = hit.collider.GetComponentInParent<AssemblyPart>();
        Debug.Log(
            $"[ASSEMBLY DIAG][BEGIN DRAG] HitCollider='{hit.collider.name}' " +
            $"HitPart='{(hitPart != null ? hitPart.name : "<none>")}' " +
            $"AltAtStart={alt} | Selected: {DescribeGroup(group)}",
            group);

        selectedGroup = group;
        selectedPart = hitPart;
        selectedConnection = null;
        if (selectedPart != null)
            PartSelected?.Invoke(selectedPart);
        GrabSelected();

        Vector2 pointer = Pointer(mouse);
        Vector3 screen = playerCamera.WorldToScreenPoint(group.transform.position);
        screenOffset = (Vector2)screen - pointer;

        // Store depth along the camera's forward axis, not distance along
        // the initial screen ray. A ray's angle changes across the viewport;
        // preserving ray length would pull the object toward the camera near
        // the screen edges.
        dragDistance = Mathf.Max(
            0.01f,
            Vector3.Dot(
                group.transform.position - playerCamera.transform.position,
                playerCamera.transform.forward));

        currentClickGroup = group;
        currentClickStartPointer = pointer;
        currentClickMoved = false;

        requestedPosition = group.transform.position;
        requestedRotation = group.transform.rotation;
        ResetInertiaTracker(group.transform);
        hasRequestedPose = true;
        dragging = true;
        didSnapThisHold = false;
    }

    private bool TryHandleDoubleClick(Mouse mouse, bool alt) {
        if (IsPointerOverUI()) {
            InvalidateLastClick();
            return false;
        }

        if (!TryGetHit(mouse, out RaycastHit hit)) {
            InvalidateLastClick();
            return false;
        }

        AssemblyGroup clickedGroup = assemblySystem.GetGroupFromCollider(hit.collider);
        if (clickedGroup == null) {
            InvalidateLastClick();
            return false;
        }

        AssemblyPart clickedPart = hit.collider.GetComponentInParent<AssemblyPart>();

        Vector2 pointer = Pointer(mouse);
        bool isDoubleClick =
            lastClickedGroup == clickedGroup &&
            Time.unscaledTime >= lastClickTime &&
            Time.unscaledTime - lastClickTime <= doubleClickInterval &&
            Vector2.Distance(pointer, lastClickPointer) <= clickMovementThreshold;

        if (isDoubleClick) {
            InvalidateLastClick();
            float forwardDepth = Vector3.Dot(
                clickedGroup.transform.position - playerCamera.transform.position,
                playerCamera.transform.forward);
            Vector3 viewportPos = playerCamera.WorldToViewportPoint(clickedGroup.transform.position);
            bool isNearCenter =
                viewportPos.z > 0f &&
                Vector2.Distance(
                    new Vector2(viewportPos.x, viewportPos.y),
                    new Vector2(0.5f, 0.5f)) <= 0.22f;

            if (forwardDepth <= doubleClickRelocationDepth && isNearCenter)
                BeginDoubleClickRelocation(clickedGroup);
            else
                BeginCentering(clickedGroup, clickedPart);
            return true;
        }

        InvalidateLastClick();
        return false;
    }

    private void BeginDoubleClickRelocation(AssemblyGroup group) {
        if (group == null || group.Body == null || playerCamera == null)
            return;

        if (useImpulseRelocation) {
            dragging = false;
            rotating = false;
            pulling = false;
            didSnapThisHold = false;
            hasRequestedPose = false;
            if (lastCenteredGroup == group)
                lastCenteredGroup = null;
            PushGroupAway(group);
            GroupRelocated?.Invoke(group);
            return;
        }

        float radius = GetGroupRadius(group);
        List<Bounds> reservedBounds = new List<Bounds>();
        if (!TryFindRelocationPosition(group, radius, reservedBounds,
                out Vector3 relocationTarget)) {
            Debug.LogWarning(
                "[ASSEMBLY RELOCATION] Не удалось найти свободное место сбоку от камеры.",
                group);
            return;
        }

        dragging = false;
        rotating = false;
        pulling = false;
        didSnapThisHold = false;
        selectedGroup = group;
        selectedPart = group.RootPart;
        selectedConnection = null;
        GrabSelected();

        centeringStartPosition = group.transform.position;
        centeringStartRotation = group.transform.rotation;
        centeringTargetPosition = relocationTarget;
        activeDisplacements.Clear();
        centeringStartTime = Time.unscaledTime;
        centeringIsRelocation = true;
        centering = true;
        hasRequestedPose = false;
        GroupRelocated?.Invoke(group);
    }

    private bool TryFindRelocationPosition(
        AssemblyGroup movingGroup,
        float objectRadius,
        List<Bounds> reservedBounds,
        out Vector3 freePosition) {
        freePosition = Vector3.zero;
        int columns = Mathf.Max(1, placementColumns);
        int rows = Mathf.Max(1, placementRows);
        float forwardDepth = Mathf.Max(
            displacedObjectDistance,
            minDistance + objectRadius * 2f);

        // Prefer perimeter cells so the object moves sideways, away from
        // the central work area, while also being placed farther from camera.
        for (int ring = 0; ring < 2; ring++) {
            for (int y = 0; y < rows; y++) {
                for (int x = 0; x < columns; x++) {
                    bool isPerimeter = x == 0 || x == columns - 1 ||
                                       y == 0 || y == rows - 1;
                    if (!isPerimeter)
                        continue;

                    float nx = columns == 1 ? 0.5f : (float)x / (columns - 1);
                    float ny = rows == 1 ? 0.5f : (float)y / (rows - 1);
                    float sx = Mathf.Lerp(Screen.width * viewportMargin,
                        Screen.width * (1f - viewportMargin), nx);
                    float sy = Mathf.Lerp(Screen.height * viewportMargin,
                        Screen.height * (1f - viewportMargin), ny);
                    Ray ray = playerCamera.ScreenPointToRay(new Vector2(sx, sy));
                    float rayForwardDot = Vector3.Dot(
                        ray.direction, playerCamera.transform.forward);
                    if (rayForwardDot <= 0.001f)
                        continue;

                    float depth = forwardDepth + ring * objectRadius;
                    float originForward = Vector3.Dot(
                        ray.origin - playerCamera.transform.position,
                        playerCamera.transform.forward);
                    Vector3 candidate = ray.origin + ray.direction *
                        ((depth - originForward) / rayForwardDot);

                    if (!IsPositionFree(movingGroup, candidate, objectRadius,
                            new List<AssemblyGroup>(), reservedBounds))
                        continue;

                    freePosition = candidate;
                    return true;
                }
            }
        }

        return false;
    }

    private void BeginCentering(AssemblyGroup group, AssemblyPart clickedPart = null) {
        if (group == null || group.Body == null || playerCamera == null)
            return;

        dragging = false;
        rotating = false;
        pulling = false;
        didSnapThisHold = false;

        selectedGroup = group;
        selectedPart = clickedPart != null ? clickedPart : group.RootPart;
        selectedConnection = null;
        GrabSelected();

        centeringStartPosition = group.transform.position;
        centeringStartRotation = group.transform.rotation;
        centeringTargetPosition =
            playerCamera.transform.position +
            playerCamera.transform.forward * minDistance;

        if (useImpulseRelocation) {
            PushObstructionsAway(group, centeringTargetPosition);
            activeDisplacements.Clear();
            centeringStartTime = Time.unscaledTime;
            centeringIsRelocation = false;
            centering = true;
            hasRequestedPose = false;
            return;
        }

        if (!TryPlanDisplacements(group, centeringTargetPosition,
                out List<DisplacementPlan> plans)) {
            Debug.LogWarning(
                "[ASSEMBLY CENTERING] Не удалось найти свободные места для объектов, мешающих центрированию.",
                group);
            ReleaseSelected();
            return;
        }

        activeDisplacements.Clear();
        activeDisplacements.AddRange(plans);
        foreach (DisplacementPlan plan in activeDisplacements)
            SetGroupGrabbed(plan.Group, true);

        centeringStartTime = Time.unscaledTime;
        centeringIsRelocation = false;
        centering = true;
        hasRequestedPose = false;
    }

    private bool TryPlanDisplacements(
        AssemblyGroup centeredGroup,
        Vector3 targetPosition,
        out List<DisplacementPlan> plans) {
        plans = new List<DisplacementPlan>();
        Collider[] overlaps = Physics.OverlapSphere(
            targetPosition, obstructionDetectionRadius);
        List<AssemblyGroup> blockers = new List<AssemblyGroup>();

        foreach (Collider overlap in overlaps) {
            if (overlap == null)
                continue;

            AssemblyGroup blocker = assemblySystem.GetGroupFromCollider(overlap);
            if (blocker == null || blocker == centeredGroup ||
                blocker.Body == null || blockers.Contains(blocker))
                continue;

            blockers.Add(blocker);
        }

        if (blockers.Count == 0)
            return true;

        List<Bounds> reservedBounds = new List<Bounds>();
        foreach (AssemblyGroup blocker in blockers) {
            float radius = GetGroupRadius(blocker);
            if (!TryFindFreePosition(blocker, radius, blockers, reservedBounds,
                    out Vector3 freePosition)) {
                plans.Clear();
                return false;
            }

            reservedBounds.Add(new Bounds(
                freePosition, Vector3.one * (radius + placementPadding) * 2f));
            plans.Add(new DisplacementPlan {
                Group = blocker,
                StartPosition = blocker.transform.position,
                TargetPosition = freePosition,
                Rotation = blocker.transform.rotation
            });
        }

        return true;
    }

    private static float GetGroupRadius(AssemblyGroup group) {
        Collider[] colliders = group.GetComponentsInChildren<Collider>(true);
        if (colliders.Length == 0)
            return 0.5f;

        bool hasBounds = false;
        Bounds bounds = default;
        foreach (Collider collider in colliders) {
            if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy)
                continue;
            if (!hasBounds) {
                bounds = collider.bounds;
                hasBounds = true;
            }
            else {
                bounds.Encapsulate(collider.bounds);
            }
        }

        return hasBounds ? Mathf.Max(0.2f, bounds.extents.magnitude) : 0.5f;
    }

    private bool TryFindFreePosition(
        AssemblyGroup movingGroup,
        float objectRadius,
        List<AssemblyGroup> relocatingGroups,
        List<Bounds> reservedBounds,
        out Vector3 freePosition) {
        freePosition = Vector3.zero;
        int columns = Mathf.Max(1, placementColumns);
        int rows = Mathf.Max(1, placementRows);

        for (int ring = 0; ring < 2; ring++) {
            for (int y = 0; y < rows; y++) {
                for (int x = 0; x < columns; x++) {
                    float nx = columns == 1 ? 0.5f : (float)x / (columns - 1);
                    float ny = rows == 1 ? 0.5f : (float)y / (rows - 1);
                    float sx = Mathf.Lerp(Screen.width * viewportMargin,
                        Screen.width * (1f - viewportMargin), nx);
                    float sy = Mathf.Lerp(Screen.height * viewportMargin,
                        Screen.height * (1f - viewportMargin), ny);
                    Ray ray = playerCamera.ScreenPointToRay(new Vector2(sx, sy));
                    float forwardDepth = Mathf.Max(
                        displacedObjectDistance, minDistance + objectRadius * 2f);

                    // Keep a constant depth measured along the camera's forward
                    // axis. A constant distance along each screen ray would
                    // make positions near the viewport edges progressively
                    // closer to the camera because those rays are oblique.
                    float rayForwardDot = Vector3.Dot(
                        ray.direction, playerCamera.transform.forward);
                    if (rayForwardDot <= 0.001f)
                        continue;

                    Vector3 candidate = ray.origin +
                                        ray.direction * (forwardDepth / rayForwardDot);
                    if (ring == 1)
                        candidate += playerCamera.transform.forward * objectRadius;

                    if (!IsPositionFree(movingGroup, candidate, objectRadius,
                            relocatingGroups, reservedBounds))
                        continue;

                    freePosition = candidate;
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsPositionFree(
        AssemblyGroup movingGroup,
        Vector3 position,
        float radius,
        List<AssemblyGroup> relocatingGroups,
        List<Bounds> reservedBounds) {
        Collider[] overlaps = Physics.OverlapSphere(
            position, radius + placementPadding);
        foreach (Collider overlap in overlaps) {
            if (overlap == null)
                continue;

            AssemblyGroup other = assemblySystem.GetGroupFromCollider(overlap);
            if (other == null || other == movingGroup)
                continue;

            bool isMovingBlocker = relocatingGroups.Contains(other);
            if (!isMovingBlocker)
                return false;
        }

        Bounds candidateBounds = new Bounds(
            position, Vector3.one * (radius + placementPadding) * 2f);
        foreach (Bounds reserved in reservedBounds) {
            if (candidateBounds.Intersects(reserved))
                return false;
        }

        return true;
    }

    private void PushObstructionsAway(AssemblyGroup centeredGroup, Vector3 targetPosition) {
        List<AssemblyGroup> toPush = new List<AssemblyGroup>();

        if (lastCenteredGroup != null &&
            lastCenteredGroup != centeredGroup &&
            lastCenteredGroup.Body != null) {
            float prevDepth = Vector3.Dot(
                lastCenteredGroup.transform.position - playerCamera.transform.position,
                playerCamera.transform.forward);
            if (prevDepth <= doubleClickRelocationDepth + 0.8f)
                toPush.Add(lastCenteredGroup);
        }

        Collider[] overlaps = Physics.OverlapSphere(
            targetPosition, obstructionDetectionRadius);
        foreach (Collider overlap in overlaps) {
            if (overlap == null)
                continue;

            AssemblyGroup blocker = assemblySystem.GetGroupFromCollider(overlap);
            if (blocker == null || blocker == centeredGroup ||
                blocker.Body == null || toPush.Contains(blocker))
                continue;

            toPush.Add(blocker);
        }

        foreach (AssemblyGroup blocker in toPush)
            PushGroupAway(blocker);
    }

    private void PushGroupAway(AssemblyGroup group) {
        if (group == null || group.Body == null || playerCamera == null)
            return;

        if (group.ZeroGravity != null && group.ZeroGravity.IsMotionLocked)
            return;

        Transform camT = playerCamera.transform;
        Vector3 spread =
            camT.right * UnityEngine.Random.Range(-0.55f, 0.55f) +
            camT.up * UnityEngine.Random.Range(-0.35f, 0.35f);
        Vector3 pushDir = (camT.forward + spread).normalized;
        Vector3 pushLinear = pushDir * doubleClickPushSpeed;
        Vector3 pushAngular = UnityEngine.Random.onUnitSphere * doubleClickPushAngularSpeed;

        group.Body.position = group.transform.position;
        group.Body.rotation = group.transform.rotation;

        if (group.ZeroGravity != null && group.ZeroGravity.IsGrabbed) {
            group.ZeroGravity.SetGrabbed(false, pushLinear, pushAngular);
        }
        else {
            group.Body.isKinematic = false;
            group.Body.ResetInertiaTensor();
            group.Body.linearVelocity = pushLinear;
            group.Body.angularVelocity = pushAngular;
            group.Body.WakeUp();
        }
    }

    private void FinishCentering(bool completed = true) {
        AssemblyPart centeredPart = selectedPart;
        AssemblyGroup centeredGroup = selectedGroup;
        bool shouldNotifyCentered = completed && !centeringIsRelocation && centeredPart != null;

        centering = false;
        centeringIsRelocation = false;
        foreach (DisplacementPlan plan in activeDisplacements)
            SetGroupGrabbed(plan.Group, false);
        activeDisplacements.Clear();
        ReleaseSelected(false);

        if (shouldNotifyCentered) {
            lastCenteredGroup = centeredGroup;
            PartCentered?.Invoke(centeredPart);
        }
    }

    private static void SetGroupGrabbed(AssemblyGroup group, bool grabbed) {
        if (group == null || group.Body == null)
            return;

        if (grabbed) {
            if (group.ZeroGravity != null) {
                group.ZeroGravity.SetGrabbed(true);
            }
            else {
                group.Body.linearVelocity = Vector3.zero;
                group.Body.angularVelocity = Vector3.zero;
                group.Body.isKinematic = true;
            }
        }
        else {
            group.Body.position = group.transform.position;
            group.Body.rotation = group.transform.rotation;
            if (group.ZeroGravity != null) {
                group.ZeroGravity.SetGrabbed(false);
            }
            else {
                group.Body.isKinematic = false;
                group.Body.ResetInertiaTensor();
                group.Body.linearVelocity = Vector3.zero;
                group.Body.angularVelocity = Vector3.zero;
                group.Body.WakeUp();
            }
        }
    }

    private void InvalidateLastClick() {
        lastClickedGroup = null;
        lastClickTime = -1f;
    }

    private void UpdateDrag(Mouse mouse) {
        if (selectedGroup == null) return;
        Vector2 scroll = mouse.scroll.ReadValue();
        if (Mathf.Abs(scroll.y) > 0.01f)
            dragDistance = Mathf.Clamp(
                dragDistance - Mathf.Sign(scroll.y) * scrollSensitivity,
                minDistance, maxDistance);

        requestedPosition = GetPointerPositionAtDepth(
            Pointer(mouse) + screenOffset, dragDistance);
    }

    private Vector3 GetPointerPositionAtDepth(Vector2 screenPosition, float forwardDepth) {
        Ray ray = playerCamera.ScreenPointToRay(screenPosition);
        Transform cameraTransform = playerCamera.transform;
        float rayForward = Vector3.Dot(ray.direction, cameraTransform.forward);
        if (rayForward <= 0.001f)
            return selectedGroup != null ? selectedGroup.transform.position : ray.origin;

        // Intersect the pointer ray with a plane parallel to the camera plane
        // at the requested forward depth. Works with perspective and
        // orthographic cameras.
        float originForward = Vector3.Dot(
            ray.origin - cameraTransform.position,
            cameraTransform.forward);
        float rayDistance = (forwardDepth - originForward) / rayForward;
        return ray.origin + ray.direction * rayDistance;
    }

    private void TrySnapSelectedGroup() {
        if (selectedGroup == null || selectedGroup.Body == null)
            return;

        // The group grabbed by Alt+LMB is always the INSERTING group.
        // TryGetSnapCandidate returns its socket first and the stationary
        // receiving socket second.
        AssemblyGroup movingGroup = selectedGroup;

        if (!assemblySystem.TryGetSnapCandidate(
                movingGroup, out AssemblySocket movingSocket, out AssemblySocket targetSocket)) {
            // A failed snap search is an audible attempt only when at least
            // one socket pair from different physical groups is within range.
            // EventAudioPlayer owns the cooldown, not this controller.
            if (assemblySystem.HasNearbySocketPair(movingGroup))
                connectionFailureAudio?.PlayOneShot();

            return;
        }

        AssemblyPart targetPart = targetSocket.GetComponentInParent<AssemblyPart>();
        AssemblyGroup targetGroup = assemblySystem.GetGroup(targetPart);

        if (targetGroup == null || targetGroup == movingGroup ||
            targetGroup.Body == null)
            return;

        Debug.Log(
            $"[ASSEMBLY DIAG][SNAP BEFORE] " +
            $"MovingSocket='{movingSocket.name}' MovingPart='{movingSocket.GetComponentInParent<AssemblyPart>()?.name}' " +
            $"TargetSocket='{targetSocket.name}' TargetPart='{targetPart?.name}' | " +
            $"Moving: {DescribeGroup(movingGroup)} | Target: {DescribeGroup(targetGroup)}",
            movingGroup);

        Vector3 targetPositionBefore = targetGroup.transform.position;
        Quaternion targetRotationBefore = targetGroup.transform.rotation;
        Vector3 movingPositionBefore = movingGroup.transform.position;
        Quaternion movingRotationBefore = movingGroup.transform.rotation;

        // Calculate a rigid transform for the INSERTING group only.
        // The receiving group's Transform and Rigidbody are never moved.
        Quaternion desiredMovingSocketRotation =
            Quaternion.LookRotation(-targetSocket.Forward, targetSocket.Up);

        Quaternion deltaRotation =
            desiredMovingSocketRotation *
            Quaternion.Inverse(movingSocket.transform.rotation);

        Quaternion snappedMovingRootRotation =
            deltaRotation * movingGroup.transform.rotation;

        Vector3 snappedMovingRootPosition =
            targetSocket.Position +
            deltaRotation * (movingGroup.transform.position - movingSocket.Position);

        // Move only the kinematic body currently held by the player.
        Rigidbody movingBody = movingGroup.Body;
        movingBody.position = snappedMovingRootPosition;
        movingBody.rotation = snappedMovingRootRotation;
        movingGroup.transform.SetPositionAndRotation(
            snappedMovingRootPosition, snappedMovingRootRotation);

        Physics.SyncTransforms();

        Debug.Log(
            $"[ASSEMBLY DIAG][SNAP POSE APPLIED] " +
            $"MovingBefore={movingPositionBefore} MovingAfter={movingGroup.transform.position} " +
            $"MovingRotationBefore={movingRotationBefore.eulerAngles} " +
            $"MovingRotationAfter={movingGroup.transform.rotation.eulerAngles} | " +
            $"TargetBefore={targetPositionBefore} TargetAfter={targetGroup.transform.position} " +
            $"TargetRotationBefore={targetRotationBefore.eulerAngles} " +
            $"TargetRotationAfter={targetGroup.transform.rotation.eulerAngles}",
            movingGroup);

        if (!assemblySystem.TryCreateConnection(
                movingSocket, targetSocket, out _)) {
            // The EventAudioPlayer's own cooldown prevents rapid repetition
            // while Alt+LMB remains held.
            connectionFailureAudio?.PlayOneShot();

            Debug.LogWarning(
                "[ASSEMBLY DIAG][SNAP FAILED] TryCreateConnection returned false.",
                movingGroup);

            return;
        }

        connectionSuccessAudio?.PlayOneShot();

        Debug.Log(
            $"[ASSEMBLY DIAG][SNAP AFTER MERGE] " +
            $"SelectedGroupNow: {DescribeGroup(assemblySystem.GetGroup(targetPart))} | " +
            $"TargetPositionBefore={targetPositionBefore} " +
            $"TargetPositionAfter={targetGroup.transform.position}",
            targetGroup);

        // The target group remains the physical root. Re-resolve it after
        // MergeGroups has parented the inserting group beneath it.
        selectedGroup = assemblySystem.GetGroup(targetPart);

        if (selectedGroup != null) {
            selectedGroup.Cache();
            GrabSelected();

            requestedPosition = selectedGroup.transform.position;
            requestedRotation = selectedGroup.transform.rotation;
            hasRequestedPose = true;
        }

        didSnapThisHold = true;
    }

    private void BeginPull(Mouse mouse) {
        if (IsPointerOverUI()) return;
        if (!TryGetHit(mouse, out RaycastHit hit)) return;
        AssemblyPart part = hit.collider.GetComponentInParent<AssemblyPart>();
        if (part == null) return;

        AssemblyGroup group = assemblySystem.GetGroup(part);
        if (group == null || group.Body == null) return;

        selectedGroup = group;
        selectedPart = part;
        selectedConnection = FindConnectionAtPart(part);
        if (selectedConnection == null) return;

        BeginPullVibration();
        disconnectionAttemptLoopAudio?.BeginLoop();

        GrabSelected();
        Vector2 pointer = Pointer(mouse);
        pullStartPointer = pointer;
        pullStartWorld = hit.point;
        pullPlaneDepth = Mathf.Max(0.01f, Vector3.Dot(
            hit.point - playerCamera.transform.position,
            playerCamera.transform.forward));
        dragging = false;
        pulling = true;
    }

    private void UpdatePull(Mouse mouse) {
        if (selectedConnection == null || selectedGroup == null) return;
        Vector2 pointer = Pointer(mouse);
        Vector3 current = playerCamera.ScreenToWorldPoint(
            new Vector3(pointer.x, pointer.y, pullPlaneDepth));
        Vector3 offset = current - pullStartWorld;
        float pullStrength = Mathf.Clamp01(
            offset.magnitude / Mathf.Max(0.0001f, separationThreshold));
        UpdatePullVibration(pullStrength);

        if (offset.magnitude < separationThreshold) return;

        StopPullVibration();
        pendingDisconnection = selectedConnection;
        pendingDisconnectionDirection = offset.normalized;
        pendingDisconnectionPoint = pullStartWorld;
        pulling = false;

        // The sound event is emitted immediately when the separation
        // threshold is reached; the physical graph split follows after a delay.
        StopDisconnectionAttemptAudio();
        disconnectionSuccessAudio?.PlayOneShot();

        disconnectionPending = true;
        disconnectionDelayRemaining = disconnectionDelay;
        if (disconnectionDelayRemaining <= 0f)
            CompletePendingDisconnection();
    }

    private void CompletePendingDisconnection() {
        if (!disconnectionPending)
            return;

        AssemblyConnection edge = pendingDisconnection;
        Vector3 direction = pendingDisconnectionDirection;
        Vector3 point = pendingDisconnectionPoint;

        disconnectionPending = false;
        pendingDisconnection = null;
        StopPullVibration();

        // The selected group was kinematic while held. Return it to dynamic
        // mode before the graph split so the system can calculate point
        // velocities and apply the separation impulses.
        if (selectedGroup != null && selectedGroup.ZeroGravity != null)
            selectedGroup.ZeroGravity.SetGrabbed(false);
        else if (selectedGroup != null && selectedGroup.Body != null)
            selectedGroup.Body.isKinematic = false;

        if (edge != null && assemblySystem != null)
            assemblySystem.TryBreakConnection(
                edge, direction, point, separationImpulse);

        selectedConnection = null;
        ReleaseSelected();
    }

    private void BeginPullVibration() {
        StopPullVibration();

        if (selectedPart == null)
            return;

        Transform partTransform = selectedPart.transform;
        pullVibrationBaseLocalPosition = partTransform.localPosition;
        pullVibrationBaseLocalRotation = partTransform.localRotation;

        pullVibrationPositionAxis = UnityEngine.Random.onUnitSphere;
        pullVibrationRotationAxis = UnityEngine.Random.onUnitSphere;
        pullVibrationPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        pullVibrationActive = true;
    }

    private void UpdatePullVibration(float strength) {
        if (!pullVibrationActive || selectedPart == null)
            return;

        Transform partTransform = selectedPart.transform;
        float intensity = Mathf.Clamp01(strength);
        float phase = Time.unscaledTime * pullVibrationFrequency *
            Mathf.PI * 2f + pullVibrationPhase;

        // Several incommensurate oscillations make the movement feel less
        // mechanical while keeping its amplitude tied to the pull strength.
        float waveA = Mathf.Sin(phase);
        float waveB = Mathf.Sin(phase * 1.37f + 1.1f);
        float waveC = Mathf.Sin(phase * 0.73f + 2.4f);

        Vector3 positionWave = new Vector3(waveA, waveB, waveC);
        Vector3 rotationWave = new Vector3(waveB, waveC, waveA);

        partTransform.localPosition = pullVibrationBaseLocalPosition +
                                      Vector3.Scale(positionWave, pullVibrationPositionAxis) *
                                      (maxPullVibrationPosition * intensity);

        Vector3 rotationOffset = Vector3.Scale(
                                     rotationWave, pullVibrationRotationAxis) *
                                 (maxPullVibrationAngle * intensity);

        partTransform.localRotation = pullVibrationBaseLocalRotation *
                                      Quaternion.Euler(rotationOffset);
    }

    private void StopPullVibration() {
        if (!pullVibrationActive)
            return;

        if (selectedPart != null) {
            Transform partTransform = selectedPart.transform;
            partTransform.localPosition = pullVibrationBaseLocalPosition;
            partTransform.localRotation = pullVibrationBaseLocalRotation;
        }

        pullVibrationActive = false;
    }

    private void StopDisconnectionAttemptAudio() {
        disconnectionAttemptLoopAudio?.EndLoop();
    }

    private AssemblyConnection FindConnectionAtPart(AssemblyPart part) {
        foreach (AssemblyConnection edge in assemblySystem.Connections)
            if (edge != null && edge.Connects(part))
                return edge;
        return null;
    }

    private void BeginRotate(Mouse mouse) {
        if (IsPointerOverUI()) return;
        if (!TryGetHit(mouse, out RaycastHit hit)) return;
        selectedGroup = assemblySystem.GetGroupFromCollider(hit.collider);
        if (selectedGroup == null || selectedGroup.Body == null) return;
        selectedPart = hit.collider.GetComponentInParent<AssemblyPart>();
        if (selectedPart != null)
            PartSelected?.Invoke(selectedPart);
        GrabSelected();
        Vector2 pointer = Pointer(mouse);
        rotationPivotWorld = GetGroupRotationPivot(selectedGroup);
        rotationRootOffsetFromPivotInLocal =
            Quaternion.Inverse(selectedGroup.transform.rotation) *
            (selectedGroup.transform.position - rotationPivotWorld);
        Vector3 pivotScreenPosition =
            playerCamera.WorldToScreenPoint(rotationPivotWorld);
        screenOffset = (Vector2)pivotScreenPosition - pointer;
        dragDistance = Mathf.Clamp(
            Vector3.Dot(
                rotationPivotWorld - playerCamera.transform.position,
                playerCamera.transform.forward),
            minDistance, maxDistance);
        requestedRotation = selectedGroup.transform.rotation;
        requestedPosition = selectedGroup.transform.position;
        ResetInertiaTracker(selectedGroup.transform);
        hasRequestedPose = true;
        rotating = true;
    }

    private void UpdateRotate(Mouse mouse) {
        Vector2 delta = mouse.delta.ReadValue();
        Transform cam = playerCamera.transform;
        Quaternion yaw = Quaternion.AngleAxis(delta.x * rotationSensitivity, cam.up);
        Quaternion pitch = Quaternion.AngleAxis(-delta.y * rotationSensitivity, cam.right);
        Quaternion deltaRot = yaw * pitch;
        requestedRotation = Quaternion.Normalize(deltaRot * requestedRotation);

        // RMB keeps controlling rotation, while the wheel changes the
        // selected group's depth without changing its screen-space anchor.
        Vector2 scroll = mouse.scroll.ReadValue();
        if (Mathf.Abs(scroll.y) > 0.01f) {
            dragDistance = Mathf.Clamp(
                dragDistance - Mathf.Sign(scroll.y) * scrollSensitivity,
                minDistance, maxDistance);
            rotationPivotWorld = GetPointerPositionAtDepth(
                Pointer(mouse) + screenOffset, dragDistance);
        }

        if (!dragging) {
            requestedPosition =
                rotationPivotWorld + requestedRotation * rotationRootOffsetFromPivotInLocal;
        }
        else {
            rotationPivotWorld =
                requestedPosition - requestedRotation * rotationRootOffsetFromPivotInLocal;
        }
    }

    private static Vector3 GetGroupRotationPivot(AssemblyGroup group) {
        if (group == null)
            return Vector3.zero;

        bool hasBounds = false;
        Bounds bounds = default;

        Renderer[] renderers = group.GetComponentsInChildren<Renderer>(false);
        for (int i = 0; i < renderers.Length; i++) {
            Renderer r = renderers[i];
            if (r == null || !r.enabled ||
                r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                continue;

            if (!hasBounds) {
                bounds = r.bounds;
                hasBounds = true;
            }
            else {
                bounds.Encapsulate(r.bounds);
            }
        }

        if (hasBounds)
            return bounds.center;

        Collider[] colliders = group.GetComponentsInChildren<Collider>(false);
        for (int i = 0; i < colliders.Length; i++) {
            Collider c = colliders[i];
            if (c == null || !c.enabled)
                continue;

            if (!hasBounds) {
                bounds = c.bounds;
                hasBounds = true;
            }
            else {
                bounds.Encapsulate(c.bounds);
            }
        }

        return hasBounds ? bounds.center : group.transform.position;
    }

    private void GrabSelected() {
        if (selectedGroup == null || selectedGroup.Body == null) return;

        // ZeroGravityObject.SetGrabbed clears velocities before switching
        // the Rigidbody to kinematic. Do not switch it first here.
        if (selectedGroup.ZeroGravity != null) {
            selectedGroup.ZeroGravity.SetGrabbed(true);
        }
        else {
            selectedGroup.Body.linearVelocity = Vector3.zero;
            selectedGroup.Body.angularVelocity = Vector3.zero;
            selectedGroup.Body.isKinematic = true;
        }
    }

    private void ResetInertiaTracker(Transform target) {
        trackedLinearVelocity = Vector3.zero;
        trackedAngularVelocity = Vector3.zero;
        if (target != null) {
            lastTrackedPosition = target.position;
            lastTrackedRotation = target.rotation;
            hasLastTrackedPose = true;
        }
        else {
            hasLastTrackedPose = false;
        }
    }

    private void ReleaseSelected(bool applyInertia = false) {
        if (selectedGroup != null && selectedGroup.Body != null) {
            Vector3 releaseLinear = Vector3.zero;
            Vector3 releaseAngular = Vector3.zero;
            if (applyInertia && enableReleaseInertia) {
                releaseLinear = Vector3.ClampMagnitude(
                    trackedLinearVelocity * linearInertiaMultiplier,
                    maxReleaseLinearSpeed);
                releaseAngular = Vector3.ClampMagnitude(
                    trackedAngularVelocity * angularInertiaMultiplier,
                    maxReleaseAngularSpeed);
            }

            selectedGroup.Body.position = selectedGroup.transform.position;
            selectedGroup.Body.rotation = selectedGroup.transform.rotation;
            if (selectedGroup.ZeroGravity != null) {
                selectedGroup.ZeroGravity.SetGrabbed(false, releaseLinear, releaseAngular);
            }
            else {
                selectedGroup.Body.isKinematic = false;
                selectedGroup.Body.ResetInertiaTensor();
                selectedGroup.Body.linearVelocity = releaseLinear;
                selectedGroup.Body.angularVelocity = releaseAngular;
                selectedGroup.Body.WakeUp();
            }
        }

        selectedGroup = null;
        selectedPart = null;
        hasRequestedPose = false;
        ResetInertiaTracker(null);
    }

    private void UpdateCursorInteractionState(Mouse mouse) {
        if (cursorController == null)
            return;

        bool leftInteraction = centering || pulling || disconnectionPending ||
                               (mouse != null && mouse.leftButton.isPressed && dragging);
        cursorController.SetLeftInteraction(leftInteraction);
    }

    private void UpdateHoverHighlight(Mouse mouse, bool alt, bool ctrl) {
        if (pulling && selectedPart != null) {
            SetHoveredGroup(null);
            SetHoveredPart(selectedPart);
            return;
        }

        if (IsPointerOverUI()) {
            ClearHoverHighlight();
            return;
        }

        if (mouse.leftButton.isPressed || mouse.rightButton.isPressed) {
            ClearHoverHighlight();
            return;
        }

        if (!TryGetHit(mouse, out RaycastHit hit)) {
            ClearHoverHighlight();
            return;
        }

        if (ctrl) {
            SetHoveredGroup(null);
            AssemblyPart hitPart = hit.collider.GetComponentInParent<AssemblyPart>();
            SetHoveredPart(hitPart != null && FindConnectionAtPart(hitPart) != null ? hitPart : null);
            return;
        }

        SetHoveredPart(null);
        SetHoveredGroup(assemblySystem.GetGroupFromCollider(hit.collider));
    }

    private void ClearHoverHighlight() {
        SetHoveredPart(null);
        SetHoveredGroup(null);
    }

    private void SetHoveredPart(AssemblyPart part) {
        if (hoveredPart == part)
            return;

        SetPartHighlighted(hoveredPart, false);
        hoveredPart = part;
        SetPartHighlighted(hoveredPart, true);
    }

    private static void SetPartHighlighted(AssemblyPart part, bool highlighted) {
        if (part == null)
            return;

        ObjectHighlight highlight = part.GetComponent<ObjectHighlight>();
        if (highlight != null)
            highlight.SetHighlighted(highlighted);
    }

    private void SetHoveredGroup(AssemblyGroup group) {
        if (hoveredGroup == group)
            return;

        SetGroupHighlighted(hoveredGroup, false);
        hoveredGroup = group;
        SetGroupHighlighted(hoveredGroup, true);
    }

    private static void SetGroupHighlighted(AssemblyGroup group, bool highlighted) {
        if (group == null)
            return;

        AssemblyPart[] groupParts =
            group.GetComponentsInChildren<AssemblyPart>(true);

        foreach (AssemblyPart part in groupParts) {
            if (part == null)
                continue;

            ObjectHighlight highlight = part.GetComponent<ObjectHighlight>();
            if (highlight != null)
                highlight.SetHighlighted(highlighted);
        }
    }

    private bool TryGetHit(Mouse mouse, out RaycastHit hit) {
        Ray ray = playerCamera.ScreenPointToRay(Pointer(mouse));
        return Physics.Raycast(ray, out hit, Mathf.Infinity);
    }

    private Vector2 Pointer(Mouse mouse) {
        return cursorController != null ? cursorController.PointerPosition : mouse.position.ReadValue();
    }

    private static bool IsPointerOverUI() {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private void OnDisable() {
        ClearHoverHighlight();
        if (cursorController != null)
            cursorController.SetLeftInteraction(false);
        centering = false;
        centeringIsRelocation = false;
        lastCenteredGroup = null;
        InvalidateLastClick();
        dragging = rotating = pulling = didSnapThisHold = false;
        StopDisconnectionAttemptAudio();
        StopPullVibration();
        if (disconnectionPending) {
            disconnectionPending = false;
            pendingDisconnection = null;
            if (selectedGroup != null && selectedGroup.ZeroGravity != null)
                selectedGroup.ZeroGravity.SetGrabbed(false);
            else if (selectedGroup != null && selectedGroup.Body != null)
                selectedGroup.Body.isKinematic = false;
        }

        foreach (DisplacementPlan plan in activeDisplacements)
            SetGroupGrabbed(plan.Group, false);
        activeDisplacements.Clear();
        ReleaseSelected();
    }
}
