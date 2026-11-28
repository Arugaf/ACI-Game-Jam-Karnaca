using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class ObjectInteractionController : MonoBehaviour {
    [Header("References")] [SerializeField]
    private Camera playerCamera;

    [SerializeField] private CursorController cursorController;

    [Header("Interaction")] [SerializeField]
    private float rotationSpeed = 0.3f;

    [Header("Depth Movement")] [SerializeField]
    private float depthSensitivity = 0.25f;

    [SerializeField] private float minDistance = 1.5f;
    [SerializeField] private float maxDistance = 8f;

    [Header("Double Click")] [SerializeField]
    private float doubleClickInterval = 0.3f;

    [SerializeField] private float centerMoveDuration = 0.4f;
    [SerializeField] private float clickMovementThreshold = 10f;

    [Header("Obstacle Management")] [SerializeField]
    private float obstructionDetectionRadius = 1.5f;

    [SerializeField] private float displacedObjectDistance = 4f;
    [SerializeField] private float placementPadding = 0.15f;
    [SerializeField] private float viewportMargin = 0.12f;
    [SerializeField] private int placementColumns = 4;
    [SerializeField] private int placementRows = 3;

    private ObjectHighlight hoveredObject;
    private ObjectHighlight selectedObject;

    private Vector2 screenOffset;
    private float dragDistance;

    private bool isDraggingObject;
    private bool isCenteringObject;

    private Vector3 centerStartPosition;
    private Vector3 centerTargetPosition;
    private float centerElapsed;

    private ObjectHighlight lastClickedObject;
    private float lastClickTime = -1f;

    private Vector2 clickStartPosition;
    private bool isClickCandidate;

    private readonly List<MoveAnimation> displacedObjects = new();

    private class MoveAnimation {
        public Transform target;
        public Vector3 startPosition;
        public Vector3 targetPosition;
    }

    private class Placement {
        public Vector3 position;
        public float radius;
    }

    private void OnValidate() {
        minDistance = Mathf.Max(0.01f, minDistance);
        maxDistance = Mathf.Max(minDistance, maxDistance);

        depthSensitivity = Mathf.Max(0f, depthSensitivity);
        doubleClickInterval = Mathf.Max(0.05f, doubleClickInterval);
        centerMoveDuration = Mathf.Max(0.01f, centerMoveDuration);
        clickMovementThreshold = Mathf.Max(0f, clickMovementThreshold);

        obstructionDetectionRadius = Mathf.Max(0.1f, obstructionDetectionRadius);
        displacedObjectDistance = Mathf.Max(0.1f, displacedObjectDistance);
        placementPadding = Mathf.Max(0f, placementPadding);
        viewportMargin = Mathf.Clamp(viewportMargin, 0.01f, 0.4f);

        placementColumns = Mathf.Max(2, placementColumns);
        placementRows = Mathf.Max(2, placementRows);
    }

    private void Update() {
        Mouse mouse = Mouse.current;

        if (mouse == null || playerCamera == null ||
            cursorController == null)
            return;

        if (mouse.leftButton.wasPressedThisFrame)
            TryBeginMovement(mouse);

        if (isDraggingObject && mouse.leftButton.isPressed) {
            TrackClickMovement(mouse);
            AdjustDepth(mouse);
            MoveObject();
        }

        if (mouse.leftButton.wasReleasedThisFrame)
            StopMovement();

        if (isCenteringObject)
            UpdateCentering();

        if (mouse.rightButton.wasPressedThisFrame && !isCenteringObject)
            TrySelect();

        if (mouse.rightButton.isPressed &&
            selectedObject != null &&
            !isCenteringObject) {
            RotateObject(mouse);
        }

        UpdateHover();
        UpdateHighlight(mouse);

        cursorController.SetLeftInteraction(
            isDraggingObject || isCenteringObject
        );
    }

    // -------------------------
    // Selection and double click
    // -------------------------

    private void TryBeginMovement(Mouse mouse) {
        if (isCenteringObject)
            return;

        ObjectHighlight target = GetObjectUnderMouse();

        if (target == null) {
            Deselect();
            lastClickedObject = null;
            return;
        }

        bool isDoubleClick =
            target == lastClickedObject &&
            Time.unscaledTime - lastClickTime <= doubleClickInterval;

        selectedObject = target;

        if (isDoubleClick) {
            lastClickedObject = null;
            isClickCandidate = false;

            StartCentering();
            return;
        }

        lastClickedObject = null;

        isDraggingObject = true;
        isClickCandidate = true;

        clickStartPosition = mouse.position.ReadValue();

        BeginMovement();
    }

    private void TrackClickMovement(Mouse mouse) {
        if (!isClickCandidate)
            return;

        float movement = Vector2.Distance(
            clickStartPosition,
            mouse.position.ReadValue()
        );

        if (movement > clickMovementThreshold)
            isClickCandidate = false;
    }

    private void StopMovement() {
        if (isDraggingObject &&
            isClickCandidate &&
            selectedObject != null) {
            lastClickedObject = selectedObject;
            lastClickTime = Time.unscaledTime;
        }

        isDraggingObject = false;
        isClickCandidate = false;

        cursorController.SetLeftInteraction(false);
    }

    private void TrySelect() {
        ObjectHighlight target = GetObjectUnderMouse();

        if (target == null) {
            Deselect();
            return;
        }

        selectedObject = target;
    }

    private void Deselect() {
        selectedObject = null;
        isDraggingObject = false;
        isCenteringObject = false;

        displacedObjects.Clear();

        cursorController.SetLeftInteraction(false);
    }

    // -------------------------
    // Centering and obstacles
    // -------------------------

    private void StartCentering() {
        centerStartPosition = selectedObject.transform.position;

        centerTargetPosition =
            playerCamera.transform.position +
            playerCamera.transform.forward * minDistance;

        if (!TryPlanDisplacements()) {
            Debug.LogWarning(
                "[ObjectInteraction] Cannot find enough free positions " +
                "for nearby objects. Centering cancelled."
            );

            return;
        }

        isDraggingObject = false;
        isCenteringObject = true;
        centerElapsed = 0f;
    }

    private bool TryPlanDisplacements() {
        displacedObjects.Clear();

        Collider[] nearbyColliders = Physics.OverlapSphere(
            centerTargetPosition,
            obstructionDetectionRadius
        );

        HashSet<ObjectHighlight> blockers = new();

        foreach (Collider col in nearbyColliders) {
            ObjectHighlight candidate =
                col.GetComponentInParent<ObjectHighlight>();

            if (candidate == null || candidate == selectedObject)
                continue;

            blockers.Add(candidate);
        }

        if (blockers.Count == 0)
            return true;

        List<ObjectHighlight> blockerList =
            new(blockers);

        List<Placement> reservedPlacements = new();

        float placementDepth = Mathf.Clamp(
            displacedObjectDistance,
            playerCamera.nearClipPlane + 0.1f,
            playerCamera.farClipPlane - 0.1f
        );

        foreach (ObjectHighlight blocker in blockerList) {
            float objectRadius = GetObjectRadius(blocker);

            if (!TryFindFreePosition(
                    blocker,
                    objectRadius,
                    blockers,
                    reservedPlacements,
                    placementDepth,
                    out Vector3 destination)) {
                displacedObjects.Clear();
                return false;
            }

            reservedPlacements.Add(new Placement {
                position = destination,
                radius = objectRadius
            });

            displacedObjects.Add(new MoveAnimation {
                target = blocker.transform,
                startPosition = blocker.transform.position,
                targetPosition = destination
            });
        }

        return true;
    }

    private bool TryFindFreePosition(
        ObjectHighlight blocker,
        float objectRadius,
        HashSet<ObjectHighlight> blockers,
        List<Placement> reservedPlacements,
        float depth,
        out Vector3 result) {
        result = Vector3.zero;

        Vector3 currentScreenPosition =
            playerCamera.WorldToScreenPoint(
                blocker.transform.position
            );

        float bestScore = float.MaxValue;
        bool found = false;

        for (int row = 0; row < placementRows; row++) {
            for (int column = 0; column < placementColumns; column++) {
                float x = Mathf.Lerp(
                    viewportMargin,
                    1f - viewportMargin,
                    (float)column / (placementColumns - 1)
                );

                float y = Mathf.Lerp(
                    viewportMargin,
                    1f - viewportMargin,
                    (float)row / (placementRows - 1)
                );

                // Leave the central working area free.
                if (Mathf.Abs(x - 0.5f) < 0.12f &&
                    Mathf.Abs(y - 0.5f) < 0.18f)
                    continue;

                Vector3 screenPoint = new Vector3(
                    x * playerCamera.pixelWidth,
                    y * playerCamera.pixelHeight,
                    depth
                );

                Vector3 candidatePosition =
                    playerCamera.ScreenToWorldPoint(screenPoint);

                if (!IsPositionFree(
                        candidatePosition,
                        objectRadius,
                        blockers,
                        reservedPlacements))
                    continue;

                float score = Vector3.SqrMagnitude(
                    candidatePosition - blocker.transform.position
                );

                if (score >= bestScore)
                    continue;

                bestScore = score;
                result = candidatePosition;
                found = true;
            }
        }

        return found;
    }

    private bool IsPositionFree(
        Vector3 position,
        float radius,
        HashSet<ObjectHighlight> blockers,
        List<Placement> reservedPlacements) {
        Collider[] overlaps = Physics.OverlapSphere(
            position,
            radius + placementPadding
        );

        foreach (Collider col in overlaps) {
            ObjectHighlight owner =
                col.GetComponentInParent<ObjectHighlight>();

            // These objects are going to move away.
            if (owner == selectedObject || blockers.Contains(owner))
                continue;

            // Any other collider occupies this position.
            return false;
        }

        // Reserve space for objects already assigned a destination.
        foreach (Placement placement in reservedPlacements) {
            float requiredDistance =
                radius + placement.radius + placementPadding;

            if (Vector3.Distance(position, placement.position) <
                requiredDistance)
                return false;
        }

        // Keep the selected object away from the new position.
        float selectedRadius = GetObjectRadius(selectedObject);

        float selectedClearance =
            radius + selectedRadius + placementPadding;

        if (Vector3.Distance(position, centerTargetPosition) <
            selectedClearance)
            return false;

        return true;
    }

    private float GetObjectRadius(ObjectHighlight obj) {
        Collider[] colliders =
            obj.GetComponentsInChildren<Collider>();

        float radius = 0.25f;

        foreach (Collider col in colliders) {
            radius = Mathf.Max(
                radius,
                col.bounds.extents.magnitude
            );
        }

        return radius;
    }

    private void UpdateCentering() {
        if (selectedObject == null) {
            isCenteringObject = false;
            displacedObjects.Clear();
            return;
        }

        centerElapsed += Time.unscaledDeltaTime;

        float t = Mathf.Clamp01(
            centerElapsed / centerMoveDuration
        );

        float smoothT = Mathf.SmoothStep(0f, 1f, t);

        selectedObject.transform.position = Vector3.Lerp(
            centerStartPosition,
            centerTargetPosition,
            smoothT
        );

        foreach (MoveAnimation animation in displacedObjects) {
            if (animation.target == null)
                continue;

            animation.target.position = Vector3.Lerp(
                animation.startPosition,
                animation.targetPosition,
                smoothT
            );
        }

        if (t >= 1f) {
            selectedObject.transform.position = centerTargetPosition;

            foreach (MoveAnimation animation in displacedObjects) {
                if (animation.target != null)
                    animation.target.position = animation.targetPosition;
            }

            displacedObjects.Clear();
            isCenteringObject = false;
        }
    }

    // -------------------------
    // Hover and highlighting
    // -------------------------

    private void UpdateHover() {
        ObjectHighlight target = GetObjectUnderMouse();

        if (hoveredObject == target)
            return;

        if (hoveredObject != null)
            hoveredObject.SetHighlighted(false);

        hoveredObject = target;
    }

    private void UpdateHighlight(Mouse mouse) {
        bool isInteracting =
            mouse.leftButton.isPressed ||
            mouse.rightButton.isPressed ||
            mouse.middleButton.isPressed ||
            isCenteringObject;

        if (hoveredObject != null)
            hoveredObject.SetHighlighted(!isInteracting);
    }

    private ObjectHighlight GetObjectUnderMouse() {
        Ray ray = playerCamera.ScreenPointToRay(
            cursorController.PointerPosition
        );

        if (!Physics.Raycast(
                ray,
                out RaycastHit hit,
                Mathf.Infinity))
            return null;

        return hit.collider.GetComponentInParent<ObjectHighlight>();
    }

    // -------------------------
    // Normal movement
    // -------------------------

    private void BeginMovement() {
        Vector3 objectPosition = selectedObject.transform.position;

        Vector3 screenPosition =
            playerCamera.WorldToScreenPoint(objectPosition);

        screenOffset = new Vector2(
            screenPosition.x,
            screenPosition.y
        ) - cursorController.PointerPosition;

        dragDistance = Vector3.Distance(
            playerCamera.transform.position,
            objectPosition
        );

        dragDistance = Mathf.Clamp(
            dragDistance,
            minDistance,
            maxDistance
        );
    }

    private void AdjustDepth(Mouse mouse) {
        float scroll = mouse.scroll.ReadValue().y;

        if (Mathf.Approximately(scroll, 0f))
            return;

        dragDistance -= Mathf.Sign(scroll) * depthSensitivity;

        dragDistance = Mathf.Clamp(
            dragDistance,
            minDistance,
            maxDistance
        );
    }

    private void MoveObject() {
        dragDistance = Mathf.Clamp(
            dragDistance,
            minDistance,
            maxDistance
        );

        Vector2 screenPosition =
            cursorController.PointerPosition + screenOffset;

        Ray ray = playerCamera.ScreenPointToRay(screenPosition);

        selectedObject.transform.position =
            playerCamera.transform.position +
            ray.direction * dragDistance;
    }

    private void RotateObject(Mouse mouse) {
        Vector2 delta = mouse.delta.ReadValue();

        Transform target = selectedObject.transform;

        Quaternion horizontalRotation = Quaternion.AngleAxis(
            delta.x * rotationSpeed,
            playerCamera.transform.up
        );

        Quaternion verticalRotation = Quaternion.AngleAxis(
            -delta.y * rotationSpeed,
            playerCamera.transform.right
        );

        target.rotation =
            horizontalRotation *
            verticalRotation *
            target.rotation;
    }

    // -------------------------
    // Cleanup
    // -------------------------

    private void OnDisable() {
        isDraggingObject = false;
        isCenteringObject = false;

        displacedObjects.Clear();

        if (cursorController != null)
            cursorController.SetLeftInteraction(false);

        if (hoveredObject != null)
            hoveredObject.SetHighlighted(false);

        hoveredObject = null;
        selectedObject = null;
    }
}
