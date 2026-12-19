"""Validate the packed route artwork against the shipped map and the stock GLB."""
import hashlib
import json
from io import BytesIO
import re
import wave

from PIL import Image
import numpy as np

from bell_score import BEAT, ROUTE, PITCHES
from meshio_cabaret import read_glb, accessor
from verify_village import assets, verify_bundle


def verify_routes():
    places = json.loads((assets / 'places.json').read_text())
    expected = {}

    def visit(value, path):
        if isinstance(value, dict):
            for key, part in value.items():
                visit(part, path + '.' + key)
        elif isinstance(value, list):
            if value and isinstance(value[0], dict):
                assert 'triangles' not in value[0] or 'material' not in value[0], path
            for i, part in enumerate(value):
                visit(part, f'{path}.{i}')
        elif isinstance(value, str) and value.startswith(('boiler.', 'rooftops.', 'owlpost.')):
            assert path == value and value not in expected, (path, value)
            expected[value] = None

    sites = {site['id']: site for site in places['places']}
    for name in ('boiler', 'rooftops', 'owlpost'):
        site = sites[name]
        assert site['parts'] == name
        expected[name] = None
        visit(site['owl' if name == 'owlpost' else 'route'], name)
    verify_bells(sites['rooftops']['route']['concert'])
    verify_bundle('winterplaces.bin', expected)
    print(len(expected), 'unique route meshes matched including all moving pieces')


def verify_bells(concert):
    """The displayed score, the server's reach tests and the pitched clips must agree."""
    root = assets.parents[1]
    server = (root/'Server/src/activities.rs').read_text()

    def constant(key):
        literal = server.split('const '+key+':', 1)[1].split('=',1)[1].split(';',1)[0]
        return json.loads(re.sub(r',\s*]', ']', literal))

    assert tuple(constant('BELL_SONG')) == tuple(concert['notes']) == ROUTE
    assert tuple(b['key'] for b in concert['bells']) == PITCHES and concert['beat'] == BEAT
    for b, point in zip(concert['bells'], constant('BELL_CENTERS'), strict=True):
        at = np.array(b['hook'])
        at[1] -= b['scale']*.48
        assert np.linalg.norm(np.array(point)-at) < .001, (point,at)
    assert constant('CAROUSEL') == concert['box']['at']
    theatre = concert['box']['flight']
    assert len(theatre['emblems']) == len(theatre['village']) == 3
    assert all(k in theatre for k in ('plate','post','halo','rein','peaks','aurora','comet','sleigh','pilot'))
    verify_airmail(root,theatre['air'])
    player = (root/'Mod/StarfallSleigh.cs').read_text()
    order = re.search(r'int\[\] Team=\{([0-9,]+)\}', player)
    assert list(map(int,order.group(1).split(','))) == constant('TEAM') == [2,0,1]
    # Two chances per winding. Check that the engraved order works in one play
    # as well as when players carry a partial team over to the second play.
    front = [(-i)%3 for i in range(6)]
    for start in range(3):
        stops = iter(front)
        assert all(sign in stops for sign in constant('TEAM')[start:])
    def sample(clip):
        with wave.open(str(root/'Audio'/('places-'+clip+'.wav')), 'rb') as f:
            assert (f.getnchannels(), f.getframerate(), f.getsampwidth()) == (1,24000,2)
            return np.frombuffer(f.readframes(f.getnframes()), '<i2')
    def pitch(clip, at, key):
        i = round(at*24000)
        segment = clip[i:i+6000]
        peak = np.abs(np.fft.rfft(segment*np.hanning(len(segment)),24000)).argmax()
        assert abs(peak-440*2**(key/12))<4, (at,key,peak)
    dawn, clue = sample('dawn'),sample('listen')
    pitch(sample('bronze'),0,PITCHES[0])
    assert len(sample('carousel')) == 15*24000
    for name,seconds in [('catch',2), ('leap',2), ('starfall',18), ('toss',2), ('north',16)]:
        sound=sample(name)
        assert len(sound)==seconds*24000 and 12000 < np.abs(sound).max() < 32000
    print('Reindeer order, six stops, sleigh stage and five sounds verified')
    for n,i in enumerate(ROUTE):
        pitch(dawn,.78+.302*n,PITCHES[i])
        pitch(clue,BEAT*n,PITCHES[i])
    print('Five bell positions, carousel, score and six audible note pairs verified')


def verify_airmail(root, sky):
    from snow_village import HOUSES
    assert len(sky['labels']) == len(sky['gifts']) == len(sky['targets']) == 3
    assert len(sky['trees']) >= 60
    # The server and player use matching four-second spline segments. Compare
    # every control point, including the return arc over the frozen lake.
    client = (root/'Mod/SkyDelivery.cs').read_text().split('SkyPath={')[1].split('};')[0]
    flight = (root/'Server/src/sky_ride.rs').read_text()
    server = flight.split('let path = [')[1].split('];')[0]
    def numbers(s):
        return np.array([float(s) for s in re.findall(r'-?[0-9]+(?:[.][0-9]*)?',s)]).reshape(8,2)
    path = numbers(client)
    assert np.allclose(path, numbers(server), rtol=0, atol=1e-6)
    assert np.allclose(path[[1,3,5]],HOUSES)
    assert np.allclose(np.array(sky['targets'])[:,[0,2]],HOUSES)
    # The full turn and all six windows (two laps) stay within the ice field.
    for i in range(8):
        a,b,c,d = (path[j%8] for j in (i-1,i,i+1,i+2))
        for t in np.arange(0,1,.005):
            v = b+.5*t*((c-a)+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)))
            assert np.linalg.norm(v)<14
    print('Sky route matched on both engines, all three roof centres crossed')


def verify_shop():
    path = assets.parent / 'Grounds/MarketStallProps.glb'
    meta = json.loads(path.with_suffix('.json').read_text())
    assert hashlib.sha256(path.read_bytes()).hexdigest() == meta['runtime_sha256']
    doc, data = read_glb(path)
    for texture, key in zip(doc['images'], ('texture_size', 'finish_map_size'), strict=True):
        v = doc['bufferViews'][texture['bufferView']]
        i = v.get('byteOffset', 0)
        with Image.open(BytesIO(data[i:i+v['byteLength']])) as atlas:
            atlas.load()
            assert list(atlas.size) == meta[key] and atlas.width == atlas.height*2
    counts = {}
    for mesh in doc['meshes']:
        name = mesh['name']
        prim, = mesh['primitives']
        uv = np.asarray(accessor(doc, data, prim['attributes']['TEXCOORD_0']))
        xyz = np.asarray(accessor(doc, data, prim['attributes']['POSITION']))
        faces = np.asarray(accessor(doc, data, prim['indices'])).reshape(-1, 3)
        assert len(uv) == len(xyz) and faces.max() < len(xyz) < 65536
        assert np.isfinite(xyz).all() and uv.min() >= 0 and uv.max() <= 1
        if name.startswith('shelf_kind_') or name in ('prop_lantern', 'hang_cord'):
            assert uv[:, 0].min() >= .5
        elif name == 'StallProps':
            assert np.ptp(uv[faces, 0], axis=1).max() <= .5
            assert uv[:, 0].min() < .5 < uv[:, 0].max()
        else:
            assert uv[:, 0].max() <= .5
        counts[name] = len(faces)
    assert counts == meta['triangles']
    assert sum(counts.values()) == meta['runtime_triangles']
    print(len(counts), 'shop meshes verified across both atlas halves')


if __name__ == '__main__':
    verify_routes()
    verify_shop()
