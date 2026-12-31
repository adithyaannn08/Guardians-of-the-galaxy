Shader "Galaxy/Planet" {
Properties { _Seed("Seed",Vector)=(0,0,0,0) _Ring("Ring",Float)=0 _Fade("Fade",Float)=1 }
SubShader { Tags { "RenderType"="Opaque" } Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma target 3.0
#include "UnityCG.cginc"
#include "../../Shaders/GalaxyNoise.cginc"
float4 _Seed;float _Ring,_Fade;
struct V {float4 vertex:POSITION;};
struct F {float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 world:TEXCOORD1;};
F vert(V v){F o;o.pos=UnityObjectToClipPos(v.vertex);o.n=normalize(v.vertex.xyz);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
float shadowRing(float3 n,float3 light,float seed){float den=light.y;if(abs(den)<.001)return 0.;float t=-n.y/den;if(t<=0.)return 0.;
    float r=length(n+light*t),u=(r-1.25)/.78;float edge=smoothstep(0.,.055,u)*(1.-smoothstep(.94,1.,u));
    return edge*saturate(.45+.23*sin(u*175.+seed*31.)+.19*sin(u*61.+seed*13.));}
float4 frag(F i):SV_Target {
    float d=frac(52.9829189*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))));clip(_Fade-d);
    float3 n=normalize(i.n),nw=UnityObjectToWorldNormal(n);
    float3 a=normalize(float3(.32,.14,-1)),b=normalize(float3(-.51,.35,-1));
    float3 al=normalize(mul((float3x3)unity_WorldToObject,a)),bl=normalize(mul((float3x3)unity_WorldToObject,b));
    float3 p=n*3.8+float3(_Seed.z*35.,_Seed.w*21.,_Seed.z*24.5);
    float f=gf(p),fine=gf(p*4.+f*2.);float3 lo,hi;
    if(_Seed.x<.25){lo=float3(.12,.025,.18);hi=float3(.91,.28,.52);}
    else if(_Seed.x<.5){lo=float3(.19,.045,.012);hi=float3(1,.58,.12);}
    else if(_Seed.x<.75){lo=float3(.025,.095,.10);hi=float3(.18,.91,.56);}
    else {lo=float3(.075,.025,.20);hi=float3(.49,.42,1);}
    float pattern=_Seed.w>.5?.5+.5*sin(n.y*39.+f*13.+fine*2.):smoothstep(.27,.75,f*.74+fine*.26);
    float3 base=lerp(lo,hi,saturate(pattern*.72+fine*.28));
    float da=dot(nw,a),db=dot(nw,b),sa=_Ring*shadowRing(n,al,_Seed.z),sb=_Ring*shadowRing(n,bl,_Seed.z);
    float3 light=float3(.022,.018,.04)+float3(1,.76,.48)*(max(da,0.)*.95+smoothstep(-.12,.18,da)*.13)*(1.-sa*.85)
        +float3(.35,.58,1)*(max(db,0.)*.63+smoothstep(-.12,.18,db)*.08)*(1.-sb*.85);
    float3 eye=normalize(_WorldSpaceCameraPos-i.world);float rim=pow(1.-saturate(dot(nw,eye)),3.);
    return float4(base*light+hi*rim*(max(da,0.)+max(db,0.)*.6)*.38,1);
}
ENDCG } } }
