"""Bake the same ship.json and model catalogue that the authority uses."""
import argparse
import json
import random
from pathlib import Path
from math import sin,exp,sqrt
from io import BytesIO
from PIL import Image,ImageDraw
from library import Library,CONTENT,ROOT,Mesh
import interior,equipment

def sky():
    im=Image.new('RGB',(2048,512))
    rng=random.Random(88)
    px=im.load()
    for xi in range(2048):
        x=xi*.5
        horizon=155+(x-440)**2*.00038-.067*(x-300)
        for yi in range(512):
            y=yi*.5
            t=y-horizon
            edge=exp(-abs(t)*.12)
            if t<0:
                v=exp(t*.026)
                color=(6+22*v+60*edge,13+48*v+159*edge,24+82*v+220*edge)
            else:
                cloud=sin(x*.066+sin(y*.17))*sin(y*.27+sin(x*.09))*.16+rng.random()*.15
                v=exp(-t*.025)*(.7+cloud)
                color=(5+62*v+125*edge,17+98*v+156*edge,34+149*v+208*edge)
            px[xi,yi]=tuple(min(255,int(c)) for c in color)
    draw=ImageDraw.Draw(im)
    for i in range(1900):
        x=rng.randint(0,1023);y=rng.randint(0,252)
        if y>140+(x-440)**2*.00038-.067*(x-300):continue
        n=rng.randint(54,225)
        draw.point((2*x,2*y),(n,n,min(n+30,255)))
        if i%50==0:draw.line((2*x-1,2*y,2*x+1,2*y),fill=(n,n,229))
    # A lit moon with a narrow atmospheric rim, above the planet's limb.
    for yi in range(33,171):
        for xi in range(1079,1131):
            x,y=(xi-1105)/25,(yi-102)/68
            q=x*x+y*y
            if q>=1:continue
            z=sqrt(1-q)
            light=max(0.,-.48*x-.71*y-.22*z)
            crater=1+.07*sin(33*x+sin(28*y))+.04*sin(20*y+7*x)+rng.uniform(-.041,.041)
            rim=(1-z)**5
            px[xi,yi]=tuple(min(255,int(c)) for c in
                (8+156*light*crater+29*rim,13+172*light*crater+49*rim,21+201*light*crater+76*rim))
    b=BytesIO();im.save(b,format='PNG');return b.getvalue()

def material_bank(lib,ship,fonts):
    lib.material('steel',texture='frame')
    lib.material('deck',texture='deck')
    lib.material('wall',texture='bulkhead')
    lib.material('fabric',texture='knit')
    lib.material('teal',texture='marine')
    for key,value,r,m in [
        ('black','111b25',.51,.3),('frame','364655',.32,.68),('brass','eda64b',.42,.37),
        ('alloy','ffffff',.4,.51),('glass','0b2637',.18,.54),('nickel','8098a9',.32,.64),('pale','dfede6',.54,.12)]:
        lib.material(key,value,r,m)
    for key,value,strength in [('ion','62f8ee',3.3),('red','ff3731',4),('ice','caeaff',4.2),
                               ('heat','ffa345',2.4),('cool','6bc7e6',1.45)]:
        lib.material(key,value,.17,.13,strength)
    lib.material('nebula',rough=.38,metal=.08,lit=1.2,atlas=sky())
    lib.material('sign',rough=.46,metal=.12,lit=1.36,atlas=interior.signage(ship,fonts))

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--models',type=Path,default=ROOT/'models.json')
    parser.add_argument('--fonts',type=Path,default=Path('/usr/share/fonts/truetype/lato'))
    opt=parser.parse_args()
    ship=json.loads((CONTENT/'ship.json').read_text(encoding='utf-8'))
    lib=Library()
    material_bank(lib,ship,opt.fonts)
    equipment.hardware(lib,opt.models)
    equipment.assemble(lib)
    objects,lights=interior.bind(lib,ship)
    lib.write(CONTENT/'Phoenix.glb')
    scene=dict(meshes=lib.names,objects=objects,lights=lights)
    (CONTENT/'stage.json').write_text(json.dumps(scene,separators=(',',':')),encoding='utf-8')
    print(len(objects),'instances ·',len(lights),'light positions')

if __name__=='__main__':main()
