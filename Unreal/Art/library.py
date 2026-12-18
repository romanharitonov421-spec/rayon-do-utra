"""Indexed glTF 2.0 mesh library. Local +X is the nose, +Y port, +Z up."""
from array import array
from functools import lru_cache
import json
import math
from pathlib import Path
import struct
import sys

ROOT=Path(__file__).resolve().parent
CONTENT=ROOT.parent/'Content'/'FlightDeck'
X=(1,0,0)
Y=(0,1,0)
Z=(0,0,1)
WHITE='ffffff'

def point(a): return (a['x'],a['y'],a.get('z',0))
def add(a,b): return (a[0]+b[0],a[1]+b[1],a[2]+b[2])
def sub(a,b):return (a[0]-b[0],a[1]-b[1],a[2]-b[2])
def mul(a,x):return (a[0]*x,a[1]*x,a[2]*x)
def dot(a,b):return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]
def cross(a,b):return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def unit(a):
    mag=math.sqrt(dot(a,a))
    if mag<1e-8:raise ValueError('Degenerate normal or tangent')
    return mul(a,1/mag)
def gl(a):return (-a[1],a[2],-a[0])

@lru_cache(maxsize=256)
def tint(s):
    v=bytes.fromhex(s.lstrip('#'))
    return tuple(round((i/255)**2.2*255) for i in v)+(255,)

class Primitive:
    def __init__(self):
        self.vertices=bytearray()
        self.triangles=array('I')
        self.low=[math.inf]*3
        self.high=[-math.inf]*3
    def vertex(self,position,normal,tangent,sign,uv,color):
        p=gl(mul(position,.025))
        for i,k in enumerate(p):
            if k<self.low[i]:self.low[i]=k
            if k>self.high[i]:self.high[i]=k
        self.vertices.extend(struct.pack('<3f3f4f2f4B',*p,*gl(normal),*gl(tangent),sign,*uv,*color))

class Mesh:
    def __init__(self):
        self.sections={}
    def face(self,points,material='steel',color=WHITE,ref=None,uv=None):
        a,b,c=points[:3]
        normal=unit(cross(sub(b,a),sub(c,a)))
        if ref is not None and dot(normal,ref)<0:
            points=list(reversed(points))
            normal=mul(normal,-1)
            if uv:uv=list(reversed(uv))
        if uv:
            e,f=sub(points[1],points[0]),sub(points[2],points[0])
            dv1,dv2=uv[1][1]-uv[0][1],uv[2][1]-uv[0][1]
            det=(uv[1][0]-uv[0][0])*dv2-(uv[2][0]-uv[0][0])*dv1
            sign=1 if det>0 else -1
            tangent=unit(mul(sub(mul(e,dv2),mul(f,dv1)),sign))
        else:
            tangent=unit(cross(Y if abs(normal[2])>.8 else Z,normal))
            down=cross(tangent,normal)
            sign=-1
            uv=[(dot(p,tangent)/62,dot(p,down)/62) for p in points]
        if material not in self.sections:self.sections[material]=Primitive()
        group=self.sections[material]
        first=len(group.vertices)//52
        color=tint(color)
        for p,t in zip(points,uv):group.vertex(p,normal,tangent,sign,t,color)
        for i in range(1,len(points)-1):
            group.triangles.extend((first,first+i,first+i+1))

    def prism(self,poly,z0,z1,mat='steel',col=WHITE,axis=2,side=None):
        # Convex polygon, coordinates along the two axes following the extrusion.
        def pos(a,b,z):return ((a,b,z),(z,a,b),(b,z,a))[(axis+1)%3]
        centre=pos(sum(p[0] for p in poly)/len(poly),sum(p[1] for p in poly)/len(poly),(z0+z1)/2)
        low=[pos(x,y,z0) for x,y in poly]
        high=[pos(x,y,z1) for x,y in poly]
        self.face(low,mat,col,sub(low[0],centre))
        self.face(high,mat,col,sub(high[0],centre))
        for i,p in enumerate(low):
            self.face([p,low[i-1],high[i-1],high[i]],side or mat,col,sub(p,centre))
    def plate(self,x,y,z,w,d,h,mat='steel',col=WHITE,bevel=0,axis=2,side=None):
        a,b,c=(x,y,z)[axis],(x,y,z)[(axis+1)%3],(x,y,z)[(axis+2)%3]
        span,u,v=(w,d,h)[axis],(w,d,h)[(axis+1)%3]*.5,(w,d,h)[(axis+2)%3]*.5
        r=min(bevel,u*.8,v*.8)
        if r>0:
            p=[(-u+r,-v),(u-r,-v),(u,-v+r),(u,v-r),(u-r,v),(-u+r,v),(-u,v-r),(-u,-v+r)]
        else:p=[(-u,-v),(u,-v),(u,v),(-u,v)]
        self.prism([(b+i,c+j) for i,j in p],a-span*.5,a+span*.5,mat,col,axis,side)
    def tube(self,x,y,z,r,h,mat='steel',col=WHITE,axis=2,sides=16):
        a,b,c=(x,y,z)[axis],(x,y,z)[(axis+1)%3],(x,y,z)[(axis+2)%3]
        poly=[(b+r*math.cos(2*math.pi*i/sides),c+r*math.sin(2*math.pi*i/sides)) for i in range(sides)]
        self.prism(poly,a-h*.5,a+h*.5,mat,col,axis)
    def ring(self,x,y,z,r,width,mat='ice',count=32):
        def p(a,k):return (x+k*math.cos(a),y+k*math.sin(a),z)
        for i in range(count):
            a=2*math.pi*i/count
            b=2*math.pi*(i+1)/count
            self.face([p(a,r),p(b,r),p(b,r-width),p(a,r-width)],mat,ref=Z)

class Library:
    def __init__(self):
        assert sys.byteorder=='little'
        self.doc={'asset':{'version':'2.0','generator':'Phoenix 88 / Hull Foundry 1.1'},
            'scene':0,'scenes':[{'nodes':[]}], 'nodes':[],'meshes':[],'materials':[],'textures':[],
            'images':[],'accessors':[],'bufferViews':[]}
        self.data=bytearray()
        self.names={}
        self.materials={}
        self.count=0
    def append(self,key,item):
        items=self.doc[key]
        items.append(item)
        return len(items)-1
    def view(self,data,**extra):
        n=self.append('bufferViews',dict(buffer=0,byteOffset=len(self.data),byteLength=len(data),**extra))
        self.data.extend(data)
        self.data.extend(b'\0'*(-len(data)%4))
        return n
    def texture(self,name,data):
        n=self.append('images',dict(name=name,bufferView=self.view(data),mimeType='image/png'))
        return {'index':self.append('textures',{'source':n})}
    def material(self,name,hexcol='ffffff',rough=.58,metal=.12,lit=0,texture=None,atlas=None):
        color=[(b/255)**2.2 for b in bytes.fromhex(hexcol)]
        pbr=dict(baseColorFactor=color+[1],roughnessFactor=rough,metallicFactor=metal)
        item=dict(name=name,pbrMetallicRoughness=pbr,doubleSided=True)
        if texture:
            def tile(t):
                key=texture+'_'+t
                return self.texture(key,(ROOT/'textures'/(key+'.png')).read_bytes())
            pbr.update(baseColorTexture=tile('color'),metallicRoughnessTexture=tile('orm'),metallicFactor=1,roughnessFactor=1)
            item['normalTexture']=tile('normal')
        if atlas:
            image=self.texture(name,atlas)
            pbr['baseColorTexture']=image
            item['emissiveTexture']=image
        if lit>0:
            item['emissiveFactor']=[min(lit,1)*x for x in color]
            if lit>1:
                k='KHR_materials_emissive_strength'
                self.doc['extensionsUsed']=[k]
                item['extensions']={k:{'emissiveStrength':lit}}
        self.materials[name]=self.append('materials',item)

    def mesh(self,name,mesh):
        assert name not in self.names and mesh.sections
        parts=[]
        for mat,group in mesh.sections.items():
            n=len(group.vertices)//52
            index=self.view(group.triangles.tobytes(),target=34963)
            triangles=self.append('accessors',dict(bufferView=index,componentType=5125,type='SCALAR',count=len(group.triangles)))
            self.count+=len(group.triangles)//3
            source=self.view(group.vertices,byteStride=52,target=34962)
            attributes={}
            for key,offset,kind in [('POSITION',0,'VEC3'),('NORMAL',12,'VEC3'),('TANGENT',24,'VEC4'),
                                    ('TEXCOORD_0',40,'VEC2'),('COLOR_0',48,'VEC4')]:
                info=dict(bufferView=source,componentType=5126,count=n,type=kind,byteOffset=offset)
                if key=='POSITION':info.update(min=group.low,max=group.high)
                if key=='COLOR_0':info.update(componentType=5121,normalized=True)
                attributes[key]=self.append('accessors',info)
            parts.append(dict(attributes=attributes,indices=triangles,material=self.materials[mat]))
        index=self.append('meshes',dict(name=name,primitives=parts))
        self.names[name]=index
        node=self.append('nodes',dict(name=name,mesh=index))
        self.doc['scenes'][0]['nodes'].append(node)

    def write(self,path):
        self.doc['buffers']=[{'byteLength':len(self.data)}]
        js=json.dumps(self.doc,separators=(',',':'),ensure_ascii=False).encode()
        js+=b' '*(-len(js)%4)
        head=struct.pack('<4sIII4s',b'glTF',2,len(js)+len(self.data)+28,len(js),b'JSON')
        with path.open('wb') as f:
            f.write(head)
            f.write(js)
            f.write(struct.pack('<I4s',len(self.data),b'BIN\0'))
            f.write(self.data)
        print(path.name,len(self.names),'models',self.count,'triangles',path.stat().st_size,'bytes',flush=True)
