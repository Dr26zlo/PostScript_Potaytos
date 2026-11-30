Shader "PostScriptum/City Map Reveal"
{
    Properties {_MainTex("Road and lanterns",2D)="white"{} _FullTex("Complete map",2D)="white"{} _Brightness("Light",Float)=1}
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
            sampler2D _MainTex,_FullTex;float4 _ProgressA,_ProgressB;float _Brightness;
            struct V {float4 vertex:POSITION;float2 uv:TEXCOORD0;};struct F {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
            F vert(V v){F o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
            float patch(float2 p,float2 center,float2 radius,float progress)
            {
                float d=length((p-center)/radius);
                float n=noise(p*18)*.15+noise(p*61)*.055;
                float edge=1-smoothstep(.86,1.08,d);
                float bloom=1-smoothstep(progress*1.7-.20,progress*1.7+.035,d*.85+n);
                return progress<=0?0:progress>=1?edge:edge*bloom;
            }
            fixed4 frag(F i):SV_Target
            {
                float2 p=float2(i.uv.x,1-i.uv.y);
                float bridge=patch(p,float2(.24,.41),float2(.29,.24),_ProgressA.x);
                float bakeryArea=patch(p,float2(.47,.34),float2(.155,.21),1);
                float homeArea=patch(p,float2(.165,.17),float2(.215,.21),1);
                // Hidden neighbours must never leak into the first landmark's ink bloom.
                bridge*=1-max(bakeryArea,homeArea);
                float r=bridge;
                r=max(r,patch(p,float2(.47,.34),float2(.155,.21),_ProgressA.y));
                r=max(r,patch(p,float2(.165,.17),float2(.215,.21),_ProgressA.z));
                r=max(r,patch(p,float2(.82,.36),float2(.20,.24),_ProgressA.w));
                r=max(r,patch(p,float2(.155,.77),float2(.20,.22),_ProgressB.x));
                r=max(r,patch(p,float2(.715,.77),float2(.28,.24),_ProgressB.y));
                fixed4 base=tex2D(_MainTex,i.uv),full=tex2D(_FullTex,i.uv);
                float complete=step(5.999,_ProgressA.x+_ProgressA.y+_ProgressA.z+_ProgressA.w+_ProgressB.x+_ProgressB.y);
                fixed4 c=lerp(base,full,max(r,complete));c.rgb*=_Brightness;return c;
            }
            ENDCG
        }
    }
}
