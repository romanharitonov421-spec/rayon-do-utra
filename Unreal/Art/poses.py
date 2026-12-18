"""Add weapon and crouch cycles to our GLB without re-exporting skin, weights, or PBR.
Run with Blender 3.6 in background and -- source.glb destination.glb. No .blend is modified.
"""
import json
from pathlib import Path
from math import sin, pi
from mathutils import Vector, Quaternion
import struct
import sys

def quat(xyzw):
    x,y,z,w=xyzw
    return Quaternion((w,x,y,z)).normalized()

def save_quat(q):
    return (q.x,q.y,q.z,q.w)

def bend(a,b,c,origin,target,pole):
    first=b-a
    second=c-b
    reach=target-origin
    axis=reach.normalized()
    d=max(abs(first.length-second.length)+.002,min(reach.length,first.length+second.length-.002))
    h=(d*d+first.length_squared-second.length_squared)/(2*d)
    pole=(pole-axis*axis.dot(pole)).normalized()
    elbow=origin+axis*h+pole*max(0.,first.length_squared-h*h)**.5
    return first.rotation_difference(elbow-origin),second.rotation_difference(origin+axis*d-elbow)

def clips(source,dest):
    file=Path(source).read_bytes()
    magic,version,length,jlen,jtype=struct.unpack_from('<5I',file)
    assert magic==0x46546c67 and version==2 and length==len(file) and jtype==0x4e4f534a
    data=json.loads(file[20:20+jlen])
    binary=bytearray(file[28+jlen:])
    nodes=data['nodes']
    meta=data['asset'].setdefault('extras',{})
    original=meta.setdefault('phoenixSource',[len(data['animations']),len(data['accessors']),len(data['bufferViews']),len(binary)])
    for group,n in zip(['animations','accessors','bufferViews'],original):
        del data[group][n:]
    del binary[original[3]:]
    assert len(data['animations'])==3
    ids={node['name']:i for i,node in enumerate(nodes)}
    parents={child:k for k,node in enumerate(nodes) for child in node.get('children',[])}
    root=ids['Hips']
    def fetch(index):
        accessor=data['accessors'][index]
        view=data['bufferViews'][accessor['bufferView']]
        n={'SCALAR':1,'VEC3':3,'VEC4':4}[accessor['type']]
        assert accessor['componentType']==5126
        off=view.get('byteOffset',0)+accessor.get('byteOffset',0)
        return [struct.unpack_from('<%df'%n,binary,off+i*view.get('byteStride',4*n)) for i in range(accessor['count'])]
    def emit(rows):
        offset=len(binary)
        n=len(rows[0])
        for row in rows:binary.extend(struct.pack('<%df'%n,*row))
        view=len(data['bufferViews'])
        data['bufferViews'].append(dict(buffer=0,byteOffset=offset,byteLength=len(binary)-offset))
        i=len(data['accessors'])
        data['accessors'].append(dict(bufferView=view,componentType=5126,count=len(rows),type='VEC%d'%n))
        return i
    def pose(pose_rot,pose_trans):
        positions={}
        rotations={}
        def solve(i):
            parent=parents.get(i,-1)
            q=pose_rot.get(i,quat(nodes[i].get('rotation',(0,0,0,1))))
            p=pose_trans if i==root and pose_trans is not None else Vector(nodes[i].get('translation',(0,0,0)))
            if i==root:positions[i],rotations[i]=p,q
            else:
                positions[i]=positions[parent]+rotations[parent]@p
                rotations[i]=rotations[parent]@q
            for child in nodes[i].get('children',[]):solve(child)
        solve(root)
        return positions,rotations
    rest,baseline=pose({},None)
    def animate(weapon,walking,kneel):
        base=next(a for a in data['animations'] if a['name']==('Walk' if walking else 'Stand'))
        keys={}
        for channel in base['channels']:
            target=channel['target']
            sampler=base['samplers'][channel['sampler']]
            keys[target['node'],target['path']]=fetch(sampler['output'])
        index_time=base['samplers'][0]['input']
        frames=fetch(index_time)
        tracks={i:[] for i in baseline}
        roots=[]
        for frame in range(len(frames)):
            t=frame/(len(frames)-1)*2*pi
            rotation={i:quat(keys[i,'rotation'][frame]) for i in baseline}
            hip=Vector(keys[root,'translation'][frame])
            drop=.675 if kneel else 0
            if kneel:
                hip.y=.302+(.021*sin(t*2) if walking else .006*sin(t))
                hip.z=-.064
                rotation[root]=Quaternion(Vector((1,0,0)),.076)
                rotation[ids['Spine']]=Quaternion(Vector((1,0,0)),.061)
            rotation[ids['Head']]=Quaternion(Vector((1,0,0)),(-.13 if kneel else .017)+.01*sin(t))
            position,absolute=pose(rotation,hip)
            roots.append(tuple(hip))
            def set_world(i,delta):
                absolute[i]=delta@baseline[i]
                rotation[i]=(absolute[parents[i]].inverted()@absolute[i]).normalized()
            for s in (-1,1):
                side='.L' if s>0 else '.R'
                if kneel:
                    a,b,c=(ids[name+side] for name in ('Thigh','Shin','Foot'))
                    ankle=Vector((.197*s,.098+(.065*max(0,s*sin(t)) if walking else 0),
                                  s*(.173*sin(t) if walking else .167)-.07))
                    q1,q2=bend(rest[a],rest[b],rest[c],position[a],ankle,Vector((s*.36,0,1)))
                    set_world(a,q1)
                    set_world(b,q2)
                    set_world(c,Quaternion(Vector((0,1,0)),s*.12))
                a,b,c=(ids[name+side] for name in ('UpperArm','Forearm','Hand'))
                if s<0:
                    wrist=Vector((-.109,1.235-drop,.182))
                    if weapon=='Blade':wrist=Vector((-.203,1.31-drop,.28))
                else:
                    wrist=Vector((-.036,1.275-drop,.406))
                    if weapon=='Pistol':wrist=Vector((-.019,1.223-drop,.203))
                    if weapon=='Blade':wrist=Vector((.292,1.037-drop,.167))
                pole=Vector((s*.65,-1,-.28))
                q1,q2=bend(rest[a],rest[b],rest[c],position[a],wrist,pole)
                set_world(a,q1)
                set_world(b,q2)
                tilt=-.42 if weapon=='Blade' and s>0 else -.932
                set_world(c,Quaternion(Vector((0,1,0)),s*-.11)@Quaternion(Vector((1,0,0)),tilt))
            for i,channel in tracks.items():
                q=rotation[i]
                if channel and quat(channel[-1]).dot(q)<0:q.negate()
                channel.append(save_quat(q))
        sequence=dict(name=('Kneel' if kneel else '')+weapon+('Walk' if walking else ''),channels=[],samplers=[])
        def bind(i,kind,values):
            idx=len(sequence['samplers'])
            sequence['channels'].append(dict(sampler=idx,target=dict(node=i,path=kind)))
            sequence['samplers'].append(dict(input=index_time,output=emit(values),interpolation='LINEAR'))
        bind(root,'translation',roots)
        for i,track in tracks.items():bind(i,'rotation',track)
        data['animations'].append(sequence)
    for lowered in (False,True):
        for model in ('Rifle','Pistol','Blade'):
            for walk in (False,True):animate(model,walk,lowered)
    data['buffers'][0]['byteLength']=len(binary)
    doc=json.dumps(data,ensure_ascii=False,separators=(',',':')).encode('utf-8')
    doc+=b' '*(-len(doc)%4)
    header=struct.pack('<5I',magic,2,len(binary)+len(doc)+28,len(doc),jtype)
    Path(dest).write_bytes(header+doc+struct.pack('<II',len(binary),0x004e4942)+binary)
    print('Guard88 ·',len(data['animations']),'animations ·',len(binary),'binary bytes')

if __name__=='__main__':clips(*sys.argv[sys.argv.index('--')+1:])
