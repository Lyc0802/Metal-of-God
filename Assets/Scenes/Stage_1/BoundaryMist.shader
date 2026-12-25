Shader "Metal of God/Boundary Mist"
{
    Properties
    {
        _LowColor ("Lower Mist", Color) = (0.37, 0.43, 0.49, 1)
        _HighColor ("Upper Mist", Color) = (0.62, 0.66, 0.7, 1)
        _Scale ("Cloud Size (m)", Range(1, 50)) = 14
        _Speed ("Drift (m/s)", Range(0, 2)) = 0.32
        _Contrast ("Cloud Contrast", Range(0, 1)) = 0.38
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        ZWrite On
        Blend Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _LowColor;
            half4 _HighColor;
            float _Scale;
            float _Speed;
            float _Contrast;
        CBUFFER_END

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float height : TEXCOORD1;
        };

        Varyings Vert(float3 positionOS : POSITION)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(positionOS);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.height = saturate(positionOS.y + 0.5);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "BoundaryMist"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float MistHash(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float MistNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(MistHash(cell), MistHash(cell + float2(1,0)), f.x);
                float b = lerp(MistHash(cell + float2(0,1)), MistHash(cell + 1.0), f.x);
                return lerp(a, b, f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = float2(i.positionWS.z + i.positionWS.x * 0.73, i.positionWS.y * 1.65);
                p /= max(_Scale, 0.01);
                float drift = _Time.y * _Speed / max(_Scale, 0.01);
                float cloud = 0.60 * MistNoise(p - float2(drift, 0));
                cloud += 0.28 * MistNoise(p * 2.13 + float2(-drift * 1.4, drift * 0.23));
                cloud += 0.12 * MistNoise(p * 4.37 - float2(drift * 2.1, drift * 0.4));
                float shade = (cloud - 0.5) * _Contrast;
                float height = smoothstep(0.0, 1.0, i.height + shade);
                half3 color = lerp(_LowColor.rgb, _HighColor.rgb, height);
                return half4(color * (1.0 + shade), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthFrag
            half DepthFrag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
    }
}
