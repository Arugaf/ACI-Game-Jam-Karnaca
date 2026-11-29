using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

public class PhysicsObjectDiagnostics : MonoBehaviour {
    [SerializeField] private string diagnosticLabel = "Physics Object";

    private static readonly BindingFlags PrivateInstance =
        BindingFlags.Instance | BindingFlags.NonPublic;

    [ContextMenu("Dump Physics Diagnostics")]
    public void DumpDiagnostics() {
        Dump(diagnosticLabel);
    }

    public void Dump(string label) {
        StringBuilder sb = new StringBuilder(8192);

        sb.AppendLine();
        sb.AppendLine("==================================================");
        sb.AppendLine($"PHYSICS DIAGNOSTICS: {label}");
        sb.AppendLine($"Object: {gameObject.name}");
        sb.AppendLine($"Time: {Time.time:F3} | FixedTime: {Time.fixedTime:F3}");
        sb.AppendLine("==================================================");

        AppendTransformHierarchy(sb);
        AppendRigidbodies(sb);
        AppendColliders(sb);
        AppendZeroGravityObject(sb);

        sb.AppendLine("==================================================");

        Debug.Log(sb.ToString(), this);
    }

    private void AppendTransformHierarchy(StringBuilder sb) {
        sb.AppendLine();
        sb.AppendLine("--- TRANSFORM HIERARCHY ---");

        Transform[] transforms = GetComponentsInChildren<Transform>(true);

        foreach (Transform t in transforms) {
            sb.AppendLine($"Transform: {GetPath(t)}");
            sb.AppendLine($"  Active: {t.gameObject.activeInHierarchy}");
            sb.AppendLine($"  Position: {t.position}");
            sb.AppendLine($"  Rotation: {t.rotation.eulerAngles}");
            sb.AppendLine($"  LocalScale: {t.localScale}");
            sb.AppendLine($"  LossyScale: {t.lossyScale}");
            sb.AppendLine($"  Parent: {(t.parent != null ? GetPath(t.parent) : "<none>")}");
        }
    }

    private void AppendRigidbodies(StringBuilder sb) {
        sb.AppendLine();
        sb.AppendLine("--- RIGIDBODIES ---");

        HashSet<Rigidbody> bodies = new HashSet<Rigidbody>();

        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>(true))
            bodies.Add(rb);

        Transform current = transform.parent;

        while (current != null) {
            Rigidbody rb = current.GetComponent<Rigidbody>();

            if (rb != null)
                bodies.Add(rb);

            current = current.parent;
        }

        if (bodies.Count == 0) {
            sb.AppendLine("No Rigidbody found.");
            return;
        }

        foreach (Rigidbody rb in bodies) {
            sb.AppendLine($"Rigidbody: {GetPath(rb.transform)}");
            sb.AppendLine($"  Mass: {rb.mass}");
            sb.AppendLine($"  IsKinematic: {rb.isKinematic}");
            sb.AppendLine($"  UseGravity: {rb.useGravity}");
            sb.AppendLine($"  DetectCollisions: {rb.detectCollisions}");
            sb.AppendLine($"  LinearVelocity: {rb.linearVelocity}");
            sb.AppendLine($"  AngularVelocity: {rb.angularVelocity}");
            sb.AppendLine($"  LinearDamping: {rb.linearDamping}");
            sb.AppendLine($"  AngularDamping: {rb.angularDamping}");
            sb.AppendLine($"  CollisionDetection: {rb.collisionDetectionMode}");
            sb.AppendLine($"  Interpolation: {rb.interpolation}");
            sb.AppendLine($"  Constraints: {rb.constraints}");
            sb.AppendLine($"  SolverIterations: {rb.solverIterations}");
            sb.AppendLine($"  SolverVelocityIterations: {rb.solverVelocityIterations}");
            sb.AppendLine($"  MaxDepenetrationVelocity: {rb.maxDepenetrationVelocity}");
            sb.AppendLine($"  MaxAngularVelocity: {rb.maxAngularVelocity}");
            sb.AppendLine($"  CenterOfMass: {rb.centerOfMass}");
            sb.AppendLine($"  WorldCenterOfMass: {rb.worldCenterOfMass}");
            sb.AppendLine($"  InertiaTensor: {rb.inertiaTensor}");
            sb.AppendLine($"  InertiaTensorRotation: {rb.inertiaTensorRotation.eulerAngles}");
            sb.AppendLine($"  Sleeping: {rb.IsSleeping()}");
        }
    }

    private void AppendColliders(StringBuilder sb) {
        sb.AppendLine();
        sb.AppendLine("--- COLLIDERS ---");

        Collider[] colliders = GetComponentsInChildren<Collider>(true);

        if (colliders.Length == 0) {
            sb.AppendLine("No colliders found.");
            return;
        }

        foreach (Collider col in colliders) {
            Rigidbody attachedBody = col.attachedRigidbody;

            sb.AppendLine($"Collider: {GetPath(col.transform)}");
            sb.AppendLine($"  Type: {col.GetType().Name}");
            sb.AppendLine($"  Enabled: {col.enabled}");
            sb.AppendLine($"  IsTrigger: {col.isTrigger}");
            sb.AppendLine($"  AttachedRigidbody: " +
                          (attachedBody != null ? GetPath(attachedBody.transform) : "<none>"));
            sb.AppendLine($"  BoundsCenter: {col.bounds.center}");
            sb.AppendLine($"  BoundsSize: {col.bounds.size}");

            if (col is BoxCollider box) {
                sb.AppendLine($"  BoxCenter: {box.center}");
                sb.AppendLine($"  BoxSize: {box.size}");
            }
            else if (col is SphereCollider sphere) {
                sb.AppendLine($"  SphereCenter: {sphere.center}");
                sb.AppendLine($"  SphereRadius: {sphere.radius}");
            }
            else if (col is CapsuleCollider capsule) {
                sb.AppendLine($"  CapsuleCenter: {capsule.center}");
                sb.AppendLine($"  CapsuleRadius: {capsule.radius}");
                sb.AppendLine($"  CapsuleHeight: {capsule.height}");
                sb.AppendLine($"  CapsuleDirection: {capsule.direction}");
            }
            else if (col is MeshCollider mesh) {
                sb.AppendLine($"  Mesh: {(mesh.sharedMesh != null ? mesh.sharedMesh.name : "<none>")}");
                sb.AppendLine($"  Convex: {mesh.convex}");
            }
        }
    }

    private void AppendZeroGravityObject(StringBuilder sb) {
        sb.AppendLine();
        sb.AppendLine("--- ZERO GRAVITY OBJECT ---");

        ZeroGravityObject zeroG = GetComponent<ZeroGravityObject>();

        if (zeroG == null) {
            sb.AppendLine("ZeroGravityObject not found on this GameObject.");
            return;
        }

        sb.AppendLine($"Component: {zeroG.GetType().Name}");
        sb.AppendLine($"  Enabled: {zeroG.enabled}");
        sb.AppendLine($"  IsGrabbed: {zeroG.IsGrabbed}");
        sb.AppendLine($"  RotationPermanentlyStopped: {zeroG.RotationPermanentlyStopped}");

        AppendPrivateField(sb, zeroG, "randomizeInitialRotation");
        AppendPrivateField(sb, zeroG, "initialAngularVelocity");
        AppendPrivateField(sb, zeroG, "randomRotationSpeed");

        AppendPrivateField(sb, zeroG, "maxAngularVelocity");
        AppendPrivateField(sb, zeroG, "angularDamping");

        AppendPrivateField(sb, zeroG, "maxLinearSpeed");
        AppendPrivateField(sb, zeroG, "cameraRepulsionMaxSpeed");
        AppendPrivateField(sb, zeroG, "linearDamping");
        AppendPrivateField(sb, zeroG, "maxDisplacement");
        AppendPrivateField(sb, zeroG, "boundarySpring");

        AppendPrivateField(sb, zeroG, "playerCamera");
        AppendPrivateField(sb, zeroG, "minimumCameraDistance");
        AppendPrivateField(sb, zeroG, "cameraRepulsionStrength");
        AppendPrivateField(sb, zeroG, "maxCameraRepulsionAcceleration");

        AppendPrivateField(sb, zeroG, "logCollisionDiagnostics");

        AppendPrivateField(sb, zeroG, "solverIterations");
        AppendPrivateField(sb, zeroG, "solverVelocityIterations");
        AppendPrivateField(sb, zeroG, "maxDepenetrationVelocity");

        AppendPrivateField(sb, zeroG, "restPosition");
    }

    private static void AppendPrivateField(
        StringBuilder sb,
        object target,
        string fieldName) {
        FieldInfo field = target.GetType().GetField(
            fieldName,
            PrivateInstance
        );

        if (field == null) {
            sb.AppendLine($"  {fieldName}: <FIELD NOT FOUND>");
            return;
        }

        object value = field.GetValue(target);

        if (value is Camera camera) {
            sb.AppendLine(
                $"  {fieldName}: {(camera != null ? camera.name : "<null>")}"
            );

            if (camera != null)
                sb.AppendLine($"    CameraPosition: {camera.transform.position}");

            return;
        }

        sb.AppendLine($"  {fieldName}: {value ?? "<null>"}");
    }

    private static string GetPath(Transform t) {
        if (t == null)
            return "<null>";

        string path = t.name;
        Transform parent = t.parent;

        while (parent != null) {
            path = parent.name + "/" + path;
            parent = parent.parent;
        }

        return path;
    }
}