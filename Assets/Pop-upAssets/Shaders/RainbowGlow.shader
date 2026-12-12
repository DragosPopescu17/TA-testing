// Rainbow card glow - "Option B" (angle-driven gradient ramp)
// URP, unlit, additive. Works on a SpriteRenderer, a MeshRenderer quad, or a uGUI Image.
//
// Textures:
//   _MainTex   : glow mask. R = 1 at the card edge, fading to 0 at the glow radius. (Bake with Tools > Tech Art > Glow Texture Baker)
//   _RampTex   : looping rainbow strip. Wrap = Repeat, no mipmaps, sRGB on.
//   _RayNoise  : looping 1D noise strip for light rays. Wrap = Repeat, no mipmaps, sRGB off.
// Do NOT put _MainTex in a sprite atlas: the shader assumes the glow quad's UVs run 0..1.

Shader "TechArt/RainbowGlow"
{
    Properties
    {
        [NoScaleOffset] _MainTex   ("Glow Mask (R)", 2D) = "black" {}
        [NoScaleOffset] _RampTex   ("Rainbow Ramp (looping)", 2D) = "white" {}
        [NoScaleOffset] _RayNoise  ("Ray Noise (R, looping)", 2D) = "gray" {}

        [Header(Colour)]
        _HueOffset      ("Hue Offset (0-1 = one full cycle)", Float) = 0
        [Toggle(_WORLD_ANGLE)] _WorldAngle ("Rainbow fixed to screen (card spins through it)", Float) = 1
        _Intensity      ("Intensity", Range(0, 8)) = 1.5

        [Header(Halo)]
        _HaloPower      ("Halo Falloff Power", Range(0.5, 8)) = 2.5

        [Header(Rim)]
        _RimStart       ("Rim Start (mask value)", Range(0, 1)) = 0.9
        _RimIntensity   ("Rim Intensity", Range(0, 8)) = 2
        _RimTint        ("Rim Tint (0 = white, 1 = rainbow)", Range(0, 1)) = 0.3

        [Header(Rays)]
        _RayCount       ("Ray Tiling (whole number)", Float) = 3
        _RaySpeed       ("Ray Drift Speed", Float) = 0.02
        _RayStrength    ("Ray Strength", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Blend One One      // additive
        ZWrite Off
        Cull Off

        Pass
        {
            Name "RainbowGlow"
            // No LightMode tag -> SRPDefaultUnlit: draws in the URP Universal renderer AND the 2D renderer.

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _WORLD_ANGLE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_RampTex);  SAMPLER(sampler_RampTex);
            TEXTURE2D(_RayNoise); SAMPLER(sampler_RayNoise);

            CBUFFER_START(UnityPerMaterial)
                float _HueOffset;
                float _Intensity;
                float _HaloPower;
                float _RimStart;
                float _RimIntensity;
                float _RimTint;
                float _RayCount;
                float _RaySpeed;
                float _RayStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;      // SpriteRenderer colour / uGUI colour + CanvasGroup alpha
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4  color      : COLOR;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            // Direction from the quad's centre (uv 0.5) to this pixel, in WORLD XY.
            // Built from screen-space derivatives, so it is correct even when Unity batches sprites / UI
            // (batching destroys the object origin, so we can't just use the object position).
            // Valid for flat quads, which a card always is.
            float2 WorldOffsetFromQuadCentre (float2 uv, float3 positionWS)
            {
                float2 dUVdx = ddx(uv);          float2 dUVdy = ddy(uv);
                float2 dWdx  = ddx(positionWS.xy); float2 dWdy = ddy(positionWS.xy);

                // Jw: d(world)/d(screen), Juv: d(uv)/d(screen). world-per-uv = Jw * inverse(Juv)
                float det = dUVdx.x * dUVdy.y - dUVdy.x * dUVdx.y;
                float2x2 invJuv = float2x2( dUVdy.y, -dUVdy.x,
                                           -dUVdx.y,  dUVdx.x) / det;
                float2x2 Jw = float2x2(dWdx.x, dWdy.x,
                                       dWdx.y, dWdy.y);
                return mul(mul(Jw, invJuv), uv - 0.5);
            }

            half4 frag (Varyings i) : SV_Target
            {
                half mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).r;

                // 1. Angle around the card centre, remapped to 0..1
                #if defined(_WORLD_ANGLE)
                    float2 dir = WorldOffsetFromQuadCentre(i.uv, i.positionWS);  // rainbow stays put, card rotates through it
                #else
                    float2 dir = i.uv - 0.5;                                       // rainbow is glued to the card
                #endif
                float angle01 = atan2(dir.y, dir.x) * 0.15915494 + 0.5;           // 1 / (2*PI)

                // 2. Ramp lookup. _HueOffset just slides along the strip; Repeat wrap + frac makes it loop.
                //    LOD 0 on purpose: frac() has a hard jump at the seam, which would make the GPU pick a tiny mip there and draw a line.
                float rampU = frac(angle01 + _HueOffset);
                half3 rainbow = SAMPLE_TEXTURE2D_LOD(_RampTex, sampler_RampTex, float2(rampU, 0.5), 0).rgb;

                // 3. Light rays: same angle, tiled a whole number of times so there's no seam
                float rayU = angle01 * round(_RayCount) + _Time.y * _RaySpeed;
                half  ray  = SAMPLE_TEXTURE2D_LOD(_RayNoise, sampler_RayNoise, float2(rayU, 0.5), 0).r;
                // rays mostly affect the outer glow (low mask), leaving the edge clean
                half  rayMul = lerp(1.0, ray * 2.0, _RayStrength * (1.0 - mask));

                // 4. Layers
                half  halo   = pow(mask, _HaloPower);
                half  rim    = smoothstep(_RimStart, 1.0, mask);
                half3 rimCol = lerp(half3(1, 1, 1), rainbow, _RimTint);

                half3 col = rainbow * halo * rayMul + rimCol * rim * _RimIntensity;
                col *= _Intensity * i.color.rgb * i.color.a;

                return half4(col, 0);   // alpha unused with Blend One One
            }
            ENDHLSL
        }
    }
}
