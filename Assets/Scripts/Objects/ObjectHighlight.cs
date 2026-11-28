using UnityEngine;

public class ObjectHighlight : MonoBehaviour {
    [SerializeField] private Color highlightColor = Color.yellow;

    private Renderer[] renderers;
    private Material[][] materials;
    private Color[][] originalColors;

    private void Awake() {
        renderers = GetComponentsInChildren<Renderer>();

        materials = new Material[renderers.Length][];
        originalColors = new Color[renderers.Length][];

        for (int i = 0; i < renderers.Length; i++) {
            materials[i] = renderers[i].materials;
            originalColors[i] = new Color[materials[i].Length];

            for (int j = 0; j < materials[i].Length; j++) {
                Material mat = materials[i][j];

                if (mat.HasProperty("_BaseColor"))
                    originalColors[i][j] = mat.GetColor("_BaseColor");
                else if (mat.HasProperty("_Color"))
                    originalColors[i][j] = mat.GetColor("_Color");
                else
                    originalColors[i][j] = Color.white;
            }
        }
    }

    public void SetHighlighted(bool highlighted) {
        for (int i = 0; i < materials.Length; i++) {
            for (int j = 0; j < materials[i].Length; j++) {
                Material mat = materials[i][j];

                string property = mat.HasProperty("_BaseColor")
                    ? "_BaseColor"
                    : "_Color";

                if (!mat.HasProperty(property))
                    continue;

                mat.SetColor(
                    property,
                    highlighted
                        ? highlightColor
                        : originalColors[i][j]
                );
            }
        }
    }
}