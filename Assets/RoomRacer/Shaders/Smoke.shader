// Soft puffs of tyre smoke and dust. Each particle brings its own colour and size.
Shader "RoomRacer/Smoke"
{
    Properties
    {
        _Density ("Density", Range(0, 1)) = 0.8
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+25"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "Smoke"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RoomRacer.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Density;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv : TEXCOORD0;    // z is a random number for each particle
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 spot : TEXCOORD0;
                half4 color : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(position);
                output.spot = float3(input.uv.xy * 2 - 1, input.uv.z * 40);

                // Smoke is dark at night, except in the light of a lamp.
                half4 light = LampLight(position);
                output.color = input.color;
                output.color.rgb = input.color.rgb * lerp(half(1), half(0.3), _RoomRacerNight.a) + light.rgb * 0.8;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 spot = input.spot.xy;
                half ragged = half(Noise(spot * 2.2 + input.spot.z) * 0.6 + Noise(spot * 5.1 + input.spot.z * 1.7) * 0.4);
                half puff = saturate(1 - half(length(spot)) - (ragged - 0.35) * 0.55);
                half alpha = puff * (2 - puff) * input.color.a * _Density;
                return half4(input.color.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
