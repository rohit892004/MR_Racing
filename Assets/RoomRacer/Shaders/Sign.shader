// Text and panels that float in the room. One mesh holds a whole sign: letters come from a picture that stores the
// distance to their outline, so they stay sharp up close. Panels are boxes with round corners, made without a picture.
Shader "RoomRacer/Sign"
{
    Properties
    {
        [NoScaleOffset] _Letters ("Letters", 2D) = "black" {}
        _Visible ("Visible", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+100"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Sign"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Cull Off
            ZWrite Off

            // Always readable, also when a wall or a hand is in front of it.
            ZTest Always
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Letters);
            SAMPLER(sampler_Letters);

            CBUFFER_START(UnityPerMaterial)
                half _Visible;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 spot : TEXCOORD0;      // letter: place in the picture. panel: metres from its middle, corner radius, 1
                float4 box : TEXCOORD1;       // panel: half its size, width of the border, how far it is filled
                half4 border : TEXCOORD2;     // panel: colour of the border and of the empty part
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : TEXCOORD0;
                float4 spot : TEXCOORD1;
                float4 box : TEXCOORD2;
                half4 border : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.spot = input.spot;
                output.box = input.box;
                output.border = input.border;
                return output;
            }

            half4 Letter(Varyings input)
            {
                float inside = SAMPLE_TEXTURE2D(_Letters, sampler_Letters, input.spot.xy).r - 0.5;
                half cover = half(saturate(inside / max(fwidth(inside), 0.004) + 0.5));
                return half4(input.color.rgb, 1) * (cover * input.color.a);
            }

            half4 Panel(Varyings input)
            {
                float2 corner = abs(input.spot.xy) - input.box.xy + input.spot.z;
                float inside = input.spot.z - length(max(corner, 0)) - min(max(corner.x, corner.y), 0);
                float pixel = max(length(float2(ddx(inside), ddy(inside))), 0.00001);
                half cover = half(saturate(inside / pixel + 0.5));
                half rim = half(saturate((input.box.z - inside) / pixel + 0.5)) * step(0.00001, half(input.box.z));

                // The filled part ends at a sharp line. More than 1 is a panel without that.
                float end = (input.box.w * 2 - 1) * input.box.x;
                half filled = input.box.w > 1 ? half(1) : half(saturate((end - input.spot.x) / pixel + 0.5));

                half4 color = lerp(input.border, input.color, filled);
                color = lerp(color, input.border, rim * step(1, half(input.box.w)));
                return half4(color.rgb, 1) * (color.a * cover);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 letter = Letter(input);
                half4 panel = Panel(input);
                return (input.spot.w > 0.5 ? panel : letter) * _Visible;
            }
            ENDHLSL
        }
    }
}
