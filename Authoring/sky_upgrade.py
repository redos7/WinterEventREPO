"""Higher-resolution variants of the existing procedural sky (no map/collision changes)."""
from pathlib import Path
from night_sky import panorama,veil,lunar_texture
out=Path(__file__).resolve().parents[1]/'Mod/SkyArt'
out.mkdir(exist_ok=True)
for name,data in [('Midwinter sky',panorama(4096,1536)),('Sky cirrus',veil('Cloud',4096,1024)),('Sky aurora',veil('Aurora',4096,1024)),('Lunar surface',lunar_texture(1536))]:
 (out/(name+'.png')).write_bytes(data)
 print(name,len(data),flush=True)
