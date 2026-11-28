using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Handles mouse interaction with repairable objects:
/// hover highlighting, LMB dragging, RMB rotation, scroll-wheel depth control,
/// double-click centering and automatic relocation of obstructing objects.
///
/// Requires ObjectHighlight on every interactable object's root.
/// ZeroGravityObject is optional; objects without it remain fully interactable.
/// </summary>
public class ObjectInteractionController : MonoBehaviour {
    [Header("References")] [SerializeField]
    private Camera playerCamera;

    [SerializeField] private CursorController cursorController;

    [Header("Dragging")] [SerializeField] private float depthSensitivity = 0.5f;
    [SerializeField] private float minDistance = 1.5f;
    [SerializeField] private float maxDistance = 8f;

    [Header("Rotation")] [SerializeField] private float rotationSensitivity = 0.2f;

    [Header("Double Click")] [SerializeField]
    private float doubleClickInterval = 0.3f;

    [SerializeField] private float clickMovementThreshold = 8f;

    [Header("Centering")] [SerializeField] private float centerMoveDuration = 0.35f;
    [SerializeField] private float obstructionDetectionRadius = 1.5f;
    [SerializeField] private float displacedObjectDistance = 3f;
    [SerializeField] private float placementPadding = 0.15f;
    [SerializeField, Range(0f, 0.45f)] private float viewportMargin = 0.08f;
    [SerializeField, Min(1)] private int placementColumns = 5;
    [SerializeField, Min(1)] private int placementRows = 3;

    private ObjectHighlight selectedObject;
    private ObjectHighlight hoveredObject;

    private bool isDraggingObject;
    private float dragDistance;
    private Vector2 screenOffset;

    private Vector2 leftPressPosition;
    private ObjectHighlight leftPressedObject;
    private bool leftPressWasClick;

    private ObjectHighlight previousClickObject;
    private float previousClickTime = -1f;

    private bool isRotatingObject;
    private bool isCenteringObject;
    private Coroutine centeringCoroutine;

    private readonly HashSet<ZeroGravityObject> grabbedPhysicsObjects =
        new HashSet<ZeroGravityObject>();

    private readonly List<DisplacementPlan> activeDisplacements =
        new List<DisplacementPlan>();

    private struct DisplacementPlan {
        public ObjectHighlight Object;
        public Vector3 StartPosition;
        public Vector3 TargetPosition;
        public Quaternion StartRotation;
    }

    private void Awake() {
        if (playerCamera == null)
            playerCamera = Camera.main;

        if (cursorController == null)
            cursorController = FindAnyObjectByType<CursorController>();
    }

    private void Update() {
        Mouse mouse = Mouse.current;

        if (mouse == null || playerCamera == null) {
            UpdateCursorInteractionState(mouse);
            return;
        }

        if (isCenteringObject) {
            UpdateCursorInteractionState(mouse);
            UpdatePhysicsGrabState(mouse);
            return;
        }

        HandleMouseButtons(mouse);
        HandleDragging(mouse);
        HandleRotation(mouse);
        UpdateHover(mouse);

        UpdateCursorInteractionState(mouse);
        UpdatePhysicsGrabState(mouse);
    }

    private void HandleMouseButtons(Mouse mouse) {
        if (mouse.leftButton.wasPressedThisFrame)
            BeginLeftInteraction(mouse);

        if (mouse.leftButton.wasReleasedThisFrame)
            EndLeftInteraction(mouse);

        if (mouse.rightButton.wasPressedThisFrame)
            BeginRightInteraction();

        if (mouse.rightButton.wasReleasedThisFrame)
            isRotatingObject = false;
    }

    private void BeginLeftInteraction(Mouse mouse) {
        ObjectHighlight hitObject = GetObjectUnderPointer();

        // A click on empty space must not capture the cursor or start dragging.
        if (hitObject == null) {
            leftPressedObject = null;
            leftPressWasClick = false;
            return;
        }

        SelectObject(hitObject);

        isDraggingObject = true;
        leftPressedObject = hitObject;
        leftPressPosition = cursorController != null
            ? cursorController.PointerPosition
            : mouse.position.ReadValue();
        leftPressWasClick = true;

        Vector2 pointerPosition = cursorController != null
            ? cursorController.PointerPosition
            : mouse.position.ReadValue();

        Vector3 objectScreenPosition =
            playerCamera.WorldToScreenPoint(selectedObject.transform.position);

        screenOffset = (Vector2)objectScreenPosition - pointerPosition;

        Ray ray = playerCamera.ScreenPointToRay(pointerPosition);
        dragDistance = Vector3.Dot(
            selectedObject.transform.position - playerCamera.transform.position,
            ray.direction
        );

        dragDistance = Mathf.Clamp(dragDistance, minDistance, maxDistance);
    }

    private void EndLeftInteraction(Mouse mouse) {
        bool wasDragging = isDraggingObject;
        isDraggingObject = false;

        if (!wasDragging || leftPressedObject == null) {
            leftPressedObject = null;
            leftPressWasClick = false;
            return;
        }

        Vector2 releasePosition = cursorController != null
            ? cursorController.PointerPosition
            : mouse.position.ReadValue();

        float pointerMovement =
            Vector2.Distance(leftPressPosition, releasePosition);

        bool isClick =
            leftPressWasClick &&
            pointerMovement <= clickMovementThreshold;

        if (isClick)
            ProcessClick(leftPressedObject);

        leftPressedObject = null;
        leftPressWasClick = false;
    }

    private void BeginRightInteraction() {
        ObjectHighlight hitObject = GetObjectUnderPointer();

        if (hitObject == null) {
            isRotatingObject = false;
            return;
        }

        SelectObject(hitObject);
        isRotatingObject = true;
    }

    private void ProcessClick(ObjectHighlight clickedObject) {
        float now = Time.unscaledTime;

        bool isDoubleClick =
            previousClickObject == clickedObject &&
            previousClickTime >= 0f &&
            now - previousClickTime <= doubleClickInterval;

        if (isDoubleClick) {
            previousClickObject = null;
            previousClickTime = -1f;
            StartCentering(clickedObject);
        }
        else {
            previousClickObject = clickedObject;
            previousClickTime = now;
        }
    }

    private void HandleDragging(Mouse mouse) {
        if (!isDraggingObject || selectedObject == null ||
            !mouse.leftButton.isPressed)
            return;

        Vector2 pointerPosition = cursorController != null
            ? cursorController.PointerPosition
            : mouse.position.ReadValue();

        Vector2 scroll = mouse.scroll.ReadValue();

        if (Mathf.Abs(scroll.y) > 0.01f) {
            dragDistance -= Mathf.Sign(scroll.y) * depthSensitivity;
            dragDistance = Mathf.Clamp(dragDistance, minDistance, maxDistance);
        }

        // Keep the depth inside the configured limits even if values were
        // changed in the Inspector while the object is being dragged.
        dragDistance = Mathf.Clamp(dragDistance, minDistance, maxDistance);

        Vector2 screenPosition = pointerPosition + screenOffset;
        Ray ray = playerCamera.ScreenPointToRay(screenPosition);

        selectedObject.transform.position =
            playerCamera.transform.position + ray.direction * dragDistance;
    }

    private void HandleRotation(Mouse mouse) {
        if (!isRotatingObject || selectedObject == null ||
            !mouse.rightButton.isPressed)
            return;

        Vector2 delta = mouse.delta.ReadValue();

        Transform cameraTransform = playerCamera.transform;

        Quaternion yaw = Quaternion.AngleAxis(
            delta.x * rotationSensitivity,
            cameraTransform.up
        );

        Quaternion pitch = Quaternion.AngleAxis(
            -delta.y * rotationSensitivity,
            cameraTransform.right
        );

        selectedObject.transform.rotation =
            yaw * pitch * selectedObject.transform.rotation;
    }

    private void UpdateHover(Mouse mouse) {
        bool anyMouseButtonPressed =
            mouse.leftButton.isPressed ||
            mouse.rightButton.isPressed ||
            mouse.middleButton.isPressed;

        if (anyMouseButtonPressed || isCenteringObject) {
            SetHoveredObject(null);
            return;
        }

        SetHoveredObject(GetObjectUnderPointer());
    }

    private ObjectHighlight GetObjectUnderPointer() {
        Vector2 pointerPosition = cursorController != null
            ? cursorController.PointerPosition
            : Mouse.current != null
                ? Mouse.current.position.ReadValue()
                : Vector2.zero;

        Ray ray = playerCamera.ScreenPointToRay(pointerPosition);

        if (!Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity))
            return null;

        return hit.collider.GetComponentInParent<ObjectHighlight>();
    }

    private void SelectObject(ObjectHighlight obj) {
        selectedObject = obj;
    }

    private void SetHoveredObject(ObjectHighlight obj) {
        if (hoveredObject == obj)
            return;

        if (hoveredObject != null)
            hoveredObject.SetHighlighted(false);

        hoveredObject = obj;

        if (hoveredObject != null)
            hoveredObject.SetHighlighted(true);
    }

    private void UpdateCursorInteractionState(Mouse mouse) {
        if (cursorController == null)
            return;

        bool leftInteraction =
            isCenteringObject ||
            (mouse != null &&
             isDraggingObject &&
             mouse.leftButton.isPressed);

        cursorController.SetLeftInteraction(leftInteraction);
    }

    private void UpdatePhysicsGrabState(Mouse mouse) {
        bool shouldGrabSelected =
            isCenteringObject ||
            (mouse != null &&
             isDraggingObject &&
             mouse.leftButton.isPressed) ||
            (mouse != null &&
             mouse.rightButton.isPressed &&
             selectedObject != null);

        if (shouldGrabSelected && selectedObject != null)
            GrabPhysicsObject(selectedObject);

        // Release stale selections, but keep objects participating in the
        // current centering animation grabbed until that animation completes.
        if (grabbedPhysicsObjects.Count > 0) {
            ZeroGravityObject selectedPhysics = shouldGrabSelected && selectedObject != null
                ? selectedObject.GetComponent<ZeroGravityObject>()
                : null;

            List<ZeroGravityObject> toRelease =
                new List<ZeroGravityObject>(grabbedPhysicsObjects);

            foreach (ZeroGravityObject physicsObject in toRelease) {
                if (physicsObject == null) {
                    grabbedPhysicsObjects.Remove(physicsObject);
                    continue;
                }

                if (physicsObject == selectedPhysics ||
                    IsObjectInActiveDisplacements(physicsObject))
                    continue;

                ReleasePhysicsObject(physicsObject);
            }
        }
    }

    private bool IsObjectInActiveDisplacements(ZeroGravityObject physicsObject) {
        for (int i = 0; i < activeDisplacements.Count; i++) {
            if (activeDisplacements[i].Object == null)
                continue;

            if (activeDisplacements[i].Object.GetComponent<ZeroGravityObject>() ==
                physicsObject)
                return true;
        }

        return false;
    }

    private void GrabPhysicsObject(ObjectHighlight obj) {
        if (obj == null)
            return;

        ZeroGravityObject physicsObject =
            obj.GetComponent<ZeroGravityObject>();

        if (physicsObject == null || grabbedPhysicsObjects.Contains(physicsObject))
            return;

        physicsObject.ResetAngularVelocity();
        physicsObject.SetGrabbed(true);

        grabbedPhysicsObjects.Add(physicsObject);
    }

    private void ReleasePhysicsObject(ZeroGravityObject physicsObject) {
        if (physicsObject == null)
            return;

        if (grabbedPhysicsObjects.Remove(physicsObject))
            physicsObject.SetGrabbed(false);
    }

    private void StartCentering(ObjectHighlight obj) {
        if (obj == null || isCenteringObject)
            return;

        selectedObject = obj;
        isCenteringObject = true;
        isDraggingObject = false;
        isRotatingObject = false;

        if (centeringCoroutine != null)
            StopCoroutine(centeringCoroutine);

        centeringCoroutine = StartCoroutine(CenterObjectRoutine(obj));
    }

    private IEnumerator CenterObjectRoutine(ObjectHighlight obj) {
        if (obj == null) {
            FinishCentering();
            yield break;
        }

        GrabPhysicsObject(obj);

        Vector3 targetPosition =
            playerCamera.transform.position +
            playerCamera.transform.forward * minDistance;

        if (!TryPlanDisplacements(obj, targetPosition, out List<DisplacementPlan> plans)) {
            FinishCentering();
            yield break;
        }

        activeDisplacements.Clear();
        activeDisplacements.AddRange(plans);

        foreach (DisplacementPlan plan in activeDisplacements)
            GrabPhysicsObject(plan.Object);

        Vector3 objectStartPosition = obj.transform.position;
        Quaternion objectStartRotation = obj.transform.rotation;

        float duration = Mathf.Max(0.01f, centerMoveDuration);
        float elapsed = 0f;

        while (elapsed < duration) {
            if (obj == null)
                break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            obj.transform.position =
                Vector3.Lerp(objectStartPosition, targetPosition, smoothT);

            obj.transform.rotation =
                Quaternion.Slerp(objectStartRotation, objectStartRotation, smoothT);

            for (int i = 0; i < activeDisplacements.Count; i++) {
                DisplacementPlan plan = activeDisplacements[i];

                if (plan.Object == null)
                    continue;

                plan.Object.transform.position =
                    Vector3.Lerp(plan.StartPosition, plan.TargetPosition, smoothT);

                plan.Object.transform.rotation = plan.StartRotation;
            }

            yield return null;
        }

        if (obj != null)
            obj.transform.position = targetPosition;

        for (int i = 0; i < activeDisplacements.Count; i++) {
            DisplacementPlan plan = activeDisplacements[i];

            if (plan.Object != null)
                plan.Object.transform.position = plan.TargetPosition;
        }

        FinishCentering();
    }

    private bool TryPlanDisplacements(
        ObjectHighlight centeredObject,
        Vector3 targetPosition,
        out List<DisplacementPlan> plans) {
        plans = new List<DisplacementPlan>();

        Collider[] overlaps = Physics.OverlapSphere(
            targetPosition,
            obstructionDetectionRadius
        );

        List<ObjectHighlight> blockers = new List<ObjectHighlight>();

        foreach (Collider overlap in overlaps) {
            if (overlap == null)
                continue;

            ObjectHighlight blocker =
                overlap.GetComponentInParent<ObjectHighlight>();

            if (blocker == null ||
                blocker == centeredObject ||
                blockers.Contains(blocker))
                continue;

            blockers.Add(blocker);
        }

        if (blockers.Count == 0)
            return true;

        List<Bounds> reservedBounds = new List<Bounds>();

        foreach (ObjectHighlight blocker in blockers) {
            if (blocker == null)
                continue;

            float radius = GetObjectRadius(blocker);
            if (!TryFindFreePosition(
                    blocker,
                    targetPosition,
                    radius,
                    reservedBounds,
                    out Vector3 freePosition)) {
                plans.Clear();
                return false;
            }

            Bounds reservation = new Bounds(freePosition, Vector3.one * radius * 2f);
            reservedBounds.Add(reservation);

            plans.Add(new DisplacementPlan {
                Object = blocker,
                StartPosition = blocker.transform.position,
                TargetPosition = freePosition,
                StartRotation = blocker.transform.rotation
            });
        }

        return true;
    }

    private float GetObjectRadius(ObjectHighlight obj) {
        Collider[] colliders = obj.GetComponentsInChildren<Collider>();

        if (colliders.Length == 0)
            return 0.5f;

        Bounds bounds = colliders[0].bounds;

        for (int i = 1; i < colliders.Length; i++)
            bounds.Encapsulate(colliders[i].bounds);

        return Mathf.Max(0.2f, bounds.extents.magnitude);
    }

    private bool TryFindFreePosition(
        ObjectHighlight movingObject,
        Vector3 centerPosition,
        float objectRadius,
        List<Bounds> reservedBounds,
        out Vector3 freePosition) {
        freePosition = Vector3.zero;

        int columns = Mathf.Max(1, placementColumns);
        int rows = Mathf.Max(1, placementRows);

        for (int ring = 0; ring < 2; ring++) {
            for (int y = 0; y < rows; y++) {
                for (int x = 0; x < columns; x++) {
                    float normalizedX = columns == 1
                        ? 0.5f
                        : (float)x / (columns - 1);

                    float normalizedY = rows == 1
                        ? 0.5f
                        : (float)y / (rows - 1);

                    float screenX = Mathf.Lerp(
                        Screen.width * viewportMargin,
                        Screen.width * (1f - viewportMargin),
                        normalizedX
                    );

                    float screenY = Mathf.Lerp(
                        Screen.height * viewportMargin,
                        Screen.height * (1f - viewportMargin),
                        normalizedY
                    );

                    Ray ray = playerCamera.ScreenPointToRay(
                        new Vector2(screenX, screenY)
                    );

                    float distance = Mathf.Max(
                        displacedObjectDistance,
                        minDistance + objectRadius * 2f
                    );

                    Vector3 candidate = ray.origin + ray.direction * distance;

                    if (ring == 1)
                        candidate += ray.direction * objectRadius;

                    if (!IsPositionFree(
                            movingObject,
                            candidate,
                            objectRadius,
                            reservedBounds))
                        continue;

                    freePosition = candidate;
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsPositionFree(
        ObjectHighlight movingObject,
        Vector3 position,
        float radius,
        List<Bounds> reservedBounds) {
        Collider[] overlaps = Physics.OverlapSphere(
            position,
            radius + placementPadding
        );

        foreach (Collider overlap in overlaps) {
            if (overlap == null)
                continue;

            ObjectHighlight other =
                overlap.GetComponentInParent<ObjectHighlight>();

            if (other == null || other == movingObject)
                continue;

            // Objects that are themselves being relocated are allowed to
            // overlap their old positions; their destination is reserved below.
            bool isAnotherBlocker = false;

            for (int i = 0; i < activeDisplacements.Count; i++) {
                if (activeDisplacements[i].Object == other) {
                    isAnotherBlocker = true;
                    break;
                }
            }

            if (!isAnotherBlocker)
                return false;
        }

        Bounds candidateBounds =
            new Bounds(position, Vector3.one * (radius + placementPadding) * 2f);

        foreach (Bounds reserved in reservedBounds) {
            if (candidateBounds.Intersects(reserved))
                return false;
        }

        return true;
    }

    private void FinishCentering() {
        isCenteringObject = false;
        centeringCoroutine = null;

        for (int i = 0; i < activeDisplacements.Count; i++) {
            ObjectHighlight displacedObject = activeDisplacements[i].Object;

            if (displacedObject != null)
                ReleasePhysicsObject(
                    displacedObject.GetComponent<ZeroGravityObject>()
                );
        }

        activeDisplacements.Clear();

        if (selectedObject != null)
            ReleasePhysicsObject(selectedObject.GetComponent<ZeroGravityObject>());

        UpdateCursorInteractionState(Mouse.current);
    }

    private void OnDisable() {
        if (centeringCoroutine != null) {
            StopCoroutine(centeringCoroutine);
            centeringCoroutine = null;
        }

        isCenteringObject = false;
        isDraggingObject = false;
        isRotatingObject = false;
        leftPressedObject = null;
        leftPressWasClick = false;

        SetHoveredObject(null);

        foreach (ZeroGravityObject physicsObject in grabbedPhysicsObjects) {
            if (physicsObject != null)
                physicsObject.SetGrabbed(false);
        }

        grabbedPhysicsObjects.Clear();
        activeDisplacements.Clear();

        if (cursorController != null)
            cursorController.SetLeftInteraction(false);
    }

    private void OnValidate() {
        depthSensitivity = Mathf.Max(0.001f, depthSensitivity);
        minDistance = Mathf.Max(0.01f, minDistance);
        maxDistance = Mathf.Max(minDistance, maxDistance);
        rotationSensitivity = Mathf.Max(0f, rotationSensitivity);
        doubleClickInterval = Mathf.Max(0.05f, doubleClickInterval);
        clickMovementThreshold = Mathf.Max(0f, clickMovementThreshold);
        centerMoveDuration = Mathf.Max(0.01f, centerMoveDuration);
        obstructionDetectionRadius = Mathf.Max(0.01f, obstructionDetectionRadius);
        displacedObjectDistance = Mathf.Max(0.01f, displacedObjectDistance);
        placementPadding = Mathf.Max(0f, placementPadding);
        placementColumns = Mathf.Max(1, placementColumns);
        placementRows = Mathf.Max(1, placementRows);
    }
}
