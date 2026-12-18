"""Architectural kit for the six accessible levels. All dimensions follow Host/Hull.cs."""
from io import BytesIO
from pathlib import Path
from math import sin,cos,pi
from PIL import Image,ImageDraw,ImageFont
from library import Mesh,X,Y,Z,WHITE

def signage(ship,fonts):
    atlas=Image.new('RGB',(2048,4096),'#0c1820')
    draw=ImageDraw.Draw(atlas)
    def face(size):return ImageFont.truetype(str(fonts/'Lato-Heavy.ttf'),size)
    accent=['#ffbf6b','#86f4df','#91b8ff','#84f1c0','#efab88','#afd2ff']
    for door in ship['gates']:
        i=door['id']
        a=ship['cells'][door['a']]
        b=ship['cells'][door['b']]
        x,y=i%4*512,i//4*128
        fg=accent[a['level']]
        draw.rectangle((x+5,y+5,x+506,y+122),fill='#0e1b24',outline='#586975',width=2)
        draw.rectangle((x+10,y+11,x+20,y+116),fill=fg)
        draw.text((x+34,y+19),'ПАЛУБА  %02d    /    88-Й  КОРПУС'%(a['level']+1),font=face(18),fill=fg)
        draw.text((x+433,y+19),'%03d'%(i+1),font=face(19),fill='#b9ccdc')
        txt=(door['title'] if b['kind'] not in ['walk','bridge'] else 'Галерея   /   '+('мостик' if a['level']==5 else 'транзит')).upper()
        size=45
        while draw.textlength(txt,font=face(size))>450:size-=1
        draw.text((x+32,y+77),txt,anchor='lm',font=face(size),fill='#f4f8fa')
    raw=BytesIO()
    atlas.save(raw,format='PNG')
    return raw.getvalue()

def plaque(m,i):
    a,b=(i%4*512+1)/2048,(i//4*128+1)/4096
    m.face([(11,-53,145),(11,-53,119),(11,53,119),(11,53,145)],'sign',
           uv=[(a,b),(a,b+126/4096),(a+510/2048,b+126/4096),(a+510/2048,b)],ref=X)

def wall(m,lo,hi,h,opening,window=False):
    # All panels face +X. An offset portal may sit anywhere along the wall.
    def inset(a,b):
        span=b-a
        if span<.01:return
        m.plate(1,(a+b)/2,h/2,2,span,h,'steel')
        steps=max(1,round(span/107))
        w=span/steps
        for i in range(steps):
            y=a+w*(i+.5)
            if w<30:continue
            if window:
                m.plate(3,y,h*.57,3,w-4,h*.58,'black',bevel=10,axis=0)
                # One continuous horizon across the three bridge walls.
                u,v=i/steps,(i+1)/steps
                if window in (2,3,4):
                    u,v=(window-2+u)/3,(window-2+v)/3
                m.face([(6,y-w*.45,h*.815),(6,y-w*.45,h*.32),(6,y+w*.45,h*.32),(6,y+w*.45,h*.815)],
                       'nebula',ref=X,uv=[(u,0),(u,1),(v,1),(v,0)])
                for edge in (-1,1):
                    m.plate(7,y+w*.478*edge,h*.56,5,w*.048,h*.522,'nickel',bevel=1.1)
                    m.plate(9.7,y+w*.478*edge,h*.59,.8,1.58,h*.17,'cool')
                m.plate(5,y,16,6,w-5,28,'wall',bevel=5,axis=0)
                m.plate(6,y,h*.89,3,w-5,h*.16,'wall',bevel=6,axis=0)
                m.plate(7,y,h*.28,4,w-2,2,'cool')
                continue
            m.plate(3,y,25,4,w-2,39,'wall','aeafb6',4,0)
            m.plate(3,y,87,4,w-2,80,'wall','e7eef0',6,0)
            m.plate(3,y,128+(h-128)/2,4,w-2,h-131,'steel',bevel=5,axis=0)
            m.plate(5.2,y,53,.8,w-3,8,'teal')
            m.plate(5.35,y,57.8,.65,w-4,1.1,'brass')
            if i%2==0:
                m.plate(5.51,y,102,1.1,w*.69,25,'steel',bevel=3,axis=0)
                for r in range(4):m.plate(6.23,y,95+r*4.75,.48,w*.52,2,'black')
            else:
                m.plate(5.6,y,83,1.2,w*.68,44,'steel',bevel=3,axis=0)
                m.plate(6.54,y,83,1.1,w*.6,40,'teal',bevel=4,axis=0)
                m.plate(7.2,y,80,.5,w*.5,1.3,'ion')
            m.plate(6,a+w*i+1.9,h/2,8,4,h,'steel')
            m.plate(10.3,a+w*i+1.9,83,.86,1.6,46,'cool')
        m.plate(5,(a+b)/2,6,9,span,9,'black')
        m.plate(8,(a+b)/2,12,3,span,1.4,'ion')
        m.plate(6,(a+b)/2,h-8,9,span,16,'frame')
    if not opening:
        inset(lo,hi)
        return
    half=opening*.5
    inset(lo,-half)
    inset(half,hi)
    m.plate(2,0,(h+113)/2,4,opening,h-113,'steel')
    m.plate(6,0,131,8,opening+22,32,'black',bevel=4,axis=0)
    m.plate(7,0,147,10,opening+36,6,'steel',bevel=2,axis=0)
    for side in (-1,1):
        m.plate(6,side*(half+4),60,10,11,120,'frame',bevel=3,axis=0)
        m.plate(11,side*(half+4),64,3,4,85,'cool',bevel=1,axis=0)
        m.plate(8,side*(half+17),54,11,14,24,'black',bevel=2,axis=0)
        m.plate(14,side*(half+17),55,2,9,7,'ion',bevel=1,axis=0)
        m.plate(14,side*(half+17),48,2,8,2,'brass')
        m.prism([(side*(half-19),114),(side*(half+3),92),(side*(half+3),119),(side*(half-19),119)],.1,10,'steel',axis=0)
    m.plate(5,0,.38,16,opening,.76,'steel')
    for j in range(-int(half/11)+1,int(half/11)):
        y=j*11
        m.prism([(0,y),(0,y+4.8),(10,y+10),(10,y+5.2)],.77,.93,'brass')

def slab(m,w,d,h,lane):
    # Recessed floor seams, flush toe strips, service grills and ceiling light wells.
    m.plate(0,0,-5,w,d,10,'deck')
    m.plate(0,0,h+4,w,d,8,'steel')
    nx,ny=max(1,round(w/120)),max(1,round(d/120))
    for i in range(nx+1):
        x=-w/2+i*w/nx
        m.plate(x,0,.06,1.35,d,.1,'black')
        m.plate(x,0,h-4,5,d,9,'frame')
    for j in range(ny+1):
        y=-d/2+j*d/ny
        m.plate(0,y,.07,w,1.16,.11,'black')
    for sign in (-1,1):
        m.plate(0,sign*(d/2-18),.16,w,4,.2,'brass' if lane else 'steel')
        m.plate(0,sign*(d/2-23),.19,w,1.07,.2,'wall')
        if lane:
            m.plate(0,sign*72,.17,w,14,.22,'steel')
            m.plate(0,sign*67,.35,w,1.3,.14,'cool')
            for n in range(-2,3):
                x=n*77
                m.plate(x,sign*76,.34,40,1.7,.12,'wall')
        for k,r in enumerate([3.1,2.1]):
            m.tube(0,sign*(d/2-17-k*7),h-19,r,w,'nickel' if k else 'steel',axis=0,sides=8)
    for x in range(int(-w//2)+96,int(w//2),200):
        for y in range(int(-d//2)+95,int(d//2),224):
            if y+38>d/2:continue
            m.plate(x,y,h-6,106,38,10,'black',bevel=9)
            m.plate(x,y,h-11,91,27,3,'nickel',bevel=5)
            for s in (-1,1):m.plate(x,y+s*5.7,h-13,84,8,1.2,'ice',bevel=3)

def port(m):
    m.ring(0,0,.6,100,6,'teal')
    m.ring(0,0,.66,89,1.6,'ion')
    for s in (-1,1):
        m.plate(0,s*110,.4,175,3,.6,'brass')
        m.plate(0,s*177,87,260,8,4,'cool')
        for x in [-144,144]:
            m.plate(x,s*143,59,12,18,118,'steel',bevel=4)
            m.plate(x,s*143,83,14,19,3,'heat')
    m.plate(0,0,.89,82,8,.35,'wall')
    m.plate(0,0,.92,8,82,.35,'wall')

def core(m):
    for radius,z,depth,material in [
        (58,8,16,'steel'),(45,28,30,'frame'),(43,75,92,'glass'),(49,121,13,'nickel'),
        (34,139,25,'frame'),(18,156,23,'ion'),(55,83,4,'ion'),(55,52,4,'ion')]:
        m.tube(0,0,z,radius,depth,material,sides=24)
    for i in range(12):
        a=i*pi/6
        m.tube(47*cos(a),47*sin(a),70,4,96,'ion' if i%2 else 'frame',sides=8)
    m.ring(0,0,1.1,80,2,'heat')

def barrier(m):
    m.plate(0,0,50,100,100,100,'steel',bevel=8)
    for s in (-1,1):
        m.plate(0,s*49,47,82,4,68,'wall',bevel=8,axis=1)
        m.plate(s*49,0,48,4,84,68,'teal',bevel=8,axis=0)
        m.plate(s*51,0,76,2,64,3,'cool')
        for k in (-1,1):m.plate(k*39,s*50,51,7,5,84,'nickel')
    m.plate(0,0,97,102,102,5,'brass',bevel=9)

def stockade(m):
    for k in (-1,1):
        m.plate(0,k*320,1,580,4,.8,'brass')
        m.plate(k*295,0,.6,4,631,.9,'wall')
        for i in range(5):m.plate((i-2)*93,k*244,1.1,51,2,1,'ice')
    m.ring(0,0,1,145,4,'cool',48)
    m.ring(0,0,1,132,2,'wall',48)
    for x in (-57,57):m.plate(x,0,1,21,170,1,'wall')
    m.plate(0,0,1,100,23,1,'wall')

def bind(lib,ship):
    placements=[]
    lights=[]
    owner=-1
    def place(model,deck,x,y,z=0,yaw=0,sx=1,sy=1,sz=1):
        assert model in lib.names,model
        placements.append(dict(section=owner,model=model,level=deck,x=x,y=y,z=z,yaw=yaw,sx=sx,sy=sy,sz=sz))
    def lamp(deck,x,y,z,color,energy,reach):
        lights.append(dict(section=owner,level=deck,x=x,y=y,z=z,color=color,energy=energy,radius=reach))
    def define(name,fn,*args):
        if name not in lib.names:
            mesh=Mesh()
            fn(mesh,*args)
            lib.mesh(name,mesh)
        return name
    # Gate data always uses the same indices as the host's moving doors.
    for h in ship['gates']:
        a=ship['cells'][h['a']]
        d=a['level']
        rotation=0 if h['acrossX'] else 90
        # Each plaque belongs to the side its printed face points towards.
        front=a['x']>h['x'] if h['acrossX'] else a['y']>h['y']
        owner=h['a'] if front else h['b']
        place(define('sign'+str(h['id']),plaque,h['id']),d,h['x'],h['y'],yaw=rotation)
        owner=h['b'] if front else h['a']
        place('sign'+str(h['id']),d,h['x'],h['y'],yaw=rotation+180)
    for c in ship['cells']:
        owner=c['id']
        x,y,level=c['x'],c['y'],c['level']
        kind=c['kind']
        w,d=c['width'],c['depth']
        ceiling={'dock':278,'arena':350,'bridge':215,'flagship':216}.get(kind,166)
        exits=[t for t in ship['gates'] if c['id'] in (t['a'],t['b'])]
        lane=kind in ['bridge','walk']
        name='slab%d_%d_%d'%(w,d,ceiling)
        place(define(name,slab,w,d,ceiling,lane),level,x,y)
        for side in (-1,1):
            for xx in (True,False):
                a=x+side*w//2 if xx else x
                b=y if xx else y+side*d//2
                g=next((t for t in exits if t['acrossX']==xx and (t['x']==a if xx else t['y']==b)),None)
                rot=(180 if side==1 else 0) if xx else (-90 if side==1 else 90)
                width=g['width'] if g else 0
                half=d//2 if xx else w//2
                shift=0
                if g:
                    shift=-side*(g['y']-b) if xx else side*(g['x']-a)
                    a,b=g['x'],g['y']
                sky=not g and (kind in ('bridge','observer') or level==5 or (kind=='quarters' and not xx))
                if sky and kind=='flagship':sky=(2 if side<0 else 4) if xx else 3
                key='wall_%d_%d_%d_%d_%d'%(half,shift,ceiling,width,sky)
                key=key.replace('-','n')
                place(define(key,wall,-half-shift,half-shift,ceiling,width,sky),level,a,b,yaw=rot)
        if kind in ('lift','pod'):
            place(define('platform',port),level,x,y)
        if kind=='dock':
            place(define('landing',stockade),level,-4770,0)
            place('shuttle',level,-4730,-330,88,16,2.85,2.85,2.85)
            for i in range(7):
                for j in range(4):lamp(level,-1670-555*i,-855+j*567,218,'bedbf2',2.8,605)
            for s in [-1,1]:lamp(level,-4740,390*s,130,'49bdfb',1.45,454)
        elif kind=='arena':
            place(define('core',core),level,2145,ship['reactor']['x']-5550)
            for v in ship['stations']:place('pad',level,2145-v['y'],v['x']-5550,1)
            for v in ship['cover']:
                place(define('barrier',barrier),level,2145-v['at']['y'],v['at']['x']-5550,
                    sx=v['d']/100,sy=v['w']/100,sz=v['h']/100)
            for a in range(3):
                for b in range(5):lamp(level,1655+a*488,-184+450*b,233,'d6e5ff',3.65,550)
            lamp(level,2145,-200,156,'24efff',3,355)
        else:
            if kind=='flagship':
                lamp(level,x,y+115,85,'40d9ff',1.8,194)
                for side in (-1,1):
                    lamp(level,x+side*148,y-67,127,'3686e3',1.65,228)
            lamp(level,x,y,ceiling-37,'e5f2ff' if lane else 'd8e6ed',2.1 if lane else 2.45,337)
            if not lane:
                lamp(level,x+105,y,83,'ffac60' if c['room'] in (4,5) else '32cfd8',.72,218)
            if lane and x%800==0:
                lamp(level,x-120,y,68,'56b5ce',.85,246)
    for prop in ship['fixtures']:
        owner=prop['cell']
        c=ship['cells'][owner]
        place(prop['model'],c['level'],prop['x'],prop['y'],.65,prop['yaw'])
    # A fully enclosed moving cabin replaces the stationary deck while in transit.
    owner=-1
    place('slab400_400_166',-1,0,0)
    for x,y,a in ((-200,0,0),(200,0,180),(0,-200,90),(0,200,-90)):
        place('wall_200_0_166_0_0',-1,x,y,0,a)
    place('platform',-1,0,0)
    lamp(-1,0,0,125,'bddcfc',2.5,340)
    return placements,lights
