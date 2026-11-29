using UnityEngine;

/// <summary>
/// Owns the shared Rigidbody of an assembled satellite and detaches child
/// SatellitePartState objects into independent zero-gravity rigidbodies.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class SatelliteAssembly : MonoBehaviour {
    [Header("References")] [SerializeField]
    private Rigidbody assemblyRigidbody;

    [SerializeField] private ZeroGravityObject assemblyZeroGravity;
    [SerializeField] private ObjectHighlight assemblyHighlight;

    [Header("Detached Part Physics")]
    [Tooltip("Mass assigned to every detached part. Tune per part later if needed.")]
    [SerializeField, Min(0.01f)]
    private float detachedPartMass = 1f;

    [Tooltip("If enabled, detached parts collide with the remaining satellite and other parts.")] [SerializeField]
    private bool enableDetachedCollisions = true;

    [Header("Post-Separation Motion Limits")]
    [Tooltip("Maximum speed of a detached part after separation, in metres per second.")]
    [SerializeField, Min(0.01f)]
    private float detachedMaxLinearSpeed = 3f;

    [Tooltip("Maximum distance a detached part may drift from its new rest position.")] [SerializeField, Min(0f)]
    private float detachedMaxDisplacement = 4f;

    [Tooltip("Restoring spring strength for detached parts. Lower values allow them to drift farther.")]
    [SerializeField, Min(0f)]
    private float detachedBoundarySpring = 1.5f;

    [Tooltip("Maximum speed of the remaining satellite after a part is detached.")] [SerializeField, Min(0.01f)]
    private float assemblyMaxLinearSpeedAfterSeparation = 1.5f;

    [Tooltip("Maximum drift distance of the remaining satellite after a part is detached.")] [SerializeField, Min(0f)]
    private float assemblyMaxDisplacementAfterSeparation = 2f;

    [Tooltip("Restoring spring strength of the remaining satellite after separation.")] [SerializeField, Min(0f)]
    private float assemblyBoundarySpringAfterSeparation = 1.5f;

    private void Awake() {
        if (assemblyRigidbody == null)
            assemblyRigidbody = GetComponent<Rigidbody>();

        if (assemblyZeroGravity == null)
            assemblyZeroGravity = GetComponent<ZeroGravityObject>();

        if (assemblyHighlight == null)
            assemblyHighlight = GetComponent<ObjectHighlight>();

        if (assemblyRigidbody == null)
            Debug.LogError($"[{nameof(SatelliteAssembly)}] Missing Rigidbody on {name}.", this);

        if (assemblyZeroGravity == null)
            Debug.LogError($"[{nameof(SatelliteAssembly)}] Missing ZeroGravityObject on {name}.", this);

        if (assemblyHighlight == null)
            Debug.LogError($"[{nameof(SatelliteAssembly)}] Missing ObjectHighlight on {name}.", this);
    }

    public bool CanDetach(SatellitePartState part) {
        if (part == null || assemblyRigidbody == null)
            return false;

        if (!part.transform.IsChildOf(transform))
            return false;

        if (part.GetComponent<Rigidbody>() != null ||
            part.GetComponent<ZeroGravityObject>() != null) {
            Debug.LogWarning(
                $"Cannot detach {part.name}: remove its Rigidbody and ZeroGravityObject while it is assembled.",
                part
            );
            return false;
        }

        return true;
    }

    /// <summary>
    /// Separates a part and applies equal/opposite impulses at the same world
    /// point, producing both translation and torque on the two bodies.
    /// </summary>
    public Rigidbody DetachPart(
        SatellitePartState part,
        Vector3 pullDirection,
        Vector3 worldApplicationPoint,
        float impulseMagnitude) {
        if (!CanDetach(part))
            return null;

        if (assemblyRigidbody.isKinematic) {
            Debug.LogWarning(
                $"[{nameof(SatelliteAssembly)}] The assembly must be dynamic before applying separation impulses.",
                this
            );
            return null;
        }

        if (pullDirection.sqrMagnitude < 0.0001f)
            pullDirection = (part.transform.position - transform.position).normalized;

        if (pullDirection.sqrMagnitude < 0.0001f)
            pullDirection = transform.right;

        pullDirection.Normalize();
        impulseMagnitude = Mathf.Max(0f, impulseMagnitude);

        // Remove the assembly highlight before changing hierarchy so the new
        // part highlight can cache its unmodified material colors.
        if (assemblyHighlight != null)
            assemblyHighlight.SetHighlighted(false);

        Vector3 partPosition = part.transform.position;
        Quaternion partRotation = part.transform.rotation;
        Vector3 inheritedVelocity = assemblyRigidbody.GetPointVelocity(worldApplicationPoint);
        Vector3 inheritedAngularVelocity = assemblyRigidbody.angularVelocity;

        // A child Collider stops belonging to the assembly's compound collider
        // as soon as the part is reparented out of the assembly hierarchy.
        part.transform.SetParent(null, true);
        part.transform.SetPositionAndRotation(partPosition, partRotation);
        Physics.SyncTransforms();

        Rigidbody detachedBody = part.gameObject.AddComponent<Rigidbody>();
        detachedBody.mass = detachedPartMass;
        detachedBody.useGravity = false;
        detachedBody.isKinematic = false;
        detachedBody.interpolation = RigidbodyInterpolation.Interpolate;
        detachedBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        detachedBody.solverIterations = assemblyRigidbody.solverIterations;
        detachedBody.solverVelocityIterations = assemblyRigidbody.solverVelocityIterations;
        detachedBody.maxDepenetrationVelocity = assemblyRigidbody.maxDepenetrationVelocity;
        detachedBody.linearVelocity = inheritedVelocity;
        detachedBody.angularVelocity = assemblyRigidbody.angularVelocity;

        ZeroGravityObject detachedZeroGravity =
            part.gameObject.AddComponent<ZeroGravityObject>();

        if (assemblyZeroGravity != null)
            detachedZeroGravity.CopyConfigurationFrom(assemblyZeroGravity);

        // The assembled satellite normally has a deliberately tiny movement
        // envelope. Do not copy that envelope unchanged to separated bodies:
        // it would clamp the impulse and pull both objects back almost at once.
        detachedZeroGravity.ConfigureMotionLimits(
            detachedMaxLinearSpeed,
            detachedMaxDisplacement,
            detachedBoundarySpring
        );

        if (assemblyZeroGravity != null) {
            assemblyZeroGravity.ConfigureMotionLimits(
                assemblyMaxLinearSpeedAfterSeparation,
                assemblyMaxDisplacementAfterSeparation,
                assemblyBoundarySpringAfterSeparation
            );
        }

        detachedBody.linearVelocity = inheritedVelocity;
        detachedBody.angularVelocity = inheritedAngularVelocity;

        // Give the separated part its own independent highlight root.
        ObjectHighlight detachedHighlight =
            part.GetComponent<ObjectHighlight>();

        if (detachedHighlight == null)
            detachedHighlight = part.gameObject.AddComponent<ObjectHighlight>();
        else
            detachedHighlight.RefreshRenderers();

        detachedHighlight.SetHighlightColor(part.HighlightColor);

        if (assemblyHighlight != null)
            assemblyHighlight.RefreshRenderers();

        if (!enableDetachedCollisions)
            IgnoreCollisionsWithAssembly(part, true);

        Physics.SyncTransforms();

        assemblyRigidbody.ResetInertiaTensor();
        detachedBody.ResetInertiaTensor();

        Debug.Log(
            $"ASSEMBLY: mass={assemblyRigidbody.mass}, " +
            $"COM={assemblyRigidbody.worldCenterOfMass}, " +
            $"inertia={assemblyRigidbody.inertiaTensor}, " +
            $"angularVelocity={assemblyRigidbody.angularVelocity}"
        );

        Debug.Log(
            $"DETACHED: mass={detachedBody.mass}, " +
            $"COM={detachedBody.worldCenterOfMass}, " +
            $"inertia={detachedBody.inertiaTensor}, " +
            $"angularVelocity={detachedBody.angularVelocity}"
        );

        Vector3 impulse = pullDirection * impulseMagnitude;

        // Newton's third law: equal impulses, opposite directions. Applying
        // them at the same world point also generates the corresponding torque.
        detachedBody.AddForceAtPosition(impulse, worldApplicationPoint, ForceMode.Impulse);
        assemblyRigidbody.AddForceAtPosition(-impulse, worldApplicationPoint, ForceMode.Impulse);

        Debug.Log($"Detached satellite part: {part.name}", part);
        return detachedBody;
    }

    private void IgnoreCollisionsWithAssembly(SatellitePartState part, bool ignore) {
        Collider[] partColliders = part.GetComponentsInChildren<Collider>(true);
        Collider[] assemblyColliders = GetComponentsInChildren<Collider>(true);

        foreach (Collider partCollider in partColliders) {
            foreach (Collider assemblyCollider in assemblyColliders) {
                if (partCollider == null || assemblyCollider == null ||
                    partCollider == assemblyCollider)
                    continue;

                Physics.IgnoreCollision(partCollider, assemblyCollider, ignore);
            }
        }
    }

    private void OnValidate() {
        detachedPartMass = Mathf.Max(0.01f, detachedPartMass);
        detachedMaxLinearSpeed = Mathf.Max(0.01f, detachedMaxLinearSpeed);
        detachedMaxDisplacement = Mathf.Max(0f, detachedMaxDisplacement);
        detachedBoundarySpring = Mathf.Max(0f, detachedBoundarySpring);
        assemblyMaxLinearSpeedAfterSeparation = Mathf.Max(0.01f, assemblyMaxLinearSpeedAfterSeparation);
        assemblyMaxDisplacementAfterSeparation = Mathf.Max(0f, assemblyMaxDisplacementAfterSeparation);
        assemblyBoundarySpringAfterSeparation = Mathf.Max(0f, assemblyBoundarySpringAfterSeparation);
    }
}
