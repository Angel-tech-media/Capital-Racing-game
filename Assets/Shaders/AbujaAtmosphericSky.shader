Shader "Abuja/AtmosphericSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.12, 0.28, 0.58, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.42, 0.58, 0.78, 1)
        _HorizonColor ("Horizon Color", Color) = (0.88, 0.68, 0.48, 1)
        _GroundColor ("Ground Bounce Color", Color) = (0.18, 0.14, 0.12, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.90, 0.72, 1)
        _SunDir ("Sun Direction", Vector) = (0.4, 0.35, 0.85, 0)
        _SunSize ("Sun Disk Size", Range(0.995, 0.9999)) = 0.9991
        _SunHaloIntensity ("Sun Halo Intensity", Range(0, 4)) = 1.6
        _CloudColor ("Cloud Color", Color) = (0.95, 0.92, 0.88, 1)
        _CloudRimColor ("Cloud Rim Color", Color) = (1.0, 0.78, 0.52, 1)
        _CloudCoverage ("Cloud Coverage", Range(0, 1)) = 0.42
        _NightFactor ("Night Factor", Range(0, 1)) = 0.0
        _CityGlowColor ("City Horizon Glow", Color) = (0.95, 0.48, 0.16, 1)
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirOS : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor;
                float4 _MidSkyColor;
                float4 _HorizonColor;
                float4 _GroundColor;
                float4 _SunColor;
                float4 _SunDir;
                float _SunSize;
                float _SunHaloIntensity;
                float4 _CloudColor;
                float4 _CloudRimColor;
                float _CloudCoverage;
                float _NightFactor;
                float4 _CityGlowColor;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm3(float2 p)
            {
                float v = 0.0;
                float amp = 0.52;
                float2 shift = float2(19.7, 37.3);
                for (int i = 0; i < 3; i++)
                {
                    v += amp * Noise2D(p);
                    p = p * 2.08 + shift;
                    amp *= 0.48;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.dirOS);
                float3 sunDir = normalize(_SunDir.xyz);
                float elev = dir.y;

                // 1. Multi-stop atmospheric sky gradient (horizon -> mid -> zenith)
                float upperT = pow(saturate(elev), 0.55);
                float midT = smoothstep(0.0, 0.30, saturate(elev));
                float3 skyCol = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, midT);
                skyCol = lerp(skyCol, _ZenithColor.rgb, upperT * upperT);

                // Ground hemisphere bounce below horizon
                if (elev < 0.0)
                {
                    float gT = saturate(-elev * 5.0);
                    skyCol = lerp(_HorizonColor.rgb * 0.72, _GroundColor.rgb, gT);
                }

                // 2. Solar Mie halo + crisp disk
                float sunDot = saturate(dot(dir, sunDir));
                float mieWide = pow(sunDot, 5.0) * 0.45 * _SunHaloIntensity;
                float mieTight = pow(sunDot, 48.0) * 0.90 * _SunHaloIntensity;
                float sunDisk = smoothstep(_SunSize - 0.0005, _SunSize + 0.0002, sunDot);
                float horizonBoost = 1.0 - saturate(elev * 3.0);
                float3 sunContrib = _SunColor.rgb * (mieWide * (0.65 + 0.55 * horizonBoost) + mieTight + sunDisk * 3.5);
                skyCol += sunContrib * smoothstep(-0.08, 0.04, elev) * (1.0 - _NightFactor * 0.78);

                // 3. Procedural animated FBM high-altitude clouds with sun-rim lighting
                if (elev > 0.025 && _CloudCoverage > 0.01)
                {
                    float2 cloudUV = dir.xz / (elev + 0.16) * 1.45;
                    cloudUV += float2(_Time.y * 0.008, _Time.y * 0.004);
                    float n = Fbm3(cloudUV);
                    float thresh = lerp(0.80, 0.36, _CloudCoverage);
                    float cloudMask = smoothstep(thresh, thresh + 0.24, n);
                    cloudMask *= smoothstep(0.025, 0.18, elev);

                    float rimLight = pow(sunDot, 6.0) * 0.85 + pow(sunDot, 22.0) * 0.6;
                    float3 cCol = lerp(_CloudColor.rgb, _CloudRimColor.rgb, saturate(rimLight));
                    skyCol = lerp(skyCol, cCol, cloudMask * lerp(0.72, 0.38, _NightFactor));
                }

                // 4. Twinkling procedural starfield at night
                if (_NightFactor > 0.05 && elev > 0.04)
                {
                    float2 starGrid = floor(dir.xz / max(0.08, elev + 0.25) * 110.0 + float2(dir.y * 40.0, -dir.z * 25.0));
                    float rnd = Hash21(starGrid);
                    float starBright = smoothstep(0.992, 0.9995, rnd);
                    float twinkle = 0.65 + 0.35 * sin(_Time.y * (2.0 + rnd * 5.0) + rnd * 40.0);
                    float horizonFade = smoothstep(0.04, 0.28, elev);
                    skyCol += float3(0.88, 0.93, 1.0) * starBright * twinkle * horizonFade * _NightFactor * 1.45;
                }

                // 5. Warm Abuja urban light-pollution horizon band at night
                float cityBand = exp(-pow(elev * 7.5, 2.0)) * _NightFactor;
                float cityMod = 0.65 + 0.35 * Noise2D(float2(atan2(dir.z, dir.x) * 2.5, 1.7));
                skyCol += _CityGlowColor.rgb * cityBand * cityMod * 0.38;

                return half4(skyCol, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
