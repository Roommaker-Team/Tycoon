Shader "Unhyeongung/Autumn Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.16, 0.40, 0.76, 1)
        _Horizon ("Horizon", Color) = (0.65, 0.79, 0.89, 1)
        _Ground ("Below horizon", Color) = (0.36, 0.32, 0.29, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith;
                half4 _Horizon;
                half4 _Ground;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.direction = positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float height = normalize(input.direction).y;
                half3 sky = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(height), 0.42));
                half3 color = lerp(sky, _Ground.rgb, smoothstep(0.01, 0.53, -height));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
