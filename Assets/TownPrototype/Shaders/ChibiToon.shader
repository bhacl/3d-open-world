Shader "TownPrototype/ChibiToon"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Color("Legacy Color", Color) = (1, 1, 1, 1)
        _ShadowTint("Shadow Tint", Color) = (0.64, 0.66, 0.88, 1)
        _RimColor("Rim Color", Color) = (1.0, 0.98, 0.90, 1)
        _RimStrength("Rim Strength", Range(0, 1)) = 0.26
        _RimPower("Rim Power", Range(1, 8)) = 3.4
        _Smoothness("Smoothness", Range(0, 1)) = 0.20
        _Metallic("Metallic", Range(0, 1)) = 0.0
        _CelSoftness("Cel Softness", Range(0.02, 0.6)) = 0.20
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 200

        // Shared UnityPerMaterial CBUFFER across ALL passes so URP SRP Batcher batches 100% of materials!
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _Color;
                half4 _ShadowTint;
                half4 _RimColor;
                half _RimStrength;
                half _RimPower;
                half _Smoothness;
                half _Metallic;
                half _CelSoftness;
                half4 _EmissionColor;
            CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS    : TEXCOORD1;
                half fogFactor    : TEXCOORD2;
                float4 shadowCoord : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normalize(normInputs.normalWS);
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                OUT.shadowCoord = GetShadowCoord(posInputs);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                half3 N = normalize(IN.normalWS);
                half3 V = normalize(GetWorldSpaceNormalizeViewDir(IN.positionWS));
                half3 albedo = _BaseColor.rgb;

                Light mainLight = GetMainLight(IN.shadowCoord);
                half3 L = normalize(mainLight.direction);
                half ndl = dot(N, L);
                half shadowAtten = lerp(0.28h, 1.0h, mainLight.shadowAttenuation * mainLight.distanceAttenuation);

                // Crisp candy-storybook cel shading with cool lavender shadow contrast
                half cel = smoothstep(-0.14h, _CelSoftness, ndl) * shadowAtten;
                half3 shadowCol = albedo * _ShadowTint.rgb * 0.56h;
                half3 litCol = albedo * mainLight.color * 0.98h;
                half3 diffuse = lerp(shadowCol, litCol, cel);

                // Light hemisphere sky/ground ambient bounce
                half upFactor = saturate(N.y * 0.5h + 0.5h);
                half3 hemi = lerp(unity_AmbientGround.rgb, unity_AmbientSky.rgb, upFactor);
                half3 ambient = albedo * (hemi * 0.28h + unity_AmbientEquator.rgb * 0.08h);

                // Soft candy specular highlight for shiny eyes, metal tools, water & jelly slimes
                half3 H = normalize(L + V);
                half ndh = saturate(dot(N, H));
                half specPower = lerp(12.0h, 96.0h, _Smoothness);
                half specStep = smoothstep(0.62h, 0.78h, pow(ndh, specPower * 0.35h));
                half specAmount = (_Smoothness * 0.45h + _Metallic * 0.35h) * specStep * cel;
                half3 specular = mainLight.color * specAmount;

                // Delicate sunlit rim glow along upper silhouettes
                half fresnel = pow(1.0h - saturate(dot(N, V)), _RimPower);
                half rimMask = saturate(ndl * 0.5h + 0.65h) * saturate(N.y * 0.45h + 0.65h);
                half3 rim = _RimColor.rgb * (fresnel * _RimStrength * rimMask) * mainLight.color;

                // Additional point lights (evening street lamps, cozy windows, glowing forge hearth)
                half3 extraLight = half3(0, 0, 0);
                #ifdef _ADDITIONAL_LIGHTS
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint i = 0u; i < pixelLightCount; ++i)
                {
                    Light addLight = GetAdditionalLight(i, IN.positionWS);
                    half addNdl = saturate(dot(N, addLight.direction) * 0.65h + 0.35h);
                    extraLight += albedo * addLight.color * (addNdl * addLight.distanceAttenuation * addLight.shadowAttenuation * 0.85h);
                }
                #endif

                half3 color = diffuse + ambient + specular + rim + extraLight + _EmissionColor.rgb;
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    output.positionCS.z = min(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    output.positionCS.z = max(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthOnlyVert
            #pragma fragment DepthOnlyFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthOnlyVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFrag(Varyings input) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
