using UnityEngine;

/// <summary>
/// Switches only the visual model of a shared logical object.
/// Rigidbody and primary collider stay on this component's root.
/// </summary>
public class RealityVisuals : MonoBehaviour {
    [Header("Reality Models")] [SerializeField]
    private GameObject realityAVisual;

    [SerializeField] private GameObject realityBVisual;

    [Header("Manager")] [SerializeField] private RealityManager realityManager;

    private void Awake() {
        if (realityManager == null)
            realityManager = FindAnyObjectByType<RealityManager>();
    }

    private void OnEnable() {
        if (realityManager == null)
            realityManager = FindAnyObjectByType<RealityManager>();

        if (realityManager == null) {
            Debug.LogError($"[{nameof(RealityVisuals)}] No RealityManager found for {name}.", this);
            return;
        }

        realityManager.RealityChanged += HandleRealityChanged;
        ApplyReality(realityManager.CurrentReality);
    }

    private void OnDisable() {
        if (realityManager != null)
            realityManager.RealityChanged -= HandleRealityChanged;
    }

    private void HandleRealityChanged(RealityType reality) => ApplyReality(reality);

    public void ApplyReality(RealityType reality) {
        bool showA = reality == RealityType.A;
        if (realityAVisual != null) realityAVisual.SetActive(showA);
        if (realityBVisual != null) realityBVisual.SetActive(!showA);
    }
}