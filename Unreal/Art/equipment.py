from library import Mesh, WHITE, X, Y, Z, add, sub, mul, point, unit, cross
import json
from math import sin,cos,pi

def hardware(lib,path):
    doc=json.loads(path.read_text())
    for name,pieces in doc['models'].items():
        mesh=Mesh()
        for part in pieces:
            pose=part['pose']
            base=point(pose['origin'])
            axes=[mul(point(pose[axis]),k) for axis,k in zip(['forward','left','up'],point(part['size']))]
            def world(a):
                i,j,k=point(a)
                return add(add(base,mul(axes[0],i)),add(mul(axes[1],j),mul(axes[2],k)))
            hue=part['tint'][1:]
            mat='alloy'
            if part['glow']:
                r,g,b=bytes.fromhex(hue)
                mat='heat' if r>g*1.35 else 'ion' if b>r*1.35 else 'ice'
                hue=WHITE
            for face in doc['profiles'][part['shape']]:
                poly=[world(face[k]) for k in ('a','b','c')]
                mesh.face(poly,mat,hue)
        lib.mesh(name,mesh)

def assemble(lib):
    def model(name,fn,*args):
        m=Mesh()
        fn(m,*args)
        lib.mesh(name,m)

    def hatch(m):
        p=m.plate
        p(0,0,57,6,118,114,'steel',axis=0)
        for side in (-1,1):
            p(3.2*side,0,55,1.1,111,108,'alloy','485968',3,0)
            for s in (-1,1):
                p(4*side,s*27.8,56.5,1.6,53,107,'wall','abb9c5',3,0)
                p(4.93*side,s*33,63,.8,37,67,'steel',WHITE,6,0)
                p(5.43*side,s*33,63,.56,34,64,'alloy','445463',5,0)
                p(5.8*side,s*33,64,.28,32,1,'brass')
                p(5*side,s*5.2,56,.71,2.1,102,'teal')
                for i in range(4):p(5.19*side,s*10.4,26+i*19,.86,1.7,7,'heat')
                for i in range(4):p(5*side,s*33,12+i*3,.78,27,1.6,'black')
            p(5*side,0,57,1.05,1.7,114,'black')
    model('hatch',hatch)
    for name,mat in [('ok','ion'),('denied','red'),('wait','heat')]:
        model(name,lambda m:m.plate(0,0,0,2.4,44,2.2,mat,bevel=.82,axis=0))

    def console(m,wide=False):
        p=m.plate
        w=76 if wide else 44
        p(0,0,2,27,w,4,'steel',bevel=4)
        p(-4,0,21,17,w*.75,40,'steel',bevel=3)
        p(5,0,20,2,w*.58,23,'black',bevel=3,axis=0)
        p(6.6,0,28,1,w*.52,1.1,'ion')
        for s in (-1,1):
            p(0,s*w*.42,20,13,5,39,'wall',bevel=2)
            p(8,s*w*.42,21,4,3.8,12,'teal',bevel=.9,axis=0)
        p(1,0,39,26,w,6,'steel',bevel=3)
        p(8,0,42,12,w-5,1,'black',bevel=1)
        for i in range(10):
            for j in range(3):p(5+j*3,(i-4.5)*(w-9)/10,42.87,1.9,(w-14)/10,.52,
                                'heat' if i==0 and j==2 else 'ion' if i>7 and j==1 else 'nickel')
        p(-7,0,52,5,w-1,27,'wall',bevel=4,axis=0)
        p(-4.3,0,52,2,w-4,24,'steel',bevel=3,axis=0)
        p(-3,0,52,.9,w-6,21,'glass',bevel=2,axis=0)
        p(-2.39,0,60,.37,w-11,.85,'ion')
        for i in range(5):
            n=(w-10)*(.19+((i*5)%7)*.043)
            p(-2.34,(w-11)*.5-n*.5,57.22-i*2.35,.4,n,.63,'heat' if i==2 else 'cool')
        for i in range(7):
            h=2+10*abs(sin(.53*i))
            p(-2.36,-w*.31+i*w*.039,46+h*.5,.34,w*.024,h,'cool' if i!=4 else 'ice')
    model('panel',console)
    model('desk',console,True)

    def battery(m):
        for z,r,h,mat in [(3,24,6,'steel'),(34,19,59,'teal'),(35,17,60,'glass'),(69,23,9,'steel'),
                           (72,16,6,'wall'),(75,10,3,'ice')]:m.tube(0,0,z,r,h,mat)
        for i in range(8):
            a=pi*.25*i
            m.tube(cos(a)*20,sin(a)*20,36,2,53,'ion' if i%2 else 'nickel',sides=8)
        for z in [8,17,56,65]:m.tube(0,0,z,22,3,'steel')
    model('battery',battery)
    def turbine(m):
        for i,(z,r,h) in enumerate([(65,27,128),(6,37,12),(18,34,8),(112,32,7),(124,37,14)]):
            m.tube(0,0,z,r,h,'steel' if i else 'black',sides=20)
        for i in range(10):m.tube(0,0,23+i*8.6,29,3.2,'heat' if i%3==0 else 'nickel')
        for i in range(6):
            a=i*pi/3
            m.tube(cos(a)*32,sin(a)*32,62,4,113,'wall',sides=10)
        m.ring(0,0,132,27,4,'heat')
    model('turbine',turbine)
    model('engine',turbine)

    def crate(m,w,d,h):
        p=m.plate
        p(0,0,h/2,d,w,h,'steel',bevel=w*.095)
        for s in (-1,1):
            p(s*d*.5,0,h*.5,1.1,w*.79,h*.76,'wall','b8c2c8',h*.1,0)
            p(s*(d*.5+1),0,h*.52,1.5,w*.66,h*.56,'alloy','4c5463',h*.07,0)
            p(s*(d*.5+1.9),0,h*.56,.65,w*.25,h*.13,'brass')
            p(0,s*w*.5,h*.5,d*.81,1,h*.69,'teal',bevel=3,axis=1)
            p(0,s*w*.31,h*.5,d+4,w*.08,h+1,'nickel',bevel=1,axis=1)
            p(0,s*w*.31,h*.5,d+5,w*.05,h+1.5,'black',bevel=1,axis=1)
            for k in (-1,1):
                p(k*d*.5,s*w*.31,h*.77,5,w*.11,h*.16,'brass',bevel=1,axis=0)
        p(0,0,h+.5,d*.65,w*.45,2,'wall',bevel=2)
        p(0,0,h+1.61,d*.49,w*.18,.6,'black')
    model('box',crate,30,30,27)
    model('cargo',crate,68,67,54)
    model('cart',crate,44,50,24)
    def cell(m):
        for z,r,h,mat in [(17,11,30,'teal'),(3,14,5,'steel'),(9,12,2,'ion'),(28,14,6,'nickel'),(33,8,4,'black')]:
            m.tube(0,0,z,r,h,mat,sides=12)
        for i in range(5):
            a=2*pi*i/5
            m.tube(11*cos(a),11*sin(a),17,1.3,20,'ion',sides=6)
    model('cell',cell)
    def shelf(m):
        for x in (-48,48):
            for y in (-37,37):m.plate(x,y,54,6,6,108,'steel','b2bdc7',1)
        for z in [2,40,80,106]:
            m.plate(0,0,z,106,82,3,'steel',bevel=2)
            m.plate(0,40,z,88,2,2,'brass')
            m.plate(0,-40,z,88,2,2,'brass')
        m.plate(0,0,93,30,34,18,'teal',bevel=2)
        m.plate(0,0,100,31,37,1,'ion')
    model('shelf',shelf)
    def locker(m):
        m.plate(0,0,47,30,58,94,'steel',bevel=4)
        for s in (-1,1):
            m.plate(15,s*13.4,48,3,25,85,'wall',bevel=2,axis=0)
            m.plate(17,s*6,48,2,4,17,'black',bevel=1,axis=0)
            m.plate(18,s*6,53,1.2,3,2,'ion')
            for i in range(5):m.plate(17,s*13,74+2*i,1,16,1.12,'steel')
    model('locker',locker)
    def bed(m,ward):
        p=m.plate
        for z in ([24] if ward else [16,64]):
            p(0,0,z-8,138,55,13,'steel',bevel=6)
            p(0,0,z-1,144,61,6,'wall',bevel=5)
            p(0,0,z+4,139,52,7,'fabric','bed0da',7)
            p(-50,0,z+10,29,45,9,'pale',bevel=6)
            p(21,0,z+7,85,54,4,'teal' if ward else 'fabric',bevel=4)
            for s in (-1,1):
                p(0,29*s,z-3,105,4,2,'ion')
                for end in (-1,1):p(end*68,26*s,z*.5,5,5,z,'nickel')
        if ward:
            p(-60,23,44,5,4,54,'nickel')
            p(-61,15,67,5,25,16,'glass',bevel=2,axis=0)
            p(-58,15,67,.9,11,3,'ion')
            p(-57.9,15,67,1,3,11,'ion')
    model('bed',bed,True)
    model('bunk',bed,False)
    def chair(m):
        m.tube(0,0,3,18,6,'steel')
        m.tube(0,0,13,6,18,'nickel')
        m.plate(0,0,22,34,35,10,'fabric',bevel=4)
        m.plate(-14,0,36,8,35,42,'steel',bevel=6,axis=0)
        m.plate(-9,0,40,5,32,29,'fabric',bevel=4,axis=0)
        for s in [-1,1]:m.plate(0,s*17,30,25,4,7,'teal',bevel=1)
    model('chair',chair)
    def pillar(m):
        m.tube(0,0,48,17,96,'steel',sides=8)
        for z in (4,20,80,96):m.tube(0,0,z,21,7,'nickel',sides=8)
        m.tube(0,0,91,21,1.5,'ion',sides=8)
        m.tube(0,0,101,15,6,'glass',sides=8)
    model('pillar',pillar)
    def target(m):
        m.plate(0,0,3,22,46,6,'steel',bevel=2)
        m.plate(0,0,31,8,11,54,'frame')
        for i,mat in enumerate(('steel','wall','heat','black','red')):
            m.tube(2*i,0,59,23-4.4*i,4,mat,axis=0,sides=24)
    model('target',target)
    def beacon(m):
        m.tube(0,0,4,15,8,'steel')
        m.tube(0,0,39,6,64,'nickel')
        m.tube(0,0,69,11,15,'heat')
        m.tube(0,0,78,12,5,'black')
    model('relay',beacon)
    def pad(m):
        m.tube(0,0,.4,42,.8,'steel',sides=24)
        m.ring(0,0,1.1,40,3,'ion')
        m.ring(0,0,1.13,27,1,'heat')
    model('pad',pad)
    def medical(m):
        m.plate(0,0,1,79,44,3,'fabric',bevel=4)
        m.plate(0,0,5,69,32,7,'wall',bevel=8)
        m.plate(0,0,9,21,6,1,'red')
        m.plate(0,0,9.1,6,21,1,'red')
    model('casualty',medical)
    model('warning',lambda m:m.ring(0,0,1,37,4,'red'))
    model('ring',lambda m:m.ring(0,0,0,20,2,'ion'))
    model('spark',lambda m:m.tube(0,0,0,4,6,'heat',sides=6))
    model('lamp',lambda m:m.tube(0,0,0,1.75,2,'ion',sides=8))
    def bolt(m,mat):
        m.tube(-17,0,0,1,40,mat,axis=0,sides=8)
        m.tube(-4,0,0,1.2,9,'ice',axis=0,sides=8)
    model('boltRed',bolt,'red')
    model('boltBlue',bolt,'ion')

    # Sockets are in the same rest pose as Guard88, expressed in deck units.
    def harness(m,heavy):
        p=m.plate
        if heavy:
            for i in [-1,0,1]:
                p(6.6,i*4.4,48,2.4,4.2,5.5,'steel',bevel=.77,axis=0)
                p(7.86,i*4.4,49,.24,3.8,1.3,'brass')
            p(-7,0,54,3,18,14,'steel',bevel=2,axis=0)
        else:
            p(5.4,-7.2,52,2.5,3.2,11,'fabric',bevel=.48)
            for i in range(4):m.tube(6.75,-7.2,49+i*2.35,.8,4,'brass',axis=1,sides=8)
    for i in (1,2):model('model'+str(i),harness,i==2)

    def back(m,radio):
        p=m.plate
        p(-7.3,0,52,5.6,14,18,'steel',bevel=2,axis=0)
        p(-10,0,52,1,13,16,'wall',bevel=2,axis=0)
        if radio:
            p(-9,6.1,65,.57,.57,19,'black')
            p(-9,6.1,74,.68,.68,1.1,'red')
            p(-10.7,0,55,1,11,7,'black',bevel=1,axis=0)
            for i in range(4):p(-11.25,-3+i*2,55,.35,.68,4.3,'ion' if i==3 else 'nickel')
            p(-10.8,0,48,1,8,2,'teal')
        else:
            for s in (-1,1):
                m.tube(-10,5.6*s,51,3.1,18,'teal',sides=14)
                for z in [42,59]:m.tube(-10,5.6*s,z,3.36,2.3,'steel')
                m.tube(-10,5.6*s,40.5,2,1.3,'ion')
    for i in [1,2]:
        model('pack'+str(i),back,i==1)
        m=Mesh()
        if i==1:
            m.plate(2.4,-5.3,69,6.1,1.75,2.5,'steel',bevel=.62,axis=1)
            m.tube(5.44,-5.34,69,.85,.53,'ion',axis=0)
        else:
            for s in (-1,1):
                m.tube(4.5,3*s,65.6,1.53,3.6,'black',axis=0)
                m.tube(6.4,3*s,65.6,1.23,.38,'nickel',axis=0)
                m.tube(6.65,3*s,65.6,.74,.38,'teal',axis=0)
        lib.mesh('helmet'+str(i),m)
        s=1 if i==1 else -1
        m=Mesh()
        m.plate(0,s*10.4,60,11.4,8.4,3.6,'steel',bevel=1.6)
        m.plate(0,s*14,57,10.6,2.9,7,'teal',bevel=1.8,axis=1)
        m.plate(0,s*15.51,55,8,.35,.9,'brass')
        lib.mesh('pauldron'+str(i),m)
        m=Mesh()
        for side in (-1,1):
            m.plate(0,side*7.5,42,6.3,3,6.4,'fabric',bevel=.43)
            m.plate(0,side*9.1,43,5.5,.4,1.4,'nickel' if i==1 else 'brass')
        lib.mesh('rig'+str(i),m)

    for i in range(2,8):
        m=Mesh()
        m.plate(6.53,4.1,56.9,1,5,2.3,'black',bevel=.25,axis=0)
        for j in range(i-1):
            m.plate(7.1,2.55+j%3*1.52,56.45+j//3,.3,1.12,.73,'ice' if i<4 else 'heat')
        lib.mesh('rank'+str(i),m)
    for i,hue in enumerate(['4affeb','ffc967','86beff','ce89ef'],1):
        m=Mesh()
        m.plate(2.3,5.29,68.6,1.5,.68,.9,'alloy',hue,.16,1)
        lib.mesh('optic'+str(i),m)
    for i in range(3,6):
        m=Mesh()
        m.tube(7,-3.96,55,1.56,1.2,'nickel',axis=0,sides=6)
        m.tube(7.7,-3.96,55,1.16,.35,['ion','heat','cool'][i-3],axis=0,sides=6)
        lib.mesh('badge'+str(i),m)
    for i in range(1,7):
        m=Mesh()
        if i==2:
            m.plate(-5.3,-7.9,43,5.5,5,7.5,'wall',bevel=.76)
            for w,h in [(4,1.3),(1.3,4)]:m.plate(-5.3,-10.51,43,w,.34,h,'red')
        elif i==3:
            m.plate(0,5.63,70,2,2,5,'frame')
            m.plate(1.63,5.63,72,5.5,2.7,1.8,'steel')
            m.plate(4.5,5.63,72,.25,1.8,1,'heat')
        elif i==6:
            m.plate(2,12.36,44,5,3.7,7,'frame',bevel=.62)
            m.plate(2,14.2,44,4,.63,5,'cool')
        else:
            for j in range(3):
                y=4.57*(j-1)
                m.plate(-6.2,y,41.43,4.7,4.23,6.4,'fabric',bevel=.68)
                m.plate(-8.57,y,42.4,.75,3.6,1.5,['steel','brass','wall','heat','nickel','teal'][i-1])
        lib.mesh('job'+str(i),m)
    for i in range(1,5):
        m=Mesh()
        if i==1 or i>=3:
            m.plate(-2,10,61.1,9,10,2.2,'brass' if i==4 else 'teal',bevel=1.4)
            m.plate(-1,15,58.4,9,1.4,6,'fabric',bevel=1.35,axis=1)
        if i>=2:
            length=19 if i==2 else 29
            z=40 if i==2 else 58
            for side in (-1,1):
                m.plate(-8,side*5,z-length*.5,1.5,9.7,length,'fabric','225d69' if i==4 else '567998',1.8,0)
                m.plate(-8.82,side*5,z-length+2,.5,9.4,.98,'brass')
        lib.mesh('dress'+str(i),m)
    for i,hue in enumerate(['f55661','58b0ff','40e9bc','b28aff','f0cd68'],1):
        m=Mesh()
        m.tube(7.1,4,53.35,1.47,1.1,'brass',axis=0,sides=6+i)
        m.tube(7.76,4,53.35,.91,.26,'alloy',hue,axis=0,sides=6+i)
        lib.mesh('medal'+str(i),m)
        m=Mesh()
        m.plate(1,-13.7,54,5.5,1.44,4.7,'alloy',hue,.5,1)
        m.plate(1,-14.53,54,2.5,.49,.73,'nickel')
        lib.mesh('division'+str(i),m)
    for i,hue in enumerate(['ffa34c','29ebd2','78beff','ff556d','b992ff']):
        for shape in range(3):
            m=Mesh()
            for j in range(shape+1):
                m.plate(1,13.85,52+j*1.5,5,1.42,.97,'alloy',hue,.14,1)
            lib.mesh('stripe%d_%d'%(i,shape),m)
    for i,hue in enumerate(['ffc86e','75edff','bc82ff'],1):
        m=Mesh()
        for side in [-1,1]:
            m.plate(-.34,side*3.1,73.43,6,.87,1.56,'alloy',hue,.36,1)
        lib.mesh('finish'+str(i),m)
    model('trim1',lambda m:m.plate(5.23,6.3,51,2,1.97,16,'teal',bevel=.4))
    model('trim2',lambda m:m.plate(-.67,0,74.2,7.3,1.29,1.41,'brass',bevel=.56))

    # Flag bridge. The globe, three power indicators and table are independent
    # meshes so the live status can change without loading a new room.
    def tactical(m):
        p=m.plate
        p(0,0,1.4,74,122,3,'frame',bevel=10)
        p(0,0,4,66,113,3,'wall',bevel=10)
        for side in (-1,1):
            p(0,34*side,22,47,25,36,'steel',bevel=6)
            p(24,34*side,23,3,17,27,'teal',bevel=4,axis=0)
            for x in (-19,19):
                p(x,34*side,20,3.8,28,21,'nickel',bevel=1)
        m.tube(0,0,22,14,34,'glass')
        for z in range(10,34,4):m.tube(0,0,z,15.2,.83,'cool')
        p(0,0,39,74,120,7,'frame',bevel=11)
        p(0,0,42,73,118,4,'wall',bevel=10)
        p(0,0,44.5,68,113,2,'black',bevel=9)
        for z,r,h,mat in [(46,29,1.4,'nickel'),(46.8,27,1,'glass')]:m.tube(0,0,z,r,h,mat,sides=48)
        for i in [3,9,16,24.5]:m.ring(0,0,47.38,i,.44,'cool',48)
        for side in (-1,1):
            p(0,side*43,45.68,49,22,1,'glass',bevel=4)
            for j in range(9):
                p(-16+j*4,side*43,46.24,2.4,11,.4,'cool' if j==3 else 'nickel')
                p(-16+j*4,side*51,46.24,2.4,1.3,.5,'heat' if j%3==0 else 'ice')
            p(36,side*39,42,1.9,27,1.9,'ion')
        for i in (-16,0,16):m.tube(32,i,45.5,3.8,2.8,'frame',sides=12)
    model('tactical',tactical)
    def planet(m):
        def sphere(lon,lat,r=20):
            return (r*cos(lat)*cos(lon),r*cos(lat)*sin(lon),r*sin(lat))
        def cell(a,b,c,d,mat):
            poly=[sphere(a,c),sphere(b,c),sphere(b,d),sphere(a,d)]
            m.face(poly,mat,ref=sphere(.5*(a+b),.5*(c+d)))
        for j in range(-7,8):
            lat=j*pi/16
            for i in range(48):
                lon=i*pi/24
                cell(lon,lon+pi/24,lat,lat+.009,'ion' if j%3==0 else 'cool')
                if i%4==0:cell(lon,lon+.015,lat+.01,lat+pi/16,'cool')
                value=sin(7*lon+2*cos(lat*5))+cos(3*lat+sin(4*lon))+sin(5*lat-3*lon)
                if value>1.17:
                    cell(lon+.02,lon+.113,lat+.03,lat+.165,'cool')
        for i in range(96):
            a=i*pi/48
            b=(i+1)*pi/48
            ring=lambda k,r:(r*cos(k),r*sin(k),8*sin(k+.37))
            poly=[ring(a,30),ring(b,30),ring(b,29.3),ring(a,29.3)]
            m.face(poly,'ion',ref=Z)
            m.face(poly,'ion',ref=(0,0,-1))
        m.tube(30,0,2.8,1.48,2.5,'heat',sides=10)
        m.tube(0,-29,-7,1.17,2.1,'ice')
    model('planet',planet)
    model('fault',lambda m:m.tube(0,0,0,1.75,2,'red',sides=8))
