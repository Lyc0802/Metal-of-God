Shader "Metal of God/Castle Sky"
{
    Properties
    {
        [NoScaleOffset] _Clouds ("Cloud field", 2D) = "gray" {}
        [NoScaleOffset] _Hills ("Skyline", 2D) = "black" {}
        _Horizon ("Horizon", Color) = (0.62,0.66,0.70,1)
        _Zenith ("Zenith", Color) = (0.22,0.34,0.48,1)
        _Coverage ("Cloud cover", Range(0,1)) = 0.54
        _Wind ("Wind speed", Range(0,2)) = 0.35
        _Exposure ("Exposure", Range(0,3)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Clouds);
            SAMPLER(sampler_Clouds);
            TEXTURE2D(_Hills);
            SAMPLER(sampler_Hills);
            CBUFFER_START(UnityPerMaterial)
                half4 _Horizon, _Zenith;
                float _Coverage, _Wind, _Exposure;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 ray : TEXCOORD0;
            };

            Varyings Vert(float3 pos : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(pos);
                o.ray = pos;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.ray);
                float h = saturate(d.y);
                float3 sky = lerp(_Horizon.rgb, _Zenith.rgb, sqrt(h));
                // Match the Stage_1 directional light at pitch 50, yaw -151.184.
                float3 sun = normalize(float3(0.31,0.766,0.563));
                float alignment = saturate(dot(d,sun));
                float2 wind = _Time.y * _Wind * float2(0.002,0.00037);
                float2 p = d.xz * (0.29 / (h + 0.16));
                float coarse = SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,p + wind).r;
                float fine = SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,p * 3.8 + wind * 1.7).r;
                float density = 0.77 * coarse + 0.23 * fine + _Coverage - 0.5;
                float cloud = smoothstep(0.35,0.65,density) * smoothstep(0.015,0.28,h);
                float3 warm = float3(1.0,0.83,0.58);
                float3 vapor = lerp(float3(0.67,0.71,0.74),float3(0.16,0.205,0.26),smoothstep(0.43,0.93,density));
                vapor += warm * 0.52 * pow(alignment,10.0);
                sky = lerp(sky,vapor,cloud);
                sky += warm * (0.72 * pow(alignment,24.0) + 2.5 * pow(alignment,320.0)
                    + 5.0 * smoothstep(0.99987,0.99996,alignment)) * (1.0 - 0.84 * cloud);

                // Use continuous angular derivatives across the panorama seam.
                float u = atan2(d.x,d.z + 1e-7) / (2.0 * PI) + 0.5;
                float2 uv = float2(u,0.5 + d.y * 1.6);
                float2 gx = ddx(uv), gy = ddy(uv);
                gx.x -= round(gx.x);
                gy.x -= round(gy.x);
                float ridge = SAMPLE_TEXTURE2D_GRAD(_Hills,sampler_Hills,uv,gx,gy).r;
                float mist = smoothstep(-0.32,0.05,d.y) * (1.0 - smoothstep(0.23,0.31,d.y));
                sky = lerp(sky, float3(0.057,0.091,0.134), ridge * mist);
                sky = lerp(sky, float3(0.11,0.15,0.20),smoothstep(0.0,0.35,-d.y));
                return half4(sky * _Exposure,1);
            }
            ENDHLSL
        }
    }
}
