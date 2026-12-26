Shader "Abuja/WetAsphalt"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BaseMap ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 0.75
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "black" {}
        _Smoothness ("Base Smoothness", Range(0, 1)) = 0.55
        _RoadWetness ("Road Wetness", Range(0, 1)) = 0.78
        _ReflectionStrength ("Planar Reflection Strength", Range(0, 1.5)) = 0.72
        _ReflectionDistortion ("Reflection Distortion", Range(0, 0.1)) = 0.028
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_AbujaPlanarReflectionTex); SAMPLER(sampler_AbujaPlanarReflectionTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _Smoothness;
                half _RoadWetness;
                half _ReflectionStrength;
                half _ReflectionDistortion;
            CBUFFER_END

            // Stage 2 global rendering controls (outside UnityPerMaterial for SRP Batcher compatibility)
            float _AbujaStage2Initialized;
            float _AbujaNoiseStrength;
            float _AbujaNormalStrength;
            float _AbujaRoughnessEnabled;
            float _AbujaPlanarReflectionStrength;
            float _AbujaFresnelStrength;
            float _AbujaRoadWetness;
            float _AbujaRainIntensity;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float4 screenPos : TEXCOORD4;
                float fogCoord : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1.0, 0.0)), f.x),
                    lerp(Hash21(i + float2(0.0, 1.0)), Hash21(i + float2(1.0, 1.0)), f.x),
                    f.y);
            }

            float Fbm3(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 3; i++)
                {
                    v += a * Noise2D(p);
                    p = p * 2.07 + float2(13.1, 7.7);
                    a *= 0.5;
                }
                return v;
            }

            float2 RainRipples(float2 uv, float t)
            {
                float2 cell = floor(uv);
                float2 f = frac(uv) - 0.5;
                float rnd = Hash21(cell);
                float phase = frac(t * (0.75 + rnd * 0.55) + rnd);
                float dist = length(f);
                float ring = sin((dist - phase * 0.45) * 42.0) * exp(-abs(dist - phase * 0.45) * 14.0);
                float fade = (1.0 - phase) * smoothstep(0.48, 0.02, dist);
                float2 dir = dist > 0.001 ? normalize(f) : float2(0.0, 0.0);
                return dir * ring * fade;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                bool init = _AbujaStage2Initialized > 0.5;
                float noiseOn = init ? _AbujaNoiseStrength : 1.0;
                float normalOn = init ? _AbujaNormalStrength : 1.0;
                float roughOn = init ? _AbujaRoughnessEnabled : 1.0;
                float planarOn = init ? _AbujaPlanarReflectionStrength : 1.0;
                float fresnelOn = init ? _AbujaFresnelStrength : 1.0;
                float wetness = init ? _AbujaRoadWetness : _RoadWetness;
                float rain = init ? _AbujaRainIntensity : 0.0;

                float4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                float4 mgSample = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                float3 albedo = baseSample.rgb;

                // World-space procedural bitumen variation, hairline cracks, and puddle mask
                float macroNoise = Fbm3(IN.positionWS.xz * 0.032);
                float microNoise = Noise2D(IN.positionWS.xz * 0.65);
                float crackLine = smoothstep(0.035, 0.005, abs(Noise2D(IN.positionWS.xz * 0.42) - 0.5));
                float noiseVar = lerp(1.0, (0.86 + macroNoise * 0.24 + (microNoise - 0.5) * 0.12 - crackLine * 0.18), noiseOn);
                albedo *= noiseVar;

                // Lane paint mask (bright white/amber markings stay rougher & resist puddles)
                float luma = dot(baseSample.rgb, float3(0.299, 0.587, 0.114));
                float paintMask = smoothstep(0.38, 0.62, luma);

                // Organic puddle accumulation driven by wetness
                float puddleField = Fbm3(IN.positionWS.xz * 0.048 + float2(7.3, -4.1));
                float puddleThresh = lerp(1.15, 0.34, saturate(wetness));
                float puddleMask = smoothstep(puddleThresh - 0.12, puddleThresh + 0.10, puddleField) * (1.0 - paintMask * 0.85) * saturate(wetness * 1.4);
                float dampMask = saturate(wetness * (0.45 + macroNoise * 0.45)) * (1.0 - paintMask * 0.45);

                // Wet porous asphalt darkens noticeably
                albedo *= lerp(1.0, 0.62, dampMask);
                albedo *= lerp(1.0, 0.72, puddleMask);

                // Tangent-space normal + crack perturbation + puddle flattening + rain ripples
                float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale * normalOn);
                nTS.xy *= lerp(1.0, 0.08, puddleMask);
                if (rain > 0.01 && puddleMask > 0.05)
                {
                    float2 rip = RainRipples(IN.positionWS.xz * 1.35, _Time.y) + RainRipples(IN.positionWS.xz * 2.1 + 3.7, _Time.y * 1.2 + 0.33);
                    nTS.xy += rip * rain * puddleMask * 0.45 * normalOn;
                }
                float3 bitangentWS = cross(IN.normalWS, IN.tangentWS.xyz) * IN.tangentWS.w;
                float3x3 tbn = float3x3(IN.tangentWS.xyz, bitangentWS, IN.normalWS);
                float3 N = normalize(mul(nTS, tbn));
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float NdotV = saturate(dot(N, V));

                float baseSmooth = lerp(0.18, saturate(mgSample.a * _Smoothness * 1.15), roughOn);
                float wetSmooth = lerp(baseSmooth, lerp(0.76, 0.95, puddleMask), dampMask * roughOn);
                float smoothness = lerp(wetSmooth, min(wetSmooth, 0.56), paintMask);
                float metallic = lerp(0.0, mgSample.r, roughOn);

                // Main directional light + shadows
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float NdotL = saturate(dot(N, L));
                float shadowAtten = mainLight.shadowAttenuation;

                float specPower = exp2(10.0 * smoothness + 1.0);
                float specNorm = (specPower + 8.0) / 25.13;
                float3 specColor = lerp(float3(0.04, 0.04, 0.04), albedo, metallic);
                float3 directSpec = specColor * pow(saturate(dot(N, H)), specPower) * specNorm * NdotL * mainLight.color * shadowAtten * lerp(0.12, 1.0, lerp(0.25, smoothness, roughOn));
                float3 diffuse = albedo * (1.0 - metallic) * (NdotL * mainLight.color * shadowAtten + SampleSH(N));

                // Additional lights (headlights & pooled Abuja streetlights)
                #if defined(_ADDITIONAL_LIGHTS)
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < addCount; li++)
                {
                    Light al = GetAdditionalLight(li, IN.positionWS);
                    float aNdotL = saturate(dot(N, al.direction));
                    float3 aH = normalize(al.direction + V);
                    float aAtten = al.distanceAttenuation * al.shadowAttenuation;
                    diffuse += albedo * (1.0 - metallic) * al.color * aNdotL * aAtten;
                    directSpec += specColor * pow(saturate(dot(N, aH)), specPower * 0.7) * aNdotL * al.color * aAtten * lerp(0.15, 0.9, smoothness);
                }
                #endif

                // Environment IBL + real planar reflection on wet road / puddles
                float fresnel = pow(1.0 - NdotV, 4.0);
                float3 R = reflect(-V, N);
                float3 envRefl = GlossyEnvironmentReflection(R, 1.0 - smoothness, 1.0);

                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float2 reflDistort = nTS.xy * _ReflectionDistortion * lerp(1.6, 0.35, puddleMask);
                float2 reflUV = saturate(screenUV + reflDistort);
                float3 planarCol = SAMPLE_TEXTURE2D(_AbujaPlanarReflectionTex, sampler_AbujaPlanarReflectionTex, reflUV).rgb;
                float reflFactor = saturate((0.18 + fresnel * 0.82 * lerp(0.35, 1.0, fresnelOn)) * (dampMask * 0.42 + puddleMask * 0.92) * _ReflectionStrength * planarOn);
                float3 reflection = lerp(envRefl * smoothness * 0.45 * roughOn, max(planarCol, envRefl * 0.4), reflFactor);

                float3 color = diffuse + directSpec + reflection;
                color = MixFog(color, IN.fogCoord);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = posCS;
                return OUT;
            }

            half4 ShadowPassFragment(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings DepthOnlyVertex(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }
            half4 DepthOnlyFragment(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
