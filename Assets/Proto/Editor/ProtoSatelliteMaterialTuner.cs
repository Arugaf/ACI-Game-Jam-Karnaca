#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Proto.Editor
{
    /// <summary>
    /// Editor utility for tuning metallic/smoothness properties of satellite URP Lit materials
    /// and ensuring a skybox-only ReflectionProbe in space scenes.
    /// </summary>
    public static class ProtoSatelliteMaterialTuner
    {
        private const string ProbeObjectName = "SpaceReflectionProbe";
        private const string UrpLitShaderName = "Universal Render Pipeline/Lit";

        private struct MaterialTexturePair
        {
            public readonly string MaterialPath;
            public readonly string TexturePath;

            public MaterialTexturePair(string materialPath, string texturePath)
            {
                MaterialPath = materialPath;
                TexturePath = texturePath;
            }
        }

        private static readonly MaterialTexturePair[] HullAndAntennaMaterials =
        {
            new MaterialTexturePair("Assets/3d/China/Materials/BigChina.mat", "Assets/3d/China/BigChina.png"),
            new MaterialTexturePair("Assets/3d/China/Materials/ChinaSmall.mat", "Assets/3d/China/ChinaSmall.png"),
            new MaterialTexturePair("Assets/3d/China/Materials/Antena.mat", "Assets/3d/China/Antena.png"),
            new MaterialTexturePair("Assets/3d/Russia/Materials/Big.mat", "Assets/3d/Russia/Big.png"),
            new MaterialTexturePair("Assets/3d/Russia/Materials/Small.mat", "Assets/3d/Russia/Small.png"),
            new MaterialTexturePair("Assets/3d/Russia/Materials/Antena.mat", "Assets/3d/Russia/Antena.png"),
            new MaterialTexturePair("Assets/3d/Materials/Russia.mat", null)
        };

        private static readonly MaterialTexturePair[] SolarPanelMaterials =
        {
            new MaterialTexturePair("Assets/3d/China/Materials/SolarLChina.mat", "Assets/3d/China/SolarLChina.png"),
            new MaterialTexturePair("Assets/3d/China/Materials/SolarRChina.mat", "Assets/3d/China/SolarRChina.png"),
            new MaterialTexturePair("Assets/3d/Russia/Materials/Lsolar.mat", "Assets/3d/Russia/Lsolar.png"),
            new MaterialTexturePair("Assets/3d/Russia/Materials/Rsolar.mat", "Assets/3d/Russia/Rsolar.png")
        };

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EnvironmentReflectionsId = Shader.PropertyToID("_EnvironmentReflections");
        private static readonly int SpecularHighlightsId = Shader.PropertyToID("_SpecularHighlights");

        [MenuItem("Proto/Tune Satellite Metallic Materials")]
        public static void ApplySatelliteMaterialSettings()
        {
            int updatedCount = 0;

            updatedCount += ApplyGroup(HullAndAntennaMaterials, metallic: 0.12f, smoothness: 0.10f);
            updatedCount += ApplyGroup(SolarPanelMaterials, metallic: 0.08f, smoothness: 0.14f);

            AssetDatabase.SaveAssets();
            Debug.Log($"[ProtoSatelliteMaterialTuner] Updated {updatedCount} satellite material(s).");
        }

        /// <summary>
        /// Finds an existing "SpaceReflectionProbe" child under <paramref name="parent"/> (when non-null)
        /// or creates a new one configured for skybox-only realtime reflections.
        /// </summary>
        public static ReflectionProbe EnsureSpaceReflectionProbe(
            Transform parent,
            Vector3 localPosition,
            Vector3 boxSize,
            float intensity = 1.15f)
        {
            Transform probeTransform = parent != null ? parent.Find(ProbeObjectName) : null;
            GameObject probeGo;

            if (probeTransform != null)
            {
                probeGo = probeTransform.gameObject;
            }
            else
            {
                probeGo = new GameObject(ProbeObjectName);
                probeTransform = probeGo.transform;
                if (parent != null)
                {
                    probeTransform.SetParent(parent, false);
                }
            }

            probeTransform.localPosition = localPosition;
            probeTransform.localRotation = Quaternion.identity;
            probeTransform.localScale = Vector3.one;

            ReflectionProbe probe = probeGo.GetComponent<ReflectionProbe>();
            if (probe == null)
            {
                probe = probeGo.AddComponent<ReflectionProbe>();
            }

            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = boxSize;
            probe.intensity = intensity;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.cullingMask = 0;

            EditorUtility.SetDirty(probe);
            return probe;
        }

        private static int ApplyGroup(MaterialTexturePair[] pairs, float metallic, float smoothness)
        {
            int count = 0;
            for (int i = 0; i < pairs.Length; i++)
            {
                string path = pairs[i].MaterialPath;
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    Debug.LogWarning($"[ProtoSatelliteMaterialTuner] Material not found at path: {path}");
                    continue;
                }

                if (mat.shader != null && mat.shader.name != UrpLitShaderName)
                {
                    Debug.LogWarning(
                        $"[ProtoSatelliteMaterialTuner] Material '{path}' uses shader '{mat.shader.name}' instead of '{UrpLitShaderName}'. Applying available properties without changing shader.");
                }

                string texturePath = pairs[i].TexturePath;
                if (!string.IsNullOrEmpty(texturePath))
                {
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                    if (tex != null)
                    {
                        if (mat.HasProperty(BaseMapId))
                        {
                            mat.SetTexture(BaseMapId, tex);
                        }

                        if (mat.HasProperty(MainTexId))
                        {
                            mat.SetTexture(MainTexId, tex);
                        }

                        if (mat.HasProperty(BaseColorId))
                        {
                            mat.SetColor(BaseColorId, Color.white);
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"[ProtoSatelliteMaterialTuner] Texture not found at path: {texturePath}");
                    }
                }

                if (mat.HasProperty(MetallicId))
                {
                    mat.SetFloat(MetallicId, metallic);
                }

                if (mat.HasProperty(SmoothnessId))
                {
                    mat.SetFloat(SmoothnessId, smoothness);
                }

                if (mat.HasProperty(EnvironmentReflectionsId))
                {
                    mat.SetFloat(EnvironmentReflectionsId, 0f);
                }

                if (mat.HasProperty(SpecularHighlightsId))
                {
                    mat.SetFloat(SpecularHighlightsId, 0f);
                }

                mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");

                EditorUtility.SetDirty(mat);
                count++;
            }

            return count;
        }
    }
}
#endif
