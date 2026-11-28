using UnityEngine;

/// <summary>
/// Highlights renderers from both reality model hierarchies, including
/// currently inactive models, so the highlight survives reality switching.
/// </summary>
public class ObjectHighlight : MonoBehaviour {
    [SerializeField] private Color highlightColor = Color.yellow;

    private Renderer[] renderers;
    private Material[][] materials;
    private Color[][] originalColors;
    private string[][] colorProperties;

    private void Awake() {
        // Include inactive renderers from both reality model trees.
        renderers = GetComponentsInChildren<Renderer>(true);

        materials = new Material[renderers.Length][];
        originalColors = new Color[renderers.Length][];
        colorProperties = new string[renderers.Length][];

        for (int i = 0; i < renderers.Length; i++) {
            materials[i] = renderers[i].materials;
            originalColors[i] = new Color[materials[i].Length];
            colorProperties[i] = new string[materials[i].Length];

            for (int j = 0; j < materials[i].Length; j++) {
                Material mat = materials[i][j];

                if (mat.HasProperty("_BaseColor"))
                    colorProperties[i][j] = "_BaseColor";
                else if (mat.HasProperty("_Color"))
                    colorProperties[i][j] = "_Color";

                string property = colorProperties[i][j];
                originalColors[i][j] = property != null ? mat.GetColor(property) : Color.white;
            }
        }
    }

    public void SetHighlighted(bool highlighted) {
        if (materials == null)
            return;

        for (int i = 0; i < materials.Length; i++) {
            for (int j = 0; j < materials[i].Length; j++) {
                Material mat = materials[i][j];
                string property = colorProperties[i][j];

                if (mat == null || property == null)
                    continue;

                mat.SetColor(property, highlighted ? highlightColor : originalColors[i][j]);
            }
        }
    }

    private void OnDestroy() {
        if (materials == null)
            return;

        for (int i = 0; i < materials.Length; i++) {
            for (int j = 0; j < materials[i].Length; j++) {
                if (materials[i][j] != null)
                    Destroy(materials[i][j]);
            }
        }
    }
}
