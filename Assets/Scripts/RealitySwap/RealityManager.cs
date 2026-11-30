using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Owns the active reality and switches environment presentation.
/// Shared gameplay objects (satellite parts, camera and physics bodies) must
/// remain outside the two environment roots.
/// </summary>
public class RealityManager : MonoBehaviour {
    [Serializable]
    private class EnvironmentProfile {
        [Header("Global Rendering")] public Material skybox;
        public Color ambientLight = Color.gray;
        [Min(0f)] public float ambientIntensity = 1f;

        [Header("Fog")] public bool fogEnabled;
        public Color fogColor = Color.gray;
        public FogMode fogMode = FogMode.ExponentialSquared;
        [Min(0f)] public float fogDensity = 0.01f;
        public float fogStartDistance;
        [Min(0f)] public float fogEndDistance = 300f;
    }

    [Header("Initial State")] [SerializeField]
    private RealityType startingReality = RealityType.A;

    [Header("Input")] [SerializeField] private bool enableKeyboardSwitch = true;
    [SerializeField] private Key switchKey = Key.Tab;

    [Header("Transition")]
    [Tooltip("Optional. If assigned, keyboard switching plays this effect before applying the target reality.")]
    [SerializeField]
    private RealityTransitionEffect transitionEffect;

    [Header("Environment Roots")]
    [Tooltip("Environment-only objects. Do not put the camera or shared satellite here.")]
    [SerializeField]
    private GameObject realityAEnvironment;

    [Tooltip("Environment-only objects. Do not put the camera or shared satellite here.")] [SerializeField]
    private GameObject realityBEnvironment;

    [Header("Environment Profiles")] [SerializeField]
    private EnvironmentProfile realityAProfile = new EnvironmentProfile();

    [SerializeField] private EnvironmentProfile realityBProfile = new EnvironmentProfile();

    public RealityType CurrentReality { get; private set; }
    public event Action<RealityType> RealityChanged;

    private Func<bool> customTransitionIsPlaying;
    private Action<RealityType> customTransitionPlayer;

    public void SetCustomTransition(Func<bool> isPlayingGetter, Action<RealityType> playHandler) {
        customTransitionIsPlaying = isPlayingGetter;
        customTransitionPlayer = playHandler;
    }

    public void ClearCustomTransition(Action<RealityType> playHandler) {
        if (customTransitionPlayer != playHandler)
            return;

        customTransitionIsPlaying = null;
        customTransitionPlayer = null;
    }

    private void Awake() {
        if (transitionEffect == null)
            transitionEffect = FindAnyObjectByType<RealityTransitionEffect>();

        CurrentReality = startingReality;
        ApplyEnvironment(CurrentReality);
    }

    private void Update() {
        if (!enableKeyboardSwitch || Keyboard.current == null)
            return;

        if (Keyboard.current[switchKey].wasPressedThisFrame)
            ToggleReality();
    }

    public void ToggleReality() {
        if (customTransitionPlayer != null) {
            if (customTransitionIsPlaying != null && customTransitionIsPlaying())
                return;

            RealityType customTarget = CurrentReality == RealityType.A
                ? RealityType.B
                : RealityType.A;

            customTransitionPlayer.Invoke(customTarget);
            return;
        }

        if (transitionEffect != null && transitionEffect.IsPlaying)
            return;

        RealityType target = CurrentReality == RealityType.A
            ? RealityType.B
            : RealityType.A;

        if (transitionEffect != null)
            transitionEffect.PlayTransition(target);
        else
            SetReality(target);
    }

    /// <summary>
    /// Applies a reality immediately. The transition effect calls this at
    /// its visual midpoint. Other gameplay systems may also call it directly.
    /// </summary>
    public void SetReality(RealityType reality) {
        if (CurrentReality == reality)
            return;

        CurrentReality = reality;
        ApplyEnvironment(CurrentReality);
        RealityChanged?.Invoke(CurrentReality);
    }

    private void ApplyEnvironment(RealityType reality) {
        bool isA = reality == RealityType.A;

        if (realityAEnvironment != null)
            realityAEnvironment.SetActive(isA);

        if (realityBEnvironment != null)
            realityBEnvironment.SetActive(!isA);

        ApplyProfile(isA ? realityAProfile : realityBProfile);
    }

    private static void ApplyProfile(EnvironmentProfile profile) {
        if (profile == null)
            return;

        if (profile.skybox != null)
            RenderSettings.skybox = profile.skybox;

        RenderSettings.ambientLight = profile.ambientLight;
        RenderSettings.ambientIntensity = profile.ambientIntensity;
        RenderSettings.fog = profile.fogEnabled;
        RenderSettings.fogColor = profile.fogColor;
        RenderSettings.fogMode = profile.fogMode;
        RenderSettings.fogDensity = profile.fogDensity;
        RenderSettings.fogStartDistance = profile.fogStartDistance;
        RenderSettings.fogEndDistance = profile.fogEndDistance;

        DynamicGI.UpdateEnvironment();
    }
}