using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Authored connector. Forward points out of the part; compatible sockets
/// face each other when connected. No automatic connection is performed here.
/// </summary>
[DisallowMultipleComponent]
public sealed class AssemblySocket : MonoBehaviour {
    [Header("Compatibility")]
    [SerializeField] private string socketType = "Structural";
    [SerializeField] private List<string> acceptsSocketTypes = new List<string> { "Structural" };
    [SerializeField] private bool singleConnection = true;

    [Header("Snap tolerances")]
    [SerializeField, Min(0.001f)] private float snapDistance = 0.35f;
    [SerializeField, Range(0f, 180f)] private float maxAngleError = 12f;

    private AssemblyConnection occupiedBy;

    public string SocketType => socketType;
    public bool IsOccupied => singleConnection && occupiedBy != null;
    public float SnapDistance => snapDistance;
    public float MaxAngleError => maxAngleError;
    public Vector3 Position => transform.position;
    public Vector3 Forward => transform.forward;
    public Vector3 Up => transform.up;

    public bool IsCompatibleWith(AssemblySocket other) {
        if (other == null || other == this || IsOccupied || other.IsOccupied)
            return false;

        AssemblyPart a = GetComponentInParent<AssemblyPart>();
        AssemblyPart b = other.GetComponentInParent<AssemblyPart>();
        if (a == null || b == null || a == b)
            return false;

        return Accepts(other.socketType) && other.Accepts(socketType);
    }

    public bool IsAlignedWith(AssemblySocket other) {
        if (other == null) return false;
        return Vector3.Angle(Forward, -other.Forward) <=
               Mathf.Min(maxAngleError, other.maxAngleError);
    }

    public bool IsCloseEnough(AssemblySocket other) {
        return other != null &&
               Vector3.Distance(Position, other.Position) <=
               Mathf.Min(snapDistance, other.snapDistance);
    }

    internal void Occupy(AssemblyConnection connection) => occupiedBy = connection;

    internal void Vacate(AssemblyConnection connection) {
        if (occupiedBy == connection) occupiedBy = null;
    }

    private bool Accepts(string candidate) {
        for (int i = 0; i < acceptsSocketTypes.Count; i++)
            if (string.Equals(acceptsSocketTypes[i], candidate,
                    StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private void OnValidate() {
        if (string.IsNullOrWhiteSpace(socketType)) socketType = "Structural";
        snapDistance = Mathf.Max(0.001f, snapDistance);
        maxAngleError = Mathf.Clamp(maxAngleError, 0f, 180f);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected() {
        Gizmos.color = IsOccupied ? Color.gray : Color.cyan;
        Gizmos.DrawWireSphere(transform.position, 0.025f);
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * 0.18f);
    }
#endif
}
