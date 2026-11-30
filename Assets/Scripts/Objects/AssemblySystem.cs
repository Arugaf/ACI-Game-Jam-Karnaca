using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Owns the connection graph and physical compound-body groups.
/// This system never searches for or connects nearby sockets on its own.
/// TryCreateConnection is called only by the explicit Alt+LMB interaction.
/// </summary>
[DisallowMultipleComponent]
public sealed class AssemblySystem : MonoBehaviour {
    [Header("Part physics defaults")] [SerializeField, Min(0.01f)]
    private float defaultPartMass = 1f;

    [SerializeField] private bool addMissingHighlights = true;

    [Header("Snap geometry")] [SerializeField, Min(0f)]
    private float geometryPadding = 0.015f;

    [Header("Assembly Rules")] [SerializeField]
    private bool requireRepairedToConnect = false;

    private readonly List<AssemblyPart> parts = new List<AssemblyPart>();
    private readonly List<AssemblyConnection> connections = new List<AssemblyConnection>();
    private RealityManager realityManager;
    private float nextSnapDiagnosticTime;

    public IReadOnlyList<AssemblyPart> Parts => parts;
    public IReadOnlyList<AssemblyConnection> Connections => connections;

    public event Action<AssemblyConnection> ConnectionCreated;
    public event Action<AssemblyConnection> ConnectionBroken;

    public bool IsFullyAssembled {
        get {
            if (parts.Count == 0)
                return false;

            AssemblyPart start = null;

            foreach (AssemblyPart part in parts) {
                if (part != null) {
                    start = part;
                    break;
                }
            }

            if (start == null)
                return false;

            HashSet<AssemblyPart> visited = new HashSet<AssemblyPart>();
            Queue<AssemblyPart> queue = new Queue<AssemblyPart>();

            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0) {
                AssemblyPart current = queue.Dequeue();

                foreach (AssemblyConnection connection in connections) {
                    if (connection == null)
                        continue;

                    AssemblyPart next = connection.Other(current);

                    if (next == null || visited.Contains(next))
                        continue;

                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }

            return visited.Count == parts.Count;
        }
    }

    private void Awake() {
        realityManager = FindAnyObjectByType<RealityManager>();
        AssemblyPart[] found =
            FindObjectsByType<AssemblyPart>(FindObjectsInactive.Include);

        foreach (AssemblyPart part in found) RegisterPart(part);
        InitializeInitialGroups();
    }

    public void RegisterPart(AssemblyPart part) {
        if (part != null && !parts.Contains(part)) parts.Add(part);
    }

    private void InitializeInitialGroups() {
        foreach (AssemblyPart part in parts) {
            if (part == null) continue;
            Rigidbody body = part.GetComponent<Rigidbody>();
            ZeroGravityObject zeroG = part.GetComponent<ZeroGravityObject>();

            if (body == null) body = part.gameObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            if (zeroG == null) zeroG = part.gameObject.AddComponent<ZeroGravityObject>();
            if (part.GetComponent<AssemblyGroup>() == null)
                part.gameObject.AddComponent<AssemblyGroup>();

            if (addMissingHighlights && part.GetComponent<ObjectHighlight>() == null)
                part.gameObject.AddComponent<ObjectHighlight>();
        }
    }

    public AssemblyGroup GetGroup(AssemblyPart part) {
        if (part == null) return null;

        // During scene initialization several initial connections can be merged
        // in the same frame. Destroy(component) is deferred until the end of the
        // frame, so a previously merged child may temporarily still contain its
        // old AssemblyGroup component.
        //
        // GetComponentInParent returns the nearest marker, which can therefore
        // be stale. The physical group is represented by the OUTERMOST marker
        // in the ancestor chain: the marker on the current compound Rigidbody
        // root. Return the last marker found while walking toward the hierarchy
        // root.
        AssemblyGroup current = null;
        Transform node = part.transform;

        while (node != null) {
            AssemblyGroup candidate = node.GetComponent<AssemblyGroup>();
            if (candidate != null)
                current = candidate;

            node = node.parent;
        }

        return current;
    }

    public AssemblyGroup GetGroupFromCollider(Collider collider) {
        if (collider == null) return null;
        AssemblyPart part = collider.GetComponentInParent<AssemblyPart>();
        if (part != null) return GetGroup(part);
        return collider.GetComponentInParent<AssemblyGroup>();
    }

    public bool IsPartConnected(AssemblyPart part) {
        if (part == null)
            return false;

        foreach (AssemblyConnection edge in connections) {
            if (edge != null && edge.Connects(part))
                return true;
        }

        return false;
    }

    public bool IsPartRepaired(AssemblyPart part) {
        if (part == null)
            return false;

        Proto.ProtoPartMetadata meta = part.GetComponent<Proto.ProtoPartMetadata>();
        if (meta != null)
            return meta.IsRepaired;

        SatellitePartState state = part.GetComponent<SatellitePartState>();
        if (state != null) {
            if (realityManager == null)
                realityManager = FindAnyObjectByType<RealityManager>();

            return realityManager == null || state.IsRepaired(realityManager.CurrentReality);
        }

        return true;
    }

    private bool AreAllPartsRepaired(IEnumerable<AssemblyPart> groupParts) {
        if (groupParts == null)
            return false;

        bool hasRepairablePart = false;
        foreach (AssemblyPart part in groupParts) {
            if (part == null)
                continue;

            if (part.GetComponent<Proto.ProtoPartMetadata>() != null ||
                part.GetComponent<SatellitePartState>() != null)
                hasRepairablePart = true;

            if (!IsPartRepaired(part))
                return false;
        }

        return hasRepairablePart;
    }

    private void RefreshGroupMotionLock(AssemblyGroup group) {
        if (group == null || group.ZeroGravity == null)
            return;

        AssemblyPart[] groupParts = group.GetComponentsInChildren<AssemblyPart>(true);
        group.ZeroGravity.SetMotionLocked(AreAllPartsRepaired(groupParts));
    }

    /// <summary>
    /// Creates a scene-authored starting connection only when it satisfies
    /// the same socket compatibility, distance, orientation and geometry
    /// checks used by the runtime snap search.
    /// </summary>
    public bool TryCreateInitialConnection(
        AssemblySocket socketA,
        AssemblySocket socketB,
        out AssemblyConnection created) {
        created = null;

        if (socketA == null || socketB == null ||
            !socketA.IsCompatibleWith(socketB) ||
            !socketA.IsCloseEnough(socketB) ||
            !socketA.IsAlignedWith(socketB))
            return false;

        AssemblyPart partA = socketA.GetComponentInParent<AssemblyPart>();
        AssemblyPart partB = socketB.GetComponentInParent<AssemblyPart>();
        AssemblyGroup groupA = GetGroup(partA);
        AssemblyGroup groupB = GetGroup(partB);

        if (partA == null || partB == null ||
            groupA == null || groupB == null || groupA == groupB)
            return false;

        if (!IsCandidateGeometryClear(groupA, groupB, socketA, socketB))
            return false;

        return TryCreateConnection(socketA, socketB, out created, allowUnrepaired: true);
    }


    public bool HasNearbySocketPair(AssemblyGroup movingGroup) {
        if (movingGroup == null)
            return false;

        List<AssemblySocket> movingSockets = GetSocketsInGroup(movingGroup);

        foreach (AssemblySocket source in movingSockets) {
            if (source == null)
                continue;

            foreach (AssemblyPart part in parts) {
                if (part == null)
                    continue;

                AssemblyGroup otherGroup = GetGroup(part);

                if (otherGroup == null || otherGroup == movingGroup)
                    continue;

                foreach (AssemblySocket target in part.Sockets) {
                    if (target == null)
                        continue;

                    float distance = Vector3.Distance(
                        source.Position, target.Position);

                    float allowedDistance = Mathf.Min(
                        source.SnapDistance, target.SnapDistance);

                    if (distance <= allowedDistance)
                        return true;
                }
            }
        }

        return false;
    }


    public bool TryCreateConnection(
        AssemblySocket movingSocket,
        AssemblySocket targetSocket,
        out AssemblyConnection created,
        bool allowUnrepaired = false) {
        created = null;

        if (movingSocket == null || targetSocket == null ||
            !movingSocket.IsCompatibleWith(targetSocket))
            return false;

        AssemblyPart movingPart = movingSocket.GetComponentInParent<AssemblyPart>();
        AssemblyPart targetPart = targetSocket.GetComponentInParent<AssemblyPart>();
        if (requireRepairedToConnect && !allowUnrepaired &&
            (!IsPartRepaired(movingPart) || !IsPartRepaired(targetPart)))
            return false;

        AssemblyGroup movingGroup = GetGroup(movingPart);
        AssemblyGroup targetGroup = GetGroup(targetPart);

        Debug.Log(
            $"[ASSEMBLY DIAG][CREATE CONNECTION RESOLVE] " +
            $"MovingSocket='{movingSocket.name}' MovingPart='{(movingPart != null ? movingPart.name : "<null>")}' " +
            $"TargetSocket='{targetSocket.name}' TargetPart='{(targetPart != null ? targetPart.name : "<null>")}' | " +
            $"MovingGroup='{(movingGroup != null ? movingGroup.name : "<null>")}' " +
            $"TargetGroup='{(targetGroup != null ? targetGroup.name : "<null>")}'");

        if (movingPart == null || targetPart == null ||
            movingGroup == null || targetGroup == null ||
            movingGroup == targetGroup)
            return false;

        AssemblyConnection edge = new AssemblyConnection(movingSocket, targetSocket);
        if (!edge.Activate()) return false;

        connections.Add(edge);
        MergeGroups(movingGroup, targetGroup);
        created = edge;
        ConnectionCreated?.Invoke(edge);
        return true;
    }

    public bool TryBreakConnection(
        AssemblyConnection connection,
        Vector3 pullDirection,
        Vector3 worldPoint,
        float impulse) {
        if (connection == null || !connections.Contains(connection))
            return false;

        AssemblyGroup oldGroup = GetGroup(connection.PartA);
        if (oldGroup == null || oldGroup != GetGroup(connection.PartB))
            return false;

        Rigidbody oldBody = oldGroup.Body;
        ZeroGravityObject oldZeroG = oldGroup.ZeroGravity;
        bool oldMotionLocked = oldZeroG != null && oldZeroG.IsMotionLocked;
        if (oldBody == null || (oldBody.isKinematic && !oldMotionLocked)) return false;

        Vector3 oldAngular = oldBody.isKinematic ? Vector3.zero : oldBody.angularVelocity;
        Vector3 oldLinearAtPoint = oldBody.isKinematic ? Vector3.zero : oldBody.GetPointVelocity(worldPoint);
        float oldMass = oldBody.mass;
        Vector3 oldCom = oldBody.worldCenterOfMass;

        connection.Deactivate();
        connections.Remove(connection);

        List<HashSet<AssemblyPart>> components = GetConnectedComponents(oldGroup);
        if (components.Count < 2) {
            // The removed edge was part of a cycle. The graph changed, but
            // another path still keeps every part in one rigid component.
            ConnectionBroken?.Invoke(connection);
            return true;
        }

        AssemblyPart oldRootPart = oldGroup.RootPart;
        HashSet<AssemblyPart> retained = FindComponentContaining(components, oldRootPart);
        if (retained == null) retained = components[0];

        // Save the physical settings before any old group component is removed.
        float massPerPart = oldMass / Mathf.Max(1, CountPartsInGroup(oldGroup));
        foreach (HashSet<AssemblyPart> component in components) {
            if (component == retained) continue;
            AssemblyPart newRootPart = ChooseRoot(component);
            if (newRootPart == null) continue;

            Transform newRoot = newRootPart.transform;
            newRoot.SetParent(null, true);

            foreach (AssemblyPart part in component) {
                if (part == null || part == newRootPart) continue;
                part.transform.SetParent(newRoot, true);
            }

            bool componentLocked = AreAllPartsRepaired(component);
            Rigidbody newBody = newRoot.GetComponent<Rigidbody>();
            if (newBody == null) newBody = newRoot.gameObject.AddComponent<Rigidbody>();
            CopyBodySettings(oldBody, newBody);
            newBody.mass = Mathf.Max(0.01f, massPerPart * component.Count);
            newBody.isKinematic = componentLocked;
            newBody.useGravity = false;

            ZeroGravityObject newZeroG = newRoot.GetComponent<ZeroGravityObject>();
            if (newZeroG == null) newZeroG = newRoot.gameObject.AddComponent<ZeroGravityObject>();
            if (oldZeroG != null) newZeroG.CopyConfigurationFrom(oldZeroG);
            newZeroG.SetMotionLocked(componentLocked);
            if (newRoot.GetComponent<AssemblyGroup>() == null)
                newRoot.gameObject.AddComponent<AssemblyGroup>();
            if (addMissingHighlights && newRoot.GetComponent<ObjectHighlight>() == null)
                newRoot.gameObject.AddComponent<ObjectHighlight>();

            if (!componentLocked) {
                newBody.ResetInertiaTensor();
                newBody.linearVelocity = oldBody.isKinematic
                    ? Vector3.zero
                    : oldBody.GetPointVelocity(newBody.worldCenterOfMass);
                newBody.angularVelocity = oldAngular;
                newBody.WakeUp();
            }
        }

        // Move the parts belonging to the retained component back under its root.
        foreach (AssemblyPart part in retained) {
            if (part == null || part == oldRootPart) continue;
            part.transform.SetParent(oldRootPart.transform, true);
        }

        // The original Rigidbody remains on the retained root.
        bool retainedLocked = AreAllPartsRepaired(retained);
        oldBody.mass = Mathf.Max(0.01f, massPerPart * retained.Count);
        if (oldZeroG != null)
            oldZeroG.SetMotionLocked(retainedLocked);
        else
            oldBody.isKinematic = retainedLocked;

        if (!oldBody.isKinematic) {
            oldBody.ResetInertiaTensor();
            oldBody.linearVelocity = oldLinearAtPoint;
            oldBody.angularVelocity = oldAngular;
            oldBody.WakeUp();
        }

        if (pullDirection.sqrMagnitude < 0.0001f)
            pullDirection = connection.A != null ? connection.A.transform.forward : transform.right;
        pullDirection.Normalize();

        Vector3 separationImpulse = pullDirection * Mathf.Max(0f, impulse);
        if (!oldBody.isKinematic)
            oldBody.AddForceAtPosition(-separationImpulse, worldPoint, ForceMode.Impulse);

        AssemblyPart detachedRoot = null;
        foreach (HashSet<AssemblyPart> component in components) {
            if (component != retained) {
                detachedRoot = ChooseRoot(component);
                break;
            }
        }

        if (detachedRoot != null) {
            Rigidbody detachedBody = detachedRoot.GetComponent<Rigidbody>();
            if (detachedBody != null) {
                if (!detachedBody.isKinematic) {
                    detachedBody.AddForceAtPosition(separationImpulse, worldPoint, ForceMode.Impulse);
                }
                else {
                    detachedRoot.transform.position += pullDirection * 0.25f;
                    detachedBody.position = detachedRoot.transform.position;
                }
            }
        }

        Physics.SyncTransforms();
        ConnectionBroken?.Invoke(connection);
        return true;
    }

    private void MergeGroups(AssemblyGroup moving, AssemblyGroup target) {
        if (moving == null || target == null || moving == target)
            return;

        Rigidbody movingBody = moving.Body;
        Rigidbody targetBody = target.Body;

        if (movingBody == null || targetBody == null)
            return;

        Debug.Log(
            $"[ASSEMBLY DIAG][MERGE BEFORE] " +
            $"MovingGroup='{moving.name}' MovingRoot='{moving.transform.root.name}' " +
            $"MovingPosition={moving.transform.position} MovingBodyPosition={movingBody.position} " +
            $"MovingKinematic={movingBody.isKinematic} MovingMass={movingBody.mass:F3} | " +
            $"TargetGroup='{target.name}' TargetRoot='{target.transform.root.name}' " +
            $"TargetPosition={target.transform.position} TargetBodyPosition={targetBody.position} " +
            $"TargetKinematic={targetBody.isKinematic} TargetMass={targetBody.mass:F3}",
            target);

        // The target is the receiving group and remains the physical root.
        // Preserve its motion. The moving group is under direct player control
        // during snapping, so its Rigidbody velocity is not a meaningful
        // physical velocity to average into the result.
        bool targetWasKinematic = targetBody.isKinematic;
        Vector3 targetLinearVelocity = targetWasKinematic ? Vector3.zero : targetBody.linearVelocity;
        Vector3 targetAngularVelocity = targetWasKinematic ? Vector3.zero : targetBody.angularVelocity;
        float combinedMass = targetBody.mass + movingBody.mass;

        Transform movingRoot = moving.transform;

        // Destroy(component) is deferred until the end of the frame. Disable
        // the redundant source physics immediately so two active Rigidbodies
        // cannot simulate as nested bodies during the remainder of this frame.
        if (!movingBody.isKinematic) {
            movingBody.linearVelocity = Vector3.zero;
            movingBody.angularVelocity = Vector3.zero;
        }

        movingBody.detectCollisions = false;
        movingBody.isKinematic = true;

        ZeroGravityObject sourceZeroGravity = moving.ZeroGravity;
        if (sourceZeroGravity != null)
            sourceZeroGravity.enabled = false;

        moving.enabled = false;

        // Keep the inserting group at its snapped world pose and make all its
        // colliders part of the target Rigidbody's compound collider.
        movingRoot.SetParent(target.transform, true);

        // Keep ObjectHighlight on the former group root. It still belongs to
        // that AssemblyPart and must retain its configured highlight color.

        Destroy(moving);
        if (sourceZeroGravity != null)
            Destroy(sourceZeroGravity);
        Destroy(movingBody);

        targetBody.mass = Mathf.Max(0.01f, combinedMass);
        RefreshGroupMotionLock(target);
        if (!targetBody.isKinematic) {
            targetBody.ResetInertiaTensor();

            // Do not inject an impulse or average the grabbed body's stale
            // kinematic velocity. The receiving group's motion is authoritative.
            targetBody.linearVelocity = targetLinearVelocity;
            targetBody.angularVelocity = targetAngularVelocity;
            targetBody.WakeUp();
        }

        Physics.SyncTransforms();

        Debug.Log(
            $"[ASSEMBLY DIAG][MERGE AFTER] " +
            $"TargetGroup='{target.name}' TargetRoot='{target.transform.root.name}' " +
            $"TargetPosition={target.transform.position} TargetBodyPosition={targetBody.position} " +
            $"TargetKinematic={targetBody.isKinematic} TargetMass={targetBody.mass:F3} " +
            $"TargetVelocity={targetBody.linearVelocity} TargetAngularVelocity={targetBody.angularVelocity} | " +
            $"MovingRootParent='{movingRoot.parent?.name}' " +
            $"MovingRootPosition={movingRoot.position}",
            target);
    }

    public List<AssemblySocket> GetSocketsInGroup(AssemblyGroup group) {
        List<AssemblySocket> result = new List<AssemblySocket>();
        if (group == null) return result;
        AssemblyPart[] groupParts = group.GetComponentsInChildren<AssemblyPart>(true);
        foreach (AssemblyPart part in groupParts)
            if (part != null)
                result.AddRange(part.Sockets);
        return result;
    }

    public bool IsCandidateGeometryClear(
        AssemblyGroup movingGroup,
        AssemblyGroup targetGroup,
        AssemblySocket movingSocket,
        AssemblySocket targetSocket) {
        if (movingGroup == null || targetGroup == null ||
            movingSocket == null || targetSocket == null)
            return false;

        Quaternion desiredSocketRotation =
            Quaternion.LookRotation(-targetSocket.Forward, targetSocket.Up);
        Quaternion deltaRotation =
            desiredSocketRotation * Quaternion.Inverse(movingSocket.transform.rotation);
        Vector3 candidateRootPosition =
            targetSocket.Position + deltaRotation * (movingGroup.transform.position - movingSocket.Position);

        Collider[] sourceColliders = movingGroup.GetComponentsInChildren<Collider>(true);
        HashSet<Collider> ignored = new HashSet<Collider>(
            targetGroup.GetComponentsInChildren<Collider>(true));

        foreach (Collider source in sourceColliders) {
            if (source == null || source.isTrigger) continue;

            Bounds bounds = source.bounds;
            Vector3 candidateCenter =
                candidateRootPosition + deltaRotation * (bounds.center - movingGroup.transform.position);
            Quaternion candidateRotation = deltaRotation * source.transform.rotation;
            Vector3 halfExtents = bounds.extents + Vector3.one * geometryPadding;

            Collider[] overlaps = Physics.OverlapBox(
                candidateCenter, halfExtents, candidateRotation,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);

            foreach (Collider overlap in overlaps) {
                if (overlap == null || overlap == source || ignored.Contains(overlap))
                    continue;
                if (overlap.transform.IsChildOf(movingGroup.transform))
                    continue;

                Debug.Log(
                    $"[ASSEMBLY DIAG][GEOMETRY BLOCKED] " +
                    $"MovingGroup='{movingGroup.name}' TargetGroup='{targetGroup.name}' | " +
                    $"SourceCollider='{source.name}' SourcePart='{source.GetComponentInParent<AssemblyPart>()?.name}' | " +
                    $"BlockingCollider='{overlap.name}' BlockingPart='{overlap.GetComponentInParent<AssemblyPart>()?.name}' " +
                    $"BlockingRoot='{overlap.transform.root.name}' | " +
                    $"CandidateCenter={candidateCenter} CandidateRotation={candidateRotation.eulerAngles}",
                    overlap);
                return false;
            }
        }

        return true;
    }

    public bool TryGetSnapCandidate(
        AssemblyGroup movingGroup,
        out AssemblySocket movingSocket,
        out AssemblySocket targetSocket) {
        movingSocket = null;
        targetSocket = null;

        if (movingGroup == null) {
            Debug.LogWarning("[ASSEMBLY DIAG][CANDIDATE SEARCH] Moving group is NULL.");
            return false;
        }

        // Limit summary output to four times per second while the user holds Alt.
        bool logThisSearch = Time.unscaledTime >= nextSnapDiagnosticTime;
        if (logThisSearch)
            nextSnapDiagnosticTime = Time.unscaledTime + 0.25f;

        List<AssemblySocket> movingSockets = GetSocketsInGroup(movingGroup);
        float bestDistance = float.PositiveInfinity;
        int compatiblePairs = 0;
        int withinDistancePairs = 0;
        int alignedPairs = 0;
        int geometryClearPairs = 0;

        if (logThisSearch) {
            Debug.Log(
                $"[ASSEMBLY DIAG][CANDIDATE SEARCH] MovingGroup='{movingGroup.name}' " +
                $"Sockets={movingSockets.Count} RegisteredParts={parts.Count}");
        }

        foreach (AssemblySocket source in movingSockets) {
            if (source == null) continue;

            AssemblyPart sourcePart = source.GetComponentInParent<AssemblyPart>();
            if (requireRepairedToConnect && !IsPartRepaired(sourcePart)) {
                if (logThisSearch)
                    Debug.Log(
                        $"[ASSEMBLY DIAG][SOURCE REJECTED] Socket='{source.name}' reason=UNREPAIRED");
                continue;
            }

            if (source.IsOccupied) {
                if (logThisSearch)
                    Debug.Log(
                        $"[ASSEMBLY DIAG][SOURCE REJECTED] Socket='{source.name}' reason=OCCUPIED");
                continue;
            }

            foreach (AssemblyPart part in parts) {
                if (part == null) continue;

                if (requireRepairedToConnect && !IsPartRepaired(part)) {
                    if (logThisSearch)
                        Debug.Log(
                            $"[ASSEMBLY DIAG][TARGET REJECTED] Part='{part.name}' reason=UNREPAIRED");
                    continue;
                }

                AssemblyGroup otherGroup = GetGroup(part);
                if (otherGroup == null || otherGroup == movingGroup) continue;

                foreach (AssemblySocket target in part.Sockets) {
                    if (target == null) continue;

                    bool compatible = source.IsCompatibleWith(target);
                    if (!compatible) {
                        if (logThisSearch && (target.IsOccupied || source.IsOccupied)) {
                            Debug.Log(
                                $"[ASSEMBLY DIAG][PAIR REJECTED] Source='{source.name}' " +
                                $"Target='{target.name}' reason=OCCUPIED " +
                                $"SourceOccupied={source.IsOccupied} TargetOccupied={target.IsOccupied}");
                        }

                        continue;
                    }

                    compatiblePairs++;

                    float distance = Vector3.Distance(source.Position, target.Position);
                    float allowed = Mathf.Min(source.SnapDistance, target.SnapDistance);
                    if (distance > allowed) {
                        if (logThisSearch && distance <= allowed * 2.5f) {
                            Debug.Log(
                                $"[ASSEMBLY DIAG][PAIR REJECTED] Source='{source.name}' " +
                                $"Target='{target.name}' reason=TOO_FAR " +
                                $"Distance={distance:F4} Allowed={allowed:F4}");
                        }

                        continue;
                    }

                    withinDistancePairs++;

                    bool aligned = source.IsAlignedWith(target);
                    if (!aligned) {
                        if (logThisSearch) {
                            Debug.Log(
                                $"[ASSEMBLY DIAG][PAIR REJECTED] Source='{source.name}' " +
                                $"Target='{target.name}' reason=NOT_ALIGNED " +
                                $"Angle={Vector3.Angle(source.Forward, -target.Forward):F2} " +
                                $"AllowedAngle={Mathf.Min(source.MaxAngleError, target.MaxAngleError):F2}");
                        }

                        continue;
                    }

                    alignedPairs++;

                    if (distance >= bestDistance) continue;

                    bool geometryClear = IsCandidateGeometryClear(
                        movingGroup, otherGroup, source, target);

                    if (!geometryClear) {
                        if (logThisSearch) {
                            Debug.Log(
                                $"[ASSEMBLY DIAG][PAIR REJECTED] Source='{source.name}' " +
                                $"Target='{target.name}' reason=GEOMETRY_BLOCKED " +
                                $"Distance={distance:F4} MovingGroup='{movingGroup.name}' " +
                                $"TargetGroup='{otherGroup.name}'");
                        }

                        continue;
                    }

                    geometryClearPairs++;
                    bestDistance = distance;
                    movingSocket = source;
                    targetSocket = target;
                }
            }
        }

        if (logThisSearch) {
            Debug.Log(
                $"[ASSEMBLY DIAG][CANDIDATE SUMMARY] MovingGroup='{movingGroup.name}' " +
                $"Compatible={compatiblePairs} WithinDistance={withinDistancePairs} " +
                $"Aligned={alignedPairs} GeometryClear={geometryClearPairs} " +
                $"SelectedSource='{(movingSocket != null ? movingSocket.name : "<none>")}' " +
                $"SelectedTarget='{(targetSocket != null ? targetSocket.name : "<none>")}'");
        }

        return movingSocket != null && targetSocket != null;
    }

    private List<HashSet<AssemblyPart>> GetConnectedComponents(AssemblyGroup group) {
        List<HashSet<AssemblyPart>> result = new List<HashSet<AssemblyPart>>();
        AssemblyPart[] groupParts = group.GetComponentsInChildren<AssemblyPart>(true);
        HashSet<AssemblyPart> visited = new HashSet<AssemblyPart>();

        foreach (AssemblyPart start in groupParts) {
            if (start == null || visited.Contains(start)) continue;
            HashSet<AssemblyPart> component = new HashSet<AssemblyPart>();
            Queue<AssemblyPart> queue = new Queue<AssemblyPart>();
            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0) {
                AssemblyPart current = queue.Dequeue();
                component.Add(current);
                foreach (AssemblyConnection edge in connections) {
                    AssemblyPart next = edge.Other(current);
                    if (next != null && !visited.Contains(next)) {
                        visited.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }

            result.Add(component);
        }

        return result;
    }

    private HashSet<AssemblyPart> FindComponentContaining(
        List<HashSet<AssemblyPart>> components, AssemblyPart part) {
        foreach (HashSet<AssemblyPart> component in components)
            if (component.Contains(part))
                return component;
        return null;
    }

    private AssemblyPart ChooseRoot(HashSet<AssemblyPart> component) {
        foreach (AssemblyPart part in component)
            if (part != null)
                return part;
        return null;
    }

    private int CountPartsInGroup(AssemblyGroup group) {
        return group.GetComponentsInChildren<AssemblyPart>(true).Length;
    }

    private void CopyBodySettings(Rigidbody source, Rigidbody destination) {
        destination.mass = source.mass;
        destination.linearDamping = source.linearDamping;
        destination.angularDamping = source.angularDamping;
        destination.useGravity = false;
        destination.interpolation = source.interpolation;
        destination.collisionDetectionMode = source.collisionDetectionMode;
        destination.solverIterations = source.solverIterations;
        destination.solverVelocityIterations = source.solverVelocityIterations;
        destination.maxDepenetrationVelocity = source.maxDepenetrationVelocity;
        destination.maxAngularVelocity = source.maxAngularVelocity;
    }
}
