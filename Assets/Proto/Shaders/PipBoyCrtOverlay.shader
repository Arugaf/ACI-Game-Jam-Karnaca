Shader "Proto/PipBoyCrtOverlay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (0.22, 0.95, 0.65, 1)
        _ScanlineDensity ("Scanline Density", Float) = 240.0
        _ScanlineAlpha ("Scanline Alpha", Range(0, 0.5)) = 0.14
        _RollSpeed ("Roll Bar Speed", Float) = 0.22
        _RollAlpha ("Roll Bar Alpha", Range(0, 0.4)) = 0.08
        _VignetteStrength ("Vignette Strength", Range(0, 1)) = 0.35
        _GlitchIntensity ("Glitch Intensity", Range(0, 1)) = 0.0
        _GlitchTime ("Glitch Time", Float) = 0.0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            float _ScanlineDensity;
            float _ScanlineAlpha;
            float _RollSpeed;
            float _RollAlpha;
            float _VignetteStrength;
            float _GlitchIntensity;
            float _GlitchTime;

            float hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 texSample = tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd;
                float2 uv = IN.texcoord;

                // Horizontal scanlines
                float scanMask = 0.5 + 0.5 * sin(uv.y * _ScanlineDensity * 3.14159265);
                float scanAlpha = (1.0 - scanMask) * _ScanlineAlpha;

                // Soft rolling CRT refresh bar
                float rollDist = frac(uv.y + _Time.y * _RollSpeed) - 0.5;
                float rollBar = exp(-rollDist * rollDist * 32.0);
                float rollAlpha = rollBar * _RollAlpha;

                // Subtle CRT edge vignette
                float2 centered = uv - float2(0.5, 0.5);
                float distSq = dot(centered, centered) * 4.0;
                float vignette = saturate(distSq * _VignetteStrength);

                // Phosphor tint from vertex/material color
                fixed3 tintColor = IN.color.rgb;
                fixed3 outRgb = tintColor * (0.65 * scanMask + 0.55 * rollBar);
                float outAlpha = scanAlpha + rollAlpha + vignette * 0.42;

                // Vignette darkens edges without washing out the center
                outRgb = lerp(outRgb, fixed3(0.0, 0.0, 0.0), saturate(vignette * 0.85));

                // Brief CRT static / tracking tear interference on tab or layer switch
                if (_GlitchIntensity > 0.001)
                {
                    float gTime = floor(_GlitchTime * 36.0);
                    float bandIndex = floor(uv.y * 26.0);
                    float bandRand = hash12(float2(bandIndex, gTime));
                    float bandMask = step(0.58 - _GlitchIntensity * 0.35, bandRand);

                    // Horizontal tracking tear line
                    float tearCenter = frac(sin(gTime * 12.9898) * 43758.5453);
                    float tearDist = abs(uv.y - tearCenter);
                    float tearLine = smoothstep(0.032, 0.0, tearDist);

                    // Fine phosphor snow/grain
                    float2 grainCoord = floor(uv * float2(220.0, 140.0));
                    float snow = hash12(grainCoord + gTime * 7.13);
                    float snowMask = step(0.72, snow) * 0.55 + snow * 0.35;

                    float glitchMask = saturate(bandMask * 0.65 + tearLine * 1.1 + snowMask * 0.45) * _GlitchIntensity;
                    fixed3 glitchColor = lerp(tintColor * 1.35, fixed3(0.95, 1.0, 0.98), tearLine * 0.75 + snowMask * 0.35);

                    outRgb = lerp(outRgb, glitchColor, saturate(glitchMask));
                    outAlpha = saturate(outAlpha + glitchMask * 0.52);
                }

                half4 color = half4(outRgb, saturate(outAlpha * IN.color.a * texSample.a));

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
