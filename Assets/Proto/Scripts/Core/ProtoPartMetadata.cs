using UnityEngine;

namespace Proto
{
    public class ProtoPartMetadata : MonoBehaviour
    {
        [SerializeField] private int partIndex;
        [SerializeField] private string partTitle;
        [SerializeField] private string puzzleSubtitle;
        [SerializeField] private bool isRepaired;
        [SerializeField] private Renderer primaryRenderer;
        [SerializeField] private Material repairedMaterial;

        public int PartIndex => partIndex;
        public string PartTitle => partTitle;
        public string PuzzleSubtitle => puzzleSubtitle;
        public bool IsRepaired => isRepaired;

        public void Configure(int index, string title, string subtitle)
        {
            partIndex = index;
            partTitle = title;
            puzzleSubtitle = subtitle;
        }

        public void ConfigureVisual(Renderer rend, Material repairedMat)
        {
            primaryRenderer = rend;
            repairedMaterial = repairedMat;
        }

        public void SetRepaired(bool repaired)
        {
            isRepaired = repaired;
            if (repaired && primaryRenderer != null && repairedMaterial != null)
                primaryRenderer.sharedMaterial = repairedMaterial;
        }
    }
}
