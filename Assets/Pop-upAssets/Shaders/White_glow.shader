Shader "Custom/White_glow"
{
 Properties
    {
        [PerRendererData] _MainTex ("Sticker Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _ShineAmount ("Shine Amount", Range(0,1)) = 0
        [HDR] _ShineColor ("Shine Color", Color) = (1,1,1,1)

        _Brightness ("Brightness", Range(1,5)) = 1.5
        _ShineSpeed ("Shine Speed", Range(0,10)) = 3
        _ShineWidth ("Shine Width", Range(0.01,1)) = 0.25
        _ShineIntensity ("Shine Intensity", Range(0,5)) = 1.5
        _ShineAngle ("Shine Angle", Range(-180,180)) = 30

        // UI masking support
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)]
        _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "CanUseSpriteAtlas" = "True"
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
            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;

            float4 _Color;
            float4 _ShineColor;
            float4 _ClipRect;

            float _ShineAmount;
            float _Brightness;
            float _ShineSpeed;
            float _ShineWidth;
            float _ShineIntensity;
            float _ShineAngle;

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
                o.color = v.color * _Color;

                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 original =
                    tex2D(_MainTex, i.uv) * i.color;

                // White surface during spinning.
                float3 whiteColor =
                    _ShineColor.rgb * _Brightness;

                float3 result = lerp(
                    original.rgb,
                    whiteColor,
                    _ShineAmount
                );

                // Highlight direction.
                float angle = radians(_ShineAngle);

                float2 direction = float2(
                    cos(angle),
                    sin(angle)
                );

                float diagonal = dot(
                    i.uv - 0.5,
                    direction
                );

                // Moving highlight.
                float shinePosition = lerp(
                    -1.5,
                    1.5,
                    frac(_Time.y * _ShineSpeed)
                );

                float distanceToShine =
                    abs(diagonal - shinePosition);

                float shine = 1.0 - smoothstep(
                    0.0,
                    _ShineWidth,
                    distanceToShine
                );

                // Highlight is only visible when activated.
                result +=
                    shine *
                    _ShineColor.rgb *
                    _ShineIntensity *
                    _ShineAmount;

                // Preserve sprite transparency.
                float alpha = original.a;

                #ifdef UNITY_UI_CLIP_RECT
                    alpha *= UnityGet2DClipping(
                        i.worldPosition.xy,
                        _ClipRect
                    );
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                    clip(alpha - 0.001);
                #endif

                return float4(result, alpha);
            }

            ENDCG
        }
    }
}