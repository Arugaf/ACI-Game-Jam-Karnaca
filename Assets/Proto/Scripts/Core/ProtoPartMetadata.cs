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
        [SerializeField] private Renderer[] primaryRenderers;
        [SerializeField] private Material repairedMaterial;

        public int PartIndex => partIndex;
        public string PartTitle => partTitle;
        public string PuzzleSubtitle => puzzleSubtitle;
        public bool IsRepaired => isRepaired;

        private void Awake()
        {
            if (isRepaired)
                SyncMotionLock(true);
        }

        public void Configure(int index, string title, string subtitle)
        {
            partIndex = index;
            partTitle = title;
            puzzleSubtitle = subtitle;
        }

        public void ConfigureVisual(Renderer rend, Material repairedMat)
        {
            primaryRenderer = rend;
            primaryRenderers = rend != null ? new[] { rend } : null;
            repairedMaterial = repairedMat;
        }

        public void ConfigureVisual(Renderer[] rends, Material repairedMat)
        {
            primaryRenderers = rends;
            primaryRenderer = rends != null && rends.Length > 0 ? rends[0] : null;
            repairedMaterial = repairedMat;
        }

        public void SetRepaired(bool repaired)
        {
            isRepaired = repaired;
            SyncMotionLock(repaired);

            if (!repaired || repairedMaterial == null)
                return;

            if (primaryRenderers != null && primaryRenderers.Length > 0)
            {
                for (int i = 0; i < primaryRenderers.Length; i++)
                {
                    if (primaryRenderers[i] != null)
                        ApplyMaterialToAllSlots(primaryRenderers[i], repairedMaterial);
                }
            }
            else if (primaryRenderer != null)
            {
                ApplyMaterialToAllSlots(primaryRenderer, repairedMaterial);
            }
        }

        private static void ApplyMaterialToAllSlots(Renderer rend, Material mat)
        {
            int count = Mathf.Max(1, rend.sharedMaterials.Length);
            if (count == 1)
            {
                rend.sharedMaterial = mat;
                return;
            }

            var arr = new Material[count];
            for (int i = 0; i < count; i++)
                arr[i] = mat;
            rend.sharedMaterials = arr;
        }

        private void SyncMotionLock(bool locked)
        {
            ZeroGravityObject zgo = GetComponent<ZeroGravityObject>();
            if (zgo == null)
                zgo = GetComponentInParent<ZeroGravityObject>();

            if (zgo != null)
                zgo.SetMotionLocked(locked);
        }
    }
}
