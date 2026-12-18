"""Create the editor kit from an explicit file list. Never zip an active project tree."""
import argparse
from hashlib import sha256
from pathlib import Path, PurePosixPath
import xml.etree.ElementTree as ET
import zipfile

root=Path(__file__).resolve().parents[1]
repo=root.parent
name='Phoenix-UE5'
release='1.1.0-alpha.1'

def inputs():
    yield root/'Phoenix.uproject'
    yield root/'README.md'
    yield root/'PORT.md'
    yield root/'.gitattributes'
    yield from sorted(root.glob('*.cmd'))
    for sub,patterns in {
        'Host':['*.cs','*.csproj'],
        'Source':['**/*.cpp','**/*.h','**/*.cs'],
        'Config':['*.ini'],
        'Tests':['*.cs','*.csproj','*.cpp','*.py'],
        'Scripts':['*.ps1','*.py','*.sh'],
        'Art':['*.py','*.mjs'],
        'Probe':['*.gd','*.tscn','project.godot','export_presets.cfg','README.md'],
        'Content/FlightDeck':['Guard88.glb','Phoenix.glb','stage.json','ship.json','Effects/*.pcm'],
        'Runtime':['PhoenixHost.dll','PhoenixHost.deps.json','PhoenixHost.runtimeconfig.json'],
        'Plugins/glTFRuntime':['LICENSE','README.md','glTFRuntime.uplugin','Source/**/*','Resources/**/*','Content/**/*','Config/**/*']
    }.items():
        for pattern in patterns:
            for file in sorted((root/sub).glob(pattern)):
                if file.is_file():yield file
    project=root/'Host/PhoenixHost.csproj'
    include=ET.parse(project).find('.//Compile')
    excluded={p.resolve() for part in include.get('Exclude').split(';') for p in project.parent.glob(part)}
    shared={p.resolve() for p in project.parent.glob(include.get('Include'))}
    yield from sorted(shared-excluded)
    for check in ('CombatChecks','PhoenixChecks'):
        yield repo/'Tests'/(check+'.cs')

def safe(path):
    item=PurePosixPath(path)
    if item.is_absolute() or '..' in item.parts or any(q in item.parts for q in
        ('Saved','.git','.godot','bin','obj','__pycache__','Intermediate','Binaries','DerivedDataCache')):
        raise RuntimeError('private or generated path '+path)
    # glTFRuntime's own fixture contains an empty nested directory tree.
    if path=='Unreal/Plugins/glTFRuntime/Source/glTFRuntimeEditor/Private/Tests/Fixtures/Dummy.zip':
        if sha256((repo/path).read_bytes()).hexdigest()!='e1c6ee1de160fb90e327673b99ce0d00d20b7ac9475ba23a374c1af2cdebc25f':
            raise RuntimeError('plugin fixture changed')
        return
    if item.suffix.lower() in {'.key','.sql','.db','.sqlite','.log','.pdb','.exe','.bak','.dmp','.zip'}:
        raise RuntimeError('prohibited suffix '+path)
    if item.suffix=='.json' and item.name not in {'ship.json','stage.json','PhoenixHost.deps.json','PhoenixHost.runtimeconfig.json'}:
        raise RuntimeError('unexpected JSON '+path)
    if item.suffix=='.dll' and item.name!='PhoenixHost.dll':raise RuntimeError('unexpected library')
    if len(path)>180:raise RuntimeError('path too long '+path)

def package(out):
    files={}
    for path in inputs():
        key=path.relative_to(repo).as_posix()
        safe(key)
        if path.is_symlink() or key in files or not path.stat().st_size:raise RuntimeError(key)
        files[key]=path
    required={'Unreal/01-PLAY.cmd','Unreal/00-VERIFY.cmd','Unreal/Phoenix.uproject',
        'Unreal/Plugins/glTFRuntime/glTFRuntime.uplugin','Unreal/Plugins/glTFRuntime/LICENSE',
        'Unreal/Runtime/PhoenixHost.dll','Unreal/Runtime/PhoenixHost.runtimeconfig.json',
        'Unreal/Runtime/PhoenixHost.deps.json','Unreal/Content/FlightDeck/Guard88.glb',
        'Unreal/Content/FlightDeck/Phoenix.glb','Unreal/Content/FlightDeck/ship.json',
        'Unreal/Content/FlightDeck/stage.json','Code/Rounds.cs','Code/Simulation.cs','Tests/CombatChecks.cs'}
    if not required<=files.keys():raise RuntimeError(sorted(required-files.keys()))
    if len({s.lower() for s in files})!=len(files):raise RuntimeError('case-insensitive filename collision')
    if len([s for s in files if s.endswith('.pcm')])!=8:raise RuntimeError('missing effects')
    if len([s for s in files if s.endswith('.uasset')])<10:raise RuntimeError('missing plugin materials')
    manifest=[]
    out.mkdir(exist_ok=True,parents=True)
    target=out/(name+'-'+release+'.zip')
    staging=target.with_suffix('.partial')
    with zipfile.ZipFile(staging,'w',zipfile.ZIP_DEFLATED,compresslevel=2) as z:
        for path,file in files.items():
            body=file.read_bytes()
            if file.suffix in ('.ps1','.cmd'):
                body=body.replace(b'\r\n',b'\n').replace(b'\n',b'\r\n')
            if path.startswith('Unreal/'):
                manifest.append(sha256(body).hexdigest()+'  '+path[7:])
            z.writestr(name+'/'+path,body)
        z.writestr(name+'/Unreal/checksums.sha256','\n'.join(sorted(manifest))+'\n')
        text=('ФЕНИКС  /  88  /  '+release+'\n\nРаспакуй папку целиком. Открой Unreal и запусти 00-VERIFY.cmd, затем 01-PLAY.cmd.\n'
              'Нужны UE 5.6 и Visual Studio 2022 с компонентами C++. Нативная сборка ещё требует проверки.\n'
              'Первый обход и остальные тесты описаны в Unreal/README.md.\n\n')
        text+=(root/'README.md').read_text(encoding='utf-8')
        z.writestr(name+'/START.txt',text.replace('\n','\r\n').encode('utf-8-sig'))
    with zipfile.ZipFile(staging) as z:
        if len(z.infolist())!=len(files)+2 or z.testzip() is not None:raise RuntimeError('CRC validation failed')
        for field in manifest:
            expected,rel=field.split('  ',1)
            if sha256(z.read(name+'/Unreal/'+rel)).hexdigest()!=expected:raise RuntimeError(rel)
    staging.replace(target)
    digest=sha256(target.read_bytes()).hexdigest()
    Path(str(target)+'.sha256').write_text(digest+'  '+target.name+'\n',encoding='ascii')
    print(f'{target.name}  ·  {len(files)+2} files  ·  {target.stat().st_size} bytes')
    print(digest)

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('destination',type=Path)
    package(parser.parse_args().destination)
