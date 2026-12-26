Shader "Abuja/CarPaintFresnel"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.02, 0.68, 0.34, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 1.0
        _Metallic ("Metallic", Range(0, 1)) = 0.78
        _Smoothness ("Smoothness", Range(0, 1)) = 0.92
        _ClearCoatStrength ("Clearcoat Strength", Range(0, 1)) = 0.88
        _ClearCoatSmoothness ("Clearcoat Smoothness", Range(0, 1)) = 0.96
        _RimColor ("Fresnel Rim Color", Color) = (1.0, 0.82, 0.56, 1)
        _RimPower ("Fresnel Rim Power", Range(1, 8)) = 3.8
        _RimStrength ("Fresnel Rim Strength", Range(0, 1.5)) = 0.42
        _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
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

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _Metallic;
                half _Smoothness;
                half _ClearCoatStrength;
                half _ClearCoatSmoothness;
                half4 _RimColor;
                half _RimPower;
                half _RimStrength;
                half4 _EmissionColor;
            CBUFFER_END

            float _AbujaStage2Initialized;
            float _AbujaNormalStrength;
            float _AbujaRoughnessEnabled;
            float _AbujaFresnelStrength;
            float _AbujaNoiseStrength;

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
                float fogCoord : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float FlakeHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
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
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                bool init = _AbujaStage2Initialized > 0.5;
                float normalOn = init ? _AbujaNormalStrength : 1.0;
                float roughOn = init ? _AbujaRoughnessEnabled : 1.0;
                float fresnelOn = init ? _AbujaFresnelStrength : 1.0;
                float noiseOn = init ? _AbujaNoiseStrength : 1.0;

                float3 baseAlbedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseColor.rgb;
                float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale * normalOn);
                float3 bitangentWS = cross(IN.normalWS, IN.tangentWS.xyz) * IN.tangentWS.w;
                float3x3 tbn = float3x3(IN.tangentWS.xyz, bitangentWS, IN.normalWS);
                float3 N = normalize(mul(nTS, tbn));
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float NdotV = saturate(dot(N, V));

                float metallic = lerp(0.0, _Metallic, roughOn);
                float smooth = lerp(0.22, _Smoothness, roughOn);
                float coatStrength = lerp(0.0, _ClearCoatStrength, roughOn);
                float coatSmooth = _ClearCoatSmoothness;

                // Subtle automotive metallic micro-flake sparkle
                float flake = FlakeHash(floor(IN.positionWS.xz * 260.0 + IN.positionWS.y * 260.0)) * 0.08 * metallic * noiseOn;
                float3 albedo = baseAlbedo * (1.0 + flake);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float NdotL = saturate(dot(N, L));
                float shadowAtten = mainLight.shadowAttenuation;

                // Diffuse + ambient
                float3 diffuse = albedo * (1.0 - metallic) * (NdotL * mainLight.color * shadowAtten + SampleSH(N));

                // Dual-lobe specular: tinted metallic base coat + crisp white dielectric clearcoat
                float3 baseF0 = lerp(float3(0.04, 0.04, 0.04), albedo, metallic);
                float basePow = exp2(9.0 * smooth + 1.0);
                float coatPow = exp2(10.0 * coatSmooth + 1.5);
                float3 baseSpec = baseF0 * pow(saturate(dot(N, H)), basePow) * ((basePow + 8.0) / 25.13) * NdotL * mainLight.color * shadowAtten;
                float3 coatSpec = float3(1, 1, 1) * pow(saturate(dot(N, H)), coatPow) * ((coatPow + 8.0) / 25.13) * NdotL * mainLight.color * shadowAtten * coatStrength * 0.55;

                // Additional lights (streetlights & headlights)
                #if defined(_ADDITIONAL_LIGHTS)
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < addCount; li++)
                {
                    Light al = GetAdditionalLight(li, IN.positionWS);
                    float aNdotL = saturate(dot(N, al.direction));
                    float3 aH = normalize(al.direction + V);
                    float aAtten = al.distanceAttenuation * al.shadowAttenuation;
                    diffuse += albedo * (1.0 - metallic) * al.color * aNdotL * aAtten;
                    coatSpec += lerp(baseF0, float3(1, 1, 1), 0.65) * pow(saturate(dot(N, aH)), coatPow * 0.55) * aNdotL * al.color * aAtten * lerp(0.15, 0.9, smooth);
                }
                #endif

                // Probe / skybox reflection (reads AbujaPlayerReflectionProbe!)
                float fresnel = pow(1.0 - NdotV, _RimPower);
                float3 R = reflect(-V, N);
                float3 envBase = GlossyEnvironmentReflection(R, 1.0 - smooth, 1.0);
                float3 envCoat = GlossyEnvironmentReflection(R, 1.0 - coatSmooth, 1.0);
                float3 refl = envBase * baseF0 * lerp(0.25, 0.85, roughOn) + envCoat * (0.06 + 0.62 * pow(1.0 - NdotV, 5.0)) * coatStrength;

                // Restrained golden-hour Fresnel rim aligned with grazing angle
                float rimSunMask = 0.40 + 0.60 * saturate(dot(-V, L) * 0.5 + 0.5);
                float3 rim = _RimColor.rgb * mainLight.color * fresnel * _RimStrength * fresnelOn * rimSunMask;

                float3 color = diffuse + baseSpec + coatSpec + refl + rim + _EmissionColor.rgb;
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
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
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings DepthVert(Attributes IN) { Varyings OUT; UNITY_SETUP_INSTANCE_ID(IN); OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz); return OUT; }
            half4 DepthFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
