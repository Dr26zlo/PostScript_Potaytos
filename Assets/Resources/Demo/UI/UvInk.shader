Shader "Postcript/UV Ink"
{
    Properties { _MainTex("Ink",2D)="white" {} _MaskTex("Exposure",2D)="black" {} }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend One Zero
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex,_MaskTex;
            fixed4 frag(v2f_img i):SV_Target
            {
                fixed4 ink=tex2D(_MainTex,i.uv);
                ink.a*=tex2D(_MaskTex,i.uv).a;
                return ink;
            }
            ENDCG
        }
    }
}
