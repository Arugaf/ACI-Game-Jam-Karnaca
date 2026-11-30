using UnityEngine;
using UnityEngine.UI;

namespace Proto
{
    /// <summary>
    /// Drives the PipBoyCrtOverlay shader on a UI Image and plays brief CRT static/glitch
    /// interference bursts when triggered (e.g., on tab or layer switch).
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class ProtoPipBoyGlitchOverlay : MonoBehaviour
    {
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");
        private static readonly int GlitchIntensityPropId = Shader.PropertyToID("_GlitchIntensity");
        private static readonly int GlitchTimePropId = Shader.PropertyToID("_GlitchTime");

        [SerializeField] private Image overlayImage;

        private Material runtimeMaterial;
        private float glitchDuration;
        private float glitchRemaining;
        private float glitchPeakIntensity;
        private float glitchElapsed;

        private void Awake()
        {
            if (overlayImage == null)
                overlayImage = GetComponent<Image>();

            if (overlayImage != null)
            {
                overlayImage.raycastTarget = false;
                if (overlayImage.material != null)
                {
                    runtimeMaterial = new Material(overlayImage.material)
                    {
                        name = overlayImage.material.name + "_Runtime"
                    };
                    overlayImage.material = runtimeMaterial;
                    runtimeMaterial.SetFloat(GlitchIntensityPropId, 0f);
                }
            }
        }

        private void OnDestroy()
        {
            if (runtimeMaterial != null)
            {
                if (overlayImage != null && overlayImage.material == runtimeMaterial)
                    overlayImage.material = null;
                Destroy(runtimeMaterial);
                runtimeMaterial = null;
            }
        }

        public void SetTint(Color tint)
        {
            if (overlayImage != null)
                overlayImage.color = tint;

            if (runtimeMaterial != null)
                runtimeMaterial.SetColor(ColorPropId, tint);
        }

        public void TriggerGlitch(float duration, float intensity)
        {
            if (runtimeMaterial == null)
                return;

            glitchDuration = Mathf.Max(0.04f, duration);
            glitchRemaining = glitchDuration;
            glitchPeakIntensity = Mathf.Clamp01(intensity);
            glitchElapsed = 0f;

            runtimeMaterial.SetFloat(GlitchIntensityPropId, glitchPeakIntensity);
            runtimeMaterial.SetFloat(GlitchTimePropId, Time.unscaledTime);
        }

        private void Update()
        {
            if (glitchRemaining <= 0f || runtimeMaterial == null)
                return;

            float dt = Time.unscaledDeltaTime;
            glitchRemaining -= dt;
            glitchElapsed += dt;

            if (glitchRemaining <= 0f)
            {
                glitchRemaining = 0f;
                runtimeMaterial.SetFloat(GlitchIntensityPropId, 0f);
                return;
            }

            float normalizedRemaining = Mathf.Clamp01(glitchRemaining / glitchDuration);
            float flicker = 0.72f + 0.28f * Mathf.Sin(glitchElapsed * 95f);
            float currentIntensity = glitchPeakIntensity * normalizedRemaining * flicker;

            runtimeMaterial.SetFloat(GlitchIntensityPropId, currentIntensity);
            runtimeMaterial.SetFloat(GlitchTimePropId, Time.unscaledTime);
        }
    }
}
