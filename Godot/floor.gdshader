shader_type spatial;
render_mode specular_schlick_ggx;
varying vec3 world_p;
void vertex() {
    world_p = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
}
void fragment(){
    vec2 p=world_p.xz;
    float r=length(p);
    float contact=exp(-6.*length(p*vec2(.89,1.05)));
    float shoe=exp(-62.*pow(length((vec2(abs(p.x),p.y)-vec2(.169,.047))*vec2(1.34,.73)),2.));
    float cone=1.-smoothstep(.2,5.5,r);
    ALBEDO=mix(vec3(.055,.078,.099),vec3(.132,.165,.20),cone)*(1.-.65*contact)*(1.-.72*shoe);
    ROUGHNESS=.71;
    METALLIC=.19;
    // The infinity sweep sits behind the figure at every angle.
    ALPHA=1.-smoothstep(1.7,5.25,r);
}
