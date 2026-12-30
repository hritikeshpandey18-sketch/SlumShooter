// Puddles and drain water: samples the planar reflection texture in screen space,
// ripples it with a noise texture, blends with a murky base colour by a Fresnel term,
// and receives the sun's shadows and fog.
Shader "SlumShooter/PlanarWater"
{
    Properties
    {
        _BaseColor("Murk Colour", Color) = (0.22, 0.2, 0.16, 1)
        _Reflectivity("Reflectivity", Range(0, 1)) = 0.85
        _Distortion("Ripple Distortion", Range(0, 0.08)) = 0.012
        _NoiseTex("Ripple Noise", 2D) = "gray" {}
        _RippleSpeed("Ripple Speed", Float) = 0.03
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_PlanarReflectionTex); SAMPLER(sampler_PlanarReflectionTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Reflectivity;
                half _Distortion;
                float4 _NoiseTex_ST;
                float _RippleSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _RippleSpeed;
                float2 n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, i.positionWS.xz * 0.35 + float2(t, t * 0.7)).rg - 0.5;
                float2 n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, i.positionWS.xz * 0.9 - float2(t * 1.3, t)).rg - 0.5;
                float2 ripple = n1 + n2 * 0.5;
                float2 uv = i.screenPos.xy / max(i.screenPos.w, 1e-4) + ripple * _Distortion;
                half3 refl = SAMPLE_TEXTURE2D(_PlanarReflectionTex, sampler_PlanarReflectionTex, uv).rgb;

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                half fresnel = 0.3 + 0.7 * pow(1.0 - saturate(viewDir.y), 3.0);

                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 ambient = SampleSH(half3(0, 1, 0));
                half3 baseCol = _BaseColor.rgb * (light.color * light.shadowAttenuation * 0.55 + ambient);
                half3 col = lerp(baseCol, refl * lerp(0.6, 1.0, light.shadowAttenuation), saturate(fresnel * _Reflectivity));

                // a small sun glint
                float3 h = normalize(light.direction + viewDir);
                float3 nrm = normalize(float3(ripple.x * 0.15, 1, ripple.y * 0.15));
                col += light.color * pow(saturate(dot(nrm, h)), 180.0) * 2.0 * light.shadowAttenuation;

                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
