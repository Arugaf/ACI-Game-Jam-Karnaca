using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Highlights all renderers in this object's hierarchy, including inactive
/// reality models. Uses MaterialPropertyBlock instead of instantiating or
/// destroying materials, so refreshing after detachment cannot break shaders.
/// </summary>
public class ObjectHighlight : MonoBehaviour {
    [SerializeField] private Color highlightColor = Color.yellow;

    private Renderer[] renderers;
    private MaterialPropertyBlock propertyBlock;
    private string[][] colorProperties;
    private Color[][] originalColors;
    private bool isHighlighted;

    private void Awake() {
        propertyBlock = new MaterialPropertyBlock();
        RefreshRenderers();
    }

    /// <summary>
    /// Rebuilds the renderer cache after hierarchy changes. Does not create,
    /// replace, or destroy materials.
    /// </summary>
    public void RefreshRenderers() {
        if (propertyBlock == null)
            propertyBlock = new MaterialPropertyBlock();

        // If currently highlighted, restore the old cached renderers first.
        if (isHighlighted)
            ApplyHighlight(false);

        Renderer[] foundRenderers = GetComponentsInChildren<Renderer>(true);

        // Each AssemblyPart owns a separate highlight component. Exclude
        // renderers belonging to nested AssemblyParts from this cache.
        AssemblyPart ownerPart = GetComponent<AssemblyPart>();
        if (ownerPart != null) {
            List<Renderer> ownedRenderers = new List<Renderer>();
            foreach (Renderer candidate in foundRenderers) {
                if (candidate == null)
                    continue;

                AssemblyPart rendererPart =
                    candidate.GetComponentInParent<AssemblyPart>();

                if (rendererPart == ownerPart)
                    ownedRenderers.Add(candidate);
            }
            renderers = ownedRenderers.ToArray();
        }
        else {
            renderers = foundRenderers;
        }

        colorProperties = new string[renderers.Length][];
        originalColors = new Color[renderers.Length][];

        for (int i = 0; i < renderers.Length; i++) {
            Material[] sharedMaterials = renderers[i].sharedMaterials;
            colorProperties[i] = new string[sharedMaterials.Length];
            originalColors[i] = new Color[sharedMaterials.Length];

            for (int j = 0; j < sharedMaterials.Length; j++) {
                Material mat = sharedMaterials[j];

                if (mat == null)
                    continue;

                if (mat.HasProperty("_BaseColor"))
                    colorProperties[i][j] = "_BaseColor";
                else if (mat.HasProperty("_Color"))
                    colorProperties[i][j] = "_Color";

                string property = colorProperties[i][j];
                originalColors[i][j] =
                    property != null ? mat.GetColor(property) : Color.white;
            }
        }

        if (isHighlighted)
            ApplyHighlight(true);
    }

    public void SetHighlighted(bool highlighted) {
        isHighlighted = highlighted;
        ApplyHighlight(highlighted);
    }

    /// <summary>Changes the highlight tint without rebuilding the renderer cache.</summary>
    public void SetHighlightColor(Color color) {
        highlightColor = color;
        if (isHighlighted)
            ApplyHighlight(true);
    }

    private void ApplyHighlight(bool highlighted) {
        if (renderers == null || propertyBlock == null)
            return;

        for (int i = 0; i < renderers.Length; i++) {
            Renderer renderer = renderers[i];

            if (renderer == null)
                continue;

            for (int j = 0; j < colorProperties[i].Length; j++) {
                string property = colorProperties[i][j];

                if (string.IsNullOrEmpty(property))
                    continue;

                renderer.GetPropertyBlock(propertyBlock, j);
                propertyBlock.SetColor(
                    property,
                    highlighted ? highlightColor : originalColors[i][j]
                );
                renderer.SetPropertyBlock(propertyBlock, j);
                propertyBlock.Clear();
            }
        }
    }

    private void OnDestroy() {
        // Materials are owned by their renderers/assets, never by this helper.
        // Do not Destroy() them here.
    }
}
