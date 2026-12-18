"""Short non-musical mechanical effects, mono signed 16-bit little-endian at 24 kHz."""
from array import array
from pathlib import Path
from math import exp, sin, pi
from random import Random
import sys

RATE=24000
DEST=Path(__file__).resolve().parents[1]/'Content'/'FlightDeck'/'Effects'
DEST.mkdir(exist_ok=True)
rng=Random(88264)

def render(name,length,envelope):
    low=mid=slow=0.
    pcm=array('h')
    for i in range(round(length*RATE)):
        t=i/RATE
        white=rng.uniform(-1,1)
        low+=.057*(white-low)
        mid+=.27*(white-mid)
        slow+=.016*(white-slow)
        v=envelope(t,slow*7,(low-slow)*4,(mid-low)*2,white-mid)
        soft=v/(1+abs(v))
        fade=min(1.,t/.0011,max(0.,(length-t)/.018))
        pcm.append(round(soft*fade*28800))
    if sys.byteorder!='little':pcm.byteswap()
    (DEST/(name+'.pcm')).write_bytes(pcm.tobytes())

def hit(t,start,amount,rate):
    return amount*exp(-rate*(t-start)) if t>=start else 0.

def step(t,rumble,low,mid,air):
    heel=hit(t,.002,1.9,42)+hit(t,.058,.71,48)
    return (rumble+.63*low)*heel+mid*(hit(t,0,.7,118)+hit(t,.063,.45,88))+air*hit(t,.031,.17,26)

def hatch(t,rumble,low,mid,air):
    rail=sin(pi*min(t/.48,1))**.45
    seal=hit(t,.008,1.7,33)+hit(t,.455,2.1,37)+hit(t,.491,.33,87)
    return rumble*(seal+.58*rail)+low*(.42*rail+.54*seal)+mid*.46*seal+air*.16*rail

def fire(t,rumble,low,mid,air):
    # A pressure crack, a rapidly decaying electrical discharge and a short reflection.
    arc=sin((1-exp(-t*47))*133+120*t)
    return .94*arc*exp(-27*t)+1.2*mid*exp(-49*t)+(rumble+low)*hit(t,.008,2,24)+air*hit(t,.12,.17,31)

def hardware(t,rumble,low,mid,air):
    return (low+.6*mid+.27*air)*(hit(t,.001,1.2,76)+hit(t,.09,.82,80)+hit(t,.337,1.46,63)+hit(t,.38,.45,86))

render('step',.23,step)
render('hatch',.65,hatch)
render('fire',.33,fire)
render('impact',.23,lambda t,r,l,m,a: (1.6*l+1.1*m+.52*a)*exp(-37*t)+r*hit(t,.064,.7,27))
render('cell',.56,hardware)
render('switch',.125,lambda t,r,l,m,a: (l+.8*m+.53*a)*(hit(t,0,.93,90)+hit(t,.048,.52,120)))
render('lift',.84,lambda t,r,l,m,a: (r+.61*l)*sin(min(1,t/.82)*pi)**.52+.64*m*hit(t,.12,.74,14))
render('blade',.38,lambda t,r,l,m,a: (l*.86+m*.92+a*.35)*sin(t*pi/.38)**2)
