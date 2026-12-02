
Shader "UI/FireflyGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Particle Texture", 2D) = "white" {}

        [HDR] _Color ("Glow Color", Color) = (1, 0.75, 0.2, 1)

        _Brightness ("Brightness", Range(0, 10)) = 2
        _CoreSize ("Core Size", Range(0.01, 0.9)) = 0.15
        _CoreIntensity ("Core Intensity", Range(0, 5)) = 2

        _GlowSize ("Glow Size", Range(0.01, 1)) = 0.9
        _GlowIntensity ("Glow Intensity", Range(0, 5)) = 0.65
        _GlowSoftness ("Glow Softness", Range(0.5, 8)) = 2

        _WhiteCore ("White Core", Range(0, 1)) = 1
        _UseTexture ("Use Particle Texture", Range(0, 1)) = 0

        // UI masking support
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "CanUseSpriteAtlas" = "False"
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

        Blend One One

        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            sampler2D _MainTex;

            float4 _Color;
            float4 _ClipRect;

            float _Brightness;
            float _CoreSize;
            float _CoreIntensity;

            float _GlowSize;
            float _GlowIntensity;
            float _GlowSoftness;

            float _WhiteCore;
            float _UseTexture;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;

                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;

                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                // Distance from particle center
                float2 centeredUV = i.uv * 2.0 - 1.0;
                float dist = length(centeredUV);

                // Bright central core
                float core = 1.0 - smoothstep(
                    0.0,
                    _CoreSize,
                    dist
                );

                core *= _CoreIntensity;

                // Soft outer glow
                float glow = saturate(
                    1.0 - dist / _GlowSize
                );

                glow = pow(glow, _GlowSoftness);
                glow *= _GlowIntensity;

                // Particle texture (optional)
                float4 tex = tex2D(_MainTex, i.uv);
                float textureMask = lerp(
                    1.0,
                    tex.a,
                    _UseTexture
                );

                // Color configuration
                float3 glowColor = _Color.rgb;

                float3 coreColor = lerp(
                    glowColor,
                    float3(1, 1, 1),
                    _WhiteCore
                );

                // Combine core and halo
                float3 finalColor =
                    coreColor * core +
                    glowColor * glow;

                // Respect Particle System color
                // and Color over Lifetime alpha
                float alpha =
                    i.color.a *
                    _Color.a *
                    textureMask;

                #ifdef UNITY_UI_CLIP_RECT
                    alpha *= UnityGet2DClipping(
                        i.worldPosition.xy,
                        _ClipRect
                    );
                #endif

                finalColor *= i.color.rgb;
                finalColor *= _Brightness;
                finalColor *= alpha;

                return float4(finalColor, 0);
            }

            ENDCG
        }
    }
}
