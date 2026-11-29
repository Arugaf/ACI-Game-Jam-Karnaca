using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rebuilds the authored starting assembly and reports each initialization step.
/// Diagnostic version: logs whether Start runs, which references are resolved,
/// how many pairs are configured, and whether each pair is accepted.
/// </summary>
[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public sealed class AssemblyInitialConnections : MonoBehaviour {
    [Serializable]
    private sealed class SocketPair {
        [SerializeField] private AssemblySocket socketA;
        [SerializeField] private AssemblySocket socketB;

        public AssemblySocket A => socketA;
        public AssemblySocket B => socketB;
    }

    [SerializeField] private AssemblySystem assemblySystem;
    [SerializeField] private List<SocketPair> initialConnections =
        new List<SocketPair>();

    private void Start() {
        Debug.Log(
            $"[AssemblyInitialConnections] Start invoked on '{name}'. " +
            $"Component enabled: {enabled}; GameObject active: {gameObject.activeInHierarchy}; " +
            $"Configured pairs: {(initialConnections == null ? -1 : initialConnections.Count)}.",
            this);

        if (assemblySystem == null) {
            Debug.Log(
                "[AssemblyInitialConnections] Assembly System reference is empty. " +
                "Trying FindAnyObjectByType<AssemblySystem>().",
                this);

            assemblySystem = FindAnyObjectByType<AssemblySystem>();
        }

        if (assemblySystem == null) {
            Debug.LogError(
                "[AssemblyInitialConnections] AssemblySystem was not found. " +
                "No initial connections will be created.",
                this);
            return;
        }

        Debug.Log(
            $"[AssemblyInitialConnections] Using AssemblySystem on '{assemblySystem.name}'. " +
            $"Registered parts: {assemblySystem.Parts.Count}; " +
            $"Existing connections: {assemblySystem.Connections.Count}.",
            assemblySystem);

        if (initialConnections == null) {
            Debug.LogError(
                "[AssemblyInitialConnections] Initial Connections list is null.",
                this);
            return;
        }

        for (int i = 0; i < initialConnections.Count; i++) {
            SocketPair pair = initialConnections[i];

            if (pair == null || pair.A == null || pair.B == null) {
                Debug.LogError(
                    $"[AssemblyInitialConnections] Pair #{i + 1} has an unassigned socket. " +
                    $"Socket A: {(pair != null && pair.A != null ? pair.A.name : "NULL")}; " +
                    $"Socket B: {(pair != null && pair.B != null ? pair.B.name : "NULL")}.",
                    this);
                continue;
            }

            AssemblyPart partA = pair.A.GetComponentInParent<AssemblyPart>();
            AssemblyPart partB = pair.B.GetComponentInParent<AssemblyPart>();

            Debug.Log(
                $"[AssemblyInitialConnections] Trying pair #{i + 1}: " +
                $"'{pair.A.name}' (part: {(partA != null ? partA.name : "NULL")}) <-> " +
                $"'{pair.B.name}' (part: {(partB != null ? partB.name : "NULL")}). " +
                $"Distance: {Vector3.Distance(pair.A.Position, pair.B.Position):F4}; " +
                $"Aligned: {pair.A.IsAlignedWith(pair.B)}; " +
                $"Close enough: {pair.A.IsCloseEnough(pair.B)}; " +
                $"Compatible: {pair.A.IsCompatibleWith(pair.B)}.",
                this);

            bool success = assemblySystem.TryCreateInitialConnection(
                pair.A, pair.B, out AssemblyConnection created);

            if (success) {
                Debug.Log(
                    $"[AssemblyInitialConnections] Pair #{i + 1} CREATED successfully. " +
                    $"Total connections: {assemblySystem.Connections.Count}.",
                    this);
            }
            else {
                Debug.LogError(
                    $"[AssemblyInitialConnections] Pair #{i + 1} REJECTED by AssemblySystem. " +
                    "Inspect the preceding diagnostic values. Also check group ownership " +
                    "and geometry clearance.",
                    this);
            }
        }

        Debug.Log(
            $"[AssemblyInitialConnections] Initialization finished. " +
            $"Created connections: {assemblySystem.Connections.Count}.",
            this);
    }
}
