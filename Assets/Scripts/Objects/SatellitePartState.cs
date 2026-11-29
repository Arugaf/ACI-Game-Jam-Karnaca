using System;
using UnityEngine;

/// <summary>
/// Stores independent repair state for one logical satellite part in A and B.
/// Each reality has its own broken/repaired visuals, but both share one root,
/// Transform and Rigidbody.
/// </summary>
public class SatellitePartState : MonoBehaviour {
    [Header("Initial Repair State")] [SerializeField]
    private bool repairedInRealityA;

    [SerializeField] private bool repairedInRealityB;

    [Header("Reality A Visual State")] [SerializeField]
    private GameObject realityABrokenVisual;

    [SerializeField] private GameObject realityARepairedVisual;

    [Header("Reality B Visual State")] [SerializeField]
    private GameObject realityBBrokenVisual;

    [SerializeField] private GameObject realityBRepairedVisual;

    [Header("Highlight")] [SerializeField] private Color highlightColor = new Color(0.2f, 0.85f, 1f, 1f);

    [Header("Manager")] [SerializeField] private RealityManager realityManager;

    public Color HighlightColor => highlightColor;

    public event Action<RealityType, bool> RepairStateChanged;

    public bool IsRepaired(RealityType reality) =>
        reality == RealityType.A ? repairedInRealityA : repairedInRealityB;

    private void Awake() {
        if (realityManager == null)
            realityManager = FindAnyObjectByType<RealityManager>();
        ApplyAllVisualStates();
    }

    /// <summary>Changes the repair state in the specified reality only.</summary>
    public void SetRepaired(RealityType reality, bool repaired) {
        if (IsRepaired(reality) == repaired)
            return;

        if (reality == RealityType.A)
            repairedInRealityA = repaired;
        else
            repairedInRealityB = repaired;

        ApplyVisualState(reality);
        RepairStateChanged?.Invoke(reality, repaired);
    }

    /// <summary>Repairs this part in whichever reality is currently active.</summary>
    public void RepairCurrentReality() {
        ResolveManager();
        if (realityManager == null) {
            Debug.LogError($"[{nameof(SatellitePartState)}] No RealityManager found for {name}.", this);
            return;
        }

        SetRepaired(realityManager.CurrentReality, true);
    }

    /// <summary>Marks this part as damaged in the currently active reality.</summary>
    public void DamageCurrentReality() {
        ResolveManager();
        if (realityManager != null)
            SetRepaired(realityManager.CurrentReality, false);
    }

    private void ResolveManager() {
        if (realityManager == null)
            realityManager = FindAnyObjectByType<RealityManager>();
    }

    private void ApplyAllVisualStates() {
        ApplyVisualState(RealityType.A);
        ApplyVisualState(RealityType.B);
    }

    private void ApplyVisualState(RealityType reality) {
        bool repaired = IsRepaired(reality);

        if (reality == RealityType.A) {
            if (realityABrokenVisual != null) realityABrokenVisual.SetActive(!repaired);
            if (realityARepairedVisual != null) realityARepairedVisual.SetActive(repaired);
        }
        else {
            if (realityBBrokenVisual != null) realityBBrokenVisual.SetActive(!repaired);
            if (realityBRepairedVisual != null) realityBRepairedVisual.SetActive(repaired);
        }
    }
}
