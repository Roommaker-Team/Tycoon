Shader "Unhyeongung/Street facade glass"
{
    Properties
    {
        [MainColor] _BaseColor ("Glass tint", Color) = (0.29, 0.40, 0.47, 1)
        _Reflectivity ("Reflection brightness", Range(0, 1)) = 0.62
        _ReflectionMip ("Reflection softness", Range(0, 5)) = 1.2
        [HideInInspector] _PaneOpacity ("Pane opacity", Range(0, 1)) = 1
        [HideInInspector] _SrcBlend ("Source blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination blend", Float) = 0
        [HideInInspector] _ZWrite ("Depth write", Float) = 1
        [HideInInspector] _ReflectionReady ("Capture available", Float) = 0
        [HideInInspector] _StreetReflection ("Street reflection", Cube) = "" {}
        [HideInInspector] _ProbeOrigin ("Capture origin", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ProbeMinimum ("Domain minimum", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ProbeMaximum ("Domain maximum", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURECUBE(_StreetReflection);
            SAMPLER(sampler_StreetReflection);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _PaneOpacity;
                half _Reflectivity;
                half _ReflectionMip;
                half _ReflectionReady;
                float4 _ProbeOrigin;
                float4 _ProbeMinimum;
                float4 _ProbeMaximum;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            float3 LocalReflection(float3 positionWS, float3 direction)
            {
                float3 positive = step(0.0, direction);
                float3 safeDirection = max(abs(direction), 0.0001) * (positive * 2.0 - 1.0);
                float3 boxPlane = lerp(_ProbeMinimum.xyz, _ProbeMaximum.xyz, positive);
                float3 intersections = (boxPlane - positionWS) / safeDirection;
                float depth = max(0.0, min(min(intersections.x, intersections.y), intersections.z));
                return positionWS - _ProbeOrigin.xyz + direction * depth;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 reflected = reflect(-V, N);
                float grime = sin(input.uv.x * 147.0 + input.uv.y * 108.0) *
                    cos(input.uv.y * 91.0 - input.uv.x * 62.0);
                reflected.y += grime * 0.0015;
                float3 lookup = (_ReflectionReady > 0.5) ? LocalReflection(input.positionWS, reflected) : reflected;

                half sky = smoothstep(-0.13, 0.7, reflected.y);
                half3 environment = lerp(half3(0.09, 0.10, 0.11), half3(0.35, 0.47, 0.62), sky);
                if (_ReflectionReady > 0.5)
                {
                    half3 captured = SAMPLE_TEXTURECUBE_LOD(_StreetReflection, sampler_StreetReflection, lookup, _ReflectionMip).rgb;
                    environment = lerp(environment, min(captured, 1.65), 0.88);
                }

                half3 reflection = environment * half3(0.79, 0.90, 0.96);
                half grazing = pow(1.0 - saturate(dot(N, V)), 4.0);
                half weight = _Reflectivity * lerp(0.55, 1.0, grazing);
                half3 tint = _BaseColor.rgb * (0.64 + sky * 0.12 + grime * 0.022);
                return half4(lerp(tint, reflection, weight), lerp(_PaneOpacity, 1.0h, grazing));
            }
            ENDHLSL
        }
    }
}
