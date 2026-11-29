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

        public void Configure(RealityManager manager, Material ruMat, Material cnMat)
        {
            realityManager = manager;
            targetRenderer = GetComponent<Renderer>();
            russianMaterial = ruMat;
            chineseMaterial = cnMat;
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

            if (targetRenderer != null)
            {
                Material target = isRussian ? russianMaterial : chineseMaterial;
                if (target != null)
                    targetRenderer.sharedMaterial = target;
            }

            if (russianRoot != null)
                russianRoot.SetActive(isRussian);

            if (chineseRoot != null)
                chineseRoot.SetActive(!isRussian);
        }
    }
}
