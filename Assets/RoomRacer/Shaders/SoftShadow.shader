// A soft dark patch in the shape of a car seen from above. It darkens the track, and the real floor in passthrough.
Shader "RoomRacer/Soft Shadow"
{
    Properties
    {
        _Strength ("Strength", Range(0, 1)) = 0.6
        _Softness ("Softness", Range(0.05, 1)) = 0.45
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Soft Shadow"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Strength;
                half _Softness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 spot : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.spot = input.uv * 2 - 1;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // A box with round corners: 0 in the middle, 1 at the edge.
                half2 corner = max(abs(half2(input.spot)) - (1 - _Softness), 0) / _Softness;
                half inside = saturate(1 - length(corner));
                return half4(0, 0, 0, inside * inside * (3 - 2 * inside) * _Strength);
            }
            ENDHLSL
        }
    }
}
