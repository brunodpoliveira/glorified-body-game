// The dome of force of the laser deflect (rounds 407 and 408; the Akira frame, reference/characters/
// akira_laser_deflect_tetsuo.png): gold light added over the room. Bright at its rim and where the view grazes it, faint in
// its middle, with slow bands that flow out from the axis, a soft grain, and a ring and a glow that spread from the point where
// the stream meets it (_HitPoint, _HitStrength). Both faces. LaserDeflect sets the numbers. PROPOSED.
Shader "GB/ForceDome"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.7, 0.24, 1)
        _Intensity ("Intensity", Float) = 2.2
        _Fade ("Fade", Range(0, 1)) = 1
        _HitPoint ("Hit point (world)", Vector) = (0, 0, 0, 0)
        _HitStrength ("Hit strength", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForceDome"
            Tags { "LightMode" = "SRPDefaultUnlit" }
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
                float _Intensity;
                float _Fade;
                float4 _HitPoint;
                float _HitStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings vert (Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = i.uv;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash(c), b = Hash(c + float2(1, 0)), d = Hash(c + float2(0, 1)), e = Hash(c + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(d, e, f.x), f.y);
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float graze = pow(1.0 - abs(dot(n, v)), 2.0);
                float t = _Time.y;
                // Bands that flow out from the axis to the rim.
                float flow = frac(i.uv.y * 5.0 - t * 1.4);
                float bands = smoothstep(0.0, 0.2, flow) * smoothstep(0.55, 0.2, flow);
                // A grain that moves round the axis.
                float grain = Noise(float2(i.uv.x * 26.0 + t * 0.7, i.uv.y * 9.0 - t * 1.9));
                // The rim of the cap.
                float rim = smoothstep(0.78, 1.0, i.uv.y);
                // The contact: a bright core and a ring that runs out from it.
                float d = distance(i.positionWS, _HitPoint.xyz);
                float ring = exp(-pow((d - frac(t * 2.2) * 0.9) * 10.0, 2.0)) * (1.0 - frac(t * 2.2));
                float hit = (exp(-d * 5.0) * 1.6 + ring * 0.9) * _HitStrength;
                float a = 0.07 + graze * 0.85 + bands * 0.16 + grain * 0.1 + rim * 0.55 + hit;
                a *= _Fade;
                return half4(_Color.rgb * _Intensity * a, 1.0);
            }
            ENDHLSL
        }
    }
}
