using UnityEngine;

/// <summary>
/// Marker/configuration component on the current physical root of a connected
/// component. A group has exactly one Rigidbody and one ZeroGravityObject.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody), typeof(ZeroGravityObject))]
public sealed class AssemblyGroup : MonoBehaviour {
    public Rigidbody Body { get; private set; }
    public ZeroGravityObject ZeroGravity { get; private set; }
    public AssemblyPart RootPart => GetComponent<AssemblyPart>();

    private void Awake() {
        Cache();
    }

    public void Cache() {
        Body = GetComponent<Rigidbody>();
        ZeroGravity = GetComponent<ZeroGravityObject>();
    }
}
