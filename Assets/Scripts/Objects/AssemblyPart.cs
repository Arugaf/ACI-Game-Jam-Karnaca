using UnityEngine;

/// <summary>One logical satellite part. Put this on the part's physical root.</summary>
[DisallowMultipleComponent]
public sealed class AssemblyPart : MonoBehaviour {
    [SerializeField] private string partId;
    public string PartId => string.IsNullOrWhiteSpace(partId) ? name : partId;
    public AssemblySocket[] Sockets => GetComponentsInChildren<AssemblySocket>(true);

    private void OnValidate() {
        if (string.IsNullOrWhiteSpace(partId))
            partId = name;
    }
}
