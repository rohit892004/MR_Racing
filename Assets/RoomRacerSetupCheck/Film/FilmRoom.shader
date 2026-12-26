// Temporary. The drawn living room of the trailer. It stands where the player's own room is in the headset: a picture whose
// light doesn't change, which the game makes darker and lights up with its lamps. The sum is the one of RoomOccluder.shader
// over passthrough: colour + (1 - alpha) * room.
Shader "Hidden/RoomRacer/Film Room"
{
    Properties
    {
        [MainTexture] _BaseMap ("Picture of the room", 2D) = "white" {}
        _Shine ("How much the window shines on it", Range(0, 2)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-10" }

        Pass
        {
            Name "Film Room"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/RoomRacer/Shaders/RoomRacer.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Shine;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 spot : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.spot = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.spot);
                output.uv = input.uv;
                return output;
            }

            // A soft box: how much of the range from a to b is seen with this much blur.
            float Seen(float x, float a, float b, float blur)
            {
                float2 edge = saturate((float2(x - a, b - x) + blur) / (2 * blur));
                edge = edge * edge * (3 - 2 * edge);
                return edge.x * edge.y * saturate((b - a) / (b - a + blur));
            }

            // The window and the lamp, mirrored in the varnish of the floor. It isn't smooth, so they are only a glow.
            float3 Mirrored(float3 spot, float grain)
            {
                float3 view = normalize(spot - GetCameraPositionWS());
                float3 ray = float3(view.x, -view.y, view.z);
                if (ray.z < 0.02) return 0;
                float3 light = 0;
                float facing = saturate(-view.y);
                float fresnel = 0.045 + 0.55 * pow(1 - facing, 4);
                float way = (3.89 - spot.z) / ray.z;
                float3 at = spot + ray * way;
                float blur = 0.10 + way * (0.17 + 0.05 * grain);
                light += float3(0.16, 0.27, 0.62) * 1.75 * Seen(at.x, 0.72, 1.88, blur) * Seen(at.y, 0.9, 2.3, blur * 2.6);
                way = (3.35 - spot.z) / ray.z;
                at = spot + ray * way;
                blur = 0.12 + way * (0.15 + 0.05 * grain);
                light += float3(1.0, 0.56, 0.26) * 5.0 * Seen(at.x, 2.30, 2.60, blur) * Seen(at.y, 1.42, 1.72, blur * 2.6);
                return light * fresnel * _Shine;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 room = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                if (_Shine > 0) room += Mirrored(input.spot, saturate(room.r * 4));
                half4 light = LampLight(input.spot);
                half dark = _RoomRacerNight.a * saturate(1 - light.a);
                return half4(room * (1 - dark) + _RoomRacerNight.rgb * dark + light.rgb, 1);
            }
            ENDHLSL
        }
    }
}
