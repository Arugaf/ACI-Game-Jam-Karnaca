using UnityEngine;

namespace Proto
{
    public class ProtoLayerVisual : MonoBehaviour
    {
        [SerializeField] private RealityManager realityManager;
        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private Material russianMaterial;
        [SerializeField] private Material chineseMaterial;
        [SerializeField] private GameObject russianRoot;
        [SerializeField] private GameObject chineseRoot;
        [SerializeField] private ProtoPartMetadata partMetadata;

        public void Configure(RealityManager manager, Material ruMat, Material cnMat, Renderer target = null)
        {
            realityManager = manager;
            targetRenderer = target != null ? target : GetComponent<Renderer>();
            russianMaterial = ruMat;
            chineseMaterial = cnMat;
            if (partMetadata == null)
                partMetadata = GetComponentInParent<ProtoPartMetadata>();
        }

        public void ConfigureRoots(RealityManager manager, GameObject ruRoot, GameObject cnRoot)
        {
            realityManager = manager;
            russianRoot = ruRoot;
            chineseRoot = cnRoot;
        }

        private void Awake()
        {
            if (targetRenderer == null)
                targetRenderer = GetComponent<Renderer>();
            if (partMetadata == null)
                partMetadata = GetComponentInParent<ProtoPartMetadata>();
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
            bool isRussian = reality == RealityType.A;

            if (targetRenderer != null && (partMetadata == null || !partMetadata.IsRepaired))
            {
                Material target = isRussian ? russianMaterial : chineseMaterial;
                if (target != null)
                    ApplyMaterialToAllSlots(targetRenderer, target);
            }

            if (russianRoot != null)
                russianRoot.SetActive(isRussian);

            if (chineseRoot != null)
                chineseRoot.SetActive(!isRussian);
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
    }
}
