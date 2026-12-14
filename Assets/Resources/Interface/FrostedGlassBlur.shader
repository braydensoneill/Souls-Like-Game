Shader "Hidden/BON/FrostedGlassBlur"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _BlurRadius ("Blur radius", Float) = 2.5
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        float _BlurRadius;
        half3 _GlassHue;

        fixed4 Blur(float2 uv, float2 direction)
        {
            // Same filter, independently controlled radius for body and header/footer.
            float2 step = _MainTex_TexelSize.xy * direction * _BlurRadius;
            fixed4 result = tex2D(_MainTex, uv) * .227027;
            result += tex2D(_MainTex, uv + step * 1.384615) * .316216;
            result += tex2D(_MainTex, uv - step * 1.384615) * .316216;
            result += tex2D(_MainTex, uv + step * 3.230769) * .070270;
            result += tex2D(_MainTex, uv - step * 3.230769) * .070270;
            result.a = 1;
            return result;
        }
        fixed4 Horizontal(v2f_img input) : SV_Target { return Blur(input.uv, float2(1, 0)); }
        fixed4 Vertical(v2f_img input) : SV_Target
        {
            half3 scene = Blur(input.uv, float2(0, 1)).rgb;
            return fixed4(dot(scene, half3(.2126, .7152, .0722)) * _GlassHue, 1);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Horizontal
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Vertical
            ENDCG
        }
    }
    Fallback Off
}