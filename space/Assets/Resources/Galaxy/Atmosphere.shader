Shader "Galaxy/Atmosphere" {
Properties { _Tint("Tint",Color)=(.6,.3,1,1) }
SubShader { Tags { "Queue"="Transparent+1" "RenderType"="Transparent" } Cull Front ZWrite Off Blend SrcAlpha One
Pass { CGPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma target 3.0
#include "UnityCG.cginc"
float4 _Tint;
struct V {float4 vertex:POSITION;float3 normal:NORMAL;};
struct F {float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 world:TEXCOORD1;};
F vert(V v){F o;o.pos=UnityObjectToClipPos(v.vertex);o.n=UnityObjectToWorldNormal(v.normal);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
float4 frag(F i):SV_Target {float3 n=normalize(i.n),v=normalize(_WorldSpaceCameraPos-i.world);
    float rim=pow(1.-abs(dot(n,v)),3.);
    float lit=saturate(dot(n,normalize(float3(.32,.14,-1))))+.6*saturate(dot(n,normalize(float3(-.51,.35,-1))));
    return float4(_Tint.rgb,rim*lit*.38);}
ENDCG } } }
