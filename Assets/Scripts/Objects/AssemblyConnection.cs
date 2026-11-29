using UnityEngine;

/// <summary>One logical edge between two connector sockets.</summary>
public sealed class AssemblyConnection {
    public AssemblySocket A { get; }
    public AssemblySocket B { get; }
    public AssemblyPart PartA => A != null ? A.GetComponentInParent<AssemblyPart>() : null;
    public AssemblyPart PartB => B != null ? B.GetComponentInParent<AssemblyPart>() : null;

    public AssemblyConnection(AssemblySocket a, AssemblySocket b) {
        A = a;
        B = b;
    }

    public bool Activate() {
        if (A == null || B == null || !A.IsCompatibleWith(B)) return false;
        A.Occupy(this);
        B.Occupy(this);
        return true;
    }

    public void Deactivate() {
        if (A != null) A.Vacate(this);
        if (B != null) B.Vacate(this);
    }

    public bool Connects(AssemblyPart part) => part != null && (PartA == part || PartB == part);
    public AssemblyPart Other(AssemblyPart part) {
        if (part == PartA) return PartB;
        if (part == PartB) return PartA;
        return null;
    }
}
