"""Fit the Meshy kitten to the winter stall. Units are metres, +Y up, +Z forward.
The input is the specific neutral sculpt beside this script. No generation at build time.
"""
from pathlib import Path
from io import BytesIO
import json
import struct

import numpy as np
from PIL import Image, ImageDraw
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree

from fit_skin import fit_skin

HERE = Path(__file__).resolve().parent
X, Y, Z = np.eye(3)
bones = {}


def bone(name, at, parent=None):
    bones[name] = np.array(at, float), parent
    return name


def unit(v):
    return v / np.maximum(1e-12, np.linalg.norm(v, axis=-1, keepdims=True))


def ramp(x, a, b):
    k = np.clip((x-a)/(b-a), 0, 1)
    return k*k*(3-2*k)


def load():
    data = (HERE / 'Kitten.glb').read_bytes()
    n = struct.unpack_from('<I', data, 12)[0]
    doc = json.loads(data[20:20+n])
    buf = data[28+n:]

    def view(k):
        d = doc['bufferViews'][k]
        off = d.get('byteOffset', 0)
        return buf[off:off+d['byteLength']]

    def array(k, width=3, dtype='<f4'):
        return np.frombuffer(view(doc['accessors'][k]['bufferView']), dtype).reshape(-1, width)

    image = Image.open(BytesIO(view(doc['images'][0]['bufferView'])))
    prim = doc['meshes'][0]['primitives'][0]
    attr = prim['attributes']
    return (array(attr['POSITION']).astype(float), array(attr['NORMAL']), array(attr['TEXCOORD_0'], 2),
            array(prim['indices'], 3, '<u4').astype(int), image)


def refine(p, n, uv, tris):
    # Split facial edges, including both sides of any UV seam. The painting
    # stays in place while the folds of the eyelids and muzzle gain vertices.
    for length in (.038, .021, .013):
        edges = np.stack((tris, np.roll(tris, -1, axis=1)), axis=2).reshape(-1, 2)
        pairs, ix = np.unique(np.sort(edges, axis=1), axis=0, return_inverse=True)
        xyz = p[pairs]
        x, y, z = xyz.mean(axis=1).T
        eyes = (abs(abs(x+.52)-.134) < .135) & (abs(y-.43) < .128)
        chin = (abs(x+.52) < .12) & (abs(y-.275) < .062)
        split = (z > .48) & (eyes | chin) & (np.linalg.norm(xyz[:, 1]-xyz[:, 0], axis=1) > length)
        ids = np.full(len(pairs), -1)
        ids[split] = np.arange(len(p), len(p)+split.sum())
        mids = ids[ix].reshape(-1, 3)
        p, n, uv = [np.vstack((a, a[pairs[split]].mean(axis=1))) for a in (p, n, uv)]
        result = []
        for tri, mid in zip(tris, mids):
            if max(mid) < 0:
                result.append(tri)
                continue
            # Rotate to put a split edge first and any unsplit edge last.
            i = next(i for i in range(3) if mid[i] >= 0 and (mid[i-1] < 0 or min(mid) >= 0))
            a, b, c = np.roll(tri, -i)
            d, e, g = np.roll(mid, -i)
            if e < 0:
                result.extend(((a, d, c), (d, b, c)))
            elif g < 0:
                result.extend(((a, d, c), (d, e, c), (d, b, e)))
            else:
                result.extend(((a, d, g), (d, b, e), (g, e, c), (d, e, g)))
        tris = np.array(result)
    return p, unit(n), uv, tris


def tail_mask(p, tris):
    # The tip overlaps the right hock in projection. Follow the surface, not a
    # bounding box. Weld the UV islands only for this connectivity calculation.
    unique, ids = np.unique(p.round(5), axis=0, return_inverse=True)
    a, b, c = ids[tris].T
    links = coo_matrix((np.ones(3*len(a)), (np.r_[a,b,c], np.r_[b,c,a])), shape=(len(unique),)*2)
    mask = unique[:, 0] > -.09
    _, groups = connected_components(links.tocsr()[mask,:][:,mask], directed=False)
    mask[mask] = groups == np.argmax(np.bincount(groups))
    return mask[ids]


def separate_scarf(p, n, uv, tris):
    # Edge loops on Kitten.glb, in scarf winding. The first follows the fold
    # under the neck wrap. Three much smaller bridges weld tassels to fur.
    # Cut on the welded topology so that every UV copy gets the same treatment.
    loops = [
        [8759,9158,9219,9665,9921,10246,10524,10820,11253,11624,11494,
         11176,10895,10626,9996,9618,9524,9222,8958,8864,8403,8456,8642],
        [9067,9402,9562,9844,9412], [10000,10502,9958], [10650,10589,10493],
    ]
    _, vertex = np.unique(p.round(5), axis=0, return_inverse=True)
    welded = vertex[tris]
    edges = np.stack((welded, np.roll(welded, -1, axis=1)), axis=2).reshape(-1, 2)
    def key(a, b):
        return np.minimum(a,b)*len(p)+np.maximum(a,b)
    seams = np.concatenate([key(vertex[loop], np.roll(vertex[loop], 1)) for loop in loops])
    keys = key(*edges.T)
    order = np.argsort(keys).reshape(-1, 2)
    assert np.array_equal(keys[order[:,0]], keys[order[:,1]])
    a,b = (order[~np.isin(keys[order[:,0]], seams)]//3).T
    adjacent = coo_matrix((np.ones(len(a)), (a,b)), shape=(len(tris),)*2)
    _, group = connected_components(adjacent, directed=False)
    cloth = group == group[np.where(tris == 8620)[0][0]]  # innermost tassel
    assert cloth.sum() == 378

    # Close both sides. Zip across the long, curved fold instead of spanning
    # its concave outline with a fan. The cap faces are inside the collar.
    rim = loops[0]
    caps = []
    for i in range(10):
        caps.extend([(rim[i-2], rim[i-1], rim[20-i]), (rim[i-1], rim[19-i], rim[20-i])])
    caps.append((rim[8],rim[9],rim[10]))
    for loop in loops[1:]:
        caps.extend((loop[0],loop[i],loop[i+1]) for i in range(1,len(loop)-1))
    # The ends of a cap can be on different UV charts. Give the new
    # triangles their own swatches instead of sampling across the atlas.
    def close(surface, patch, fur):
        used, body = np.unique(surface, return_inverse=True)
        border, end = np.unique(patch, return_inverse=True)
        index = np.r_[used,border]
        textile = np.tile([264/2048,2032/2016], (len(border),1))
        if fur:
            textile[~np.isin(border,rim),0] = 1992/2048
        mesh = np.vstack((body,end+len(used)))
        # Every cut edge must be sealed on each surface independently.
        verts = vertex[index[mesh]]
        links = np.stack((verts, np.roll(verts,-1,1)),axis=2).reshape(-1,2)
        assert np.all(np.unique(key(*links.T), return_counts=True)[1] == 2)
        return index, np.vstack((uv[used],textile)), mesh
    coat, back_uv, back = close(tris[~cloth],np.array(caps),True)
    scarf, front_uv, front = close(tris[cloth],np.array(caps)[:,::-1],False)
    index = np.r_[coat,scarf]
    return p[index], n[index], np.vstack((back_uv,front_uv)), np.vstack((back,front+len(coat))), len(coat)


def wrap_of(rest, uv, tris, image, scarf_start):
    # The knitted ring itself, by its dye. A few stray red texels elsewhere
    # do not touch it.
    texels = np.array(image.convert('RGB'), float)
    h, w = texels.shape[:2]
    r, g, b = texels[np.clip((uv[:,1]*h).astype(int),0,h-1), np.clip((uv[:,0]*w).astype(int),0,w-1)].T
    ring = (r > 90) & (g < .42*r) & (b < .5*r) & (abs(rest[:,1]-.27) < .05) & (rest[:,2] > .02) & (rest[:,2] < .2)
    ring[scarf_start:] = False
    unique, ids = np.unique(rest.round(5), axis=0, return_inverse=True)
    a, b, c = ids[tris].T
    links = coo_matrix((np.ones(3*len(a)), (np.r_[a,b,c], np.r_[b,c,a])), shape=(len(unique),)*2).tocsr()
    links = ((links+links.T) > 0).astype(float)
    dyed = np.zeros(len(unique), bool)
    dyed[ids[ring]] = True
    _, groups = connected_components(links[dyed,:][:,dyed], directed=False)
    dyed[dyed] = groups == np.argmax(np.bincount(groups))
    # Close pinholes and frayed edges in the dye, without growing the ring.
    share = np.asarray(links.sum(1)).ravel()
    soft = dyed.astype(float)
    for _ in range(3):
        soft = .5*soft+.5*(links @ soft)/np.maximum(1, share)
    ring = soft[ids] > .5
    assert 500 < ring.sum() < 2500, 'The scarf ring has moved'
    return ring


def halve(w, parent, half, child):
    # A joint that turns half as far as its child takes over the middle of
    # the blend. Two blends of half the angle keep the girth of a limb that
    # a single one pinches.
    total = w[parent]+w[child]
    t = np.divide(w[child], total, out=np.zeros_like(total), where=total > 1e-9)
    w[half] = w[half]+total*(1-abs(2*t-1))
    w[parent] = total*np.maximum(0, 1-2*t)
    w[child] = total*np.maximum(0, 2*t-1)


def fit(p, tris, scarf_start, uv, image):
    x, y, z = p.T
    tail = tail_mask(p, tris)
    # Square the stance. The generated body stands at a slight angle to the face.
    center = -.28 - .25*ramp(z, -.42, .29)
    ax = x-center
    front = ramp(z, -.14, .12)
    head = ramp(y+.28*(z-.35), .042, .26) * ramp(z, -.16, .07)
    ear = ramp(y+.32*abs(x+.52), .64, .79) * ramp(abs(x+.52), .095, .235)
    outer = ramp(abs(ax), .035, .157)
    leg = ramp(y, -.085+.063*outer, -.441+.083*outer)
    leg *= 1-ramp(z, .414, .55)*ramp(y, -.51, -.32)
    leg *= 1-tail
    leg *= 1-ramp(abs(z), .21, .055)*ramp(y, -.45, -.32)
    # Strip the lateral bias from the stance below each shoulder.
    stand = np.column_stack((.275*ax, .253*(y+.891), .282*(z+.052-ax*.19)))
    skull = np.column_stack((.315*(x+.52), .342+.292*(y-.428), .140+.299*(z-.39)))
    rest = stand+(skull-stand)*head[:, None]
    rest[tail] = np.column_stack((.275*(x[tail]+.28), .253*(y[tail]+.891), .282*(z[tail]+.052)))
    # The inner thighs blend into a continuous belly on this sculpt.
    # Keep those vertices on the spine instead of averaging the two
    # opposing strides. Below the armpits the legs keep their full weight.
    lateral = ramp(abs(rest[:, 0]), .012, .058)
    limb = lateral * ramp(abs(rest[:, 2]), .022, .068)
    leg *= 1 - ramp(rest[:, 1], .081, .123) * (1-limb)
    leg *= 1 - .6*ramp(rest[:, 1], .115, .2)
    bone('Rump', (0,.209,-.093))
    bone('Loin', (0,.213,0), 'Rump')
    bone('Chest', (0,.216,.094), 'Rump')
    bone('Head', (0,.314,.115), 'Chest')
    # The collar turns half as far as the skull and carries the whole scarf.
    bone('Neck', (0,.264,.112), 'Chest')
    bone('Charm', (.003,.244,.177), 'Neck')
    bone('Scarf', (.052,.234,.149), 'Neck')
    bone('ScarfHem', (.061,.210,.162), 'Scarf')
    bone('Fringe', (.066,.190,.171), 'ScarfHem')
    for i, side in enumerate([-1, 1]):
        bone('Ear'+str(i), (side*.071,.393,.136), 'Head')
        bone('Eye'+str(i), (side*.041,.342,.205), 'Head')
        bone('Iris'+str(i), (side*.042-.0015,.343,.205), 'Head')
        bone('Whiskers'+str(i), (side*.033,.304,.224), 'Head')
    bone('Jaw', (0,.297,.184), 'Head')
    bone('Mouth', (0,.297,.227), 'Head')
    bone('Tongue', (0,.297,.227), 'Head')
    for i in range(4):
        rear = i >= 2
        side = 1 if i%2 else -1
        sx = side*.056
        bone('Hip'+str(i), (sx,.199,-.091 if rear else .092), 'Rump' if rear else 'Chest')
        top = bone('Thigh'+str(i), (sx,.199,-.091 if rear else .092), 'Rump' if rear else 'Chest')
        bone('Knee'+str(i), (sx,.14,-.064) if rear else (sx,.103,.078), top)
        if rear:
            knee = bone('Shin'+str(i), (sx,.14,-.064), top)
            mid = bone('Hock'+str(i), (sx,.082,-.115), knee)
        else:
            mid = bone('Shin'+str(i), (sx,.103,.078), top)
        bone('Paw'+str(i), (sx,.026,-.093 if rear else .104), mid)
    parent = 'Rump'
    for i in range(12):
        # The tail leaves the rump to the model's right. Bind along the original
        # centre line. Runtime rotations convert its tangents to a travelling curl.
        tx = -.145 + i*.091
        ty = np.interp(tx, [-.145,.22,.48,.7,.86], [.043,.045,.05,.084,.131])
        tz = np.interp(tx, [-.145,.06,.3,.5,.7,.86], [-.505,-.563,-.555,-.522,-.456,-.395])
        at = .275*(tx+.28), .253*(ty+.891), .282*(tz+.052)
        if i == 0:
            bone('TailRoot', at, 'Rump')
        parent = bone('Tail'+str(i), at, parent)
    bone('Yarn', (0,.208,0), 'Rump')
    w = {key:np.zeros(len(p)) for key in bones}

    # Assign each vertex a partition of unity, with local blends at every hinge.
    # Keep the front of the wrap on the chest under a lowered chin. The
    # little brass shell used to inherit both jaw and foreleg deformation.
    throat = ramp(rest[:,2],.095,.155)*ramp(abs(rest[:,0]),.10,.065)
    head *= 1-throat*ramp(rest[:,1],.289,.254)
    pendant = ramp(abs(rest[:,0]-.003),.021,.016)*ramp(rest[:,2],.162,.169)
    pendant *= ramp(rest[:,1],.244,.240)*ramp(rest[:,1],.202,.216)
    leg *= 1-pendant
    rest += pendant[:,None]*[0,-.006,.006]
    w['Charm'] = pendant*(1-head)*(1-leg)
    spine = (1-head)*(1-leg)*(1-pendant)*(1-tail)
    chest = ramp(z, -.324, .26)
    mid_back = 2.7*chest*(1-chest)
    w['Loin'] = spine*mid_back
    w['Rump'] = spine*(1-chest)*(1-mid_back)
    w['Chest'] = spine*chest*(1-mid_back)
    jaw = ramp(y, .292,.266)*ramp(y,.145,.21)*ramp(z,.563,.671)*ramp(abs(x+.52),.132,.042)
    w['Jaw'] = jaw*head
    w['Head'] = head*(1-ear-jaw)
    for i, side in enumerate([-1,1]):
        side_weight = ramp(side*ax, -.052, .052)
        w['Ear'+str(i)] = ear*head*((x+.52)*side>0)
        # Slide the painted iris tangentially across the curved eye. Keep a
        # fixed outer ring so the lids and surrounding coat stay in place.
        dx = (rest[:,0]-(side*.042-.0015))/.025
        dy = (rest[:,1]-.343)/.021
        pupil = ramp(dx*dx+dy*dy,1.07,.19)*ramp(rest[:,2],.18,.20)*w['Head']
        w['Iris'+str(i)] = pupil
        w['Head'] -= pupil
        # Only the fine strands project this far beyond the cheek. Keep
        # the whisker pad in place and flex the outer two thirds of the fan.
        lateral = side*rest[:,0]
        fan = ramp(lateral,.037,.068)*ramp(rest[:,2]+.40*lateral,.231,.236)
        fan *= ramp(rest[:,1],.325,.316)*w['Head']
        w['Whiskers'+str(i)] = fan
        w['Head'] -= fan
        for rear in (False,True):
            j = str(i + (2 if rear else 0))
            amount = leg*side_weight*(1-front if rear else front)
            paw = ramp(y,-.66,-.771)
            # The back of the thigh lies well behind the stifle. On the shin it
            # swung out as a corner under the rump whenever the leg folded.
            ham = .085*ramp(rest[:,2],-.085,-.125) if rear else 0
            thigh = ramp(y,-.47-ham,-.227-1.2*ham) if rear else ramp(y,-.592,-.404)
            heel = ramp(y,-.442,-.641) if rear else 0
            lower = (1-paw-thigh)*amount
            w['Paw'+j] = paw*amount
            if rear:
                w['Hock'+j] = heel*lower
            w['Shin'+j] = (1-heel)*lower
            w['Thigh'+j] = thigh*amount
    along = np.clip((x+.145)/.091,0,11)
    for i in range(12):
        w['Tail'+str(i)] = np.maximum(0,1-abs(along-i))*tail
    for i in range(4):
        halve(w, 'Thigh'+str(i), 'Knee'+str(i), 'Shin'+str(i))
        halve(w, 'Rump' if i >= 2 else 'Chest', 'Hip'+str(i), 'Thigh'+str(i))
    halve(w, 'Chest', 'Neck', 'Head')
    # The tail was cut straight off the rump. Let the two run into each other.
    croup = cKDTree(rest[tail]).query(rest)[0]
    dock = np.where(tail, 0, .5*ramp(croup,.034,.002)*ramp(rest[:,2],-.075,-.105))
    w['TailRoot'] += w['Rump']*2*dock
    w['Rump'] = w['Rump']*(1-2*dock)
    dock = np.where(tail, ramp(cKDTree(rest[~tail & (rest[:,2] < -.05)]).query(rest)[0],.026,.002), 0)
    w['TailRoot'] += w['Tail0']*dock
    w['Tail0'] = w['Tail0']*(1-dock)
    # The ring is one piece of cloth. The ruff below follows it over five
    # centimetres. The fur of the cheeks gives a little where it rests on it.
    ring = wrap_of(rest, uv, tris, image, scarf_start)
    near = cKDTree(rest[ring]).query(rest)[0]
    # The nape stretches furthest when the skull tips back, so it spreads
    # that over the whole of the withers.
    withers = ramp(rest[:,1],.235,.275)*ramp(rest[:,2],.10,.04)
    ruff = ramp(near,.052+.044*withers,.004)
    w['Neck'] += w['Chest']*ruff
    w['Chest'] = w['Chest']*(1-ruff)
    cheek = .55*ramp(near,.020,.002)*ramp(rest[:,2],.165,.135)
    w['Neck'] += w['Head']*cheek
    w['Head'] = w['Head']*(1-cheek)
    for key in w:
        w[key] = np.where(ring, 0, w[key])
    w['Neck'] = np.where(ring, 1, w['Neck'])
    weights = np.stack(list(w.values()), axis=1)
    # Ease out from under the wrap, then drape straight down. Only the
    # scarf chain influences this island, including the backs of the knots.
    cloth = rest[scarf_start:]
    drop = np.maximum(0, .233-cloth[:,1])
    cloth += ramp(drop,0,.032)[:,None]*[.013,0,.026]
    cloth[:,1] -= .59*drop
    root = ramp(cloth[:,1],.193,.225)
    fringe = ramp(cloth[:,1],.200,.173)
    weights[scarf_start:] = 0
    for name,amount in [('Scarf',root),('ScarfHem',1-root-fringe),('Fringe',fringe)]:
        weights[scarf_start:,list(bones).index(name)] = amount
    assert np.allclose(weights.sum(axis=1), 1, atol=1e-4) and weights.min() >= -1e-6
    coat = tris[(tris < scarf_start).all(axis=1)]
    weights[:scarf_start] = fit_skin(rest[:scarf_start], coat, weights[:scarf_start], list(bones))
    joints = np.argsort(-weights, axis=1)[:,:4]
    weights = np.take_along_axis(weights, joints, axis=1)
    lost = 1-weights.sum(axis=1)
    print('fifth influence: at most %.3f, above 0.05 on %d vertices' % (lost.max(), (lost > .05).sum()))
    weights /= weights.sum(axis=1, keepdims=True)
    joints[weights == 0] = 0

    # Tuck the painted lash line under the moving lid, preserving the
    # muzzle and bridge. The fur above and below the socket moves inward
    # as the eye relaxes, covering the base of the folded eyelids.
    closure = np.zeros_like(rest)
    socket = ramp(abs(abs(rest[:,0])-.041),.030,.020)
    socket *= ramp(abs(rest[:,1]-.343),.025,.018)*ramp(rest[:,2],.172,.188)
    closure[:,2] = -.005*socket
    closure[:,1] = fold(rest[:,0], rest[:,1])*ramp(rest[:,2],.17,.19)
    # Check the midline on the sculpt itself, independently of the lid strips.
    bridge = (abs(rest[:,0]) < .01) & (rest[:,2] > .19) & (abs(rest[:,1]-.33) < .035)
    if not bridge.any() or np.any(closure[bridge]):
        raise ValueError("Blink deforms the nose bridge or the landmarks have moved")
    return rest, joints, weights, closure


def embroidery(atlas, uv, rest, tris):
    # A narrow Fair Isle border in the original yarn. Project the repeat
    # across UV seams in millimetres, retaining the painted stitch shading.
    pixels = np.array(atlas)
    for tri in tris:
        xy = uv[tri]*[2048,2016]-.5
        a,b,c = xy
        basis = np.array([a-c,b-c])
        if abs(np.linalg.det(basis)) < .01:
            continue
        left, top = np.maximum(0, np.floor(xy.min(0)).astype(int))
        right, bottom = np.minimum([2047,2015], np.ceil(xy.max(0)).astype(int))
        v,u = np.mgrid[top:bottom+1,left:right+1]
        s,t = (np.stack([u.ravel(),v.ravel()],1)-c).dot(np.linalg.inv(basis)).T
        keep = (s>=-.04)&(t>=-.04)&(s+t<=1.04)
        x,y,z = (np.stack((s,t,1-s-t),1)[keep] @ rest[tri]*1000).T
        across = .85*x-.53*z+32
        row = y-209-.14*across
        diamond = abs((across+7)%14-7)+abs(row)
        ivory = ramp(diamond,6.5,4.8)
        gold = ramp(abs(abs(row)-9),2.0,.7)
        ix = v.ravel()[keep],u.ravel()[keep]
        base = pixels[ix].astype(float)
        tone = np.clip(base[:,0:1]/162,.56,1.13)
        yarn = ivory[:,None]*[255,235,192]+gold[:,None]*[255,180,68]
        pixels[ix] = np.clip(base*(1-ivory-gold)[:,None]+tone*yarn,0,255)
    atlas.paste(Image.fromarray(pixels))


def fold(x, y):
    u = np.clip((abs(x)-.044)/.027,-1,1)
    centre = .341-.006*u*u+.003*u
    path = ramp(abs(x),.012,.027)*ramp(abs(x),.071,.053)
    path *= ramp(y,.305,.322)*ramp(y,.392,.365)
    return (centre-y)*.60*path


def eyelids():
    # Build two sliding folds over each eye. Use the sculpt as a depth map
    # and borrow fur from the brow and cheek for the inside of each fold.
    # Both meet at the crease, with the upper lid overlapping the lower.
    from scipy.interpolate import PchipInterpolator
    skin = np.asarray(faces)
    triangles = np.asarray(points)[skin]
    front = (triangles[:, :, 2].min(1) > .157) & (triangles[:, :, 1].max(1) > .305)
    triangles = triangles[front]
    coords = np.asarray(tex)[skin[front]]
    low, high = triangles.min(1), triangles.max(1)

    def surface(x, y):
        keep = (low[:, 0] <= x) & (high[:, 0] >= x) & (low[:, 1] <= y) & (high[:, 1] >= y)
        depth, colour = 0, None
        for k in keep.nonzero()[0]:
            a, b, c = triangles[k]
            basis = np.array([a-c, b-c]).T[:2]
            if abs(np.linalg.det(basis)) < 1e-11:
                continue
            l, r = np.linalg.solve(basis, [x, y]-c[:2])
            w = np.array([l, r, 1-l-r])
            z = w @ triangles[k, :, 2]
            if w.min() >= -1e-6 and z > depth:
                depth = z
                colour = atlas.getpixel(tuple((w @ coords[k] * 2048).astype(int)))
        assert depth > .16
        return depth, np.array(colour, float)

    # Inner canthus, round upper arch and upswept outer corner, in mm.
    knots = [16, 19, 23, 29, 36, 43, 50, 56, 61, 66, 70]
    boundaries = PchipInterpolator(knots, np.array([
        [333, 342, 350, 357, 361, 363, 362, 359, 354, 348, 345],
        [332, 325, 324, 323, 323, 324, 325, 328, 333, 340, 345],
        [332, 332, 335, 338, 341, 343, 343, 342, 340, 340, 343]
    ]).T)
    count = 36
    for eye, sign in enumerate((-1, 1)):
        # The strips occupy the unused hem after the uniform colour swatches.
        for row, direction in enumerate((1, -1)):
            left = 416+384*(eye*2+row)
            start = len(points)
            bands = 10
            for i in range(count+1):
                u = i/count
                x = sign*(.016+.054*u)
                top, bottom, seam = boundaries(abs(x)*1000)*.001
                rim = top if row == 0 else bottom
                width = np.sin(np.pi*u)**.65
                outer = rim + direction*.0036
                inner = seam - direction*.00072*width
                # Texture follows the natural grain across the socket. The
                # crease gets a separate UV island to keep the hem out of it.
                for j in range(10):
                    xx = x+sign*(j-5)*.00015
                    fur = [surface(xx, rim+direction*(.0029+.00105*k))[1] for k in range(9)]
                    for h in range(32):
                        age = h/31
                        a = 7.99*(1-age)
                        col = (1-a%1)*fur[int(a)]+(a%1)*fur[int(a)+1]
                        ivory = np.array([218, 142, 74]) if row else np.array([232, 155, 84])
                        mix = (.06+.44*age) if row else (.09+.58*age)
                        col = ((1-mix)*np.maximum(col, [121, 73, 45])+mix*ivory)*(1-.32*age**4)
                        atlas.putpixel((left+i*10+j, 2016+h),tuple(np.rint(col).astype(int)))
                for j in range(bands+1):
                    v = min(j, bands-2)/(bands-2)
                    rest_y = outer+(rim-outer)*v
                    y = outer+(inner-outer)*v
                    contracted = y + fold(x, y)
                    line = j == bands
                    if line:
                        rest_y -= direction*.0011*width
                        contracted -= direction*(.0020 if row == 0 else .00065)*width
                    z = surface(x, y)[0]
                    edge = ramp(v, 0, .28)*ramp(width, 0, .22)
                    # Round the cornea and bury the join under the surrounding fur.
                    rest_z = surface(x, rest_y)[0]-.0027+.00115*edge
                    end_z = z-.0016+edge*(.0053+.001*np.sin(v*np.pi))
                    if row == 0:
                        end_z += v*.00135*edge
                    if line:
                        rest_z += .0001
                        end_z += .0006
                    points.append((x, rest_y, rest_z))
                    blink.append((0, contracted-rest_y, end_z-rest_z))
                    norms.append(unit(np.array([sign*(u-.14)*.78, direction*(.25-.44*v), 1.])))
                    tex.append((120/2048,2032/2048) if j>=bands-1 else
                               ((left+5+i*10)/2048, (2019+22*v)/2048))
                    joints.append([list(bones).index('Head'),0,0,0])
                    weights.append([1,0,0,0])
                    if i and j and j != bands-1:
                        b = len(points)-1
                        a = b-bands-1
                        for tri in ((a-1,b-1,b),(a-1,b,a)):
                            faces.append(tri if sign*direction>0 else tri[::-1])


def details():
    # Small UV swatches in the hem of the coat atlas. All details share the skin.
    swatches = ['#fffdf5','#592032','#28132a','#ed6977','#ffa89b','#b51238','#fa3942','#ffd666']
    draw = ImageDraw.Draw(atlas)
    draw.rectangle((1968,2016,2015,2047), fill='#d79657')
    for i, col in enumerate(swatches):
        draw.rectangle((i*48,2016,i*48+47,2047), fill=col)

    def oval(name, pos, radius, colour, steps=16, bands=8):
        start = len(points)
        for i in range(bands+1):
            lat = np.pi*(i/bands-.5)
            for j in range(steps):
                a = 2*np.pi*j/steps
                direction = np.array([np.sin(a)*np.cos(lat),np.sin(lat),np.cos(a)*np.cos(lat)])
                points.append(pos+direction*radius)
                norms.append(unit(direction/radius))
                tex.append(((colour*48+24)/2048,2032/2048))
                joints.append([list(bones).index(name),0,0,0])
                weights.append([1,0,0,0])
                blink.append([0,0,0])
                k = start+i*steps+j
                l = start+i*steps+(j+1)%steps
                if i < bands:
                    if i: faces.append((k+steps,l,k))
                    if i+1 < bands: faces.append((k+steps,l+steps,l))
    eyelids()
    for i, sign in enumerate((-1,1)):
        # Shallow catchlights sit on the iris rather than projecting from it.
        name = 'Eye'+str(i)
        oval(name, (sign*.036-.002,.348,.209 if sign<0 else .2067), (.0028,.0031,.00165), 0, 12, 6)
        oval(name, (sign*.035+.003,.338,.21 if sign<0 else .2078), (.0011,.0012,.0011), 0, 8, 5)
    # The upper lip stays at the join of the two muzzle pads. The dark
    # recess and tongue taper towards the chin instead of protruding.
    oval('Mouth', (0,.287,.2286), (.014,.011,.005), 1)
    oval('Mouth', (0,.288,.2294), (.0125,.0095,.00485), 2)
    oval('Tongue', (0,.280,.231), (.0095,.004,.0039), 3)
    oval('Tongue', (-.001,.280,.2337), (.005,.002,.0019), 4, 12, 6)

    # The play ball shares the skin. Wind a pair of wool bands around a red core,
    # each with a different axis, and put gold thread between the cream wraps.
    center = np.array([0,.208,0])
    oval('Yarn', center, (.038,)*3, 5, 24, 14)
    wraps = len(faces)
    for group, spin in enumerate([.28,2.1]):
        axis = unit(np.array([np.cos(spin),np.sin(spin),.42-group*.7]))
        side = unit(np.cross(axis,[0,0,1]))
        up = np.cross(axis,side)
        for index in range(-4,5):
            start = len(points)
            depth = index*.0046
            radius = np.sqrt((.038+.0014*group)**2-depth**2)
            colour = 7 if index==0 else 0 if abs(index)==2 else 6 if index%2 else 5
            for j in range(24):
                a = np.pi*j/12
                out = np.cos(a)*side+np.sin(a)*up
                for k in range(5):
                    b = np.pi*2*k/5
                    n = np.cos(b)*out+np.sin(b)*axis
                    points.append(center+axis*depth+out*radius+.00265*n)
                    norms.append(n)
                    tex.append(((colour*48+24)/2048,2032/2048))
                    joints.append([list(bones).index('Yarn'),0,0,0])
                    weights.append([1,0,0,0])
                    blink.append([0,0,0])
                    def v(u,t):
                        return start+(u%24)*5+t%5
                    # The exporter reflects Z. Wind the strands like the core
                    # so the outside of the wool survives back-face culling.
                    faces.extend([(v(j,k),v(j,k+1),v(j+1,k)),(v(j,k+1),v(j+1,k+1),v(j+1,k))])
    winding = np.asarray(faces[wraps:])
    a, b, c = np.asarray(points)[winding].transpose(1, 0, 2)
    assert np.all(np.sum(np.cross(b-a, c-a)*np.asarray(norms)[winding].mean(axis=1), axis=1) < 0)


def write():
    assert np.allclose(np.linalg.norm(norms, axis=1), 1)
    assert np.allclose(np.sum(weights, axis=1), 1)
    assert len(points) == len(norms) == len(tex) == len(weights) == len(joints) < 65536
    assert len(bones) <= 256 and np.max(joints) < len(bones)
    assert np.max(faces) < len(points)
    buf=bytearray()
    views,accessors,nodes=[],[],[]
    def view(data):
        views.append(dict(buffer=0,byteOffset=len(buf),byteLength=len(data)))
        buf.extend(data)
        buf.extend(b'\0'*(-len(buf)%4))
        return len(views)-1
    def acc(values,kind,dtype='<f4',bounds=False):
        a=np.array(values,dtype=dtype)
        item=dict(bufferView=view(a.tobytes()),componentType={'<f4':5126,'<u2':5123,'u1':5121}[dtype],
                  type=kind,count=len(a))
        if bounds:item.update(min=a.min(axis=0).tolist(),max=a.max(axis=0).tolist())
        accessors.append(item)
        return len(accessors)-1
    mirror=[1,1,-1]
    inverse=[]
    for name,(p,parent) in bones.items():
        t=p-bones[parent][0] if parent else p
        if parent:nodes[list(bones).index(parent)].setdefault('children',[]).append(len(nodes))
        nodes.append(dict(name=name,translation=(t*mirror).tolist()))
        m=np.eye(4)
        m[3,:3]=-p*mirror
        inverse.append(m)
    skin=dict(joints=list(range(len(bones))),skeleton=0,inverseBindMatrices=acc(inverse,'MAT4'))
    nodes.append(dict(name='Tabby',mesh=0,skin=0))
    attr=dict(POSITION=acc(np.array(points)*mirror,'VEC3',bounds=True),NORMAL=acc(np.array(norms)*mirror,'VEC3'),
              TEXCOORD_0=acc(tex,'VEC2'),JOINTS_0=acc(joints,'VEC4','u1'),WEIGHTS_0=acc(weights,'VEC4'))
    left=np.array(points)[:,0:1]<0
    lids=[np.array(blink)*mask for mask in (left,~left)]
    primitive=dict(attributes=attr,indices=acc(np.ravel(faces),'SCALAR','<u2'),material=0,
                   targets=[dict(POSITION=acc(lid*mirror,'VEC3',bounds=True)) for lid in lids])
    image=BytesIO()
    atlas.save(image,format='JPEG',quality=95,subsampling=0)
    doc=dict(asset=dict(version='2.0',generator='Cabaret / shopcat'),scene=0,scenes=[dict(nodes=[0,len(bones)])],
             nodes=nodes,skins=[skin],meshes=[dict(name='Tabby',primitives=[primitive],weights=[0,0],extras=dict(targetNames=['LidLeft','LidRight']))],
             materials=[dict(name='Winter coat',pbrMetallicRoughness=dict(baseColorTexture=dict(index=0),metallicFactor=0,roughnessFactor=.84))],
             textures=[dict(source=0)], images=[dict(bufferView=view(image.getvalue()),mimeType='image/jpeg')],
             accessors=accessors,bufferViews=views,buffers=[dict(byteLength=len(buf))])
    raw=json.dumps(doc,separators=(',',':')).encode()
    raw+=b' '*(-len(raw)%4)
    path=Path(__file__).resolve().parents[2]/'Mod/Grounds/StallCat.glb'
    path.write_bytes(struct.pack('<4sIII4s',b'glTF',2,28+len(raw)+len(buf),len(raw),b'JSON')
                     +raw+struct.pack('<I4s',len(buf),b'BIN\0')+buf)
    print(path,len(bones),'bones',len(points),'vertices',len(faces),'triangles')


if __name__ == '__main__':
    positions, normals, uv, triangles, source = load()
    positions, normals, uv, triangles = refine(positions, normals, uv, triangles)
    positions, normals, uv, triangles, scarf_start = separate_scarf(positions, normals, uv, triangles)
    rest, indices, values, closure = fit(positions, triangles, scarf_start, uv, source)
    atlas = Image.new('RGB', (2048, 2048))
    atlas.paste(source.resize((2048,2016), Image.Resampling.LANCZOS))
    embroidery(atlas, uv, rest, triangles[triangles[:,0]>=scarf_start])
    points, norms, tex = list(rest), list(normals), list(uv*[1,2016/2048])
    faces, joints, weights = list(triangles[:,::-1]), list(indices), list(values)
    blink = list(closure)
    details()
    write()
