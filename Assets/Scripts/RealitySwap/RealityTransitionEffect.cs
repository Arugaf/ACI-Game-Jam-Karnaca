using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Procedural screen-space particle wave for switching realities.
/// A -> B travels left-to-right; B -> A travels right-to-left.
/// The reality is changed at the wave's visual peak, under a brief full-screen
/// flash. No camera, satellite transform or Rigidbody is modified.
/// </summary>
public class RealityTransitionEffect : MonoBehaviour {
    [Header("References")] [SerializeField]
    private RealityManager realityManager;

    [Header("Timing")] [SerializeField, Min(0.1f)]
    private float transitionDuration = 1.8f;

    [SerializeField, Range(0.1f, 0.9f)] private float realitySwapPoint = 0.5f;

    [Header("Wave Colours")] [Tooltip("Wave colour when switching from Reality A to Reality B.")] [SerializeField]
    private Color aToBColor = new Color(0.18f, 0.82f, 1f, 1f);

    [Tooltip("Wave colour when switching from Reality B to Reality A.")] [SerializeField]
    private Color bToAColor = new Color(1f, 0.58f, 0.16f, 1f);

    [Header("Wave Shape")] [SerializeField, Range(0.08f, 0.5f)]
    private float waveWidth = 0.24f;

    [SerializeField, Range(0.1f, 1f)] private float trailWidth = 0.55f;
    [SerializeField, Range(0f, 1f)] private float waveGlowAlpha = 0.72f;
    [SerializeField, Range(0f, 1f)] private float maximumFlashAlpha = 0.9f;
    [SerializeField, Range(0.01f, 0.2f)] private float flashWidth = 0.07f;

    [Header("Per-Particle Glow")]
    [Tooltip("Brightness of the individual halo around each particle.")]
    [SerializeField, Range(0f, 1f)]
    private float particleGlowIntensity = 0.22f;

    [Tooltip("Halo size relative to the particle's core size.")] [SerializeField, Range(1f, 5f)]
    private float particleGlowSizeMultiplier = 2.8f;

    [Header("Particle Distribution")]
    [Tooltip(
        "Controls how strongly particles gather near the wave front. Higher values create a denser front and a more gradually thinning tail.")]
    [SerializeField, Range(0.8f, 3.5f)]
    private float tailDensityFalloff = 1.8f;

    [Tooltip(
        "How quickly particles become transparent toward the far end of the tail. Higher values make the tail dissolve sooner.")]
    [SerializeField, Range(0f, 4f)]
    private float tailFadeStrength = 1.65f;

    [Header("Particles")] [SerializeField, Range(40, 500)]
    private int particleCount = 240;

    [SerializeField, Range(2f, 18f)] private float minimumParticleSize = 3f;
    [SerializeField, Range(3f, 30f)] private float maximumParticleSize = 10f;
    [SerializeField, Range(0f, 1f)] private float particleTwinkle = 0.45f;
    [SerializeField, Range(0f, 80f)] private float particleDrift = 24f;

    [Tooltip("Strength of each particle's independent sideways turbulence.")] [SerializeField, Range(0f, 50f)]
    private float particleTurbulence = 18f;

    public bool IsPlaying { get; private set; }

    private Canvas transitionCanvas;
    private CanvasGroup canvasGroup;
    private Image fullScreenFlash;
    private Image waveBand;
    private Sprite glowSprite;
    private Sprite waveSprite;
    private Coroutine transitionCoroutine;
    private readonly List<WaveParticle> particles = new List<WaveParticle>();

    private RectTransform canvasRect;

    private class WaveParticle {
        public RectTransform glowRect;
        public Image glowImage;
        public RectTransform coreRect;
        public Image coreImage;
        public float xOffset;
        public float yPosition;
        public float size;
        public float phase;
        public float frequency;
        public float drift;
        public float sidewaysDrift;
        public float alpha;
        public float opacityVariation;
    }

    private void Awake() {
        if (realityManager == null)
            realityManager = FindAnyObjectByType<RealityManager>();

        CreateOverlay();
    }

    private void OnDestroy() {
        if (transitionCoroutine != null)
            StopCoroutine(transitionCoroutine);

        DestroyGeneratedSprite(glowSprite);
        DestroyGeneratedSprite(waveSprite);
    }

    public void PlayTransition(RealityType targetReality) {
        if (IsPlaying || realityManager == null || targetReality == realityManager.CurrentReality)
            return;

        if (transitionCoroutine != null)
            StopCoroutine(transitionCoroutine);

        transitionCoroutine = StartCoroutine(TransitionRoutine(targetReality));
    }

    private void CreateOverlay() {
        GameObject canvasObject = new GameObject(
            "RealityTransitionCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(CanvasGroup)
        );

        canvasObject.transform.SetParent(transform, false);

        transitionCanvas = canvasObject.GetComponent<Canvas>();
        transitionCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        transitionCanvas.overrideSorting = true;
        transitionCanvas.sortingOrder = 32767;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasGroup = canvasObject.GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        glowSprite = CreateGlowSprite(128);
        waveSprite = CreateWaveSprite(128, 256);

        waveBand = CreateImage("RealityParticleWaveBand", waveSprite);
        fullScreenFlash = CreateImage("RealityWaveFlash", null);
        SetFullscreen(fullScreenFlash.rectTransform);

        waveBand.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        waveBand.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        waveBand.rectTransform.pivot = new Vector2(0.5f, 0.5f);

        fullScreenFlash.color = Color.white;
        waveBand.color = Color.white;

        CreateParticles();

        // Draw the wave first, then each particle's individual halo and core.
        // The flash is the only layer above the particles at the swap moment.
        waveBand.transform.SetAsFirstSibling();

        for (int i = 0; i < particles.Count; i++) {
            particles[i].glowImage.transform.SetAsLastSibling();
            particles[i].coreImage.transform.SetAsLastSibling();
        }

        fullScreenFlash.transform.SetAsLastSibling();
        SetVisualsInactive();
        canvasObject.SetActive(false);
    }

    private Image CreateImage(string objectName, Sprite sprite) {
        GameObject imageObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image)
        );

        imageObject.transform.SetParent(transitionCanvas.transform, false);

        Image image = imageObject.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        image.type = Image.Type.Simple;
        image.preserveAspect = false;
        return image;
    }

    private void CreateParticles() {
        for (int i = 0; i < particleCount; i++) {
            Image glowImage = CreateImage("WaveParticleGlow_" + i, glowSprite);
            Image coreImage = CreateImage("WaveParticleCore_" + i, glowSprite);

            RectTransform glowRect = glowImage.rectTransform;
            RectTransform coreRect = coreImage.rectTransform;

            glowRect.anchorMin = new Vector2(0.5f, 0.5f);
            glowRect.anchorMax = new Vector2(0.5f, 0.5f);
            glowRect.pivot = new Vector2(0.5f, 0.5f);

            coreRect.anchorMin = new Vector2(0.5f, 0.5f);
            coreRect.anchorMax = new Vector2(0.5f, 0.5f);
            coreRect.pivot = new Vector2(0.5f, 0.5f);

            // Use a continuous power distribution instead of two separate
            // particle zones. There is no shared boundary where the tail ends:
            // density simply decreases with distance from the moving front.
            // A few particles are allowed slightly ahead of the front to make
            // its contour less mechanically straight.
            float xOffset = Mathf.Pow(Random.value, tailDensityFalloff);
            xOffset *= Random.Range(0.82f, 1.12f);
            if (Random.value < 0.075f)
                xOffset = -Random.Range(0.015f, 0.11f);

            WaveParticle particle = new WaveParticle {
                glowRect = glowRect,
                glowImage = glowImage,
                coreRect = coreRect,
                coreImage = coreImage,
                xOffset = xOffset,
                yPosition = Random.Range(-0.66f, 0.66f),
                size = Random.Range(minimumParticleSize, maximumParticleSize),
                phase = Random.Range(0f, Mathf.PI * 2f),
                frequency = Random.Range(1.5f, 5f),
                drift = Random.Range(-particleDrift, particleDrift),
                sidewaysDrift = Random.Range(-particleTurbulence, particleTurbulence),
                alpha = Random.Range(0.45f, 1f),
                opacityVariation = Random.Range(0.78f, 1.12f)
            };

            coreRect.sizeDelta = Vector2.one * particle.size;
            glowRect.sizeDelta = Vector2.one * particle.size * particleGlowSizeMultiplier;

            coreImage.color = Color.white;
            glowImage.color = Color.white;
            SetImageAlpha(coreImage, 0f);
            SetImageAlpha(glowImage, 0f);

            particles.Add(particle);
        }
    }

    private IEnumerator TransitionRoutine(RealityType targetReality) {
        IsPlaying = true;

        bool movingRight = realityManager.CurrentReality == RealityType.A && targetReality == RealityType.B;
        Color waveColor = movingRight ? aToBColor : bToAColor;

        transitionCanvas.gameObject.SetActive(true);
        canvasGroup.alpha = 1f;
        waveBand.color = waveColor;
        fullScreenFlash.color = waveColor;

        float elapsed = 0f;
        bool realityChanged = false;

        while (elapsed < transitionDuration) {
            elapsed += Time.unscaledDeltaTime;
            float normalized = Mathf.Clamp01(elapsed / transitionDuration);

            // Linear travel keeps the wave speed constant in both directions.
            // Symmetric endpoints make the reverse transition reach the
            // screen centre and flash point at the same normalized time.
            float travel = normalized;
            float screenWidth = canvasRect.rect.width;
            float screenHeight = canvasRect.rect.height;
            float direction = movingRight ? 1f : -1f;

            float frontSpread = screenWidth * waveWidth * 0.62f;
            float trailSpread = screenWidth * trailWidth;

            // anchoredPosition uses the canvas centre as x = 0.
            // The visible screen therefore spans [-screenWidth/2, +screenWidth/2].
            // Previous code used [0, screenWidth], causing the reverse wave
            // to hit the flash point while still on the right half of the screen.
            float outsideMargin = Mathf.Max(frontSpread, trailSpread) +
                                  maximumParticleSize * particleGlowSizeMultiplier +
                                  screenWidth * 0.04f;

            float leftOutside = -screenWidth * 0.5f - outsideMargin;
            float rightOutside = screenWidth * 0.5f + outsideMargin;
            float startX = movingRight ? leftOutside : rightOutside;
            float endX = movingRight ? rightOutside : leftOutside;
            float frontX = Mathf.Lerp(startX, endX, travel);

            float bandWidth = screenWidth * waveWidth;
            waveBand.rectTransform.anchoredPosition = new Vector2(frontX - direction * bandWidth * 0.12f, 0f);
            waveBand.rectTransform.sizeDelta =
                new Vector2(bandWidth + screenWidth * trailWidth * 0.35f, screenHeight * 1.35f);

            float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(normalized / 0.12f));
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((normalized - 0.82f) / 0.18f));
            float envelope = fadeIn * fadeOut;
            SetImageAlpha(waveBand, waveGlowAlpha * envelope);

            UpdateParticles(frontX, direction, screenWidth, screenHeight, normalized, waveColor, envelope);

            // A brief full-screen colour veil conceals the swap exactly when
            // the advancing front crosses the screen centre (default 0.5).
            float flashDistance = Mathf.Abs(normalized - realitySwapPoint);
            float flash = Mathf.Clamp01(1f - flashDistance / flashWidth);
            flash = flash * flash * maximumFlashAlpha;
            SetImageAlpha(fullScreenFlash, flash);

            if (!realityChanged && normalized >= realitySwapPoint) {
                realityManager.SetReality(targetReality);
                realityChanged = true;
            }

            yield return null;
        }

        if (!realityChanged)
            realityManager.SetReality(targetReality);

        SetVisualsInactive();
        canvasGroup.alpha = 0f;
        transitionCanvas.gameObject.SetActive(false);

        IsPlaying = false;
        transitionCoroutine = null;
    }

    private void UpdateParticles(
        float frontX,
        float direction,
        float screenWidth,
        float screenHeight,
        float normalized,
        Color waveColor,
        float envelope) {
        float frontSpread = screenWidth * waveWidth * 0.62f;
        float trailSpread = screenWidth * trailWidth;

        for (int i = 0; i < particles.Count; i++) {
            WaveParticle particle = particles[i];

            // Positive xOffset trails behind the front in either direction.
            float offset = particle.xOffset >= 0f
                ? particle.xOffset * trailSpread
                : particle.xOffset * frontSpread;

            float time = normalized * particle.frequency * Mathf.PI * 2f + particle.phase;
            float x = frontX - direction * offset;
            x += Mathf.Sin(time) * particle.sidewaysDrift;
            // A slower secondary oscillation prevents the wake from looking
            // like a rigid strip while keeping the motion smooth and readable.
            float y = particle.yPosition * screenHeight +
                      Mathf.Sin(time * 0.63f) * particle.drift +
                      Mathf.Sin(time * 0.31f + particle.phase) * particleTurbulence * 0.35f;

            Vector2 position = new Vector2(x, y);
            particle.glowRect.anchoredPosition = position;
            particle.coreRect.anchoredPosition = position;

            float flicker = 0.5f + 0.5f * Mathf.Sin(
                normalized * particle.frequency * Mathf.PI * 4f + particle.phase);

            // The core stays bright; its individual halo has its own,
            // independently adjustable intensity.
            float minimumBrightness = 1f - particleTwinkle * 0.65f;
            float twinkle = Mathf.Lerp(minimumBrightness, 1f, flicker);
            // Exponential attenuation has no hard cutoff: distant particles
            // become progressively fainter instead of stopping at a visible line.
            float tailFade = Mathf.Exp(-Mathf.Max(0f, particle.xOffset) * tailFadeStrength);
            float coreAlpha = particle.alpha * particle.opacityVariation * twinkle * tailFade;
            float haloAlpha = coreAlpha * particleGlowIntensity;

            Color coreColor = Color.Lerp(waveColor, Color.white, 0.38f);
            particle.coreImage.color = coreColor;
            particle.glowImage.color = waveColor;

            SetImageAlpha(particle.coreImage, coreAlpha);
            SetImageAlpha(particle.glowImage, haloAlpha);
        }
    }

    private void SetVisualsInactive() {
        if (fullScreenFlash != null) SetImageAlpha(fullScreenFlash, 0f);
        if (waveBand != null) SetImageAlpha(waveBand, 0f);

        for (int i = 0; i < particles.Count; i++) {
            SetImageAlpha(particles[i].coreImage, 0f);
            SetImageAlpha(particles[i].glowImage, 0f);
        }
    }

    private static void SetFullscreen(RectTransform rect) {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
    }

    private static void SetImageAlpha(Image image, float alpha) {
        Color color = image.color;
        color.a = Mathf.Clamp01(alpha);
        image.color = color;
    }

    private static Sprite CreateGlowSprite(int size) {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "ProceduralRealityWaveParticle";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxDistance = size * 0.5f;

        for (int y = 0; y < size; y++) {
            for (int x = 0; x < size; x++) {
                float distance = Vector2.Distance(new Vector2(x, y), center) / maxDistance;
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - distance), 2.6f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CreateWaveSprite(int width, int height) {
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.name = "ProceduralRealityWaveFront";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < height; y++) {
            float vertical = (float)y / (height - 1);
            float verticalFade = Mathf.SmoothStep(0f, 0.16f, vertical) *
                                 (1f - Mathf.SmoothStep(0.84f, 1f, vertical));

            for (int x = 0; x < width; x++) {
                float horizontal = (float)x / (width - 1);
                float center = Mathf.Exp(-Mathf.Pow((horizontal - 0.55f) / 0.22f, 2f) * 2f);
                float wisps = 0.72f + 0.28f * Mathf.Sin(vertical * 38f + horizontal * 19f);
                float alpha = center * verticalFade * wisps;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    private static void DestroyGeneratedSprite(Sprite sprite) {
        if (sprite == null)
            return;

        Texture2D texture = sprite.texture;
        Destroy(sprite);
        if (texture != null)
            Destroy(texture);
    }

    private void OnValidate() {
        transitionDuration = Mathf.Max(0.1f, transitionDuration);
        particleCount = Mathf.Clamp(particleCount, 40, 500);
        tailDensityFalloff = Mathf.Clamp(tailDensityFalloff, 0.8f, 3.5f);
        tailFadeStrength = Mathf.Clamp(tailFadeStrength, 0f, 4f);
        minimumParticleSize = Mathf.Max(1f, minimumParticleSize);
        maximumParticleSize = Mathf.Max(minimumParticleSize, maximumParticleSize);
    }
}
