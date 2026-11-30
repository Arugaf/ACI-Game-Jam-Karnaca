using TMPro;
using UnityEngine;

namespace Proto
{
    /// <summary>
    /// Updates a 3D/UI TextMeshPro label from CipherDatabase when RealityManager switches between [Р] and [К].
    /// </summary>
    public class ProtoCipherLabel : MonoBehaviour
    {
        [SerializeField] private RealityManager realityManager;
        [SerializeField] private CipherDatabase cipherDatabase;
        [SerializeField] private string cipherId;
        [SerializeField] private TMP_Text targetText;
        [SerializeField] private Color russianTextColor = new Color(0.45f, 1f, 0.78f, 1f);
        [SerializeField] private Color chineseTextColor = new Color(1f, 0.82f, 0.36f, 1f);
        [SerializeField] private Color inactiveTextColor = new Color(0.45f, 0.50f, 0.60f, 0.55f);
        [SerializeField] private string inactivePlaceholder = "---";
        [SerializeField] private float russianFontSize = 2.4f;
        [SerializeField] private float chineseFontSize = 3.8f;

        public void Configure(
            RealityManager manager,
            CipherDatabase database,
            string id,
            TMP_Text text,
            float ruSize,
            float cnSize)
        {
            realityManager = manager;
            cipherDatabase = database;
            cipherId = id;
            targetText = text;
            russianFontSize = ruSize;
            chineseFontSize = cnSize;
        }

        private void OnEnable()
        {
            if (realityManager != null)
            {
                realityManager.RealityChanged += HandleRealityChanged;
                HandleRealityChanged(realityManager.CurrentReality);
            }
        }

        private void OnDisable()
        {
            if (realityManager != null)
                realityManager.RealityChanged -= HandleRealityChanged;
        }

        private void HandleRealityChanged(RealityType reality)
        {
            if (targetText == null || cipherDatabase == null)
                return;

            CipherEntry entry = cipherDatabase.GetById(cipherId);
            if (entry == null)
                return;

            bool isRussian = reality == RealityType.A;
            bool visibleInThisLayer =
                (isRussian && entry.ExclusiveLayer == LayerMode.Russian) ||
                (!isRussian && entry.ExclusiveLayer == LayerMode.Chinese);

            if (visibleInThisLayer)
            {
                targetText.text = entry.ActiveCipherText;
                targetText.color = isRussian ? russianTextColor : chineseTextColor;
                targetText.fontSize = isRussian ? russianFontSize : chineseFontSize;
            }
            else
            {
                targetText.text = inactivePlaceholder;
                targetText.color = inactiveTextColor;
                targetText.fontSize = russianFontSize;
            }
        }
    }
}
