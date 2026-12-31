Shader "Galaxy/Ring" {
Properties { _Seed("Seed",Vector)=(0,0,0,0) _Fade("Fade",Float)=1 }
SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" } Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma target 3.0
#include "UnityCG.cginc"
float4 _Seed;float _Fade;
struct V {float4 vertex:POSITION;};struct F {float4 pos:SV_POSITION;float3 p:TEXCOORD0;};
F vert(V v){F o;o.pos=UnityObjectToClipPos(v.vertex);o.p=v.vertex.xyz;return o;}
float shadow(float3 p,float3 l){float b=dot(p,l),d=dot(p,p)-b*b;return b<0.?1.-smoothstep(.97,1.03,d):0.;}
float4 frag(F i):SV_Target {float u=(length(i.p)-1.25)/.78;
    float edge=smoothstep(0.,.055,u)*(1.-smoothstep(.94,1.,u));float q=(u-.58)*37.;
    float band=edge*saturate(.45+.23*sin(u*175.+_Seed.z*31.)+.19*sin(u*61.+_Seed.z*13.))*(1.-.93*exp(-q*q));
    float3 a=normalize(mul((float3x3)unity_WorldToObject,normalize(float3(.32,.14,-1))));
    float3 b=normalize(mul((float3x3)unity_WorldToObject,normalize(float3(-.51,.35,-1))));
    float3 light=float3(1,.73,.46)*(.20+.75*abs(a.y)*(1.-shadow(i.p,a)))+float3(.38,.62,1)*.55*abs(b.y)*(1.-shadow(i.p,b));
    return float4(lerp(float3(.52,.25,.12),float3(.42,.27,.72),_Seed.x)*light,band*.83*_Fade);
}
ENDCG } } }
