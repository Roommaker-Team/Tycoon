Shader "Unhyeongung/Distant Namsan"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 terrain : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 terrain : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.terrain = input.terrain;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half shade = saturate(dot(normalize(input.normalWS), normalize(float3(-0.6, 0.75, 0.29))));
                half height = saturate(input.terrain.x / 215.0);
                half forestGrain = sin(input.positionWS.x * 1.10 + input.positionWS.z * 0.49) *
                    sin(input.positionWS.x * 0.67 - input.positionWS.z * 0.94);
                half textureWeight = saturate(input.terrain.y * 0.62 + shade * 0.36 + forestGrain * 0.045);
                half3 forest = lerp(half3(0.105, 0.155, 0.176), half3(0.214, 0.274, 0.274), textureWeight);
                half haze = saturate(0.54 - height * 0.32 + (distance(_WorldSpaceCameraPos, input.positionWS) - 2500.0) / 10280.0);
                return half4(lerp(forest, half3(0.49, 0.59, 0.66), haze), 1.0);
            }
            ENDHLSL
        }
    }
}
