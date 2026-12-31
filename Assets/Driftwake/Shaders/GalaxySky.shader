// URP port of space/Assets/Resources/Galaxy/Sky.shader in the requested GitHub repository.
Shader "Driftwake/Galaxy Sky" {
Properties { _Origin("Origin",Vector)=(0,0,0,0) }
SubShader { Tags { "Queue"="Background" "RenderType"="Background" "RenderPipeline"="UniversalPipeline" } Cull Off ZWrite Off
Pass { HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma target 3.0
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "GalaxyNoise.hlsl"
float3 _Origin;
struct V { float4 vertex:POSITION; };
struct F { float4 pos:SV_POSITION; float3 dir:TEXCOORD0; };
F vert(V v){F o;o.pos=TransformObjectToHClip(v.vertex.xyz);o.dir=v.vertex.xyz;return o;}
float stars(float3 d) {
    float2 uv=float2(atan2(d.z,d.x)*.15915494,asin(clamp(d.y,-1.,1.))*.31830989)*1800.;
    float2 cell=floor(uv);float h=gh(float3(cell,17.));
    float2 jitter=float2(gh(float3(cell,31.)),gh(float3(cell,57.)))*.76+.12;
    float2 delta=frac(uv)-jitter;float aa=max(length(fwidth(uv))*.34,.055);
    float rad=.045+.10*pow(h,7.);float r=length(delta);
    return (1.-smoothstep(rad,rad+aa,r))*step(.985,h)*(.25+.75*h);
}
float3 sun(float3 d,float3 axis,float3 col,float radius){float q=length(d-normalize(axis))/radius;
    return col*(3.*(1.-smoothstep(.92,1.06,q))+.30*exp(-q*.30)+.13*exp(-q*.075));}
float3 burst(float3 d,float3 axis,float3 col){float r=length(d-normalize(axis));return col*(1.5*exp(-r*360.)+.23*exp(-r*60.));}
float4 frag(F i):SV_Target {
    float3 d=normalize(i.dir),p=d*4.8+sin(_Origin*.02454369)*.65;
    float broad=gf(p+float3(4,8,2)), detail=gf(p*2.8+float3(broad*2.8,0,broad*1.7));
    float fine=gf(p*7.5+detail*2.);
    float g=gc(d,float3(-.65,.18,-1),.47),v=gc(d,float3(.1,.47,-1),.40);
    float pink=gc(d,float3(.62,-.24,-1),.48),red=gc(d,float3(-.4,-.46,-1),.35);
    float gold=gc(d,float3(.85,.24,-.75),.30);
    float other=gc(d,float3(-1,.2,.6),.6)+gc(d,float3(.5,-.3,1),.65)+gc(d,float3(.1,.9,.3),.42)+gc(d,float3(-.2,-.9,.1),.38);
    float band=saturate(g+v+pink+red+gold+other);
    float density=smoothstep(.28,.71,broad*.64+detail*.36);
    float fil=pow(max(0.,detail*.65+fine*.35-.32)*2.,2.);
    float3 hue=(float3(.12,1,.4)*g+float3(.56,.15,1)*v+float3(1,.1,.48)*pink+float3(1,.12,.055)*red+float3(1,.65,.12)*gold+float3(.2,.39,.95)*other)/max(.65,g+v+pink+red+gold+other);
    float3 c=float3(.0005,.0007,.0015)+hue*band*(density*.58+fil*.42)*(.5+fine)*.78;
    c+=float3(.72,.81,1)*stars(d);
    c+=sun(d,float3(.32,.14,-1),float3(1,.7,.33),.014)+sun(d,float3(-.51,.35,-1),float3(.3,.59,1),.008);
    c+=burst(d,float3(-.64,.03,-1),float3(.25,1,.52))+burst(d,float3(.62,-.29,-1),float3(1,.22,.52));
    c+=burst(d,float3(.02,.48,-1),float3(.62,.29,1))+burst(d,float3(-.24,-.45,-1),float3(1,.32,.12));
    return float4(c,1);
}
ENDHLSL } } }
