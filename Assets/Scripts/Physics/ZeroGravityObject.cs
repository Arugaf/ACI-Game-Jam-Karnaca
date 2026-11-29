using UnityEngine;

/// <summary>
/// Lightweight zero-gravity behaviour for interactable objects.
///
/// Objects retain angular motion, while collision-induced linear motion is
/// damped and constrained to a small radius around their rest position.
/// Once manually grabbed, autonomous initial rotation is not restarted,
/// but collision impulses can still rotate the object.
///
/// A configurable safety zone around the camera prevents unattended objects
/// from drifting too close to the player's viewpoint.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class ZeroGravityObject : MonoBehaviour {
    [Header("Initial Rotation")] [SerializeField]
    private bool randomizeInitialRotation = true;

    [Tooltip("Used when random initial rotation is disabled. Values are degrees per second in local space.")]
    [SerializeField]
    private Vector3 initialAngularVelocity = new Vector3(0f, 15f, 0f);

    [Tooltip("Random angular speed in degrees per second.")] [SerializeField]
    private float randomRotationSpeed = 15f;

    [Header("Angular Motion")] [Tooltip("Maximum angular speed in radians per second.")] [SerializeField]
    private float maxAngularVelocity = 2.5f;

    [SerializeField, Min(0f)] private float angularDamping = 0.02f;

    [Header("Linear Motion")] [Tooltip("Maximum linear speed in metres per second.")] [SerializeField, Min(0.01f)]
    private float maxLinearSpeed = 0.25f;

    [Tooltip("How quickly collision-induced linear movement slows down.")] [SerializeField, Min(0f)]
    private float linearDamping = 2f;

    [Tooltip("Maximum distance the object may drift from its rest position.")] [SerializeField, Min(0f)]
    private float maxDisplacement = 0.25f;

    [Tooltip("Strength of the force that pulls the object back inside its allowed area.")] [SerializeField, Min(0f)]
    private float boundarySpring = 18f;

    [Header("Camera Safety")]
    [Tooltip("Camera used as the repulsion source. If empty, Camera.main is used.")]
    [SerializeField]
    private Camera playerCamera;

    [Tooltip("Objects closer than this distance to the camera are pushed away.")] [SerializeField, Min(0.01f)]
    private float minimumCameraDistance = 1.25f;

    [Tooltip("Strength of the force pushing objects away from the camera.")] [SerializeField, Min(0f)]
    private float cameraRepulsionStrength = 25f;

    [Tooltip("Maximum acceleration applied by camera repulsion.")] [SerializeField, Min(0f)]
    private float maxCameraRepulsionAcceleration = 20f;

    [Tooltip(
        "Maximum speed allowed while the object is inside the camera safety zone. This lets camera repulsion overcome the normal linear speed limit.")]
    [SerializeField, Min(0.01f)]
    private float cameraRepulsionMaxSpeed = 2.5f;

    [Header("Collision Diagnostics")]
    [Tooltip("Writes collision impulse and angular-velocity data to the Console. Enable temporarily while testing.")]
    [SerializeField]
    private bool logCollisionDiagnostics = false;

    [Header("Collision Stability")] [SerializeField, Min(1)]
    private int solverIterations = 12;

    [SerializeField, Min(1)] private int solverVelocityIterations = 4;

    [Tooltip("Maximum depenetration speed used by Unity's physics solver.")] [SerializeField, Min(0.01f)]
    private float maxDepenetrationVelocity = 2f;

    private Rigidbody rb;
    private Vector3 restPosition;
    private bool isGrabbed;
    private bool rotationPermanentlyStopped;

    // Temporary collision investigation state.
    private int activeCollisionCount;
    private int collisionSequence;
    private float collisionDiagnosticsUntil;

    public bool IsGrabbed => isGrabbed;
    public bool RotationPermanentlyStopped => rotationPermanentlyStopped;

    /// <summary>
    /// Overrides the allowed drift envelope at runtime. Used when an assembly
    /// or one of its parts separates and needs more room to move apart.
    /// </summary>
    public void ConfigureMotionLimits(
        float newMaxLinearSpeed,
        float newMaxDisplacement,
        float newBoundarySpring) {
        maxLinearSpeed = Mathf.Max(0.01f, newMaxLinearSpeed);
        maxDisplacement = Mathf.Max(0f, newMaxDisplacement);
        boundarySpring = Mathf.Max(0f, newBoundarySpring);
    }

    private void Awake() {
        rb = GetComponent<Rigidbody>();

        if (playerCamera == null)
            playerCamera = Camera.main;

        rb.useGravity = false;
        rb.isKinematic = false;

        rb.linearDamping = linearDamping;
        rb.angularDamping = angularDamping;

        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        rb.solverIterations = solverIterations;
        rb.solverVelocityIterations = solverVelocityIterations;
        rb.maxDepenetrationVelocity = maxDepenetrationVelocity;
        rb.maxAngularVelocity = maxAngularVelocity;

        restPosition = rb.position;

        InitializeRotation();
    }

    /// <summary>
    /// Copies the zero-gravity tuning from another object and applies it to
    /// this component. Intended for newly detached satellite parts.
    /// </summary>
    public void CopyConfigurationFrom(ZeroGravityObject source) {
        if (source == null || source == this)
            return;

        randomizeInitialRotation = source.randomizeInitialRotation;
        initialAngularVelocity = source.initialAngularVelocity;
        randomRotationSpeed = source.randomRotationSpeed;

        maxAngularVelocity = source.maxAngularVelocity;
        angularDamping = source.angularDamping;

        maxLinearSpeed = source.maxLinearSpeed;
        cameraRepulsionMaxSpeed = source.cameraRepulsionMaxSpeed;
        linearDamping = source.linearDamping;
        maxDisplacement = source.maxDisplacement;
        boundarySpring = source.boundarySpring;

        playerCamera = source.playerCamera;
        minimumCameraDistance = source.minimumCameraDistance;
        cameraRepulsionStrength = source.cameraRepulsionStrength;
        maxCameraRepulsionAcceleration = source.maxCameraRepulsionAcceleration;

        solverIterations = source.solverIterations;
        solverVelocityIterations = source.solverVelocityIterations;
        maxDepenetrationVelocity = source.maxDepenetrationVelocity;

        // Carry the diagnostic switch to dynamically-created detached parts.
        logCollisionDiagnostics = source.logCollisionDiagnostics;

        if (playerCamera == null)
            playerCamera = Camera.main;

        if (rb == null)
            rb = GetComponent<Rigidbody>();

        if (rb != null) {
            rb.useGravity = false;
            rb.linearDamping = linearDamping;
            rb.angularDamping = angularDamping;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.solverIterations = solverIterations;
            rb.solverVelocityIterations = solverVelocityIterations;
            rb.maxDepenetrationVelocity = maxDepenetrationVelocity;
            rb.maxAngularVelocity = maxAngularVelocity;
        }

        restPosition = rb != null ? rb.position : transform.position;

        // The detached body inherits its angular velocity from the assembly.
        // Do not restart the random initial spin here.
    }

    private void InitializeRotation() {
        Vector3 velocity;

        if (randomizeInitialRotation) {
            Vector3 randomAxis = Random.onUnitSphere;
            velocity = randomAxis * randomRotationSpeed * Mathf.Deg2Rad;
        }
        else {
            velocity =
                transform.TransformDirection(initialAngularVelocity) *
                Mathf.Deg2Rad;
        }

        rb.angularVelocity =
            Vector3.ClampMagnitude(velocity, maxAngularVelocity);
    }

    private void FixedUpdate() {
        if (rb == null || isGrabbed || rb.isKinematic)
            return;

        // A manual grab permanently disables the object's initial,
        // autonomous spin. It does NOT disable angular velocity produced
        // later by physical collisions.
        rb.linearVelocity =
            Vector3.ClampMagnitude(rb.linearVelocity, maxLinearSpeed);

        // Always clamp angular speed, including collision-generated spin.
        // Never force angularVelocity to zero here: doing so would erase
        // angular impulses received from other Rigidbody objects.
        Vector3 angularVelocityBeforeClamp = rb.angularVelocity;
        rb.angularVelocity =
            Vector3.ClampMagnitude(rb.angularVelocity, maxAngularVelocity);

        if (logCollisionDiagnostics &&
            (activeCollisionCount > 0 || Time.time < collisionDiagnosticsUntil)) {
            LogPhysicsSnapshot(
                activeCollisionCount > 0 ? "FIXED_UPDATE_DURING_CONTACT" : "FIXED_UPDATE_AFTER_CONTACT",
                null,
                angularVelocityBeforeClamp
            );
        }

        ApplyRestoringForce();
        ApplyCameraRepulsion();
    }

    private void ApplyRestoringForce() {
        Vector3 offset = rb.position - restPosition;
        float distance = offset.magnitude;

        if (distance <= maxDisplacement || distance <= 0.0001f)
            return;

        float excessDistance = distance - maxDisplacement;
        Vector3 inwardDirection = -offset / distance;

        rb.AddForce(
            inwardDirection * (excessDistance * boundarySpring),
            ForceMode.Acceleration
        );
    }

    private float GetAllowedLinearSpeed() {
        if (playerCamera == null)
            return maxLinearSpeed;

        float cameraDistance = Vector3.Distance(
            rb.position,
            playerCamera.transform.position
        );

        return cameraDistance < minimumCameraDistance
            ? Mathf.Max(maxLinearSpeed, cameraRepulsionMaxSpeed)
            : maxLinearSpeed;
    }

    private void ApplyCameraRepulsion() {
        if (playerCamera == null)
            return;

        Vector3 awayFromCamera = rb.position - playerCamera.transform.position;
        float distance = awayFromCamera.magnitude;

        if (distance >= minimumCameraDistance)
            return;

        Vector3 direction;

        if (distance > 0.0001f) {
            direction = awayFromCamera / distance;
        }
        else {
            // Avoid an undefined direction if the object is exactly at the
            // camera position.
            direction = playerCamera.transform.forward;
        }

        float penetration = minimumCameraDistance - distance;
        float acceleration = Mathf.Min(
            penetration * cameraRepulsionStrength,
            maxCameraRepulsionAcceleration
        );

        rb.AddForce(direction * acceleration, ForceMode.Acceleration);
    }

    /// <summary>
    /// Called by ObjectInteractionController when the player starts/stops
    /// manipulating this object.
    /// </summary>
    public void SetGrabbed(bool grabbed) {
        if (rb == null || isGrabbed == grabbed)
            return;

        isGrabbed = grabbed;

        if (grabbed) {
            // Stop the current spin and make the body kinematic while it is
            // controlled by the interaction script. Do not freeze rotation
            // constraints: manual rotation must remain possible.
            Debug.LogWarning($"{name}: rotation stopped by SetGrabbed(true)", this);
            rotationPermanentlyStopped = true;

            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
        else {
            // The controller moves the Transform while the body is kinematic.
            // Synchronize the physics pose before returning to dynamic mode.
            rb.position = transform.position;
            rb.rotation = transform.rotation;
            Physics.SyncTransforms();

            rb.isKinematic = false;

            // Rebuild the dynamic body's inertia tensor after switching back
            // from kinematic control. This ensures off-centre collision
            // impulses can generate angular velocity again.
            rb.ResetInertiaTensor();

            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            // A body manipulated through Transform while kinematic can remain
            // asleep after release. Explicitly wake it so the next contact is
            // solved as a normal dynamic collision.
            rb.WakeUp();

            restPosition = rb.position;
        }
    }

    private void OnCollisionEnter(Collision collision) {
        if (rb == null || isGrabbed || rb.isKinematic)
            return;

        activeCollisionCount++;
        collisionSequence++;

        if (logCollisionDiagnostics) {
            LogCollisionEvent("COLLISION_ENTER", collision);
            collisionDiagnosticsUntil = Time.time + 1.25f;
        }

        rb.linearVelocity =
            Vector3.ClampMagnitude(rb.linearVelocity, maxLinearSpeed);

        restPosition = rb.position;

        Vector3 angularVelocityBeforeClamp = rb.angularVelocity;
        rb.angularVelocity =
            Vector3.ClampMagnitude(rb.angularVelocity, maxAngularVelocity);

        if (logCollisionDiagnostics &&
            (angularVelocityBeforeClamp - rb.angularVelocity).sqrMagnitude > 0.000001f) {
            LogPhysicsSnapshot(
                "ANGULAR_VELOCITY_CLAMPED_ON_ENTER",
                collision.gameObject.name,
                angularVelocityBeforeClamp
            );
        }
    }

    private void OnCollisionStay(Collision collision) {
        if (rb == null || isGrabbed || rb.isKinematic)
            return;

        if (logCollisionDiagnostics)
            LogCollisionEvent("COLLISION_STAY", collision);

        rb.linearVelocity =
            Vector3.ClampMagnitude(rb.linearVelocity, maxLinearSpeed);

        Vector3 angularVelocityBeforeClamp = rb.angularVelocity;
        rb.angularVelocity =
            Vector3.ClampMagnitude(rb.angularVelocity, maxAngularVelocity);

        if (logCollisionDiagnostics &&
            (angularVelocityBeforeClamp - rb.angularVelocity).sqrMagnitude > 0.000001f) {
            LogPhysicsSnapshot(
                "ANGULAR_VELOCITY_CLAMPED_ON_STAY",
                collision.gameObject.name,
                angularVelocityBeforeClamp
            );
        }
    }

    private void OnCollisionExit(Collision collision) {
        if (rb == null)
            return;

        activeCollisionCount = Mathf.Max(0, activeCollisionCount - 1);

        if (!logCollisionDiagnostics)
            return;

        collisionDiagnosticsUntil = Time.time + 1.25f;
        LogCollisionEvent("COLLISION_EXIT", collision);
        StartCoroutine(LogAfterContactRoutine(collision.gameObject.name, collisionSequence));
    }

    private System.Collections.IEnumerator LogAfterContactRoutine(
        string otherName,
        int sequence) {
        LogPhysicsSnapshot("AFTER_EXIT_IMMEDIATE", otherName, rb != null ? rb.angularVelocity : Vector3.zero);

        yield return new WaitForSeconds(0.1f);
        if (rb == null) yield break;
        LogPhysicsSnapshot("AFTER_EXIT_0_1S", otherName, rb.angularVelocity);

        yield return new WaitForSeconds(0.4f);
        if (rb == null) yield break;
        LogPhysicsSnapshot("AFTER_EXIT_0_5S", otherName, rb.angularVelocity);

        yield return new WaitForSeconds(0.5f);
        if (rb == null) yield break;
        LogPhysicsSnapshot("AFTER_EXIT_1_0S", otherName, rb.angularVelocity);
    }

    private void LogCollisionEvent(string stage, Collision collision) {
        if (rb == null || collision == null)
            return;

        Vector3 contactPoint = collision.contactCount > 0
            ? collision.GetContact(0).point
            : rb.worldCenterOfMass;

        Vector3 leverArm = contactPoint - rb.worldCenterOfMass;
        Rigidbody otherBody = collision.rigidbody;

        string otherBodyState = otherBody != null
            ? $"OtherKinematic={otherBody.isKinematic} " +
              $"OtherSleeping={otherBody.IsSleeping()} " +
              $"OtherAV={otherBody.angularVelocity} " +
              $"OtherLV={otherBody.linearVelocity} " +
              $"OtherMass={otherBody.mass:F3}"
            : "OtherRigidbody=none";

        Debug.Log(
            $"[ZERO-G COLLISION #{collisionSequence}] {stage} | " +
            $"Object='{name}' Other='{collision.gameObject.name}' | " +
            $"{otherBodyState} | " +
            $"Time={Time.time:F3} FixedTime={Time.fixedTime:F3} | " +
            $"AV={rb.angularVelocity} | AVMag={rb.angularVelocity.magnitude:F4} | " +
            $"LV={rb.linearVelocity} | " +
            $"Impulse={collision.impulse} | RelVel={collision.relativeVelocity} | " +
            $"Contacts={collision.contactCount} | Point={contactPoint} | " +
            $"COM={rb.worldCenterOfMass} | LeverArm={leverArm} | " +
            $"Kinematic={rb.isKinematic} Grabbed={isGrabbed} Sleeping={rb.IsSleeping()} | " +
            $"AngularDamping={rb.angularDamping:F4} MaxAV={rb.maxAngularVelocity:F3} | " +
            $"Mass={rb.mass:F3} Inertia={rb.inertiaTensor} " +
            $"InertiaRotation={rb.inertiaTensorRotation} Constraints={rb.constraints}",
            this
        );
    }

    private void LogPhysicsSnapshot(
        string stage,
        string otherName,
        Vector3 angularVelocityBeforeClamp) {
        if (rb == null)
            return;

        string other = string.IsNullOrEmpty(otherName) ? "n/a" : otherName;

        Debug.Log(
            $"[ZERO-G SNAPSHOT] {stage} | Object='{name}' Other='{other}' | " +
            $"Time={Time.time:F3} FixedTime={Time.fixedTime:F3} | " +
            $"AV={rb.angularVelocity} | AVMag={rb.angularVelocity.magnitude:F4} | " +
            $"AVBeforeClamp={angularVelocityBeforeClamp} | " +
            $"LV={rb.linearVelocity} | " +
            $"Kinematic={rb.isKinematic} Grabbed={isGrabbed} Sleeping={rb.IsSleeping()} | " +
            $"ActiveContacts={activeCollisionCount} | " +
            $"AngularDamping={rb.angularDamping:F4} MaxAV={rb.maxAngularVelocity:F3} | " +
            $"Mass={rb.mass:F3} Inertia={rb.inertiaTensor} " +
            $"InertiaRotation={rb.inertiaTensorRotation} Constraints={rb.constraints}",
            this
        );
    }

    /// <summary>
    /// Stops the current autonomous spin permanently, without preventing
    /// future physical collisions from rotating the Rigidbody.
    /// </summary>
    public void ResetAngularVelocity() {
        Debug.LogWarning($"{name}: rotation stopped by ResetAngularVelocity()", this);
        rotationPermanentlyStopped = true;

        if (rb != null)
            rb.angularVelocity = Vector3.zero;
    }

    private void OnValidate() {
        randomRotationSpeed = Mathf.Max(0f, randomRotationSpeed);
        maxAngularVelocity = Mathf.Max(0.01f, maxAngularVelocity);
        angularDamping = Mathf.Max(0f, angularDamping);

        maxLinearSpeed = Mathf.Max(0.01f, maxLinearSpeed);
        linearDamping = Mathf.Max(0f, linearDamping);
        maxDisplacement = Mathf.Max(0f, maxDisplacement);
        boundarySpring = Mathf.Max(0f, boundarySpring);

        minimumCameraDistance = Mathf.Max(0.01f, minimumCameraDistance);
        cameraRepulsionStrength = Mathf.Max(0f, cameraRepulsionStrength);
        maxCameraRepulsionAcceleration =
            Mathf.Max(0f, maxCameraRepulsionAcceleration);
        cameraRepulsionMaxSpeed = Mathf.Max(0.01f, cameraRepulsionMaxSpeed);

        solverIterations = Mathf.Max(1, solverIterations);
        solverVelocityIterations = Mathf.Max(1, solverVelocityIterations);
        maxDepenetrationVelocity = Mathf.Max(0.01f, maxDepenetrationVelocity);
    }
}
