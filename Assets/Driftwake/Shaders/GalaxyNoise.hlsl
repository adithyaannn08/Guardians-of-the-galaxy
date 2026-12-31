// Adapted from space/Assets/Shaders/GalaxyNoise.cginc in the requested GitHub repository.
float gh(float3 p) {
    p=frac(p*.1031); p+=dot(p,p.yzx+33.33); return frac((p.x+p.y)*p.z);
}
float gn(float3 p) {
    float3 i=floor(p), f=frac(p); f=f*f*(3.-2.*f);
    return lerp(lerp(lerp(gh(i),gh(i+float3(1,0,0)),f.x),lerp(gh(i+float3(0,1,0)),gh(i+float3(1,1,0)),f.x),f.y),
                lerp(lerp(gh(i+float3(0,0,1)),gh(i+float3(1,0,1)),f.x),lerp(gh(i+float3(0,1,1)),gh(i+1.),f.x),f.y),f.z);
}
float gf(float3 p) {
    float s=0., a=.54;
    [unroll] for(int i=0;i<4;i++){s+=a*gn(p);p=p*2.04+float3(7.1,3.4,9.2);a*=.48;}
    return s;
}
float gc(float3 d,float3 axis,float size) {
    float3 q=d-normalize(axis);return exp(-dot(q,q)/(size*size));
}
