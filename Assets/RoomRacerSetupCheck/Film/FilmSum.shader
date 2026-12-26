// Temporary. Adds up several pictures of one moment, and divides the sum by how many they were.
Shader "Hidden/RoomRacer/Film Sum"
{
    Properties { _MainTex ("Picture", 2D) = "black" {} _Weight ("Weight", Float) = 1 }

    HLSLINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float _Weight;

    float4 Frag(v2f_img input) : SV_Target
    {
        return float4(tex2D(_MainTex, input.uv).rgb * _Weight, 1);
    }
    ENDHLSL

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            ENDHLSL
        }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
