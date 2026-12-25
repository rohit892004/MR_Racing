// Glass tubes full of light: gates, sparks and the rim of the portal. The mesh has a thin solid tube with a wider
// shell of glow around it. Alpha 1 in the mesh colour is solid, alpha 0 only adds light.
Shader "RoomRacer/Neon"
{
    Properties
    {
        [MainColor] _BaseColor ("Colour", Color) = (0.18, 0.9, 0.84, 1)
        _Strength ("Strength", Range(0, 2)) = 1
        _Flow ("Pulses along the tube", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Neon"
            Tags { "LightMode" = "UniversalForwardOnly" }

            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Strength;
                half _Flow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;    // metres along the tube
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 tint : TEXCOORD0;    // colour, and 1 for the solid part
                half3 normal : TEXCOORD1;
                float3 toEye : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(position);
                output.normal = half3(TransformObjectToWorldNormal(input.normalOS));
                output.toEye = GetCameraPositionWS() - position;
                half pulse = half(0.5 + 0.5 * sin(input.uv.x * 22 - _Time.y * 7));
                output.tint = half4(_BaseColor.rgb * input.color.rgb * (_Strength * (1 - _Flow * 0.5 + _Flow * pulse)), input.color.a);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half facing = saturate(dot(normalize(input.normal), half3(normalize(input.toEye))));
                half strength = saturate(_Strength);
                half3 solid = input.tint.rgb + facing * facing * facing * 0.65 * strength;
                half3 glow = input.tint.rgb * (facing * facing * facing * 0.75);
                return half4(lerp(glow, solid, input.tint.a), input.tint.a * strength);
            }
            ENDHLSL
        }
    }
}
