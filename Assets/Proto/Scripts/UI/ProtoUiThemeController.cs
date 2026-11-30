using System.Collections.Generic;
using UnityEngine;

namespace Proto
{
    /// <summary>
    /// Applies the active [RU] / [CN] Pip-Boy CRT palette, corner frame sprites, and CRT overlay tint
    /// across all registered UI targets.
    /// </summary>
    public class ProtoUiThemeController : MonoBehaviour
    {
        [SerializeField] private RealityManager realityManager;
        [SerializeField] private ProtoUiThemeConfig themeConfig;
        [SerializeField] private List<ProtoUiThemeTarget> targets = new List<ProtoUiThemeTarget>();
        [SerializeField] private ProtoPipBoyGlitchOverlay[] crtOverlays;
        [SerializeField] private bool playGlitchOnLayerSwitch = true;

        public ProtoUiThemeConfig Config => themeConfig;
        public RealityType CurrentReality { get; private set; } = RealityType.A;
        public ProtoUiThemePalette CurrentPalette => themeConfig != null ? themeConfig.GetPalette(CurrentReality) : null;

        public void Configure(
            RealityManager manager,
            ProtoUiThemeConfig config,
            List<ProtoUiThemeTarget> initialTargets,
            ProtoPipBoyGlitchOverlay[] overlays)
        {
            realityManager = manager;
            themeConfig = config;
            targets = initialTargets ?? new List<ProtoUiThemeTarget>();
            crtOverlays = overlays;
        }

        public void RegisterTarget(ProtoUiThemeTarget target)
        {
            if (target == null)
                return;

            if (targets == null)
                targets = new List<ProtoUiThemeTarget>();

            if (!targets.Contains(target))
                targets.Add(target);

            if (themeConfig != null)
                target.Apply(themeConfig.GetPalette(CurrentReality), CurrentReality == RealityType.A);
        }

        private void OnEnable()
        {
            if (realityManager != null)
            {
                realityManager.RealityChanged += HandleRealityChanged;
                ApplyReality(realityManager.CurrentReality, false);
            }
            else
            {
                ApplyReality(CurrentReality, false);
            }
        }

        private void Start()
        {
            if (realityManager != null)
                ApplyReality(realityManager.CurrentReality, false);
        }

        private void OnDisable()
        {
            if (realityManager != null)
                realityManager.RealityChanged -= HandleRealityChanged;
        }

        private void HandleRealityChanged(RealityType reality)
        {
            ApplyReality(reality, playGlitchOnLayerSwitch);
        }

        public void ApplyReality(RealityType reality, bool playGlitch)
        {
            CurrentReality = reality;
            if (themeConfig == null)
                return;

            bool isRussian = reality == RealityType.A;
            ProtoUiThemePalette palette = themeConfig.GetPalette(reality);
            if (palette == null)
                return;

            if (targets != null)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    if (targets[i] != null)
                        targets[i].Apply(palette, isRussian);
                }
            }

            if (crtOverlays != null)
            {
                for (int i = 0; i < crtOverlays.Length; i++)
                {
                    ProtoPipBoyGlitchOverlay overlay = crtOverlays[i];
                    if (overlay == null)
                        continue;

                    overlay.SetTint(palette.crtTint);
                    if (playGlitch)
                        overlay.TriggerGlitch(themeConfig.LayerGlitchDuration, themeConfig.LayerGlitchIntensity);
                }
            }
        }

        public void TriggerAllGlitches(float duration, float intensity)
        {
            if (crtOverlays == null)
                return;

            for (int i = 0; i < crtOverlays.Length; i++)
            {
                if (crtOverlays[i] != null)
                    crtOverlays[i].TriggerGlitch(duration, intensity);
            }
        }
    }
}
