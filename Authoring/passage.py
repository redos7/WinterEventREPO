"""The service stair mouths, shared by the drift mesh and the estate export."""
# Entrance, direction, width. Only the first 6.9 metres need a cut in the base.
STAIRS = [((-23.9, -24.3), (1, 0)), ((-5.76, -42.7), (0, 1))]
HALF = 1.08
CUTS = [[round(x - dz*HALF, 3), round(z - dx*HALF, 3),
         round(x + dx*6.9 + dz*HALF, 3), round(z + dz*6.9 + dx*HALF, 3)]
        for (x, z), (dx, dz) in STAIRS]


def cut_drifts(part):
    """Ease the banks down to the plain and remove triangles across the stairwells."""
    vertices = part['vertices']
    changed = set()
    for i, (x, y, z) in enumerate(vertices):
        distance = min(max(a-x, x-c, b-z, z-d) for a,b,c,d in CUTS)
        limit = round(-.36 + .54 * max(0, distance-.65), 4)
        if y > limit:
            vertices[i] = [x, limit, z]
            changed.add(i)
    keep = []
    for face in part['triangles']:
        xs,_,zs = zip(*(vertices[i] for i in face))
        if any(min(xs)<c and max(xs)>a and min(zs)<d and max(zs)>b for a,b,c,d in CUTS):
            for i in face:
                vertices[i][1] = -.36
                changed.add(i)
        else:
            keep.append(face)
    part['triangles'] = keep
    from snow_caps import smooth_normals
    normals = smooth_normals(vertices, keep)
    for face in keep:
        if changed.intersection(face):
            for i in face:
                part['normals'][i] = normals[i]
