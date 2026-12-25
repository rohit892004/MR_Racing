// Echo: a copy of the car, made of light. It flickers and tears a little, like a bad recording.
Shader "RoomRacer/Hologram"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (0.78, 0.2, 1, 1)
        _RimColor ("Rim", Color) = (1, 0.45, 0.85, 1)
        _Visible ("How much of it is there", Range(0, 1)) = 1
        _Tear ("Tearing", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "AlphaTest+20"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Hologram"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RoomRacer.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half _Visible;
                half _Tear;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 position : TEXCOORD0;
                half3 normal : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 position = TransformObjectToWorld(input.positionOS.xyz);

                // A few times a second, some slices of the car jump sideways.
                float beat = floor(_Time.y * 11);
                float slice = Hash(float2(floor(position.y * 90), beat));
                position.xz += (slice > 0.86 ? (slice - 0.93) * 0.32 : 0) * step(0.55, Hash(float2(beat, 3))) * _Tear;

                output.position = position;
                output.positionCS = TransformWorldToHClip(position);
                output.normal = half3(TransformObjectToWorldNormal(input.normalOS));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half facing = saturate(dot(normalize(input.normal), half3(normalize(GetCameraPositionWS() - input.position))));
                half rim = 1 - facing;
                half scan = half(0.5 + 0.5 * sin(input.position.y * 900 - _Time.y * 9));
                half flicker = half(0.86 + 0.14 * Hash(float2(floor(_Time.y * 24), 7)));

                // It comes and goes in grains.
                clip(_Visible * 1.02 - half(Noise(input.position.xz * 160 + input.position.y * 210)));

                half3 color = _BaseColor.rgb * (0.16 + 0.2 * scan) + _RimColor.rgb * (rim * rim * 0.95) + _BaseColor.rgb * (saturate(_Visible * -4 + 3) * 0.6);
                return half4(color * flicker, 0.72);
            }
            ENDHLSL
        }
    }
}
