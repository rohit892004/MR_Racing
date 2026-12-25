// Dark rubber on the road, and on the real floor. The mesh says when each piece was made, so it fades by itself.
Shader "RoomRacer/Skid Mark"
{
    Properties
    {
        _Darkness ("Darkness", Range(0, 1)) = 0.5
        _Lasts ("Seconds it lasts", Range(1, 30)) = 9
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+5"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Skid Mark"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Cull Off
            ZWrite Off
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Darkness;
                float _Lasts;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 uv : TEXCOORD0;    // -1 to 1 across, strength, and the time it was made
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half2 mark : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.mark = half2(input.uv.x, input.uv.y * saturate((input.uv.z + _Lasts - _Time.y) / (_Lasts * 0.6)));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(0.02, 0.02, 0.03, saturate((1 - abs(input.mark.x)) * 2.5) * input.mark.y * _Darkness);
            }
            ENDHLSL
        }
    }
}
