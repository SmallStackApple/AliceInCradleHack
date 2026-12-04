Shader "AliceInCradleHack/LiquidGlassBlur"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
        _AicBlurVector ("Blur direction", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        CGINCLUDE
        #include "UnityCG.cginc"

        struct appdata
        {
            float4 vertex : POSITION;
            float2 uv : TEXCOORD0;
        };

        struct v2f
        {
            float4 vertex : SV_POSITION;
            float2 uv : TEXCOORD0;
        };

        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        float4 _AicBlurVector;

        v2f vert(appdata input)
        {
            v2f output;
            output.vertex = UnityObjectToClipPos(input.vertex);
            output.uv = input.uv;
            return output;
        }

        float4 downsample(v2f input) : SV_Target
        {
            float2 d = _MainTex_TexelSize.xy;
            float4 color = tex2D(_MainTex, input.uv + float2(-d.x, -d.y));
            color += tex2D(_MainTex, input.uv + float2(d.x, -d.y));
            color += tex2D(_MainTex, input.uv + float2(-d.x, d.y));
            color += tex2D(_MainTex, input.uv + float2(d.x, d.y));
            return color * 0.25;
        }

        float4 blur(v2f input) : SV_Target
        {
            float2 d = _AicBlurVector.xy;
            float4 color = tex2D(_MainTex, input.uv) * 0.227027;
            color += tex2D(_MainTex, input.uv + d * 1.384615) * 0.316216;
            color += tex2D(_MainTex, input.uv - d * 1.384615) * 0.316216;
            color += tex2D(_MainTex, input.uv + d * 3.230769) * 0.070270;
            color += tex2D(_MainTex, input.uv - d * 3.230769) * 0.070270;
            return color;
        }
        ENDCG

        Pass
        {
            Name "Downsample"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment downsample
            ENDCG
        }

        Pass
        {
            Name "HorizontalBlur"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment blur
            ENDCG
        }

        Pass
        {
            Name "VerticalBlur"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment blur
            ENDCG
        }
    }

    Fallback Off
}
