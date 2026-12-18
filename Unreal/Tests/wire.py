"""Exercise the actual game process, with isolated storage and real TCP clients."""
from pathlib import Path
import tempfile, hashlib, subprocess, socket, time, sys, json, os, math, uuid

base=Path(__file__).resolve().parents[1]
host=base/'Host/bin/Release/net8.0/PhoenixHost.dll'
if not host.exists():host=base/'Runtime/PhoenixHost.dll'

class Client:
    def __init__(self,port,token):
        self.socket=socket.create_connection(('127.0.0.1',port),timeout=7)
        self.socket.setsockopt(socket.IPPROTO_TCP,socket.TCP_NODELAY,1)
        self.buffer=self.socket.makefile('rb')
        self.size=0
        self.last=0
        self.token=token
        self.send('hello',value=token,index=1)
    def close(self):
        self.buffer.close()
        self.socket.close()
    def send(self,op,**kwargs):
        self.socket.sendall((json.dumps(dict(op=op,**kwargs),ensure_ascii=False)+'\n').encode())
    def frame(self):
        raw=self.buffer.readline(256*1024)
        assert raw.endswith(b'\n'), 'Lost connection'
        assert self.token.encode() not in raw and hashlib.sha256(self.token.encode()).hexdigest().encode() not in raw
        self.size=max(self.size,len(raw))
        frame=json.loads(raw)
        assert frame['number']>self.last
        self.last=frame['number']
        return frame
    def until(self,fn,deadline=6):
        end=time.monotonic()+deadline
        while True:
            f=self.frame()
            if fn(f):return f
            if time.monotonic()>end:raise AssertionError((f['feet'],f['status'],f.get('menu',{}).get('title')))
    def join(self,name):
        f=self.frame()
        assert f['id']==0 and 'Позывной' in f['menu']['input']
        t=f['menu']['token']
        self.send('click',token=t,index=0,value=name)
        f=self.until(lambda f:f['id']>0)
        self.send('click',token=t,index=0,value='Старый')
        self.send('close')
        f=self.until(lambda f:'menu' not in f)
        assert any(p['name'].endswith(name) for p in f['people']) and len(f['openings'])==117
        return f

def start(folder):
    proc=subprocess.Popen(['dotnet',str(host),'--port','0','--parent',str(os.getpid()),'--data',str(folder)],
                          stdout=subprocess.PIPE,encoding='utf-8')
    ready=proc.stdout.readline()
    assert 'ready' in ready,ready
    return proc,int(ready.split('TCP ')[1].split(' ')[0])

def wait_for_shutdown(proc):
    # In parent mode the commander disconnect triggers the final save and a clean exit.
    code=proc.wait(timeout=15)
    assert code==0, f'Host exited with code {code} during shutdown'

def test():
    with tempfile.TemporaryDirectory(prefix='p88-') as name:
        folder=Path(name)
        proc,port=start(folder)
        try:
            token=(folder/'commander.key').read_text().strip()
            a=Client(port,token)
            alice=a.join('Гранит')
            assert alice['officer'] and alice['course']['key']=='round'
            b=Client(port,uuid.uuid4().hex)
            bob=b.join('Титан')
            assert not bob['officer'] and not (bob['access']&(1<<6))
            a.send('map')
            chart=a.until(lambda f:f['map'])
            assert len(chart['goals'])>15 and chart['course']['path']
            b.send('profile')
            b.until(lambda f:f.get('menu',{}).get('title') is not None)
            assert 'menu' not in a.frame()
            a.send('close')
            a.send('move',f=0,yaw=90)
            a.send('use')
            a.until(lambda f:f['openings'][next(i for i,v in enumerate(f['openings']) if v>0 and i not in lifts)]==100
                    if any(v>0 and i not in lifts for i,v in enumerate(f['openings'])) else False)
            for i in range(90):
                a.send('move',f=1,yaw=90,keys=8)
                f=a.frame()
                if f['feet']['y']>=320:break
            assert f['status']['place']=='Академия'
            a.send('move',yaw=90)
            a.send('use')
            a.until(lambda f:f.get('course',{}).get('title','').endswith('Медблок'))
            a.send('move',f=0,yaw=90)
            print('PASS network · two accounts, privacy, personal map, door, movement, first stamp',flush=True)
            b.close()
            a.close()
            wait_for_shutdown(proc)
            saves=[json.loads(path.read_bytes()) for path in folder.glob('rayon-*.json')]
            latest=max(saves,key=lambda save:save['Revision'])
            record=latest['People'][hashlib.sha256(token.encode()).hexdigest().upper()]
            assert record['Id']==alice['id'] and record['ShipRound']==1, 'Academy stamp missing from final save'
        finally:
            if proc.poll() is None:
                proc.terminate();proc.wait(timeout=5)
        proc,port=start(folder)
        try:
            a=Client(port,token)
            f=a.frame()
            assert f['id']==alice['id'] and f['course']['title'].endswith('Медблок')
            sockets=[a]
            for i in range(23):
                peer=Client(port,uuid.uuid4().hex)
                sockets.append(peer)
                peer.join('Экипаж'+str(i))
            counts=[]
            for client in sockets:
                snap=client.until(lambda f:len(f['people'])==24,deadline=10)
                counts.append(client.size)
            print('PASS TCP · saved progress after restart · 24 simultaneous sessions · max snapshot',max(counts),'bytes')
            for c in sockets:c.close()
            wait_for_shutdown(proc)
        finally:
            if proc.poll() is None:
                proc.terminate();proc.wait(timeout=5)

if __name__=='__main__':
    plan=json.loads((base/'Content/FlightDeck/ship.json').read_text(encoding='utf-8'))
    lifts={g['id'] for g in plan['gates'] if plan['cells'][g['b']]['lift']>=0}
    test()
