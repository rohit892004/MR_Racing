// The road, its edges, the moving arrows and the start line. The mesh passes sizes in metres, so nothing stretches on
// long or short tracks. It also has the edges as separate strips, so they can disappear where two roads join.
Shader "RoomRacer/Track"
{
    Properties
    {
        [Header(Colours)]
        _RoadColor ("Road", Color) = (0.13, 0.17, 0.38, 0.75)
        _EdgeColor ("Edges", Color) = (1, 0.52, 0.10, 1)
        _ArrowColor ("Arrows", Color) = (1, 0.93, 0.78, 1)
        _WarnColor ("Not drivable", Color) = (0.90, 0.10, 0.12, 0.85)
        _PreviewStrength ("Preview strength", Range(0, 1)) = 0.45

        [Header(Sizes in metres)]
        _EdgeWidth ("Edge width", Range(0, 0.2)) = 0.045
        _ArrowSpacing ("Arrow spacing", Range(0.1, 2)) = 0.55
        _ArrowWidth ("Arrow width", Range(0.02, 0.6)) = 0.2
        _ArrowThickness ("Arrow thickness", Range(0.005, 0.2)) = 0.055
        _ArrowSpeed ("Arrow speed per second", Range(-3, 3)) = 0.75
        _StartLine ("Start line", Range(0, 0.4)) = 0.1

        [Header(Glow)]
        _Glow ("Light that runs along the edges", Range(0, 1)) = 0.5
        _Grid ("Lines in the road", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Track"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off

            // Depth is written so the bridge always covers the tunnel, whichever part of the mesh comes first.
            ZWrite On

            // The second pair keeps the alpha right for passthrough, where the real room shows behind the image.
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "RoomRacer.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RoadColor;
                half4 _EdgeColor;
                half4 _ArrowColor;
                half4 _WarnColor;
                half _PreviewStrength;
                float _EdgeWidth;
                float _ArrowSpacing;
                float _ArrowWidth;
                float _ArrowThickness;
                float _ArrowSpeed;
                float _StartLine;
                half _Glow;
                half _Grid;
            CBUFFER_END

            // Set by RoadGlow: how far along the road a bright wave is, and how bright.
            float4 _RoomRacerWave;

            // Set by TrackView: how far along the road the chequered line lies.
            float _RoomRacerStart;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 road : TEXCOORD0;    // see TrackMeshBuilder.road
                half4 state : COLOR;        // see TrackMeshBuilder.states
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 road : TEXCOORD0;
                half3 state : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.road = input.road;
                output.state = input.state.rgb;
                return output;
            }

            // 1 inside a shape and 0 outside, with a soft edge one pixel wide. Depth is metres inside the shape.
            half Cover(float depth, float pixel)
            {
                return half(saturate(depth / pixel + 0.5));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float across = abs(input.road.x);
                float along = input.road.y / input.road.w;
                float pixel = max(max(fwidth(input.road.x), fwidth(along)), 0.0001);
                half edge = half(input.road.z);
                half plain = 1 - input.state.b;    // no pattern where two roads join

                // An arrow is two strokes that fall back at 45 degrees from a tip pointing down the road.
                float reach = _ArrowWidth * 0.5;
                float cell = frac((along - _Time.y * _ArrowSpeed) / _ArrowSpacing) - 0.5;
                float ahead = cell * _ArrowSpacing - reach * 0.5;
                float stroke = _ArrowThickness * 0.5 - abs(ahead + across) * 0.7071;
                half arrow = Cover(min(stroke, reach - across), pixel) * plain;

                // Thin lines across the road and one down the middle. They fade out before they would flicker.
                const float Tile = 0.1;
                float2 lines = abs(frac(float2(input.road.x, along) / Tile) - 0.5) * Tile;
                half grid = Cover(0.0012 - (Tile * 0.5 - max(lines.x, lines.y)), pixel) * half(saturate(1.4 - pixel * 260)) * plain;

                half4 color = _RoadColor;
                color.rgb += grid * _Grid * half3(0.28, 0.36, 0.7);
                color.rgb *= 1 - half(smoothstep(0.1, 0.24, across)) * 0.35;

                // The edges are tubes of light: brightest in the middle, with pulses that run along them.
                half run = half(0.5 + 0.5 * sin(along * 5.5 - _Time.y * 5));
                half3 tube = _EdgeColor.rgb * (1 - _Glow * 0.28 + _Glow * 0.5 * run * run);
                color = lerp(color, half4(tube, _EdgeColor.a), edge);

                // Two rows of black and white squares.
                float side = max(_StartLine * 0.5, 0.001);
                float past = along - _RoomRacerStart;
                half square = half(fmod(floor(past / side + 1024) + floor(input.road.x / side + 64), 2));
                half start = Cover(min(past, _StartLine - past), pixel) * (1 - edge) * step(0.001, half(_StartLine));
                color = lerp(color, half4(square.xxx * 0.9 + 0.05, 0.95), start);

                color = lerp(color, _WarnColor, input.state.r * (1 - 0.35 * edge * run));
                color = lerp(color, _ArrowColor, arrow * _ArrowColor.a * (1 - start));

                half wave = half(saturate(1 - abs(along - _RoomRacerWave.x) * 2.6)) * half(_RoomRacerWave.y);
                color.rgb += wave * wave * (_EdgeColor.rgb * 0.7 + 0.35);

                // At night the road itself gets darker, and headlights light it up.
                half4 lamp = LampLight(input.positionWS);
                color.rgb = color.rgb * lerp(half(1), lerp(half(0.55), half(0.95), max(edge, arrow)), _RoomRacerNight.a) + lamp.rgb * (color.rgb * 1.2 + 0.17) * color.a;

                color.a *= lerp(half(1), _PreviewStrength, input.state.g);
                return color;
            }
            ENDHLSL
        }
    }
}
