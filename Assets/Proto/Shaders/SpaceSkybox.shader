Shader "Proto/SpaceSkybox"
{
    Properties
    {
        _DeepSpaceColor ("Deep Space Color", Color) = (0.015, 0.022, 0.048, 1)
        _NebulaColorA ("Nebula Color A", Color) = (0.06, 0.14, 0.30, 1)
        _NebulaColorB ("Nebula Color B", Color) = (0.20, 0.07, 0.18, 1)
        _NebulaIntensity ("Nebula Intensity", Range(0, 2)) = 0.55
        _StarDensity ("Star Density", Range(20, 200)) = 85
        _StarBrightness ("Star Brightness", Range(0, 4)) = 1.6
        _RotationSpeed ("Rotation Speed", Range(-0.2, 0.2)) = 0.008
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepSpaceColor;
                half4 _NebulaColorA;
                half4 _NebulaColorB;
                half _NebulaIntensity;
                float _StarDensity;
                half _StarBrightness;
                float _RotationSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDirOS : TEXCOORD0;
            };

            float Hash31(float3 p)
            {
                p = frac(p * float3(443.8975, 397.2973, 491.1871));
                p += dot(p, p.yxz + 19.19);
                return frac((p.x + p.y) * p.z);
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(443.8975, 397.2973, 491.1871));
                p += dot(p, p.yxz + 19.19);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float ValueNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);

                return lerp(nxy0, nxy1, f.z);
            }

            float Fbm3D(float3 p)
            {
                float value = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    value += amp * ValueNoise3D(p);
                    p *= 2.03;
                    amp *= 0.5;
                }
                return value;
            }

            half3 StarLayer(float3 dir, float scale, float threshold, float sizeScale)
            {
                float3 p = dir * scale;
                // Screen-space footprint from continuous p (never from frac/dist) to avoid quad artifacts
                float px = max(length(ddx(p)), length(ddy(p)));

                float3 cell = floor(p);
                float3 local = frac(p);

                float rnd = Hash31(cell);
                if (rnd < threshold)
                    return half3(0, 0, 0);

                float3 jitter = Hash33(cell);
                float3 starPos = 0.25 + 0.5 * jitter;
                float dist = length(local - starPos);

                float starRadius = lerp(0.042, 0.092, frac(rnd * 37.13)) * sizeScale;
                float effectiveRadius = clamp(max(starRadius, px * 1.35), 0.001, 0.245);
                float energy = pow(saturate(starRadius / effectiveRadius), 1.25);
                float nyquistFade = 1.0 - smoothstep(0.18, 0.30, px);

                float t = saturate(dist / effectiveRadius);
                float core = 1.0 - t * t;
                core = core * core;

                float temp = frac(rnd * 91.31);
                half3 warm = half3(1.0, 0.86, 0.72);
                half3 cool = half3(0.76, 0.88, 1.0);
                half3 starColor = lerp(warm, cool, temp);

                return starColor * (core * energy * nyquistFade);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.viewDirOS = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.viewDirOS);

                // Gentle sky rotation around Y
                float angle = _Time.y * _RotationSpeed;
                float s = sin(angle);
                float c = cos(angle);
                dir.xz = float2(dir.x * c - dir.z * s, dir.x * s + dir.z * c);

                // Galactic band and soft nebula clouds
                float galacticPlane = exp(-abs(dot(dir, normalize(float3(0.25, 0.88, -0.38)))) * 3.8);
                float n1 = Fbm3D(dir * 2.4 + float3(1.2, 3.4, 2.1));
                float n2 = Fbm3D(dir * 4.5 - float3(2.8, 0.7, 4.3));

                half3 col = _DeepSpaceColor.rgb;
                col += _NebulaColorA.rgb * (n1 * galacticPlane * _NebulaIntensity);
                col += _NebulaColorB.rgb * (pow(n2, 1.6) * (0.35 + 0.65 * galacticPlane) * _NebulaIntensity);

                // Multi-layer stars on the unit sphere (no pole pinching)
                half3 stars = half3(0, 0, 0);
                stars += StarLayer(dir, _StarDensity, 0.86, 1.0) * 1.15;
                stars += StarLayer(dir + float3(0.37, 0.19, 0.51), _StarDensity * 1.35, 0.89, 0.85) * 0.85;
                stars += StarLayer(dir - float3(0.23, 0.61, 0.11), _StarDensity * 0.48, 0.94, 1.35) * 1.45;

                col += stars * _StarBrightness;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
