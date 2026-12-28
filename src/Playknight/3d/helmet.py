# The Playknight helmet in 3D. Same plates as src/Art.cs, given depth, bevels, worn metal and real light.
# blender -b --factory-startup -P helmet.py -- logo <out.png> [size] [samples]      see render.py for the animation
import bpy, bmesh, math, random, sys
from mathutils import Vector
S = 100.0
def pts(s): return [tuple(float(v) for v in p.split(',')) for p in s.replace('M', '').replace('L', '').replace('Z', '').split()]

# ---------- depth: how far each plate stands out of the board, in board units
def shell(x, y): u = (x - 256) / 250; v = (y - 270) / 250; return 150 * (1 - 0.9 * u * u) - 30 * v * v
def domez(x, y, e=0): r = 1 - ((x - 256) / 176) ** 2 * .93 - ((y - 262) / 196) ** 2 * .93; return 28 + e + 142 * math.sqrt(max(0.0, r))
def ridge(x, top, fall): return top - abs(x - 256) * fall
def line(x, y, ax, ay, bx, by): L = math.hypot(bx - ax, by - ay); return ((bx - ax) * (y - ay) - (by - ay) * (x - ax)) / L     # signed distance from a line

PLATES = {
 # name: (outline, depth, thickness, bevel, material, joined across the middle, part)
 'lame3': ('392,418 500,402 510,470 442,486 372,462', lambda x, y: 26 + (y - 400) * .34 - (x - 400) * .42, 16, 5, 'lacquer', 0, 'back'),
 'lame2': ('398,350 488,330 504,396 438,416 386,410', lambda x, y: 34 + (y - 335) * .34 - (x - 400) * .42, 16, 5, 'lacquer', 0, 'back'),
 'lame1': ('404,284 470,262 490,324 432,346 396,342', lambda x, y: 42 + (y - 270) * .34 - (x - 400) * .42, 16, 5, 'lacquer', 0, 'back'),
 'wing': ('398,166 446,150 486,176 480,248 448,276 406,262', lambda x, y: 62 + (x - 398) * .55, 18, 6, 'armor', 0, 'back'),
 'wingIn': ('416,184 444,174 466,188 462,236 442,254 418,246', lambda x, y: 72 + (x - 398) * .55, 12, 4, 'ember', 0, 'back'),
 'dome': ('256,84 284,86 312,93 338,105 362,122 383,146 398,176 406,204 410,232 404,262 256,250', lambda x, y: domez(x, y), 14, 4, 'armor', 0, 'back'),
 'rib1': ('284,88 308,108 328,134 344,170 353,206 356,246 340,246 337,208 329,174 314,140 296,112 270,85', lambda x, y: domez(x, y, 7), 14, 3, 'steel', 0, 'back'),
 'rib2': ('338,106 362,134 380,166 391,208 396,250 382,250 377,208 366,170 350,138 324,99', lambda x, y: domez(x, y, 7), 14, 3, 'steel', 0, 'back'),
 'crown': ('256,82 265,83 265,250 256,250', lambda x, y: domez(x, y, 12), 16, 3, 'steel', 1, 'back'),
 'visor': ('256,262 302,250 412,244 406,326 322,344 256,340', lambda x, y: shell(x, y) - 52, 10, 1, 'void', 1, 'back'),
 'cheek': ('404,286 424,306 412,398 352,462 318,474 330,372 322,336 392,320', lambda x, y: shell(x, y) - 14 - max(0, x - 385) * .8, 18, 6, 'steel', 0, 'jaw'),
 'cheekFace': ('396,322 408,316 398,390 346,446 336,450 346,374 340,346', lambda x, y: shell(x, y) + 2 - max(0, x - 385) * .6, 16, 6, 'armor', 0, 'jaw'),
 'mask': ('256,318 294,330 324,336 332,372 320,468 292,492 256,500', lambda x, y: ridge(x, 178, .62) - max(0, y - 440) * .35, 20, 6, 'armor', 1, 'jaw'),
 'nose': ('256,312 278,326 284,362 256,378', lambda x, y: ridge(x, 204, 1.0) - max(0, 330 - y) * .5, 24, 4, 'steel', 1, 'jaw'),
 'vent1': ('290,378 322,368 321,381 289,392', lambda x, y: ridge(x, 180.5, .62), 6, 0, 'slot', 0, 'jaw'),
 'vent2': ('288,402 319,391 317,405 287,416', lambda x, y: ridge(x, 180.5, .62), 6, 0, 'slot', 0, 'jaw'),
 'vent3': ('286,426 315,414 313,428 285,440', lambda x, y: ridge(x, 180.5, .62), 6, 0, 'slot', 0, 'jaw'),
 'chin': ('256,452 300,474 290,490 256,478', lambda x, y: ridge(x, 188, .62) - max(0, y - 440) * .35, 18, 4, 'ember', 1, 'jaw'),
 'brow': ('256,236 296,232 420,214 426,250 398,272 304,274 256,304', lambda x, y: shell(x, y) + 14 + (y - 214) * .32, 26, 6, 'armor', 0, 'brow'),
 'finSmall': ('300,214 346,190 446,166 408,204 352,218 304,238', lambda x, y: 206 - (x - 256) * .30, 12, 4, 'flame', 0, 'crest'),
 'fin': ('256,226 276,166 322,112 468,14 430,98 344,170 296,206 270,240 256,248', lambda x, y: 246 - (x - 256) * .26 - max(0, -line(x, y, 262, 244, 430, 98)) * .42, 14, 3, 'flame', 0, 'crest'),
 'finLow': ('256,248 270,240 296,206 344,170 430,98 410,142 342,196 300,232 272,262 256,268', lambda x, y: 246 - (x - 256) * .26 - max(0, line(x, y, 262, 244, 430, 98)) * .75, 14, 3, 'flame', 0, 'crest'),
 'gem': ('256,132 280,176 272,232 256,256', lambda x, y: ridge(x, 276, .8) - abs(y - 190) * .12, 26, 4, 'steel', 1, 'crest'),
 'gemIn': ('256,156 268,180 264,220 256,234', lambda x, y: ridge(x, 290, 1.1) - abs(y - 190) * .2, 14, 3, 'crystal', 1, 'crest'),
 'eye': ('288,322 312,300 402,274 394,297 352,311 306,322', lambda x, y: shell(x, y) - 36, 10, 2, 'eye', 0, 'eyes'),
}
RIVETS = [('brow', 'steel', 5, [(318, 240), (352, 235), (386, 231), (410, 232)]), ('cheek', 'armor', 4.4, [(414, 312), (405, 394), (356, 454)]), ('wing', 'steel', 4.4, [(408, 172), (445, 159), (477, 182), (472, 244), (446, 267)]),
          ('lame1', 'steel', 3.8, [(474, 276), (482, 306)]), ('lame2', 'steel', 3.8, [(488, 346), (495, 380)]), ('lame3', 'steel', 3.8, [(494, 418), (500, 454)])]
CORDS = [('lame1', 'lame2', [(414, 334, 424, 366), (430, 332, 439, 362), (446, 328, 455, 358), (462, 322, 471, 352)]), ('lame2', 'lame3', [(406, 402, 408, 434), (424, 404, 427, 434), (442, 402, 446, 430), (460, 396, 465, 426), (478, 391, 484, 421)])]

# ---------- materials
def nodes(name):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; t.nodes.clear(); o = t.nodes.new('ShaderNodeOutputMaterial'); b = t.nodes.new('ShaderNodeBsdfPrincipled'); t.links.new(b.outputs[0], o.inputs[0]); return m, t, b
def add(t, kind, **kw):
    n = t.nodes.new(kind)
    for k, v in kw.items():
        if k.startswith('i_'): n.inputs[int(k[2:]) if k[2:].isdigit() else k[2:].replace('_', ' ')].default_value = v
        else: setattr(n, k, v)
    return n
def ramp(t, src, *stops):
    r = t.nodes.new('ShaderNodeValToRGB'); e = r.color_ramp.elements
    while len(e) < len(stops): e.new(0.5)
    for q, (p, c) in zip(e, stops): q.position = p; q.color = (c, c, c, 1) if isinstance(c, (int, float)) else (*c, 1)
    t.links.new(src, r.inputs[0]); return r.outputs[0]
def math_(t, op, a, b=None, clamp=True):
    n = add(t, 'ShaderNodeMath', operation=op, use_clamp=clamp)
    for i, v in enumerate((a, b)):
        if v is None: continue
        if isinstance(v, (int, float)): n.inputs[i].default_value = v
        else: t.links.new(v, n.inputs[i])
    return n.outputs[0]
def mixc(t, f, a, b):
    n = add(t, 'ShaderNodeMix', data_type='RGBA'); t.links.new(f, n.inputs[0]) if not isinstance(f, (int, float)) else setattr(n.inputs[0], 'default_value', f)
    for i, v in ((6, a), (7, b)):
        if isinstance(v, tuple): n.inputs[i].default_value = (*v, 1)
        else: t.links.new(v, n.inputs[i])
    return n.outputs[2]
# Painted metal that has seen battle: bare steel on the edges, long scratches, grime in the corners, uneven shine.
def worn(name, paint, metal, rough, bare=(.42, .44, .48), wear=1.0, coat=0.0, grad=None, grain=1.0, bright=1.0):
    m, t, b = nodes(name); g = add(t, 'ShaderNodeNewGeometry'); tc = add(t, 'ShaderNodeTexCoord'); P = tc.outputs['Object']
    bev = add(t, 'ShaderNodeBevel', samples=6); bev.inputs['Radius'].default_value = .055
    dot = add(t, 'ShaderNodeVectorMath', operation='DOT_PRODUCT'); t.links.new(bev.outputs[0], dot.inputs[0]); t.links.new(g.outputs['Normal'], dot.inputs[1]); edge = math_(t, 'SUBTRACT', 1.0, dot.outputs['Value'])
    big = add(t, 'ShaderNodeTexNoise'); big.inputs['Scale'].default_value = 3.2; big.inputs['Detail'].default_value = 9; big.inputs['Roughness'].default_value = .68; t.links.new(P, big.inputs['Vector'])
    fine = add(t, 'ShaderNodeTexNoise'); fine.inputs['Scale'].default_value = 26; fine.inputs['Detail'].default_value = 8; fine.inputs['Roughness'].default_value = .7; t.links.new(P, fine.inputs['Vector'])
    chips = math_(t, 'MULTIPLY', math_(t, 'MULTIPLY', edge, 9.0 * wear), ramp(t, fine.outputs[0], (.40, 0), (.60, 1)))
    lines = None
    for rot, sc in ((.5, 1.0), (-.85, 1.3), (1.3, .8)):
        mp = add(t, 'ShaderNodeMapping'); mp.inputs['Rotation'].default_value = (0, rot, 0); mp.inputs['Scale'].default_value = (.55 * sc, 1, 34 * sc); t.links.new(P, mp.inputs['Vector'])
        n = add(t, 'ShaderNodeTexNoise'); n.inputs['Scale'].default_value = 2.1; n.inputs['Detail'].default_value = 3; t.links.new(mp.outputs[0], n.inputs['Vector']); s = ramp(t, n.outputs[0], (.70, 0), (.735, 1)); lines = s if lines is None else math_(t, 'MAXIMUM', lines, s)
    lines = math_(t, 'MULTIPLY', lines, ramp(t, big.outputs[0], (.42, 0), (.58, 1)))
    ao = add(t, 'ShaderNodeAmbientOcclusion', samples=6); ao.inputs['Distance'].default_value = .45; dirt = ramp(t, ao.outputs['AO'], (.25, 1), (.85, 0))
    base = paint
    if grad:
        sep = add(t, 'ShaderNodeSeparateXYZ'); t.links.new(P, sep.inputs[0]); ln = add(t, 'ShaderNodeVectorMath', operation='LENGTH'); cb = add(t, 'ShaderNodeCombineXYZ'); t.links.new(sep.outputs[0], cb.inputs[0]); t.links.new(sep.outputs[2], cb.inputs[2]); t.links.new(cb.outputs[0], ln.inputs[0]); base = ramp(t, math_(t, 'DIVIDE', ln.outputs['Value'], 2.95), *grad)
    shade = mixc(t, ramp(t, big.outputs[0], (.35, 0), (.7, 1)), base, mixc(t, .32 * grain, base, (0.0, 0.0, 0.0)))
    col = mixc(t, math_(t, 'MULTIPLY', dirt, .85), shade, (.012, .011, .012)); hurt = math_(t, 'MAXIMUM', chips, math_(t, 'MULTIPLY', lines, .75 * wear)); col = mixc(t, hurt, col, bare)
    t.links.new(col, b.inputs['Base Color'])
    mt = add(t, 'ShaderNodeMix', data_type='FLOAT'); t.links.new(hurt, mt.inputs[0]); mt.inputs[2].default_value = metal; mt.inputs[3].default_value = 1; t.links.new(mt.outputs[0], b.inputs['Metallic'])
    r = add(t, 'ShaderNodeMapRange'); t.links.new(fine.outputs[0], r.inputs[0]); r.inputs[1].default_value = .3; r.inputs[2].default_value = .7; r.inputs[3].default_value = rough - .09 * grain; r.inputs[4].default_value = rough + .16 * grain; t.links.new(math_(t, 'ADD', r.outputs[0], math_(t, 'MULTIPLY', dirt, .3)), b.inputs['Roughness'])
    h = math_(t, 'ADD', math_(t, 'MULTIPLY', fine.outputs[0], .25 * grain * grain), math_(t, 'MULTIPLY', hurt, -.8, False), False); bp = add(t, 'ShaderNodeBump'); bp.inputs['Strength'].default_value = .28; bp.inputs['Distance'].default_value = .02; t.links.new(h, bp.inputs['Height']); t.links.new(bev.outputs[0], bp.inputs['Normal']); t.links.new(bp.outputs[0], b.inputs['Normal'])
    b.inputs['Coat Weight'].default_value = coat; b.inputs['Coat Roughness'].default_value = .12; return m
def flat(name, c, rough=.5, metal=0.0, emit=None, power=0.0):
    m, t, b = nodes(name); b.inputs['Base Color'].default_value = (*c, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal
    if emit: b.inputs['Emission Color'].default_value = (*emit, 1); b.inputs['Emission Strength'].default_value = power
    return m
def materials():
    fire = [(0.0, (.75, .004, .05)), (.36, (.95, .035, .012)), (.68, (1.0, .16, .006)), (1.0, (1.0, .46, .02))]
    return dict(armor=worn('armor', (.70, .77, .88), .72, .25, coat=.3, grain=.7), steel=worn('steel', (.17, .20, .28), .92, .25, grain=.8), lacquer=worn('lacquer', (.030, .042, .085), .55, .24, coat=.6),
        ember=worn('ember', (.50, .035, .012), .8, .28, coat=.4), flame=worn('flame', None, .92, .24, bare=(.95, .62, .30), wear=.6, coat=.5, grad=fire, grain=.3), void=flat('void', (.004, .004, .006), .35), slot=flat('slot', (.003, .002, .002), .9, 0, (1, .05, .004), .006),
        cord=flat('cord', (.42, .012, .02), .75), crystal=flat('crystal', (.7, .01, .03), .06, 0, (1, .008, .02), .9), eye=eye_material(), pad=pad_material())
def eye_material():
    m, t, b = nodes('eye'); tc = add(t, 'ShaderNodeTexCoord'); sep = add(t, 'ShaderNodeSeparateXYZ'); t.links.new(tc.outputs['Object'], sep.inputs[0]); x = math_(t, 'DIVIDE', math_(t, 'ABSOLUTE', sep.outputs[0], None, False), 1.45)
    b.inputs['Base Color'].default_value = (0, 0, 0, 1); t.links.new(ramp(t, x, (.22, (1, .045, .004)), (.55, (1, .20, .01)), (1, (1, .52, .06))), b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = 1.6; return m
def pad_material():
    m, t, b = nodes('pad'); tc = add(t, 'ShaderNodeTexCoord'); sep = add(t, 'ShaderNodeSeparateXYZ'); t.links.new(tc.outputs['Object'], sep.inputs[0]); f = math_(t, 'ADD', math_(t, 'MULTIPLY', sep.outputs[0], .235, False), math_(t, 'ADD', math_(t, 'MULTIPLY', sep.outputs[2], -.12, False), .5, False))
    c = ramp(t, f, (0, (1, .012, .09)), (.5, (1, .14, .022)), (1, (1, .46, .0))); t.links.new(c, b.inputs['Base Color']); t.links.new(c, b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = .55; b.inputs['Roughness'].default_value = .22; b.inputs['Coat Weight'].default_value = .8; return m

# ---------- plates to meshes
def solid(name, outline, z, thick, bevel, mat, step=9.0, flip=False):
    bm = bmesh.new(); vs = [bm.verts.new((x, 0, y)) for x, y in outline]; f = bm.faces.new(vs); f.normal_update()
    r = bmesh.ops.extrude_face_region(bm, geom=[f]); back = [v for v in r['geom'] if isinstance(v, bmesh.types.BMVert)]
    for v in back: v.co.y = thick          # board: y here is distance away from the viewer
    if bevel:
        rim = [e for e in bm.edges if all(abs(v.co.y) < .001 for v in e.verts)]; bmesh.ops.bevel(bm, geom=rim, offset=min(bevel, thick * .45), segments=2, profile=.6, affect='EDGES', clamp_overlap=True)
    xs = [p[0] for p in outline]; ys = [p[1] for p in outline]
    for axis, lo, hi in ((0, min(xs), max(xs)), (2, min(ys), max(ys))):
        v = lo + step
        while v < hi - .5:
            co = [0, 0, 0]; no = [0, 0, 0]; co[axis] = v; no[axis] = 1; bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, dist=.01); v += step
    for v in bm.verts:
        x, y = v.co.x, v.co.z; d = z(x if x >= 256 else 512 - x, y) - v.co.y; px = (x - 256) / S; v.co = Vector((-px if flip else px, -d / S, (256 - y) / S))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    me.set_sharp_from_angle(angle=math.radians(32)); me.materials.append(mat); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); return o
def helmet(M):
    parts = {}; empt = {}
    for k in ('back', 'jaw', 'brow', 'crest', 'eyes'): e = bpy.data.objects.new('P_' + k, None); bpy.context.collection.objects.link(e); empt[k] = e; parts[k] = []
    def keep(o, k): o.parent = empt[k]; parts[k].append(o)
    for n, (s, z, th, bv, mat, joined, part) in PLATES.items():
        p = pts(s)
        if joined: keep(solid(n, p + [(512 - x, y) for x, y in reversed(p) if x > 256.01], z, th, bv, M[mat]), part)
        else:
            for fl in (False, True): keep(solid(n + ('L' if fl else ''), p, z, th, bv, M[mat], flip=fl), part)
    for n, mat, r, at in RIVETS:
        z, part = PLATES[n][1], PLATES[n][6]
        for x, y in at:
            for sx in (1, -1):
                bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=10, radius=r / S, location=(sx * (x - 256) / S, -(z(x, y) + 1) / S, (256 - y) / S)); o = bpy.context.object; o.scale.y = .6; bpy.ops.object.shade_smooth(); o.data.materials.append(M[mat]); keep(o, part)
    for a, b, at in CORDS:
        for x1, y1, x2, y2 in at:
            for sx in (1, -1):
                c = bpy.data.curves.new('cord', 'CURVE'); c.dimensions = '3D'; c.bevel_depth = .034; c.bevel_resolution = 4; s = c.splines.new('BEZIER'); s.bezier_points.add(1)
                za, zb = PLATES[a][1](x1, y1) + 1, PLATES[b][1](x2, y2) + 1
                for q, (x, y, z) in zip(s.bezier_points, ((x1, y1, za), (x2, y2, zb))): q.co = (sx * (x - 256) / S, -z / S, (256 - y) / S); q.handle_left_type = q.handle_right_type = 'VECTOR'
                s.bezier_points[0].handle_right_type = s.bezier_points[1].handle_left_type = 'FREE'; mid = max(za, zb) + 9
                s.bezier_points[0].handle_right = (sx * (x1 - 256) / S, -mid / S, (256 - (y1 * 2 + y2) / 3) / S); s.bezier_points[1].handle_left = (sx * (x2 - 256) / S, -mid / S, (256 - (y1 + y2 * 2) / 3) / S)
                c.materials.append(M['cord']); c.use_fill_caps = True; o = bpy.data.objects.new('cord', c); bpy.context.collection.objects.link(o); keep(o, 'back')
    return empt, parts

# ---------- stage
def lamp(name, at, look, size, power, color, sy=None):
    l = bpy.data.lights.new(name, 'AREA'); l.energy = power; l.color = color; l.size = size
    if sy: l.shape = 'RECTANGLE'; l.size_y = sy
    o = bpy.data.objects.new(name, l); o.location = at; o.rotation_euler = (Vector(look) - Vector(at)).to_track_quat('-Z', 'Y').to_euler(); bpy.context.collection.objects.link(o); return o
def lights():
    return dict(key=lamp('key', (-3.2, -6.0, 7.0), (0, -.6, .3), 1.5, 760, (1, .95, .90)), rimL=lamp('rimL', (-6.6, .5, .8), (0, -.9, 0), 1.0, 1700, (.10, .32, 1), 7), rimR=lamp('rimR', (6.6, .5, .2), (0, -.9, 0), 1.0, 1800, (1, .16, .02), 7),
        top=lamp('top', (0, -.5, 7.5), (0, -1, 0), 3, 420, (.75, .86, 1)), under=lamp('under', (0, -5.5, -5.5), (0, -1, -.6), 3.5, 28, (1, .16, .04)), strip=lamp('strip', (4.4, -7, 2.6), (0, 0, 0), .4, 90, (.8, .9, 1), 5),
        eyeL=lamp('eyeL', (-.95, -2.6, -.5), (-.75, -1.1, -.9), .5, 5, (1, .22, .03)), eyeR=lamp('eyeR', (.95, -2.6, -.5), (.75, -1.1, -.9), .5, 5, (1, .22, .03)))
def stage(w, h, samples, clear=True):
    s = bpy.context.scene; s.render.engine = 'CYCLES'; s.render.resolution_x = w; s.render.resolution_y = h; s.render.resolution_percentage = 100; s.render.film_transparent = clear; s.cycles.samples = samples; s.cycles.use_adaptive_sampling = True; s.cycles.adaptive_threshold = .02
    s.cycles.use_denoising = True; s.cycles.max_bounces = 6; s.cycles.sample_clamp_indirect = 6; s.view_settings.view_transform = 'Khronos PBR Neutral'; s.view_settings.exposure = -.1
    pr = bpy.context.preferences.addons['cycles'].preferences
    for kind in ('HIP', 'OPTIX', 'CUDA'):
        try:
            pr.compute_device_type = kind; pr.get_devices(); g = [d for d in pr.devices if d.type == kind]
            if g:
                for d in pr.devices: d.use = d.type == kind
                s.cycles.device = 'GPU'; print('rendering on', g[0].name); break
        except Exception as e: print(kind, e)
    wd = bpy.data.worlds.new('w'); s.world = wd; wd.use_nodes = True; t = wd.node_tree; bg = next(n for n in t.nodes if n.type == 'BACKGROUND'); tc = t.nodes.new('ShaderNodeTexCoord'); sp = t.nodes.new('ShaderNodeSeparateXYZ'); t.links.new(tc.outputs['Generated'], sp.inputs[0])
    t.links.new(ramp(t, math_(t, 'ADD', math_(t, 'MULTIPLY', sp.outputs[2], .5, False), .5), (0, (.02, .008, .012)), (.5, (.02, .028, .055)), (.72, (.10, .14, .24)), (1, (.03, .04, .08))), bg.inputs[0]); bg.inputs[1].default_value = .45
    c = bpy.data.cameras.new('cam'); o = bpy.data.objects.new('cam', c); bpy.context.collection.objects.link(o); s.camera = o; c.lens = 85; c.sensor_width = 36; return s, o
def fresh():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
def glow_pass(path, glow):
    "Only what shines, with everything else cut out of the picture."
    s = bpy.context.scene; n = s.cycles.samples; bg = next(q for q in s.world.node_tree.nodes if q.type == 'BACKGROUND'); w = bg.inputs[1].default_value; L = [o for o in bpy.data.objects if o.type == 'LIGHT' and not o.hide_render]; rest = [o for o in bpy.data.objects if o.type in ('MESH', 'CURVE') and o not in glow]
    s.cycles.samples = 12; bg.inputs[1].default_value = 0
    for o in L: o.hide_render = True
    for o in rest: o.is_holdout = True
    shoot(path)
    for o in L: o.hide_render = False
    for o in rest: o.is_holdout = False
    s.cycles.samples = n; bg.inputs[1].default_value = w
def shoot(path): bpy.context.scene.render.image_settings.file_format = 'PNG'; bpy.context.scene.render.image_settings.color_mode = 'RGBA'; bpy.context.scene.render.filepath = path; bpy.ops.render.render(write_still=True)

if __name__ == '__main__' and '--' in sys.argv:
    a = sys.argv[sys.argv.index('--') + 1:]
    if a and a[0] == 'logo':
        n = int(a[2]) if len(a) > 2 else 512; fresh(); s, cam = stage(n, n, int(a[3]) if len(a) > 3 else 64); M = materials(); _, parts = helmet(M); lights()
        cam.location = (0, -15.2, .06); cam.rotation_euler = (math.pi / 2, 0, 0); cam.data.lens = 36 * 13.4 / 5.45; shoot(a[1]); glow_pass(a[1].replace('.png', '-glow.png'), parts['eyes'] + [o for o in parts['crest'] if o.name.startswith('gemIn')])
