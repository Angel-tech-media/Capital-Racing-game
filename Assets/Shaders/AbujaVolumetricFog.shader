Shader "Abuja/VolumetricFog"
{
    Properties
    {
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "AbujaVolumetricFog"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _AbujaVolumetricFogStrength;
            float4 _AbujaFogColor;
            float4 _AbujaFogSunColor;
            float _AbujaFogDensity;
            float _AbujaFogHeightFalloff;
            float _AbujaFogBaseHeight;
            float4 _AbujaFogSunDir;
            float _AbujaFogAnisotropy;

            half4 Frag(Varyings input) : SV_Target
            {
                half4 sceneCol = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
                float strength = _AbujaVolumetricFogStrength;
                if (strength <= 0.001)
                    return sceneCol;

                float rawDepth = SampleSceneDepth(input.texcoord);
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 0.00001;
                #else
                    bool isSky = rawDepth >= 0.99999;
                #endif

                float3 camPos = _WorldSpaceCameraPos;
                float3 sunDir = normalize(_AbujaFogSunDir.xyz);
                float density = max(0.0, _AbujaFogDensity);
                float falloff = max(0.001, _AbujaFogHeightFalloff);
                float g = clamp(_AbujaFogAnisotropy, 0.0, 0.92);

                if (isSky)
                {
                    // Reconstruct direction to sky pixel and add only a delicate horizon Harmattan haze band
                    float3 farPos = ComputeWorldSpacePosition(input.texcoord,
                        #if UNITY_REVERSED_Z
                            0.0001,
                        #else
                            0.9999,
                        #endif
                        UNITY_MATRIX_I_VP);
                    float3 rayDir = normalize(farPos - camPos);
                    float horizonMask = exp(-max(0.0, rayDir.y) * 9.5);
                    float cosTheta = dot(rayDir, sunDir);
                    float hg = (1.0 - g * g) / (4.0 * 3.14159 * pow(max(0.05, 1.0 + g * g - 2.0 * g * cosTheta), 1.5));
                    float3 hazeCol = lerp(_AbujaFogColor.rgb, _AbujaFogSunColor.rgb, saturate(hg * 0.45));
                    return half4(lerp(sceneCol.rgb, hazeCol, saturate(horizonMask * 0.32 * strength)), sceneCol.a);
                }

                float3 worldPos = ComputeWorldSpacePosition(input.texcoord, rawDepth, UNITY_MATRIX_I_VP);
                float3 toPixel = worldPos - camPos;
                float dist = length(toPixel);
                float3 rayDir = toPixel / max(0.001, dist);

                // Lightweight 6-step height-stratified Harmattan dust/haze integration
                float clampedDist = min(dist, 4200.0);
                float stepLen = clampedDist / 6.0;
                float opticalDepth = 0.0;
                [unroll]
                for (int i = 0; i < 6; i++)
                {
                    float s = (i + 0.5) * stepLen;
                    float y = camPos.y + rayDir.y * s;
                    float hFactor = exp(-max(0.0, y - _AbujaFogBaseHeight) * falloff);
                    opticalDepth += hFactor * density * stepLen;
                }

                float fogAmount = saturate((1.0 - exp(-opticalDepth)) * 0.78) * strength;

                // Henyey-Greenstein Mie sun in-scattering for golden-hour light shafts
                float cosTheta = dot(rayDir, sunDir);
                float hg = (1.0 - g * g) / (4.0 * 3.14159 * pow(max(0.08, 1.0 + g * g - 2.0 * g * cosTheta), 1.5));
                float sunScatter = saturate(hg * 0.65) * smoothstep(30.0, 260.0, dist);
                float3 fogCol = lerp(_AbujaFogColor.rgb, _AbujaFogSunColor.rgb, sunScatter * 0.78);

                float3 finalCol = lerp(sceneCol.rgb, fogCol, fogAmount);
                return half4(finalCol, sceneCol.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
