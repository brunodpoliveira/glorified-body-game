// The red LED bars of the T54 server rack of G17 (round 243: "red LED bars"; round 246: the model passes).
// The recipe is T54's (production/tests/T54_hybrid_and_unique_props/scripts/make_rack_maps.py):
//   dots     = the LED dots of one face (UV0, _EmissionMap)
//   mask     = R: the on and off runs of each pixel column along v (it wraps, so it scrolls); G: the speed of the
//              column; B: a flicker phase (UV1, _MaskMap, 16 faces x 64 px in u)
//   emission = dots * on * flicker * _Intensity
// Unlit: the LEDs light themselves. The dark face colour shows where a LED is off.
Shader "GlorifiedBody/RackLed"
{
    Properties
    {
        [MainColor] _BaseColor("Face colour (off)", Color) = (0.008, 0.008, 0.009, 1)
        _EmissionMap("LED dots (UV0)", 2D) = "black" {}
        _MaskMap("Run mask (UV1): R runs, G speed, B flicker", 2D) = "black" {}
        _Intensity("Intensity", Float) = 3
        _Speed("Speed scale", Float) = 1
        _TimeOffset("Time offset (seconds: a second rack out of step, a still shot)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _EmissionMap_ST;
                float4 _MaskMap_ST;
                half _Intensity;
                half _Speed;
                float _TimeOffset;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float fog : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv0 = i.uv0;
                o.uv1 = i.uv1;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _Speed + _TimeOffset;
                half3 dots = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv0).rgb;
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv1);
                half run = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv1 + float2(0, t * (0.15 + 0.6 * mask.g))).r;
                half flicker = step(0.12, frac(sin((floor(t * 12) + mask.b * 97) * 43758.5)));
                half3 col = _BaseColor.rgb + dots * step(0.5, run) * lerp(1, flicker, 0.35) * _Intensity;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
        // Shadows and depth from URP's own passes.
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
