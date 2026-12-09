// Round 650 (Bruno: "Approve, add sprites"): the glow sprite on each eye of the cryo hybrid (HybridEyes), ultraviolet as the eyes
// in the Belly frame 55. Additive and unlit on a quad that faces the camera: a white-violet core and a violet halo, drawn in the
// shader from the quad's UV (no texture). It is not a light: it lights nothing (round 452). The depth test stays on, so the
// head and the walls hide it.
Shader "GB/EyeGlow"
{
    Properties
    {
        _Color ("Halo colour", Color) = (0.42, 0.24, 1.0, 1)
        _Core ("Core colour", Color) = (0.92, 0.86, 1.0, 1)
        _Intensity ("Intensity (HDR)", Float) = 3
        _CoreSize ("Core radius (0..1)", Range(0.05, 0.8)) = 0.28
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Additive"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Core;
                half _Intensity;
                half _CoreSize;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert (Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv * 2.0 - 1.0;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half r = length(i.uv);
                half halo = saturate(1.0 - r); halo *= halo;
                half core = saturate(1.0 - r / _CoreSize);
                half3 c = (_Color.rgb * halo + _Core.rgb * core * core) * _Intensity;
                return half4(c, 0);
            }
            ENDHLSL
        }
    }
}
