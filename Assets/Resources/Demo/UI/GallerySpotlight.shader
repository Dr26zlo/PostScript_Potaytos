Shader "Postcript/Gallery Spotlight"
{
    Properties { _MainTex("Scene",2D)="white"{} _SpotTex("Soft light",2D)="white"{} }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent"}
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex,_SpotTex;
            struct V {float4 vertex:POSITION;float2 uv:TEXCOORD0;};
            struct F {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
            F vert(V v){F o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
            fixed4 frag(F i):SV_Target
            {
                float2 spot=(i.uv-float2(.5,.49))/float2(.66,.80)+.5;
                float inside=step(0,spot.x)*step(spot.x,1)*step(0,spot.y)*step(spot.y,1);
                float light=tex2D(_SpotTex,spot).a*inside;
                fixed4 c=tex2D(_MainTex,i.uv);c.rgb*=lerp(float3(.055,.06,.085),float3(1,.97,.91),light);return c;
            }
            ENDCG
        }
    }
}
