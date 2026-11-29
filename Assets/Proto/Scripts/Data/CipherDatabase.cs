using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Proto
{
    public enum CipherCategory
    {
        Direction,
        Color,
        Number
    }

    public enum LayerMode
    {
        Russian = 0,
        Chinese = 1
    }

    [Serializable]
    public class CipherEntry
    {
        [SerializeField] private string id;
        [SerializeField] private CipherCategory category;
        [SerializeField] private string meaningRu;
        [SerializeField] private string meaningEn;
        [SerializeField] private string russianWord;
        [SerializeField] private string chineseGlyph;
        [SerializeField] private Color swatchColor = Color.white;
        [SerializeField] private int numberValue;
        [SerializeField] private LayerMode exclusiveLayer = LayerMode.Russian;

        public string Id => id;
        public CipherCategory Category => category;
        public string MeaningRu => meaningRu;
        public string MeaningEn => meaningEn;
        public string RussianWord => russianWord;
        public string ChineseGlyph => chineseGlyph;
        public Color SwatchColor => swatchColor;
        public int NumberValue => numberValue;
        public LayerMode ExclusiveLayer => exclusiveLayer;
        public string ActiveCipherText => exclusiveLayer == LayerMode.Russian ? russianWord : chineseGlyph;

        public CipherEntry(
            string id,
            CipherCategory category,
            string meaningRu,
            string meaningEn,
            string russianWord,
            string chineseGlyph,
            Color swatchColor,
            LayerMode exclusiveLayer,
            int numberValue = 0)
        {
            this.id = id;
            this.category = category;
            this.meaningRu = meaningRu;
            this.meaningEn = meaningEn;
            this.russianWord = russianWord;
            this.chineseGlyph = chineseGlyph;
            this.swatchColor = swatchColor;
            this.exclusiveLayer = exclusiveLayer;
            this.numberValue = numberValue;
        }
    }

    [CreateAssetMenu(fileName = "CipherDatabase", menuName = "Proto/Cipher Database")]
    public class CipherDatabase : ScriptableObject
    {
        [SerializeField] private List<CipherEntry> entries = new List<CipherEntry>();

        public IReadOnlyList<CipherEntry> Entries => entries;

        public CipherEntry GetById(string id)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Id == id)
                    return entries[i];
            }

            return null;
        }

        public string GetAllChineseGlyphsString()
        {
            var sb = new StringBuilder(entries.Count * 2);
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].ExclusiveLayer != LayerMode.Chinese)
                    continue;

                if (sb.Length > 0) sb.Append(' ');
                sb.Append(entries[i].ChineseGlyph);
            }

            return sb.ToString();
        }

        [ContextMenu("Populate Default GDD Entries")]
        public void PopulateDefaultGddEntries()
        {
            entries.Clear();

            // Directions (4): 2 Russian-only, 2 Chinese-only
            entries.Add(new CipherEntry("dir_left", CipherCategory.Direction, "Влево", "Left", "ЛУНА", "月", Color.white, LayerMode.Russian));
            entries.Add(new CipherEntry("dir_right", CipherCategory.Direction, "Вправо", "Right", "СОЛНЦЕ", "日", Color.white, LayerMode.Chinese));
            entries.Add(new CipherEntry("dir_up", CipherCategory.Direction, "Вверх", "Up", "ГОРА", "山", Color.white, LayerMode.Chinese));
            entries.Add(new CipherEntry("dir_down", CipherCategory.Direction, "Вниз", "Down", "ВОДА", "水", Color.white, LayerMode.Russian));

            // Colors (4): 2 Russian-only, 2 Chinese-only
            entries.Add(new CipherEntry("col_yellow", CipherCategory.Color, "Жёлтый", "Yellow", "ОГОНЬ", "火", new Color(0.98f, 0.80f, 0.14f, 1f), LayerMode.Russian));
            entries.Add(new CipherEntry("col_blue", CipherCategory.Color, "Синий", "Blue", "ЛЕС", "木", new Color(0.22f, 0.55f, 0.96f, 1f), LayerMode.Russian));
            entries.Add(new CipherEntry("col_green", CipherCategory.Color, "Зелёный", "Green", "ВЕТЕР", "风", new Color(0.18f, 0.80f, 0.44f, 1f), LayerMode.Chinese));
            entries.Add(new CipherEntry("col_red", CipherCategory.Color, "Красный", "Red", "КАМЕНЬ", "石", new Color(0.92f, 0.26f, 0.26f, 1f), LayerMode.Chinese));

            // Numbers 1..6 (6): 3 Russian-only, 3 Chinese-only
            entries.Add(new CipherEntry("num_1", CipherCategory.Number, "1", "1", "ПТИЦА", "鸟", Color.white, LayerMode.Chinese, 1));
            entries.Add(new CipherEntry("num_2", CipherCategory.Number, "2", "2", "РЕКА", "川", Color.white, LayerMode.Russian, 2));
            entries.Add(new CipherEntry("num_3", CipherCategory.Number, "3", "3", "ОБЛАКО", "云", Color.white, LayerMode.Chinese, 3));
            entries.Add(new CipherEntry("num_4", CipherCategory.Number, "4", "4", "ДОЖДЬ", "雨", Color.white, LayerMode.Russian, 4));
            entries.Add(new CipherEntry("num_5", CipherCategory.Number, "5", "5", "СНЕГ", "雪", Color.white, LayerMode.Chinese, 5));
            entries.Add(new CipherEntry("num_6", CipherCategory.Number, "6", "6", "ЗВЕЗДА", "星", Color.white, LayerMode.Russian, 6));
        }
    }
}
