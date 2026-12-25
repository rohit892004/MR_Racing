// Light without a surface: boost flames, sparks, light beams and the glow next to the road. It only adds light, so in
// passthrough it shines over the real room. The colour comes from the mesh or the particle.
Shader "RoomRacer/Glow"
{
    Properties
    {
        _Strength ("Strength", Range(0, 4)) = 1
        [Enum(Soft dot, 0, Ring, 1, Mesh colour only, 2, Star, 3)] _Shape ("Shape", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+30"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Cull Off
            ZWrite Off
            Blend One One, Zero One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Strength;
                half _Shape;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 spot : TEXCOORD0;
                half4 color : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.spot = input.uv * 2 - 1;
                output.color = half4(input.color.rgb, 1) * (input.color.a * _Strength);
                return output;
            }

            // A bright line that gets thinner and fainter towards its ends.
            half Ray(half along, half across)
            {
                return saturate(1 - along) * saturate(1 - across * 9);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half2 spot = abs(half2(input.spot));
                half far = length(spot);
                half shape = saturate(1 - far);
                shape *= shape;
                if (_Shape > 2.5) shape = shape * 0.6 + Ray(spot.x, spot.y) + Ray(spot.y, spot.x);
                else if (_Shape > 1.5) return half4(input.color.rgb, 0);
                else if (_Shape > 0.5) shape = pow(saturate(1 - abs(far - 0.8) * 5), 2);

                // The middle of a light looks white.
                return half4(input.color.rgb * shape + saturate(shape - 0.55) * 0.9 * input.color.a, 0);
            }
            ENDHLSL
        }
    }
}
