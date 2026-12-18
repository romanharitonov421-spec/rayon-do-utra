// Generate seamless material samples in tangent space. One tile spans 30 cm.
import {png} from './png.mjs'
import {mkdirSync} from 'node:fs'
import {fileURLToPath} from 'node:url'

const target=fileURLToPath(new URL('./textures/',import.meta.url))
mkdirSync(target,{recursive:true})
const N=512, size=N*N
let seed=884444
function random(){
 seed=(Math.imul(seed,1664525)+1013904223)>>>0
 return seed/4294967296
}
const at=(x,y)=>(x&(N-1))+((y&(N-1))*N)
const smooth=t=>t*t*(3-2*t)
const lerp=(a,b,t)=>a+(b-a)*t
function cloud(scale){
 const v=Float32Array.from({length:scale*scale},()=>random()-.5)
 const g=(i,j)=>v[i%scale+(j%scale)*scale]
 const map=new Float32Array(size)
 for(let y=0;y<N;y++){
  const t=y*scale/N,j=t|0,b=smooth(t-j)
  for(let x=0;x<N;x++){
   const s=x*scale/N,i=s|0,a=smooth(s-i)
   map[at(x,y)]=lerp(lerp(g(i,j),g(i+1,j),a),lerp(g(i,j+1),g(i+1,j+1),a),b)
  }
 }
 return map
}
const layers=[4,8,16,32,64,128,256,512].map(cloud)
function mix(weights){
 const result=new Float32Array(size)
 for(let j=0;j<weights.length;j++)
  for(let i=0;i<size;i++) result[i]+=weights[j]*layers[j][i]
 return result
}
const stains=mix([.08,.14,.12,.08,.08,.1,.11,.08])
const pit=mix([.15,.22,.21,.23,.17,.13,.1,.42])
const cut=new Float32Array(size)
for(let line=0;line<580;line++){
 const a=random()*Math.PI, x=random()*N, y=random()*N
 const len=2+Math.pow(random(),5)*55, intensity=.09+random()*.48
 for(let d=0;d<len;d+=.67){
  const px=x+d*Math.cos(a),py=y+d*Math.sin(a)+Math.sin(d*.25)*.37
  const i=at(Math.floor(px),Math.floor(py))
  cut[i]=Math.max(cut[i],intensity*(.66+random()*.34)*Math.sin(Math.PI*d/len))
 }
}
for(const type of process.argv.includes('deck')?['deck','bulkhead']:['shell','marine','knit','frame']){
 const fabric=type==='knit'
 const base={shell:[222,223,218],marine:[32,107,112],knit:[41,48,54],frame:[73,79,84],deck:[93,104,116],bulkhead:[158,165,171]}[type]
 const diffuse=new Uint8ClampedArray(size*4)
 const height=new Float32Array(size), orm=new Uint8ClampedArray(size*4), normal=new Uint8ClampedArray(size*4)
 for(let i=0;i<size;i++){
  const x=i%N,y=i/N|0
  const weave=Math.sin(x*Math.PI/2)*Math.cos(y*Math.PI/2)*.5+Math.sin((x+y)*Math.PI/4)*.26+Math.sin(y*Math.PI/8)*.21
  const scuff=Math.min(1,cut[i]+Math.max(0,pit[i]-.357)*4)
  const peel=fabric?0:Math.min(1,Math.max(0,scuff-.43)*2.6)
  const grey=1+stains[i]*(fabric?.61:.47)+layers[7][i]*.061-(fabric?-weave*.21:scuff*.51)
  for(let j=0;j<3;j++)
   diffuse[i*4+j]=lerp(base[j]*grey,116+22*layers[7][i],peel)
  height[i]=fabric?weave*.38+pit[i]*.16:stains[i]*.16+layers[7][i]*.045-scuff*.28
  const rough={knit:.79,shell:.39,marine:.44,frame:.32,deck:.365,bulkhead:.5}[type]
  const metal={knit:0,shell:.11,marine:.22,frame:.74,deck:.67,bulkhead:.29}[type]
  orm[i*4]=255
  orm[i*4+1]=(rough+stains[i]*.42+layers[7][i]*.081+scuff*.17)*255
  orm[i*4+2]=lerp(metal,.82,peel)*255
  orm[i*4+3]=255
  diffuse[i*4+3]=255
 }
 for(let y=0;y<N;y++)for(let x=0;x<N;x++){
  const i=4*at(x,y)
  const u=height[at(x-1,y)]-height[at(x+1,y)]
  const v=height[at(x,y+1)]-height[at(x,y-1)]
  const len=127/Math.hypot(u,v,1)
  normal[i]=128+len*u;normal[i+1]=128+len*v;normal[i+2]=128+len;normal[i+3]=255
 }
 if (process.argv[1].endsWith('native.mjs')){
  const channel=new Uint8ClampedArray(size*4)
  for(let i=0;i<size;i++){
    const r=orm[4*i+1]
    channel.set([r,r,r,255],4*i)
  }
  png(target+type+'_rough.png',N,N,channel)
 }
 for(const [suffix,buf] of [['color',diffuse],['normal',normal],['orm',orm]])
  png(target+type+'_'+suffix+'.png',N,N,buf)
}
