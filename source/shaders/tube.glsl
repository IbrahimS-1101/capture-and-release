// Input is display-encoded SDR. Blend light after decoding, then encode once.
vec3 sampleLight(vec2 p,float lod){
    // The editor receives one level. Approximate a wider footprint with four taps.
    vec2 halfTexel=0.5/HOOKED_size;
    vec2 hi=vec2(1.)-halfTexel;
    vec3 s;
    if(lod<=0.) s=HOOKED_tex(clamp(p,halfTexel,hi)).rgb;
    else {
        vec2 dx=vec2(.32*exp2(lod),0.)/HOOKED_size;
        vec2 dy=vec2(0.,.32*exp2(lod))/HOOKED_size;
        vec3 taps=(HOOKED_tex(clamp(p-dx,halfTexel,hi)).rgb+
                   HOOKED_tex(clamp(p+dx,halfTexel,hi)).rgb+
                   HOOKED_tex(clamp(p-dy,halfTexel,hi)).rgb+
                   HOOKED_tex(clamp(p+dy,halfTexel,hi)).rgb)*.25;
        s=mix(HOOKED_tex(clamp(p,halfTexel,hi)).rgb,taps,min(1.,lod));
    }
    return pow(max(s,vec3(0.)),vec3(2.2));
}
vec3 rowLight(vec2 p,float lod,float period){
    vec2 dx=vec2(period*soft*0.68,0.);
    vec3 center=sampleLight(p,lod);
    vec3 nearLight=(sampleLight(p-dx,lod)+sampleLight(p+dx,lod))*0.5;
    return mix(center,nearLight,soft*0.64);
}
// One RGB repeat in output pixels. The mask lives on the glass, separate from the raster.
vec3 phosphors(vec2 q) {
    vec3 centers=vec3(1.,3.,5.)/6.;
    float edge=clamp(.45/pitch,.012,.18);
    if(style==0){
        vec3 d=abs(fract(q.x-centers+.5)-.5);
        return 1.-smoothstep(vec3(.145-edge),vec3(.145+edge),d);
    }
    if(style==1){
        float y=q.y/.83;
        float x=q.x+.5*mod(floor(y),2.);
        vec3 d=abs(fract(x-centers+.5)-.5);
        float dy=abs(fract(y)-.5);
        vec3 r=max(vec3(0.),d-.072);
        float v=max(0.,(dy-.33)*.83);
        return 1.-smoothstep(vec3(.079-edge),vec3(.079+edge),sqrt(r*r+v*v));
    }
    // Triangular groups on a staggered dot lattice. Each channel has its own offset.
    vec3 x=q.x-centers;
    vec3 y=q.y/0.57735+vec3(0.,.5,0.);
    vec3 dy=fract(y+.5)-.5;
    vec3 dx=fract(x+floor(y+.5)*.5+.5)-.5;
    return 1.-smoothstep(vec3(.196-edge),vec3(.196+edge),sqrt(dx*dx+dy*dy*.33333));
}
vec4 hook(){
    vec2 uv=HOOKED_pos;
    vec2 res=HOOKED_size;
    float rows=manualRows>0.?manualRows:clamp(floor(res.y/(res.y<=480.?2.:3.)+.5),8.,480.);
    float period=res.y/(rows*res.x);
    float phase=0.;
    vec2 t=uv*2.-1.;
    vec2 p=(t*(1.+bend*t.yx*t.yx)*(1.+bend*.56)+1.)*.5;
    vec2 edge=clamp(min(p,1.-p)*res+.5,0.,1.);
    float cover=edge.x*edge.y;
    float line=p.y*rows-phase-.5;
    float center=floor(line+.5);
    float footprint=max(rows*(1.+bend*.56)*((1.+bend*t.x*t.x)/res.y+abs(2.*bend*t.x*t.y)/res.x),.0001);
    float lod=log2(max(1.,res.y/rows*.21));
    vec3 accum=vec3(0.);
    for(int j=-1;j<=1;j++){
        float r=center+float(j);
        vec3 c=rowLight(vec2(p.x,(r+phase+.5)/rows),lod,period);
        float brightness=sqrt(dot(c,vec3(.2126,.7152,.0722)));
        float width=.225+.155*brightness*spread;
        float sigma=sqrt(width*width+footprint*footprint/12.);
        float d=(line-r)/sigma;
        accum+=c*exp(-.5*d*d)/(2.506628*sigma);
    }
    vec3 signal=mix(rowLight(p,0.,period),accum,beam*(1.-smoothstep(.38,.65,footprint)));
    vec2 glass=(uv-.5)*res/pitch;
    vec3 cell=phosphors(glass);
    float mean=style==0?.29:(style==1?.27:.209);
    vec3 light=signal*mix(vec3(1.),cell/mean,mask*smoothstep(2.,4.,pitch));
    float glowLevel=log2(max(1.,res.x*period));
    vec3 diffuse=.7*sampleLight(p,glowLevel)+.3*sampleLight(p,glowLevel+1.45);
    light=light*(1.-halo*.14)+halo*(diffuse*.25+diffuse*diffuse*.55);
    light*=drive;
    // Gentle highlight compression keeps the brightest slots distinct.
    vec3 over=max(light-.78,0.);
    light=min(light,vec3(.78))+.22*(1.-exp(-over/.22));
    return vec4(pow(max(light,vec3(0.)),vec3(1./2.2))*cover,1.);
}
