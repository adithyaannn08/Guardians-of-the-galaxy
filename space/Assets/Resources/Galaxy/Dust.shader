Shader "Galaxy/Dust" {
Properties { _Travel("Travel",Vector)=(0,0,0,0) _Flow("Flow",Vector)=(0,0,1,0) _Speed("Speed",Float)=0 }
SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" } Cull Off ZWrite Off Blend One One
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma target 3.0
#include "UnityCG.cginc"
float3 _Travel,_Flow;float _Speed;
struct V {float4 vertex:POSITION;float2 corner:TEXCOORD0;float2 data:TEXCOORD1;};
struct F {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float2 fade:TEXCOORD1;float3 lit:TEXCOORD2;};
F vert(V v){F o;float3 box=float3(46,32,64);
    float3 p=frac((v.vertex.xyz*box+_Travel+box*.5)/box)*box-box*.5;
    float3 view=mul(UNITY_MATRIX_V,float4(p,1)).xyz;float depth=-view.z;
    float edge=min(min(box.x*.5-abs(p.x),box.y*.5-abs(p.y)),box.z*.5-abs(p.z));
    float fade=smoothstep(0.,5.,edge)*smoothstep(.35,1.8,depth)*(1.-smoothstep(26.,37.,depth));
    float4 head=UnityWorldToClipPos(p),tail=UnityWorldToClipPos(p-_Flow*min(_Speed*_Speed*.055,8.)*(.4+.6*v.data.x));
    float aspect=_ScreenParams.x/_ScreenParams.y;
    float2 delta=(tail.xy/max(tail.w,.35)-head.xy/max(head.w,.35))*float2(aspect,1);
    float mag=length(delta);float2 dir=mag>.00001?delta/mag:float2(0,1),side=float2(-dir.y,dir.x);
    float rad=clamp((.018+.035*v.data.x)/max(depth,1.),1./_ScreenParams.y,18./_ScreenParams.y);
    float2 offset=(dir*(v.corner.x*(mag+2.*rad)-rad)+side*v.corner.y*rad)/float2(aspect,1);
    head.xy+=offset*head.w;o.pos=head;o.uv=v.corner;o.fade=float2(fade*(.10+.32*v.data.y),smoothstep(1.,5.,mag/rad));
    float3 ray=normalize(p);float a=pow(saturate(dot(ray,normalize(float3(.32,.14,-1)))),8.);
    float b=pow(saturate(dot(ray,normalize(float3(-.51,.35,-1)))),8.);
    o.lit=float3(.64,.73,.85)+float3(.35,.16,.04)*a+float3(.04,.17,.38)*b;
    if(depth<.35)o.pos=float4(2,2,2,1);return o;}
float4 frag(F i):SV_Target {float q=2.*i.uv.x-1.,y=i.uv.y,x=i.uv.x;
    float roundA=exp(-5.*(q*q+y*y));float cap=min(x*5.,(1.-x)*5.);
    float trail=exp(-3.*y*y)*smoothstep(0.,1.,cap)*pow(1.-x,.65);
    return float4(i.lit*lerp(roundA,trail,i.fade.y)*i.fade.x,1);}
ENDCG } } }
