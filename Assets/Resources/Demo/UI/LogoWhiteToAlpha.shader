Shader "PostScriptum/Official Logo White Matte"
{
    Properties {_MainTex("Official JPG",2D)="white" {}}
    SubShader
    {
        Tags {"Queue"="Overlay" "RenderType"="Transparent"}
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 frag(v2f_img i):SV_Target
            {
                fixed4 c=tex2D(_MainTex,i.uv);
                float white=min(c.r,min(c.g,c.b));
                float alpha=smoothstep(.035,.95,saturate((1-white)/.72));
                c.rgb=saturate((c.rgb-(1-alpha))/max(alpha,.001));c.a=alpha;return c;
            }
            ENDCG
        }
    }
}
