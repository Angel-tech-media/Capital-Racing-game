Shader "Abuja/WaterCaustics"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.106, 0.498, 0.549, 0.72)
        _DeepColor ("Deep Color", Color) = (0.031, 0.196, 0.329, 0.94)
        _CausticsColor ("Caustics Color", Color) = (0.72, 0.96, 1.0, 1.0)
        _WaveScale ("Wave Scale", Float) = 0.085
        _WaveSpeed ("Wave Speed", Float) = 0.55
        _CausticsScale ("Caustics Scale", Float) = 0.22
        _CausticsStrength ("Caustics Strength", Range(0, 2)) = 1.05
        _DepthFade ("Depth Fade Distance", Float) = 7.5
        _FoamDistance ("Shore Foam Distance", Float) = 1.15
        _ReflectionDistortion ("Reflection Distortion", Range(0, 0.15)) = 0.045
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        LOD 300
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_AbujaPlanarReflectionTex); SAMPLER(sampler_AbujaPlanarReflectionTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _CausticsColor;
                half _WaveScale;
                half _WaveSpeed;
                half _CausticsScale;
                half _CausticsStrength;
                half _DepthFade;
                half _FoamDistance;
                half _ReflectionDistortion;
            CBUFFER_END

            float _AbujaStage2Initialized;
            float _AbujaWaterCausticsStrength;
            float _AbujaPlanarReflectionStrength;
            float _AbujaFresnelStrength;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                float fogCoord : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float2 Hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = frac(sin(dot(i, float2(12.9898, 78.233))) * 43758.5453);
                float b = frac(sin(dot(i + float2(1, 0), float2(12.9898, 78.233))) * 43758.5453);
                float c = frac(sin(dot(i + float2(0, 1), float2(12.9898, 78.233))) * 43758.5453);
                float d = frac(sin(dot(i + float2(1, 1), float2(12.9898, 78.233))) * 43758.5453);
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // Cellular Voronoi distance ridge for realistic animated lake caustics
            float VoronoiCaustic(float2 p, float t)
            {
                float2 n = floor(p);
                float2 f = frac(p);
                float minDist = 8.0;
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y);
                        float2 o = Hash22(n + g);
                        o = 0.5 + 0.42 * sin(t + 6.2831 * o);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        minDist = min(minDist, d);
                    }
                }
                return pow(saturate(sqrt(minDist)), 3.2);
            }

            float3 ComputeWaveNormal(float2 worldXZ, float t)
            {
                float e = 0.35;
                float2 uv1 = worldXZ * _WaveScale + float2(t * 0.42, t * 0.28);
                float2 uv2 = worldXZ * (_WaveScale * 1.9) - float2(t * 0.31, -t * 0.37);
                float hC = Noise2D(uv1) * 0.65 + Noise2D(uv2) * 0.35;
                float hX = Noise2D(uv1 + float2(e * _WaveScale, 0)) * 0.65 + Noise2D(uv2 + float2(e * _WaveScale * 1.9, 0)) * 0.35;
                float hZ = Noise2D(uv1 + float2(0, e * _WaveScale)) * 0.65 + Noise2D(uv2 + float2(0, e * _WaveScale * 1.9)) * 0.35;
                return normalize(float3((hC - hX) * 2.1, 1.0, (hC - hZ) * 2.1));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.eyeDepth = -posInputs.positionVS.z;
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                bool init = _AbujaStage2Initialized > 0.5;
                float causticOn = init ? _AbujaWaterCausticsStrength : 1.0;
                float planarOn = init ? _AbujaPlanarReflectionStrength : 1.0;
                float fresnelOn = init ? _AbujaFresnelStrength : 1.0;

                float t = _Time.y * _WaveSpeed;
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float waterDepth = max(0.0, sceneEyeDepth - IN.eyeDepth);
                float depthT = saturate(waterDepth / max(0.1, _DepthFade));

                float3 N = ComputeWaveNormal(IN.positionWS.xz, t);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float NdotV = saturate(dot(N, V));
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);

                float3 waterCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthT);

                // Dual-layer animated Voronoi caustics with subtle RGB dispersion
                float2 cUV = IN.positionWS.xz * _CausticsScale + N.xz * 0.45;
                float cR = VoronoiCaustic(cUV + float2(0.02, 0.0), t * 1.15) + VoronoiCaustic(cUV * 1.45 - t * 0.25, -t * 0.9) * 0.6;
                float cG = VoronoiCaustic(cUV, t * 1.15) + VoronoiCaustic(cUV * 1.45 - t * 0.25 + float2(0.015, 0.01), -t * 0.9) * 0.6;
                float cB = VoronoiCaustic(cUV - float2(0.02, 0.01), t * 1.15) + VoronoiCaustic(cUV * 1.45 - t * 0.25 - float2(0.015, 0.01), -t * 0.9) * 0.6;
                float causticFade = lerp(1.0, 0.22, depthT) * causticOn * _CausticsStrength;
                waterCol += float3(cR, cG, cB) * _CausticsColor.rgb * mainLight.color * causticFade * 0.55;

                // Planar reflection + skybox fallback blended via Schlick Fresnel
                float fresnel = pow(1.0 - NdotV, 3.6) * lerp(0.45, 1.0, fresnelOn);
                float2 reflUV = saturate(screenUV + N.xz * _ReflectionDistortion);
                float3 planarRefl = SAMPLE_TEXTURE2D(_AbujaPlanarReflectionTex, sampler_AbujaPlanarReflectionTex, reflUV).rgb;
                float3 skyRefl = GlossyEnvironmentReflection(reflect(-V, N), 0.08, 1.0);
                float3 refl = lerp(skyRefl, max(planarRefl, skyRefl * 0.35), planarOn);
                waterCol = lerp(waterCol, refl, saturate(0.18 + fresnel * 0.78));

                // Crisp golden-hour sun specular glitter
                float3 H = normalize(L + V);
                float sunSpec = pow(saturate(dot(N, H)), 240.0) * 3.8 + pow(saturate(dot(N, H)), 42.0) * 0.32;
                waterCol += mainLight.color * sunSpec;

                // Shoreline foam band
                float foamNoise = Noise2D(IN.positionWS.xz * 0.9 + float2(t * 0.3, -t * 0.2));
                float foam = smoothstep(_FoamDistance, 0.0, waterDepth) * smoothstep(0.28, 0.68, foamNoise);
                waterCol = lerp(waterCol, float3(0.90, 0.95, 0.98), foam * 0.65);

                float alpha = lerp(_ShallowColor.a, _DeepColor.a, depthT);
                alpha = saturate(max(alpha, foam * 0.85));
                waterCol = MixFog(waterCol, IN.fogCoord);
                return half4(waterCol, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
