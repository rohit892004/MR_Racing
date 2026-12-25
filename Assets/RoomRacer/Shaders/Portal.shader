// The way home: a disc of light that turns into a deep tunnel.
Shader "RoomRacer/Portal"
{
    Properties
    {
        _InnerColor ("Inside", Color) = (0.75, 0.97, 1, 1)
        _OuterColor ("Outside", Color) = (0.1, 0.5, 1, 1)
        _Open ("How far it is open", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+12"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Portal"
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
                half4 _InnerColor;
                half4 _OuterColor;
                half _Open;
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
                float far = length(input.spot);
                float angle = atan2(input.spot.y, input.spot.x) / 6.2831853;

                // Two layers of cloud that are pulled into the middle while they turn. The noise repeats every
                // 8 and 12 steps around, so there is no seam where the circle closes.
                float depth = 0.55 / (far + 0.12);
                float turn = depth * 0.22 - _Time.y * 0.12;
                float2 a = float2(frac(angle + turn) * 8, depth * 2 - _Time.y * 1.6);
                float2 b = float2(frac(angle - turn * 0.6) * 12, depth * 3 - _Time.y * 2.4);
                half cloud = half(lerp(Noise(a), Noise(a - float2(8, 0)), smoothstep(7, 8, a.x)) * 0.6 + lerp(Noise(b), Noise(b - float2(12, 0)), smoothstep(11, 12, b.x)) * 0.4);

                half rim = half(saturate(1 - abs(far - 0.9) * 9));
                half core = half(saturate(1 - far * 1.25));
                half3 color = lerp(_OuterColor.rgb, _InnerColor.rgb, saturate(cloud * cloud * 1.3 + core * core)) * (0.25 + cloud * 0.9 + core) + _InnerColor.rgb * rim * 0.8;
                half inside = half(saturate((1 - far) * 14)) * _Open;
                return half4(color * inside, inside * 0.9);
            }
            ENDHLSL
        }
    }
}
