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
            sampler2D _MainTex,_FullTex;float4 _ProgressA,_ProgressB;float _Brightness,_RevealTime;
            struct V {float4 vertex:POSITION;float2 uv:TEXCOORD0;};struct F {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
            F vert(V v){F o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
            float patch(float2 p,float2 center,float2 radius,float progress,out float ember,out float charEdge)
            {
                float d=length((p-center)/radius);
                // Uneven islands join into a spreading burn, rather than a circular fade.
                float n=noise(p*18)*.62+noise(p*47)*.16+noise(p*112)*.035;
                float edge=1-smoothstep(.86,1.08,d);
                float field=d*.16+n;
                float front=progress*1.20-.10;
                float bloom=1-smoothstep(front-.014,front+.014,field);
                float active=progress>0&&progress<1?1:0;
                float flicker=.65+.35*noise(p*165+_RevealTime*float2(3,-2));
                ember=exp(-abs(field-front)*105)*edge*active*flicker;
                charEdge=exp(-abs(field-front)*38)*edge*active;
                return progress<=0?0:progress>=1?edge:edge*bloom;
            }
            float region(float2 p,float2 center,float2 radius)
            {return 1-smoothstep(.86,1.08,length((p-center)/radius));}
            fixed4 frag(F i):SV_Target
            {
                float2 p=float2(i.uv.x,1-i.uv.y);
                float e,c,ember=0,charEdge=0;
                float bridge=patch(p,float2(.24,.41),float2(.29,.24),_ProgressA.x,e,c);
                float bakeryArea=region(p,float2(.47,.34),float2(.155,.21));
                float homeArea=region(p,float2(.165,.17),float2(.215,.21));
                // Hidden neighbours must never leak into the first landmark's ink bloom.
                bridge*=1-max(bakeryArea,homeArea);
                ember=e*(1-max(bakeryArea,homeArea));charEdge=c*(1-max(bakeryArea,homeArea));
                float r=bridge;
                r=max(r,patch(p,float2(.47,.34),float2(.155,.21),_ProgressA.y,e,c));ember=max(ember,e);charEdge=max(charEdge,c);
                r=max(r,patch(p,float2(.165,.17),float2(.215,.21),_ProgressA.z,e,c));ember=max(ember,e);charEdge=max(charEdge,c);
                r=max(r,patch(p,float2(.82,.36),float2(.20,.24),_ProgressA.w,e,c));ember=max(ember,e);charEdge=max(charEdge,c);
                r=max(r,patch(p,float2(.155,.77),float2(.20,.22),_ProgressB.x,e,c));ember=max(ember,e);charEdge=max(charEdge,c);
                r=max(r,patch(p,float2(.715,.77),float2(.28,.24),_ProgressB.y,e,c));ember=max(ember,e);charEdge=max(charEdge,c);
                fixed4 base=tex2D(_MainTex,i.uv),full=tex2D(_FullTex,i.uv);
                float complete=step(5.999,_ProgressA.x+_ProgressA.y+_ProgressA.z+_ProgressA.w+_ProgressB.x+_ProgressB.y);
                fixed4 result=lerp(base,full,max(r,complete));
                result.rgb=lerp(result.rgb,float3(.13,.065,.025),charEdge*.72);
                result.rgb+=ember*float3(1.05,.34,.055);
                // The final sheet owns the torn silhouette throughout every reveal stage.
                result.a=full.a;
                result.rgb*=_Brightness;return result;
            }
            ENDCG
        }
    }
}
