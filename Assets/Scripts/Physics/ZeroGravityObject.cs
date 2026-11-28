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

    [Header("Collision Stability")] [SerializeField, Min(1)]
    private int solverIterations = 12;

    [SerializeField, Min(1)] private int solverVelocityIterations = 4;

    [Tooltip("Maximum depenetration speed used by Unity's physics solver.")] [SerializeField, Min(0.01f)]
    private float maxDepenetrationVelocity = 2f;

    private Rigidbody rb;
    private Vector3 restPosition;
    private bool isGrabbed;
    private bool rotationPermanentlyStopped;

    public bool IsGrabbed => isGrabbed;
    public bool RotationPermanentlyStopped => rotationPermanentlyStopped;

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
        rb.angularVelocity =
            Vector3.ClampMagnitude(rb.angularVelocity, maxAngularVelocity);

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
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            restPosition = rb.position;
        }
    }

    private void OnCollisionEnter(Collision collision) {
        if (rb == null || isGrabbed || rb.isKinematic)
            return;

        rb.linearVelocity =
            Vector3.ClampMagnitude(rb.linearVelocity, maxLinearSpeed);

        // A collision can legitimately move the object to a new location.
        // Recenter its allowed movement area here so the restoring spring
        // does not pull it back toward its old pre-collision position.
        restPosition = rb.position;

        // Preserve angular velocity generated by the collision.
        rb.angularVelocity =
            Vector3.ClampMagnitude(rb.angularVelocity, maxAngularVelocity);
    }

    private void OnCollisionStay(Collision collision) {
        if (rb == null || isGrabbed || rb.isKinematic)
            return;

        rb.linearVelocity =
            Vector3.ClampMagnitude(rb.linearVelocity, maxLinearSpeed);

        // Preserve angular velocity generated by ongoing contact.
        rb.angularVelocity =
            Vector3.ClampMagnitude(rb.angularVelocity, maxAngularVelocity);
    }

    /// <summary>
    /// Stops the current autonomous spin permanently, without preventing
    /// future physical collisions from rotating the Rigidbody.
    /// </summary>
    public void ResetAngularVelocity() {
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

        solverIterations = Mathf.Max(1, solverIterations);
        solverVelocityIterations = Mathf.Max(1, solverVelocityIterations);
        maxDepenetrationVelocity = Mathf.Max(0.01f, maxDepenetrationVelocity);
    }
}
