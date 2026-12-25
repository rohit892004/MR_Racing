// The real room. It hides whatever is behind it, so the road disappears behind real tables and boxes. It also makes
// the real room dark, and lets the lamps of the game shine on it. The shape of the room comes from the scan.
Shader "RoomRacer/Room Occluder"
{
    Properties
    {
        // The scan is never exact. Moving it back a little stops bits of floor from cutting into the track.
        _PushBack ("Push back (metres)", Range(0, 0.1)) = 0.03
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry-10"
        }

        Pass
        {
            Name "Room Occluder"
            Tags { "LightMode" = "UniversalForwardOnly" }

            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RoomRacer.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _PushBack;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 spot : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.spot = TransformObjectToWorld(input.positionOS.xyz);
                float3 position = output.spot + normalize(output.spot - GetCameraPositionWS()) * _PushBack;
                output.positionCS = TransformWorldToHClip(position);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 light = LampLight(input.spot);
                half dark = _RoomRacerNight.a * saturate(1 - light.a);
                return half4(_RoomRacerNight.rgb * dark + light.rgb, dark);
            }
            ENDHLSL
        }
    }
}
