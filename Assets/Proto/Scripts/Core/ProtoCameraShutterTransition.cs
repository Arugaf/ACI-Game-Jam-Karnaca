using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Proto
{
    /// <summary>
    /// Camera-iris shutter transition for switching realities in Proto_Greybox.
    /// Mechanical blades close toward the screen center, swap the reality at full
    /// closure, and open back out.
    /// </summary>
    public class ProtoCameraShutterTransition : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private RealityManager realityManager;

        [Header("Timing")]
        [SerializeField, Range(0.15f, 1.5f)] private float transitionDuration = 0.42f;
        [SerializeField, Range(0.2f, 0.48f)] private float closeFraction = 0.46f;
        [SerializeField, Range(0.52f, 0.8f)] private float openStartFraction = 0.54f;

        [Header("Shutter Geometry")]
        [SerializeField, Range(6, 12)] private int bladeCount = 8;
        [SerializeField, Range(0f, 45f)] private float maxBladeTwistDegrees = 24f;

        [Header("Colors")]
        [SerializeField] private Color bladeColor = new Color(0.055f, 0.065f, 0.085f, 1f);
        [SerializeField] private Color ruAccentColor = new Color(0.22f, 0.62f, 1.0f, 0.85f);
        [SerializeField] private Color cnAccentColor = new Color(0.95f, 0.36f, 0.24f, 0.85f);

        public bool IsPlaying { get; private set; }

        private Func<bool> isPlayingDelegate;
        private Action<RealityType> playDelegate;

        private Canvas transitionCanvas;
        private RectTransform canvasRect;
        private CanvasGroup canvasGroup;
        private Sprite bladeSprite;
        private RectTransform[] bladePivots;
        private RectTransform[] bladeRects;
        private Image[] bladeEdgeImages;
        private Coroutine transitionCoroutine;

        public void Configure(RealityManager manager)
        {
            if (isActiveAndEnabled && realityManager != null && playDelegate != null)
                realityManager.ClearCustomTransition(playDelegate);

            realityManager = manager;

            if (isActiveAndEnabled && realityManager != null && playDelegate != null)
                realityManager.SetCustomTransition(isPlayingDelegate, playDelegate);
        }

        private void Awake()
        {
            if (realityManager == null)
                realityManager = FindAnyObjectByType<RealityManager>();

            isPlayingDelegate = () => IsPlaying;
            playDelegate = PlayTransition;

            CreateOverlay();
        }

        private void OnEnable()
        {
            if (realityManager != null)
                realityManager.SetCustomTransition(isPlayingDelegate, playDelegate);
        }

        private void OnDisable()
        {
            if (realityManager != null)
                realityManager.ClearCustomTransition(playDelegate);

            if (transitionCoroutine != null)
            {
                StopCoroutine(transitionCoroutine);
                transitionCoroutine = null;
            }

            IsPlaying = false;

            if (transitionCanvas != null)
                transitionCanvas.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (bladeSprite != null)
            {
                Texture2D tex = bladeSprite.texture;
                Destroy(bladeSprite);
                if (tex != null)
                    Destroy(tex);
                bladeSprite = null;
            }
        }

        public void PlayTransition(RealityType targetReality)
        {
            if (IsPlaying || realityManager == null || targetReality == realityManager.CurrentReality)
                return;

            if (transitionCoroutine != null)
                StopCoroutine(transitionCoroutine);

            transitionCoroutine = StartCoroutine(TransitionRoutine(targetReality));
        }

        private void CreateOverlay()
        {
            GameObject canvasObject = new GameObject(
                "ProtoCameraShutterCanvas",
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
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            bladeSprite = CreateBladeSprite();

            bladePivots = new RectTransform[bladeCount];
            bladeRects = new RectTransform[bladeCount];
            bladeEdgeImages = new Image[bladeCount];

            for (int i = 0; i < bladeCount; i++)
            {
                var pivotGo = new GameObject($"ShutterBladePivot_{i}", typeof(RectTransform));
                pivotGo.transform.SetParent(canvasObject.transform, false);

                RectTransform pivotRect = pivotGo.GetComponent<RectTransform>();
                pivotRect.anchorMin = new Vector2(0.5f, 0.5f);
                pivotRect.anchorMax = new Vector2(0.5f, 0.5f);
                pivotRect.pivot = new Vector2(0.5f, 0.5f);
                pivotRect.anchoredPosition = Vector2.zero;
                pivotRect.sizeDelta = Vector2.zero;

                var bladeGo = new GameObject($"ShutterBlade_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                bladeGo.transform.SetParent(pivotRect, false);

                RectTransform bladeRect = bladeGo.GetComponent<RectTransform>();
                bladeRect.anchorMin = new Vector2(0.5f, 0.5f);
                bladeRect.anchorMax = new Vector2(0.5f, 0.5f);
                bladeRect.pivot = new Vector2(0.5f, 0f);

                Image bladeImg = bladeGo.GetComponent<Image>();
                bladeImg.sprite = bladeSprite;
                bladeImg.color = bladeColor;
                bladeImg.type = Image.Type.Simple;
                bladeImg.raycastTarget = false;

                var edgeGo = new GameObject($"ShutterBladeEdge_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                edgeGo.transform.SetParent(bladeRect, false);

                RectTransform edgeRect = edgeGo.GetComponent<RectTransform>();
                edgeRect.anchorMin = new Vector2(0f, 0f);
                edgeRect.anchorMax = new Vector2(1f, 0f);
                edgeRect.pivot = new Vector2(0.5f, 0f);
                edgeRect.anchoredPosition = Vector2.zero;
                edgeRect.sizeDelta = new Vector2(0f, 3f);

                Image edgeImg = edgeGo.GetComponent<Image>();
                edgeImg.color = Color.clear;
                edgeImg.raycastTarget = false;

                bladePivots[i] = pivotRect;
                bladeRects[i] = bladeRect;
                bladeEdgeImages[i] = edgeImg;
            }

            canvasObject.SetActive(false);
        }

        private IEnumerator TransitionRoutine(RealityType targetReality)
        {
            IsPlaying = true;
            transitionCanvas.gameObject.SetActive(true);

            Color accentBase = targetReality == RealityType.A ? ruAccentColor : cnAccentColor;
            float twistSign = targetReality == RealityType.B ? 1f : -1f;
            float swapPoint = (closeFraction + openStartFraction) * 0.5f;

            float elapsed = 0f;
            bool realityChanged = false;

            ApplyBladePose(0f, twistSign, accentBase);

            while (elapsed < transitionDuration)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                elapsed += dt;

                float normalized = Mathf.Clamp01(elapsed / transitionDuration);
                float closure;

                if (normalized < closeFraction)
                {
                    float u = normalized / closeFraction;
                    closure = u * u * (3f - 2f * u);
                }
                else if (normalized <= openStartFraction)
                {
                    closure = 1f;
                }
                else
                {
                    float u = (normalized - openStartFraction) / (1f - openStartFraction);
                    float easeOut = 1f - Mathf.Pow(1f - u, 2.2f);
                    closure = 1f - easeOut;
                }

                ApplyBladePose(closure, twistSign, accentBase);

                if (!realityChanged && normalized >= swapPoint)
                {
                    realityManager.SetReality(targetReality);
                    realityChanged = true;
                }

                yield return null;
            }

            if (!realityChanged)
                realityManager.SetReality(targetReality);

            ApplyBladePose(0f, twistSign, accentBase);
            transitionCanvas.gameObject.SetActive(false);

            IsPlaying = false;
            transitionCoroutine = null;
        }

        private void ApplyBladePose(float closure, float twistSign, Color accentBase)
        {
            float w = canvasRect.rect.width;
            float h = canvasRect.rect.height;
            if (w <= 0f || h <= 0f)
            {
                w = 1920f;
                h = 1080f;
            }

            float cornerRadius = 0.5f * Mathf.Sqrt(w * w + h * h) * 1.12f;
            float bladeWidth = cornerRadius * 2.5f;
            float bladeDepth = cornerRadius * 1.45f;
            const float closedRadius = -16f;

            float radius = Mathf.Lerp(cornerRadius, closedRadius, closure);
            float twist = twistSign * maxBladeTwistDegrees * closure;
            float angleStep = 360f / bladeCount;

            float edgeEnvelope = Mathf.Clamp01(Mathf.Sin(closure * Mathf.PI) * 0.75f + closure * 0.35f);
            Color edgeColor = accentBase;
            edgeColor.a = accentBase.a * edgeEnvelope;

            for (int i = 0; i < bladeCount; i++)
            {
                float baseAngle = i * angleStep;
                bladePivots[i].localRotation = Quaternion.Euler(0f, 0f, baseAngle + twist);
                bladeRects[i].sizeDelta = new Vector2(bladeWidth, bladeDepth);
                bladeRects[i].anchoredPosition = new Vector2(0f, radius);
                bladeEdgeImages[i].color = edgeColor;
            }
        }

        private static Sprite CreateBladeSprite()
        {
            const int width = 4;
            const int height = 64;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "ProceduralShutterBlade";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < height; y++)
            {
                float t = (float)y / (height - 1);
                // Slightly lighter metallic bevel near inner edge (y = 0), deepening outward.
                float shade = Mathf.Lerp(1.0f, 0.58f, Mathf.Pow(t, 0.55f));
                Color pixel = new Color(shade, shade, shade, 1f);
                for (int x = 0; x < width; x++)
                    texture.SetPixel(x, y, pixel);
            }

            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0f), 100f);
        }

        private void OnValidate()
        {
            transitionDuration = Mathf.Clamp(transitionDuration, 0.15f, 1.5f);
            closeFraction = Mathf.Clamp(closeFraction, 0.2f, 0.48f);
            openStartFraction = Mathf.Clamp(openStartFraction, Mathf.Max(0.52f, closeFraction + 0.02f), 0.8f);
            bladeCount = Mathf.Clamp(bladeCount, 6, 12);
            maxBladeTwistDegrees = Mathf.Clamp(maxBladeTwistDegrees, 0f, 45f);
        }
    }
}
