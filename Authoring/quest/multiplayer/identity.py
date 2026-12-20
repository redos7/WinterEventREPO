import sys,json,hashlib,zipfile,subprocess
from pathlib import Path
co,z,d=map(Path,sys.argv[1:])
v=json.loads(Path(__file__).with_name('baseline.json').read_text())
def sha(f):
 with f.open('rb') as stream:return hashlib.file_digest(stream,'sha256').hexdigest()
def rev(p):return subprocess.check_output(['git','-C',str(p),'rev-parse','HEAD']).decode().strip()
def raw(b):return hashlib.sha256(b).hexdigest()
assert rev(co)==v['commit'], 'Use the tested 2.34.3 revision in baseline.json'
record=json.loads((co/'ci/plugin/inputs.json').read_text())
h=hashlib.sha256()
for part in sorted((co/'ci/plugin').glob('StarlightCabaret.dll.part*')):h.update(part.read_bytes())
assert h.hexdigest()==record['ci/plugin/StarlightCabaret.dll']
with zipfile.ZipFile(z) as f:
 assert json.loads(f.read('manifest.json'))['version_number']=='2.34.3'
 dll=raw(f.read('plugins/StarlightCabaret.dll'))
 assert dll==h.hexdigest()==v['dll']
b=dict(patched=False,commit=rev(co),version='2.34.3',package=sha(z),dll=dll,game=v['game'],engine=v['engine'],adapter=sha(d/'adapter'),world=sha(d/'sim/target/release/red-native-world'),nativeMap=sha(d/'data/cabaret.json'),peers={},source={})
assert b['adapter']==v['adapter'] and b['nativeMap']==v['nativeMap']==sha(co/'Server/data/cabaret.json')
block=(d/'fixture.py').read_text().split('"""')[1]
for f in (co/'Server/src').rglob('*.rs'):
 rel=f.relative_to(co/'Server')
 used=(d/'sim'/rel).read_bytes()
 if str(rel)=='src/world.rs':
  assert used.count(block.encode())==1
  used=used.replace(block.encode(),b'')
 assert used==f.read_bytes(),rel
 b['source'][str(rel)]=sha(f)
for c in 'ABCD':
 a=d/c; p=a/'BepInEx/plugins'
 assert sha(a/'REPO.exe')==b['game'] and sha(a/'UnityPlayer.dll')==b['engine']
 assert {k.name for k in p.rglob('*.dll')}=={'StarlightCabaret.dll','LiveTrain.dll'}
 b['peers'][c]=dict(release=sha(p/'StarlightCabaret.dll'),probe=sha(p/'LiveTrain.dll'))
 assert b['peers'][c]['release']==dll
assert len({m['probe'] for m in b['peers'].values()})==1
(d/'builds.json').write_text(json.dumps(b,indent=2))
print('Four clients verified',dll,'server',b['world'],len(b['source']),'Rust sources')
