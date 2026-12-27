"""Refine the skin of the trunk and the legs against the cat's own poses.

build.py assigns weights by anatomy. That holds the shape in a stand, but a
folded thigh still pushed a corner of the rump out. Here every pose in
poses.npz (joint matrices sampled from the rig's habits) is skinned, smoothed
on the surface with the details of the bind pose put back (a delta mush), and
the weights are solved to come as close to that as four influences allow.
"""
from pathlib import Path

import numpy as np
from scipy.sparse import coo_matrix, diags

ROUNDS, SMOOTH, EVEN, RIDGE = 2, 18, 10, 2e-2


def simplex(x):
    # The nearest rows that are positive and add up to one.
    s = -np.sort(-x, axis=1)
    c = np.cumsum(s, 1)-1
    r = (s-c/np.arange(1, x.shape[1]+1) > 0).sum(1)
    return np.maximum(0, x-c[np.arange(len(x)), r-1, None]/r[:, None])


def four(w):
    keep = np.argsort(-w, axis=1, kind='stable')[:, :4]
    out = np.zeros_like(w)
    np.put_along_axis(out, keep, np.take_along_axis(w, keep, 1), 1)
    return out/out.sum(1)[:, None]


def fit_skin(rest, tris, weights, names):
    """rest, tris and weights of the coat without the loose cloth. Returns new weights."""
    data = np.load(Path(__file__).with_name('poses.npz'))
    assert list(data['joints']) == names, 'poses.npz belongs to another skeleton'
    poses = data['poses'].astype(float)
    points, ids = np.unique(rest.round(5), axis=0, return_inverse=True)
    ids = ids.ravel()
    first = np.zeros(len(points), int)
    first[ids[::-1]] = np.arange(len(rest))[::-1]
    points, start = rest[first], weights[first]
    faces = ids[tris]
    faces = faces[(faces[:, 0] != faces[:, 1]) & (faces[:, 1] != faces[:, 2]) & (faces[:, 0] != faces[:, 2])]
    a, b, c = faces.T
    links = coo_matrix((np.ones(6*len(faces)), (np.r_[a,b,c,b,c,a], np.r_[b,c,a,a,b,c])), shape=(len(points),)*2).tocsr()
    links = (links > 0).astype(float)
    degree = np.asarray(links.sum(1)).ravel()
    mean = (diags(1/np.maximum(1, degree)) @ links).tocsr()
    beside = np.array([links.indices[links.indptr[i]] if degree[i] else i for i in range(len(points))])

    def smooth(x, steps):
        for _ in range(steps):
            x = .4*x+.6*(mean @ x)
        return x

    def frames(x):
        q = x[faces]
        face = np.cross(q[:, 1]-q[:, 0], q[:, 2]-q[:, 0])
        n = np.zeros_like(x)
        for k in range(3):
            np.add.at(n, faces[:, k], face)
        n /= np.maximum(1e-12, np.linalg.norm(n, axis=1))[:, None]
        t = x[beside]-x
        t -= (t*n).sum(1)[:, None]*n
        t /= np.maximum(1e-12, np.linalg.norm(t, axis=1))[:, None]
        return np.stack([t, np.cross(n, t), n], axis=2)

    flat = smooth(points, SMOOTH)
    detail = np.einsum('vji,vj->vi', frames(flat), points-flat)

    def target(w, m):
        x = np.einsum('vb,bij,vj->vi', w, m[:, :, :3], points)+w @ m[:, :, 3]
        y = smooth(x, SMOOTH)
        return y+np.einsum('vij,vj->vi', frames(y), detail)

    def share(*kinds):
        return start[:, [i for i, x in enumerate(names) if x.startswith(kinds)]].sum(1)

    # Trunk and legs, up to the scarf and down to the wrists. The change
    # fades out over a few centimetres where it meets the rest.
    body = share('Rump', 'Loin', 'Chest', 'Hip', 'Thigh', 'Knee', 'Shin', 'Hock', 'TailRoot', 'Neck')
    free = (body > .995) & (share('Neck') < .97) & (points[:, 1] > .055)
    fade = np.clip((smooth(free.astype(float), 6)-.55)/.4, 0, 1)*free
    rows = np.where(fade > 0)[0]
    leg = np.array([x.startswith(('Hip', 'Thigh', 'Knee', 'Shin', 'Hock', 'Paw')) for x in names])
    right = np.array([x[-1:] in '13' for x in names])
    # Below the belly a leg is only a leg. The trunk and the other leg keep
    # out of it, except in the web between them.
    had = smooth(start, 4) > .02
    barred = (points[:, 1] < .125)[:, None] & ~leg[None] & ~had
    barred |= (abs(points[:, 0]) > .014)[:, None] & leg[None] & (right[None] != (points[:, 0] > 0)[:, None]) & ~had
    count = 10
    w = start
    for _ in range(ROUNDS):
        near = (w > .01).astype(float)
        for _ in range(5):
            near = np.maximum(near, (links @ near > 0).astype(float))
        near[barred] = 0
        pick = np.argsort(-(near[rows]*(1+w[rows])+1e-9*smooth(w, 20)[rows]), axis=1, kind='stable')[:, :count]
        use = np.take_along_axis(near[rows], pick, 1) > 0
        gram = np.zeros((len(rows), count, count))
        for m in poses:
            mm = m[pick]
            x = np.einsum('vcij,vj->vci', mm[..., :3], points[rows])+mm[..., 3]-target(w, m)[rows, None]
            gram += np.einsum('vci,vdi->vcd', x, x)
        gram *= 1e4/len(poses)
        gram += RIDGE*np.eye(count)
        old = np.take_along_axis(w[rows], pick, 1)
        step = np.linalg.eigvalsh(gram)[:, -1, None]
        z = y = np.where(use, old, 0)
        t = 1.
        for _ in range(400):
            q = np.where(use, y-(np.einsum('vcd,vd->vc', gram, y)-RIDGE*old)/step, -1e3)
            last, z = z, simplex(q)
            t, s = .5*(1+np.sqrt(1+4*t*t)), t
            y = z+(s-1)/t*(z-last)
        new = w.copy()
        fitted = np.zeros((len(rows), len(names)))
        np.put_along_axis(fitted, pick, z, 1)
        new[rows] = fade[rows, None]*fitted+(1-fade[rows, None])*w[rows]
        # Neighbours have to agree on their four joints, or the coat frays.
        for _ in range(EVEN):
            new = four(np.where(fade[:, None] > 0, .35*new+.65*(mean @ new), new))
        w = new
    w = np.where(fade[:, None] > 0, np.round(w*2048)/2048, start)
    w /= w.sum(1)[:, None]
    print('refined %d of %d points over %d poses' % (len(rows), len(points), len(poses)))
    return w[ids]
