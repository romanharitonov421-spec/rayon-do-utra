shader_type sky;
void sky(){
    vec3 n=EYEDIR;
    float t=smoothstep(-0.2,0.6,n.y);
    COLOR=mix(vec3(.20,.24,.28),vec3(.039,.062,.083),t);
    if(AT_CUBEMAP_PASS){
        COLOR=mix(vec3(.07,.08,.096),vec3(.44,.49,.58),smoothstep(-.4,.9,n.y));
        vec3 a=abs(n);
        float key=smoothstep(.35,.38,n.z)*(1.-smoothstep(.24,.26,abs(n.x+.52)))*(1.-smoothstep(.27,.29,abs(n.y-.45)));
        float rim=smoothstep(.0,.04,-n.z)*(1.-smoothstep(.11,.13,abs(a.x-.71)))*(1.-smoothstep(.5,.51,abs(n.y-.22)));
        float top=smoothstep(.55,.65,n.y)*(1.-smoothstep(.19,.20,abs(n.z+.07)));
        COLOR+=vec3(3.6,3.8,4.)*key+vec3(2.,3.8,5.3)*rim+vec3(2.2,2.4,2.5)*top;
    }
}
