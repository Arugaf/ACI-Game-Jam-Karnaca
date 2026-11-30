using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Proto
{
    public enum ProtoUiThemeRole
    {
        WindowFill,
        PanelFill,
        PanelFrame,
        ButtonFill,
        ButtonFrame,
        TabActiveFill,
        TabInactiveFill,
        TabFrame,
        SlotFill,
        SlotFrame,
        TileFill,
        TileFrame,
        AccentBar,
        Divider,
        TextPrimary,
        TextSecondary,
        TextAccent,
        DangerFill,
        DangerFrame,
        BadgeFill,
        CompassDial,
        LedLit,
        LedDim,
        HeaderStatusText
    }

    /// <summary>
    /// Marks a UI Image and/or TextMeshProUGUI to automatically restyle when switching [RU] <-> [CN].
    /// </summary>
    public class ProtoUiThemeTarget : MonoBehaviour
    {
        [SerializeField] private ProtoUiThemeRole role;
        [SerializeField] private Image targetImage;
        [SerializeField] private TextMeshProUGUI targetText;
        [SerializeField] private Sprite ruSprite;
        [SerializeField] private Sprite cnSprite;
        [SerializeField] private string ruText;
        [SerializeField] private string cnText;
        [SerializeField] private bool preserveAlpha;

        public void Configure(
            ProtoUiThemeRole themeRole,
            Image image = null,
            TextMeshProUGUI text = null,
            Sprite russianSprite = null,
            Sprite chineseSprite = null,
            string russianText = null,
            string chineseText = null,
            bool keepAlpha = false)
        {
            role = themeRole;
            targetImage = image;
            targetText = text;
            ruSprite = russianSprite;
            cnSprite = chineseSprite;
            ruText = russianText;
            cnText = chineseText;
            preserveAlpha = keepAlpha;
        }

        public void Apply(ProtoUiThemePalette palette, bool isRussian)
        {
            if (palette == null)
                return;

            Color resolvedColor = ResolveColor(palette);

            if (targetImage != null)
            {
                if (preserveAlpha)
                    resolvedColor.a = targetImage.color.a;
                targetImage.color = resolvedColor;

                Sprite targetSprite = isRussian ? ruSprite : cnSprite;
                if (targetSprite != null)
                    targetImage.sprite = targetSprite;
            }

            if (targetText != null)
            {
                if (preserveAlpha)
                    resolvedColor.a = targetText.color.a;
                targetText.color = resolvedColor;

                string nextText = isRussian ? ruText : cnText;
                if (!string.IsNullOrEmpty(nextText))
                    targetText.text = nextText;
            }
        }

        private Color ResolveColor(ProtoUiThemePalette palette)
        {
            switch (role)
            {
                case ProtoUiThemeRole.WindowFill: return palette.windowFill;
                case ProtoUiThemeRole.PanelFill: return palette.panelFill;
                case ProtoUiThemeRole.PanelFrame: return palette.panelFrame;
                case ProtoUiThemeRole.ButtonFill: return palette.buttonFill;
                case ProtoUiThemeRole.ButtonFrame: return palette.buttonFrame;
                case ProtoUiThemeRole.TabActiveFill: return palette.tabActiveFill;
                case ProtoUiThemeRole.TabInactiveFill: return palette.tabInactiveFill;
                case ProtoUiThemeRole.TabFrame: return palette.tabFrame;
                case ProtoUiThemeRole.SlotFill: return palette.slotFill;
                case ProtoUiThemeRole.SlotFrame: return palette.slotFrame;
                case ProtoUiThemeRole.TileFill: return palette.tileFill;
                case ProtoUiThemeRole.TileFrame: return palette.tileFrame;
                case ProtoUiThemeRole.AccentBar: return palette.accentBar;
                case ProtoUiThemeRole.Divider: return palette.divider;
                case ProtoUiThemeRole.TextPrimary: return palette.textPrimary;
                case ProtoUiThemeRole.TextSecondary: return palette.textSecondary;
                case ProtoUiThemeRole.TextAccent: return palette.textAccent;
                case ProtoUiThemeRole.DangerFill: return palette.dangerFill;
                case ProtoUiThemeRole.DangerFrame: return palette.dangerFrame;
                case ProtoUiThemeRole.BadgeFill: return palette.badgeFill;
                case ProtoUiThemeRole.CompassDial: return palette.compassTint;
                case ProtoUiThemeRole.LedLit: return palette.ledLit;
                case ProtoUiThemeRole.LedDim: return palette.ledDim;
                case ProtoUiThemeRole.HeaderStatusText: return palette.textAccent;
                default: return palette.textPrimary;
            }
        }
    }
}
