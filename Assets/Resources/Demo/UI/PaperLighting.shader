Shader "Postcript/Paper Lighting"
{
    Properties { _MainTex ("Paper",2D)="white" {} _Brightness ("Room light",Float)=1 }
    SubShader
    {
        Tags {"Queue"="Overlay" "RenderType"="Transparent"}
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;float _Brightness;
            struct Input {float4 vertex:POSITION;float2 uv:TEXCOORD0;};
            struct Output {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
            Output vert(Input v){Output o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
            fixed4 frag(Output i):SV_Target{fixed4 c=tex2D(_MainTex,i.uv);c.rgb*=_Brightness;return c;}
            ENDCG
        }
    }
}
