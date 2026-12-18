"""Short loopback exercise for the real Phoenix process. No remote endpoint.
Usage: python Tests/activity.py --players 8 16 24 --seconds 12
"""
import argparse
import json
import math
import os
from pathlib import Path
from statistics import median
import tempfile
import time
import uuid
from wire import Client, start

def temperature():
    values=[]
    for path in Path('/sys/class/hwmon').glob('hwmon*/temp*_input'):
        try:
            values.append(int(path.read_text().strip())/1000)
        except (ValueError,OSError):
            pass
    return max(values,default=0)

def sample(proc):
    stat=Path('/proc')/str(proc.pid)/'stat'
    if not stat.exists():return (0,0)
    parts=stat.read_text().split(') ')[1].split()
    return ((int(parts[11])+int(parts[12]))/os.sysconf('SC_CLK_TCK'),
            round(int(parts[21])*os.sysconf('SC_PAGE_SIZE')/1024**2,1))

class Actor:
    def __init__(self,client,idx):
        self.socket=client.socket
        self.client=client
        self.index=idx
        self.inbox=bytearray()
        self.synced=False
        self.last=0
        self.frames=0
        self.gaps=[]
        self.received=0
        self.moved=False
        self.seen=0
        self.elapsed=0
        self.first_clock=None
        self.start_pos=None
        self.socket.settimeout(.75)
    def step(self,elapsed):
        angle=elapsed*2.35+self.index*.18
        self.client.send("move",f=1,r=0,yaw=math.degrees(angle)%360,keys=8 if self.index%3==0 else 0)
    def receive(self,now):
        data=self.socket.recv(65536)
        if not data:raise AssertionError('session ended')
        self.inbox.extend(data)
        self.received+=len(data)
        while True:
            end=self.inbox.find(10)
            if end<0:break
            raw=self.inbox[:end]
            del self.inbox[:end+1]
            if not self.synced:
                # Drop the possible tail of a packet read ahead during registration.
                self.synced=True
                continue
            if self.frames%6==0:
                message=json.loads(raw)
                if self.first_clock is None:self.first_clock=message['clock']
                self.elapsed=message['clock']-self.first_clock
                pos=message['feet']
                if not self.start_pos:self.start_pos=pos
                self.moved|=pos!=self.start_pos
                self.seen=max(self.seen,len(message.get('people',[])))
            self.frames+=1
            if self.last:self.gaps.append((now-self.last)*1000)
            self.last=now

def exercise(count,duration):
    import select
    with tempfile.TemporaryDirectory(prefix="phoenix-activity-") as path:
        host,port=start(Path(path))
        clients=[]
        try:
            for i in range(count):
                c=Client(port,uuid.uuid4().hex)
                c.join(f"Проба-{i+1}")
                clients.append(c)
            # Finish registration before timing the steady stream.
            for c in clients:
                c.until(lambda f:len(f.get('people',[]))==count,deadline=12)
            actors=[Actor(c,i) for i,c in enumerate(clients)]
            actors_by_fd={a.socket:a for a in actors}
            start_cpu,peak=sample(host)
            origin=time.monotonic()
            next_send=next_sample=0
            initial=temperature()
            peak_temp=initial
            writes=0
            while (elapsed:=time.monotonic()-origin)<duration:
                if elapsed>=next_send:
                    for actor in actors:actor.step(elapsed)
                    writes+=1
                    next_send=elapsed+.05
                if elapsed>=next_sample:
                    peak=max(peak,sample(host)[1])
                    peak_temp=max(peak_temp,temperature())
                    if peak_temp>=94:raise InterruptedError("thermal stop")
                    next_sample=elapsed+.4
                ready,_,_=select.select(list(actors_by_fd),[],[],.009)
                for sock in ready:actors_by_fd[sock].receive(time.monotonic())
            elapsed=time.monotonic()-origin
            cpu=(sample(host)[0]-start_cpu)/elapsed
            hist=sorted(gap for actor in actors for gap in actor.gaps)
            rates=[actor.frames/elapsed for actor in actors]
            assert host.poll() is None and all(a.moved and a.seen==count for a in actors)
            return dict(clients=count,duration=round(elapsed,2),moves_per_client=writes,
                frames_per_second=round(median(rates),2),minimum=round(min(rates),2),
                p95_gap_ms=round(hist[int(.95*len(hist))],2),worst_gap_ms=round(max(hist),2),
                server_time=round(median(a.elapsed for a in actors),2),server_cores=round(cpu,2),
                peak_rss_mb=peak,mbit_out=round(sum(a.received for a in actors)*8e-6/elapsed,2),
                start_c=initial,peak_c=peak_temp)
        finally:
            for c in clients:c.close()
            host.terminate()
            host.wait(timeout=8)

if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument('--players',type=int,nargs='+',default=[8,16,24])
    p.add_argument('--seconds',type=int,default=12)
    settings=p.parse_args()
    for n in settings.players:
        if n<1 or n>24 or not 4<=settings.seconds<=120:raise SystemExit('1–24 clients, 4–120 seconds')
        if temperature()>=90:raise SystemExit('cooldown required')
        print(json.dumps(exercise(n,settings.seconds)),flush=True)
