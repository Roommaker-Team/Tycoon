Shader "Unhyeongung/Tycoon/Snow Coat"
{
    Properties
    {
        [MainTexture] _BaseMap ("Snow", 2D) = "white" {}
        _Amount ("Accumulation", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+15" "RenderType" = "TransparentCutout" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Amount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS.y += lerp(.010, .027, _Amount) * saturate(output.normalWS.y);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(57.3, 113.1))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 blend = smoothstep(0, 1, frac(p));
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), blend.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), blend.x), blend.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                clip(normal.y - .31);
                float2 plane = input.positionWS.xz + input.positionWS.y * float2(.69, .43);
                float pattern = Noise(plane * 2.6) * .73 + Noise(plane * 12.0) * .27;
                float top = smoothstep(.31, .79, normal.y);
                clip(top * .63 + pattern * .37 - lerp(.87, .48, _Amount));

                half3 powder = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, plane * .56).rgb;
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half diffuse = saturate(dot(normal, sun.direction));
                half3 lighting = max(half3(.27, .30, .35), SampleSH(normal)) +
                    sun.color * diffuse * sun.shadowAttenuation * .68;
                return half4(MixFog(powder * lighting, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
