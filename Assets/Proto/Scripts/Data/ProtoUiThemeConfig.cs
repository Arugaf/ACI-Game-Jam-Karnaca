using System;
using UnityEngine;

namespace Proto
{
    [Serializable]
    public class ProtoUiThemePalette
    {
        public Color windowFill = new Color(0.024f, 0.078f, 0.071f, 0.95f);
        public Color panelFill = new Color(0.039f, 0.122f, 0.110f, 0.92f);
        public Color panelFrame = new Color(0.220f, 0.949f, 0.651f, 1.0f);

        public Color buttonFill = new Color(0.055f, 0.169f, 0.149f, 0.95f);
        public Color buttonFrame = new Color(0.220f, 0.949f, 0.651f, 1.0f);
        public Color buttonHighlight = new Color(0.122f, 0.659f, 0.541f, 1.0f);

        public Color tabActiveFill = new Color(0.082f, 0.278f, 0.239f, 1.0f);
        public Color tabInactiveFill = new Color(0.031f, 0.098f, 0.086f, 0.92f);
        public Color tabFrame = new Color(0.220f, 0.949f, 0.651f, 1.0f);

        public Color slotFill = new Color(0.016f, 0.055f, 0.047f, 1.0f);
        public Color slotFrame = new Color(0.122f, 0.659f, 0.541f, 1.0f);

        public Color tileFill = new Color(0.063f, 0.169f, 0.149f, 1.0f);
        public Color tileFrame = new Color(0.220f, 0.949f, 0.651f, 1.0f);

        public Color accentBar = new Color(0.220f, 0.949f, 0.651f, 1.0f);
        public Color divider = new Color(0.122f, 0.659f, 0.541f, 0.85f);

        public Color textPrimary = new Color(0.784f, 1.0f, 0.910f, 1.0f);
        public Color textSecondary = new Color(0.404f, 0.722f, 0.620f, 1.0f);
        public Color textAccent = new Color(0.220f, 0.949f, 0.651f, 1.0f);

        public Color dangerFill = new Color(0.212f, 0.075f, 0.090f, 0.95f);
        public Color dangerFrame = new Color(1.0f, 0.369f, 0.424f, 1.0f);

        public Color badgeFill = new Color(0.075f, 0.247f, 0.208f, 1.0f);
        public Color crtTint = new Color(0.220f, 0.949f, 0.651f, 1.0f);

        public Color ledLit = new Color(0.220f, 0.949f, 0.651f, 1.0f);
        public Color ledDim = new Color(0.078f, 0.200f, 0.173f, 1.0f);
        public Color compassTint = new Color(0.220f, 0.949f, 0.651f, 1.0f);
    }

    [CreateAssetMenu(menuName = "Proto/UI Theme Config", fileName = "ProtoUiThemeConfig")]
    public class ProtoUiThemeConfig : ScriptableObject
    {
        [Header("Layer Palettes")]
        [SerializeField] private ProtoUiThemePalette russianPalette = CreateDefaultRussianPalette();
        [SerializeField] private ProtoUiThemePalette chinesePalette = CreateDefaultChinesePalette();

        [Header("Sprites")]
        [SerializeField] private Sprite panelFill;
        [SerializeField] private Sprite panelFrameRu;
        [SerializeField] private Sprite panelFrameCn;
        [SerializeField] private Sprite buttonFill;
        [SerializeField] private Sprite buttonFrameRu;
        [SerializeField] private Sprite buttonFrameCn;
        [SerializeField] private Sprite tabFill;
        [SerializeField] private Sprite tabFrame;
        [SerializeField] private Sprite slotFrame;
        [SerializeField] private Sprite tilePlate;
        [SerializeField] private Sprite divider;
        [SerializeField] private Sprite compassDial;
        [SerializeField] private Sprite cableSegment;
        [SerializeField] private Sprite cableTerminal;
        [SerializeField] private Sprite ledLit;
        [SerializeField] private Sprite ledDim;
        [SerializeField] private Sprite colorSwatch;
        [SerializeField] private Sprite signalBars;

        [Header("CRT Materials")]
        [SerializeField] private Material terminalCrtMaterial;

        [Header("Glitch Timing")]
        [SerializeField, Min(0.05f)] private float dictionaryOpenGlitchDuration = 0.26f;
        [SerializeField, Range(0f, 1f)] private float dictionaryOpenGlitchIntensity = 0.90f;
        [SerializeField, Min(0.05f)] private float tabGlitchDuration = 0.24f;
        [SerializeField, Range(0f, 1f)] private float tabGlitchIntensity = 0.95f;
        [SerializeField, Min(0.05f)] private float layerGlitchDuration = 0.30f;
        [SerializeField, Range(0f, 1f)] private float layerGlitchIntensity = 0.80f;

        public ProtoUiThemePalette RussianPalette => russianPalette;
        public ProtoUiThemePalette ChinesePalette => chinesePalette;

        public Sprite PanelFill => panelFill;
        public Sprite PanelFrameRu => panelFrameRu;
        public Sprite PanelFrameCn => panelFrameCn;
        public Sprite ButtonFill => buttonFill;
        public Sprite ButtonFrameRu => buttonFrameRu;
        public Sprite ButtonFrameCn => buttonFrameCn;
        public Sprite TabFill => tabFill;
        public Sprite TabFrame => tabFrame;
        public Sprite SlotFrame => slotFrame;
        public Sprite TilePlate => tilePlate;
        public Sprite Divider => divider;
        public Sprite CompassDial => compassDial;
        public Sprite CableSegment => cableSegment;
        public Sprite CableTerminal => cableTerminal;
        public Sprite LedLit => ledLit;
        public Sprite LedDim => ledDim;
        public Sprite ColorSwatch => colorSwatch;
        public Sprite SignalBars => signalBars;

        public Material TerminalCrtMaterial => terminalCrtMaterial;

        public float DictionaryOpenGlitchDuration => dictionaryOpenGlitchDuration;
        public float DictionaryOpenGlitchIntensity => dictionaryOpenGlitchIntensity;
        public float TabGlitchDuration => tabGlitchDuration;
        public float TabGlitchIntensity => tabGlitchIntensity;
        public float LayerGlitchDuration => layerGlitchDuration;
        public float LayerGlitchIntensity => layerGlitchIntensity;

        public ProtoUiThemePalette GetPalette(RealityType reality)
        {
            return reality == RealityType.A ? russianPalette : chinesePalette;
        }

        public void Configure(
            Sprite pFill,
            Sprite pFrameRu,
            Sprite pFrameCn,
            Sprite bFill,
            Sprite bFrameRu,
            Sprite bFrameCn,
            Sprite tFill,
            Sprite tFrame,
            Sprite sFrame,
            Sprite tPlate,
            Sprite div,
            Sprite compass,
            Sprite cable,
            Sprite terminal,
            Sprite pipLit,
            Sprite pipDim,
            Sprite swatch,
            Sprite signal,
            Material termCrtMat)
        {
            russianPalette = CreateDefaultRussianPalette();
            chinesePalette = CreateDefaultChinesePalette();

            panelFill = pFill;
            panelFrameRu = pFrameRu;
            panelFrameCn = pFrameCn;
            buttonFill = bFill;
            buttonFrameRu = bFrameRu;
            buttonFrameCn = bFrameCn;
            tabFill = tFill;
            tabFrame = tFrame;
            slotFrame = sFrame;
            tilePlate = tPlate;
            divider = div;
            compassDial = compass;
            cableSegment = cable;
            cableTerminal = terminal;
            ledLit = pipLit;
            ledDim = pipDim;
            colorSwatch = swatch;
            signalBars = signal;
            terminalCrtMaterial = termCrtMat;

            SetGlitchTimings(0.26f, 0.90f, 0.24f, 0.95f, 0.30f, 0.80f);
        }

        public void SetGlitchTimings(
            float dictOpenDuration,
            float dictOpenIntensity,
            float tabDuration,
            float tabIntensity,
            float layerDuration,
            float layerIntensity)
        {
            dictionaryOpenGlitchDuration = Mathf.Max(0.05f, dictOpenDuration);
            dictionaryOpenGlitchIntensity = Mathf.Clamp01(dictOpenIntensity);
            tabGlitchDuration = Mathf.Max(0.05f, tabDuration);
            tabGlitchIntensity = Mathf.Clamp01(tabIntensity);
            layerGlitchDuration = Mathf.Max(0.05f, layerDuration);
            layerGlitchIntensity = Mathf.Clamp01(layerIntensity);
        }

        public static ProtoUiThemePalette CreateDefaultRussianPalette()
        {
            return new ProtoUiThemePalette
            {
                windowFill = new Color(0.024f, 0.078f, 0.071f, 0.95f),
                panelFill = new Color(0.039f, 0.122f, 0.110f, 0.92f),
                panelFrame = new Color(0.220f, 0.949f, 0.651f, 1.0f),
                buttonFill = new Color(0.055f, 0.169f, 0.149f, 0.95f),
                buttonFrame = new Color(0.220f, 0.949f, 0.651f, 1.0f),
                buttonHighlight = new Color(0.122f, 0.659f, 0.541f, 1.0f),
                tabActiveFill = new Color(0.082f, 0.278f, 0.239f, 1.0f),
                tabInactiveFill = new Color(0.031f, 0.098f, 0.086f, 0.92f),
                tabFrame = new Color(0.220f, 0.949f, 0.651f, 1.0f),
                slotFill = new Color(0.016f, 0.055f, 0.047f, 1.0f),
                slotFrame = new Color(0.122f, 0.659f, 0.541f, 1.0f),
                tileFill = new Color(0.063f, 0.169f, 0.149f, 1.0f),
                tileFrame = new Color(0.220f, 0.949f, 0.651f, 1.0f),
                accentBar = new Color(0.220f, 0.949f, 0.651f, 1.0f),
                divider = new Color(0.122f, 0.659f, 0.541f, 0.85f),
                textPrimary = new Color(0.784f, 1.0f, 0.910f, 1.0f),
                textSecondary = new Color(0.404f, 0.722f, 0.620f, 1.0f),
                textAccent = new Color(0.220f, 0.949f, 0.651f, 1.0f),
                dangerFill = new Color(0.212f, 0.075f, 0.090f, 0.95f),
                dangerFrame = new Color(1.0f, 0.369f, 0.424f, 1.0f),
                badgeFill = new Color(0.075f, 0.247f, 0.208f, 1.0f),
                crtTint = new Color(0.220f, 0.949f, 0.651f, 1.0f),
                ledLit = new Color(0.220f, 0.949f, 0.651f, 1.0f),
                ledDim = new Color(0.078f, 0.200f, 0.173f, 1.0f),
                compassTint = new Color(0.220f, 0.949f, 0.651f, 1.0f)
            };
        }

        public static ProtoUiThemePalette CreateDefaultChinesePalette()
        {
            return new ProtoUiThemePalette
            {
                windowFill = new Color(0.090f, 0.043f, 0.024f, 0.95f),
                panelFill = new Color(0.141f, 0.071f, 0.039f, 0.92f),
                panelFrame = new Color(1.0f, 0.702f, 0.220f, 1.0f),
                buttonFill = new Color(0.200f, 0.098f, 0.051f, 0.95f),
                buttonFrame = new Color(1.0f, 0.702f, 0.220f, 1.0f),
                buttonHighlight = new Color(0.878f, 0.353f, 0.169f, 1.0f),
                tabActiveFill = new Color(0.329f, 0.157f, 0.071f, 1.0f),
                tabInactiveFill = new Color(0.110f, 0.055f, 0.031f, 0.92f),
                tabFrame = new Color(1.0f, 0.702f, 0.220f, 1.0f),
                slotFill = new Color(0.071f, 0.031f, 0.016f, 1.0f),
                slotFrame = new Color(0.878f, 0.353f, 0.169f, 1.0f),
                tileFill = new Color(0.188f, 0.102f, 0.055f, 1.0f),
                tileFrame = new Color(1.0f, 0.702f, 0.220f, 1.0f),
                accentBar = new Color(1.0f, 0.702f, 0.220f, 1.0f),
                divider = new Color(0.878f, 0.353f, 0.169f, 0.85f),
                textPrimary = new Color(1.0f, 0.941f, 0.800f, 1.0f),
                textSecondary = new Color(0.788f, 0.541f, 0.333f, 1.0f),
                textAccent = new Color(1.0f, 0.702f, 0.220f, 1.0f),
                dangerFill = new Color(0.239f, 0.071f, 0.063f, 0.95f),
                dangerFrame = new Color(1.0f, 0.329f, 0.259f, 1.0f),
                badgeFill = new Color(0.329f, 0.145f, 0.071f, 1.0f),
                crtTint = new Color(1.0f, 0.702f, 0.220f, 1.0f),
                ledLit = new Color(1.0f, 0.702f, 0.220f, 1.0f),
                ledDim = new Color(0.239f, 0.118f, 0.067f, 1.0f),
                compassTint = new Color(1.0f, 0.702f, 0.220f, 1.0f)
            };
        }
    }
}
