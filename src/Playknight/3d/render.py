# The launch animation in 3D. blender -b --factory-startup -P render.py -- <folder> <width> <samples> <first> <last> <step> [color|glow|both]
import sys, os, math; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from helmet import *
from mathutils import Matrix, Euler
FPS, LENGTH, BITE = 60, 2.7, 1.55
cl = lambda v: max(0.0, min(1.0, v)); at = lambda t, a, b: cl((t - a) / (b - a)); out = lambda x: 1 - (1 - x) ** 3; inn = lambda x: x ** 3; smooth = lambda x: x * x * (3 - 2 * x)
def spring(x): c = 1.9; return 1 + (c + 1) * (x - 1) ** 3 + c * (x - 1) ** 2
def noise(i): v = math.sin(i * 127.1 + 31.7) * 43758.5453; return v - math.floor(v)
def bez(p0, p1, p2, p3, n=14): return [tuple((1 - k) ** 3 * a + 3 * (1 - k) ** 2 * k * b + 3 * (1 - k) * k * k * c + k ** 3 * d for a, b, c, d in zip(p0, p1, p2, p3)) for k in (i / n for i in range(n))]
def pad_mesh(mat):
    q = [(160, 128)]; seg = [((196, 128), (214, 142), (256, 142)), ((298, 142), (316, 128), (352, 128)), ((420, 128), (446, 214), (458, 306)), ((466, 370), (452, 400), (428, 400)), ((396, 400), (372, 352), (352, 336)), ((340, 326), (328, 324), (312, 324)), ((275, 324), (237, 324), (200, 324)), ((184, 324), (172, 326), (160, 336)), ((140, 352), (116, 400), (84, 400)), ((60, 400), (46, 370), (54, 306)), ((66, 214), (92, 128), (160, 128))]
    loop = []; p = (160, 128)
    for a, b, c in seg: loop += bez(p, a, b, c); p = c
    loops = [loop] + [[(cx + r * math.cos(k * math.pi / 16), cy + r * math.sin(k * math.pi / 16)) for k in range(32)] for cx, cy, r in ((168, 232, 34), (337, 194, 17), (301, 232, 17), (374, 232, 17), (337, 270, 17))]
    c = bpy.data.curves.new('pad', 'CURVE'); c.dimensions = '2D'; c.fill_mode = 'BOTH'; c.extrude = .20; c.bevel_depth = .09; c.bevel_resolution = 3; c.offset = -.07
    for l in loops:
        s = c.splines.new('POLY'); s.points.add(len(l) - 1); s.use_cyclic_u = True
        for v, (x, y) in zip(s.points, l): v.co = ((x - 256) / S, (262 - y) / S, 0, 1)
    o = bpy.data.objects.new('padc', c); bpy.context.collection.objects.link(o); bpy.context.view_layer.update(); me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(o); me.transform(Matrix.Rotation(math.pi / 2, 4, 'X')); me.materials.clear(); me.materials.append(mat); return me
def shards(me, mat):
    nx, ny = 8, 6; g = {}; n = 0
    for y in range(ny + 1):
        for x in range(nx + 1): g[x, y] = (40 + 432 * x / nx + ((noise(n) - .5) * 34 if 0 < x < nx else 0), 122 + 284 * y / ny + ((noise(n + 99) - .5) * 30 if 0 < y < ny else 0)); n += 1
    res = []; n = 0
    for y in range(ny):
        for x in range(nx):
            for h in range(2):
                tri = [g[x, y], g[x + 1, y], g[x + 1, y + 1]] if h == 0 else [g[x, y], g[x + 1, y + 1], g[x, y + 1]]; n += 1; bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0005); cx = sum(p[0] for p in tri) / 3; cy = sum(p[1] for p in tri) / 3
                for i in range(3):
                    a, b = tri[i], tri[(i + 1) % 3]; no = Vector((-(b[1] - a[1]), 0, -(b[0] - a[0]))); co = Vector(((a[0] - 256) / S, 0, (262 - a[1]) / S)); mid = Vector(((cx - 256) / S, 0, (262 - cy) / S))
                    if (mid - co).dot(no) > 0: no = -no
                    r = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, clear_outer=True, dist=.0001); ed = [e for e in r['geom_cut'] if isinstance(e, bmesh.types.BMEdge)]
                    if ed: bmesh.ops.holes_fill(bm, edges=ed, sides=0)
                if len(bm.faces) < 4: bm.free(); continue
                co = [v.co for v in bm.verts]; c = Vector([(min(v[i] for v in co) + max(v[i] for v in co)) / 2 for i in range(3)]); m2 = bpy.data.meshes.new('shard'); bm.to_mesh(m2); bm.free()
                o = bpy.data.objects.new('shard', m2); bpy.context.collection.objects.link(o); m2.materials.clear(); m2.materials.append(mat); bx, by = c.x * S + 256, 262 - c.z * S; far = math.sqrt((bx - 256) ** 2 * .6 + (by - 110) ** 2) / 330
                res.append(dict(o=o, c=c, start=.86 + .20 * far + .05 * noise(n + 7), time=.34 + .08 * noise(n + 3), curl=(-1 if bx < 256 else 1) * (.35 + .8 * noise(n + 5)), rot=[(noise(n + k) - .5) * 7 for k in (11, 12, 13)], out=.5 + .8 * noise(n + 17)))
    return res
def key(o, path, f, i=-1): o.keyframe_insert(path, frame=f, index=i) if i >= 0 else o.keyframe_insert(path, frame=f)
def light_at(t):
    lit = smooth(at(t, BITE, BITE + .34)); after = t - BITE; hit = math.exp(-after * 9) if after > 0 else 0; intro = 1 - at(t, .13, .35); return lit, hit, intro
def fed_at(sh, t): return sum(t > s['start'] + s['time'] for s in sh) / len(sh)
def open_at(t): return out(at(t, .70, .98)) * (1 - inn(at(t, BITE - .12, BITE)))

if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--') + 1:]; folder, w, samples, f0, f1, st = a[0], int(a[1]), int(a[2]), int(a[3]), int(a[4]), int(a[5]); what = a[6] if len(a) > 6 else 'both'
    fresh(); s, cam = stage(w, w * 2 // 3, samples); s.render.fps = FPS; M = materials()
    PLATES['throat'] = ('256,330 334,330 414,310 408,420 330,520 256,540', lambda x, y: shell(x, y) - 96, 8, 0, 'void', 1, 'back')
    empt, parts = helmet(M); L = lights(); base = {k: v.data.energy for k, v in L.items()}; me = pad_mesh(M['pad']); sh = shards(me, M['pad']); print('shards', len(sh))
    fire = bpy.data.lights.new('fire', 'POINT'); fire.color = (1, .24, .03); fire.shadow_soft_size = .22; fo = bpy.data.objects.new('fire', fire); fo.location = (0, -1.0, -1.0); bpy.context.collection.objects.link(fo)
    # the fire in the mouth, seen as a soft hot disc
    m, tt, b = nodes('hot'); tc = add(tt, 'ShaderNodeTexCoord'); ln = add(tt, 'ShaderNodeVectorMath', operation='LENGTH'); tt.links.new(tc.outputs['Object'], ln.inputs[0]); fall = math_(tt, 'SUBTRACT', 1.0, ln.outputs['Value']); em = add(tt, 'ShaderNodeEmission'); em.inputs[0].default_value = (1, .13, .012, 1); tr = add(tt, 'ShaderNodeBsdfTransparent'); mx = add(tt, 'ShaderNodeMixShader'); tt.links.new(math_(tt, 'POWER', fall, 2.3), mx.inputs[0]); tt.links.new(tr.outputs[0], mx.inputs[1]); tt.links.new(em.outputs[0], mx.inputs[2]); tt.links.new(mx.outputs[0], tt.nodes['Material Output'].inputs[0])
    bpy.ops.mesh.primitive_circle_add(vertices=48, radius=1, fill_type='NGON', rotation=(math.pi / 2, 0, 0)); hot = bpy.context.object; bpy.ops.object.transform_apply(rotation=True); hot.data.materials.append(m); hot.visible_shadow = False; hot.location = (0, -.72, -1.05)
    eyeE = M['eye'].node_tree.nodes['Principled BSDF'].inputs['Emission Strength']; gemE = M['crystal'].node_tree.nodes['Principled BSDF'].inputs['Emission Strength']; padE = M['pad'].node_tree.nodes['Principled BSDF'].inputs['Emission Strength']
    for o in [x['o'] for x in sh] + list(empt.values()) + [cam, hot]: o.rotation_mode = 'XYZ'
    th = next(o for o in parts['back'] if o.name.startswith('throat')); helm = [o for l in parts.values() for o in l if o is not th]; last = int(LENGTH * FPS) + 1
    for f in range(max(0, f0 - 1), min(last, f1 + 2)):
        t = f / FPS; lit, hit, intro = light_at(t); loom = out(at(t, .36, 1.0)); op = open_at(t); fed = fed_at(sh, t) if t < BITE else 1; crest = at(t, BITE + .03, BITE + .40)
        push = out(at(t, .3, 1.5)); sx, sz = math.sin(t * 95) * .10 * hit, math.cos(t * 81) * .08 * hit
        cam.location = (sx + .25 * math.sin(t * 1.3) * (1 - lit), -(16.4 - 1.2 * push) - .5 * hit, -.62 + sz); cam.rotation_euler = (math.pi / 2, sx * .12, sx * .10); key(cam, 'location', f); key(cam, 'rotation_euler', f); cam.data.lens = 44.5 + 15 * smooth(at(t, .3, 1.15)) * (1 - out(at(t, BITE, BITE + .45))); cam.data.keyframe_insert('lens', frame=f)
        for k, e in empt.items(): e.location = (0, 4.2 * (1 - loom), -.25 * (1 - loom)); e.rotation_euler = (.16 * (1 - loom) - .05 * op, 0, 0)
        # the jaw swings on a hinge near the ears and slides down a little
        j = empt['jaw']; ang = .30 * op; hinge = Vector((0, -.35, -.35)); R = Euler((ang, 0, 0)).to_matrix(); j.rotation_euler = (j.rotation_euler.x + ang, 0, 0); j.location = Vector(j.location) + hinge - R @ hinge + Vector((0, 0, -.80 * op))
        c = spring(crest) if crest > 0 else 0; q = empt['crest']; pv = Vector((0, -2.3, .06)); sc = Vector((max(.001, .25 * min(1, crest * 8) + .75 * c), max(.001, min(1, crest * 3)), max(.001, c))); q.scale = sc; q.location = Vector(q.location) + pv - Vector((pv.x * sc.x, pv.y * sc.y, pv.z * sc.z))
        for e in empt.values(): key(e, 'location', f); key(e, 'rotation_euler', f); key(e, 'scale', f)
        for k, l in L.items():
            g = {'key': intro * .8 + lit + 1.6 * hit, 'top': intro * .6 + lit, 'strip': intro + lit, 'under': lit, 'rimL': .85 * at(t, .40, .8) * (1 - lit) + lit + hit, 'rimR': .30 * at(t, .40, .8) * (1 - lit) + lit + hit}.get(k, at(t, .42, .6) + 2 * hit); l.data.energy = base[k] * g; key(l.data, 'energy', f)
        fl = .85 + .15 * math.sin(t * 61) * math.sin(t * 37); fire.energy = (op * (6 + 75 * fed) * fl + 160 * hit); key(fire, 'energy', f); hot.scale = [max(.001, op * (.55 + .75 * fed) * fl)] * 3; key(hot, 'scale', f); em.inputs[1].default_value = (.35 + 1.5 * fed) * fl; em.inputs[1].keyframe_insert('default_value', frame=f)
        eyeE.default_value = 1.6 * (at(t, .42, .56) * (.75 + .25 * fed) + .9 * hit); eyeE.keyframe_insert('default_value', frame=f); gemE.default_value = .9 * lit + 2 * hit; gemE.keyframe_insert('default_value', frame=f); padE.default_value = .45 + .5 * at(t, .3, .8); padE.keyframe_insert('default_value', frame=f)
        fall_ = smooth(at(t, .22, .72)); dread = at(t, .5, .86); jx = math.sin(t * 110) * .035 * dread * dread; jz = math.cos(t * 93) * .03 * dread * dread; pos = Vector((jx, -4.4 + .3 * fall_, -.62 - 1.36 * fall_ + jz)); K = .50; body = Euler((-.10 - .42 * fall_, 0, .16 * math.sin(t * 3.2))).to_matrix(); mouth = Vector((0, -.95, -1.12))
        for d in sh:
            o = d['o']; p = at(t, d['start'], d['start'] + d['time']); e = p * p * (.55 + .45 * p); part = at(t, .86, 1.0); home = pos + body @ (d['c'] * K * (1 + .10 * part)); v = home.lerp(mouth, e); sw = math.sin(p * math.pi); v += Vector((sw * d['curl'] * .75, -sw * d['out'] * .5, sw * .25)); z = K * (1 - .72 * e) * (1 if p < 1 else .0001)
            r = body @ Euler([k * p * p for k in d['rot']]).to_matrix(); o.location = v - r @ (d['c'] * z); o.rotation_euler = r.to_euler('XYZ', o.rotation_euler) ; o.scale = (z, z, z); key(o, 'location', f); key(o, 'rotation_euler', f); key(o, 'scale', f); o.hide_render = p >= 1; o.keyframe_insert('hide_render', frame=f)
        for o in helm: o.hide_render = t < .36 or (o in parts['crest'] and crest <= 0); o.keyframe_insert('hide_render', frame=f)
        th.hide_render = t < .36 or t > BITE; th.keyframe_insert('hide_render', frame=f)
        hot.hide_render = op < .02; hot.keyframe_insert('hide_render', frame=f)
    s.render.use_motion_blur = True; s.render.motion_blur_shutter = .45; os.makedirs(folder, exist_ok=True); glow = set(parts['eyes'] + [o for o in parts['crest'] if o.name.startswith('gemIn')] + [hot])
    s.render.use_persistent_data = True; s.render.image_settings.file_format = 'PNG'; s.render.image_settings.color_mode = 'RGBA'; bg = next(q for q in s.world.node_tree.nodes if q.type == 'BACKGROUND')
    for mode in ('color', 'glow'):
        if what not in ('both', mode): continue
        if mode == 'glow':
            s.cycles.samples = 8; bg.inputs[1].default_value = 0; s.render.use_motion_blur = False
            for l in list(L.values()) + [fo]: l.hide_render = True
            for o in bpy.data.objects:
                if o.type in ('MESH', 'CURVE') and o not in glow: o.is_holdout = True
        for f in range(f0, f1 + 1, st): s.frame_set(f); s.render.filepath = os.path.join(folder, '%s%04d.png' % ('g' if mode == 'glow' else 'c', f)); bpy.ops.render.render(write_still=True)
