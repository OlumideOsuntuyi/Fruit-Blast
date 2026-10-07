"""Builds and renders one trailer segment.

blender -b -P mg.py -- <segment> <out_dir> [--preview] [--frames 10,200,...] [--save]
"""
import bpy, sys, os, math, random, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib, mglib
importlib.reload(mglib)
WIDE = '--wide' in sys.argv
if WIDE:
    mglib.W, mglib.H = 1920, 1080
from mglib import *
from mathutils import Vector, Euler

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
SEG, OUT = argv[0], argv[1]
PREVIEW = '--preview' in argv
FRAMES = None
if '--frames' in argv:
    FRAMES = [int(x) for x in argv[argv.index('--frames') + 1].split(',')]
EDL = json.load(open(os.path.join(os.environ['WORK'], 'mg', 'edl.json')))


def sec(t):
    return int(round(t * FPS))


# ── shared pieces ──────────────────────────────────────────────────────────────

def backdrop(top, bottom, radial=True, dist=30, name='Backdrop', strength=1.0):
    p = plane(name, 70, 110, mat_gradient(name + 'Mat', top, bottom, radial=radial, strength=strength))
    p.location = (0, dist, 0)
    return p


def rays(name, loc, radius=26, count=18, color=CREAM, alpha=0.16, spin_frames=(0, 600), spin_deg=40):
    import bmesh
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    c = bm.verts.new((0, 0, 0))
    for i in range(count):
        a0 = math.tau * i / count
        a1 = a0 + math.tau / count * 0.45
        v0 = bm.verts.new((math.cos(a0) * radius, 0, math.sin(a0) * radius))
        v1 = bm.verts.new((math.cos(a1) * radius, 0, math.sin(a1) * radius))
        bm.faces.new((c, v0, v1))
    bm.to_mesh(me)
    bm.free()
    ob = link(bpy.data.objects.new(name, me))
    ob.location = loc
    m, nt, out = mglib._mat(name + 'Mat')
    # fade out with distance from the centre
    tc = nt.nodes.new('ShaderNodeTexCoord')
    ln = nt.nodes.new('ShaderNodeVectorMath'); ln.operation = 'LENGTH'
    nt.links.new(tc.outputs['Object'], ln.inputs[0])
    mr = nt.nodes.new('ShaderNodeMapRange'); mr.inputs['From Min'].default_value = 0; mr.inputs['From Max'].default_value = radius
    mr.inputs['To Min'].default_value = alpha; mr.inputs['To Max'].default_value = 0.0
    nt.links.new(ln.outputs['Value'], mr.inputs['Value'])
    e = nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value = srgb(color); e.inputs[1].default_value = 1.5
    t = nt.nodes.new('ShaderNodeBsdfTransparent')
    mix = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(mr.outputs['Result'], mix.inputs[0]); nt.links.new(t.outputs[0], mix.inputs[1]); nt.links.new(e.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs[0])
    m.surface_render_method = 'BLENDED'
    ob.data.materials.append(m)
    key(ob, 'rotation_euler', spin_frames[0], Euler((0, 0, 0)), 'LINEAR')
    key(ob, 'rotation_euler', spin_frames[1], Euler((0, math.radians(spin_deg), 0)), 'LINEAR')
    return ob, m


def dust(name, n=70, box=((-12, 12), (-4, 26), (-14, 14)), seed=3, f_end=600, color=(1.0, 0.85, 0.6), strength=6.0):
    rnd = random.Random(seed)
    mat = mat_emit(name + 'Mat', color, strength)
    for i in range(n):
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=rnd.uniform(0.02, 0.07))
        s = bpy.context.active_object
        s.name = f'{name}{i}'
        s.data.materials.append(mat)
        p = Vector((rnd.uniform(*box[0]), rnd.uniform(*box[1]), rnd.uniform(*box[2])))
        key(s, 'location', 0, p, 'LINEAR')
        key(s, 'location', f_end, p + Vector((rnd.uniform(-1, 1), rnd.uniform(-2, 0), rnd.uniform(0.5, 2.5))))


def title(name, loc=(0, 0, 0), width=7.0):
    """FRUIT / BLAST! in the game's display font: glossy jam-to-citrus face on a thick cream sticker."""
    root = empty(name, loc)
    face = mat_principled(name + 'Face', JAM, rough=0.18, coat=1.0)
    # gradient on the face: jam at the top to citrus at the bottom
    nt = face.node_tree
    b = nt.nodes['Principled BSDF']
    tc = nt.nodes.new('ShaderNodeTexCoord')
    sep = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(tc.outputs['Generated'], sep.inputs[0])
    ramp = nt.nodes.new('ShaderNodeValToRGB')
    ramp.color_ramp.elements[0].color = srgb(CITRUS)
    ramp.color_ramp.elements[1].color = srgb((0.95, 0.22, 0.14))
    nt.links.new(sep.outputs[1], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], b.inputs['Base Color'])
    side = mat_principled(name + 'Side', (0.55, 0.08, 0.06), rough=0.35)
    plate = mat_principled(name + 'Plate', CREAM, rough=0.55)
    ink = mat_principled(name + 'Ink', (0.30, 0.13, 0.06), rough=0.6)
    lines = []
    for i, (word, size) in enumerate((('FRUIT', 1.85), ('BLAST!', 2.25))):
        t = text(f'{name}{word}', word, size, extrude=0.22, bevel=0.035, mat_face=face, mat_side=side)
        t.data.space_character = 1.04
        t.data.offset_y = 0
        t.parent = root
        t.location = (0, 0, 1.15 - i * 2.3)
        # cream sticker behind: same text, fattened
        s = text(f'{name}{word}Plate', word, size, extrude=0.12, bevel=0.0, mat_face=plate, mat_side=plate)
        s.data.offset = 0.16
        s.data.space_character = 1.04
        s.parent = root
        s.location = (0, 0.22, 1.15 - i * 2.3)
        k = text(f'{name}{word}Ink', word, size, extrude=0.06, bevel=0.0, mat_face=ink, mat_side=ink)
        k.data.offset = 0.27
        k.data.space_character = 1.04
        k.parent = root
        k.location = (0.07, 0.42, 1.15 - i * 2.3 - 0.12)
        lines += [t, s, k]
    bpy.context.view_layer.update()
    wmax = max(o.dimensions.x for o in lines)
    root.scale = (width / wmax,) * 3
    return root


def logo_tile(name, size=5.6, path=None):
    """The game's logo on a glossy app-icon tile (rounded slab, image on the face)."""
    root = empty(name)
    path = path or os.path.join(A, 'logo_icon.png')
    slab = rounded_slab(name + 'Slab', size, size, size * 0.07, size * 0.22, 20, bevel=size * 0.02)
    slab.parent = root
    slab.data.materials.append(mat_principled(name + 'Edge', (0.36, 0.20, 0.52), rough=0.3, coat=0.6))
    face = rounded_plane(name + 'Face', size * 0.995, size * 0.995, size * 0.219, 20)
    face.parent = root
    face.location = (0, -size * 0.036, 0)
    face.data.materials.append(mat_image(name + 'Img', path, 1.0))
    gloss = rounded_plane(name + 'Gloss', size * 0.995, size * 0.995, size * 0.219, 20, uv=False)
    gloss.parent = root
    gloss.location = (0, -size * 0.04, 0)
    sm, nt, out = mglib._mat(name + 'GlossMat')
    gl = nt.nodes.new('ShaderNodeBsdfGlossy'); gl.inputs['Roughness'].default_value = 0.06
    tr = nt.nodes.new('ShaderNodeBsdfTransparent')
    fr = nt.nodes.new('ShaderNodeLayerWeight'); fr.inputs[0].default_value = 0.12
    mix = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(fr.outputs['Fresnel'], mix.inputs[0]); nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(gl.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs[0])
    sm.surface_render_method = 'BLENDED'
    gloss.data.materials.append(sm)
    return root


def glint_light(f0, f1, z=0.2):
    ld = bpy.data.lights.new('Glint', 'AREA')
    ld.energy = 3000
    ld.size = 0.6
    ld.shape = 'RECTANGLE'
    ld.size_y = 6
    ob = link(bpy.data.objects.new('Glint', ld))
    ob.rotation_euler = Euler((math.radians(90), 0, math.radians(-20)))
    key(ob, 'location', f0, Vector((-9, -4, z)), 'CUBIC', 'EASE_IN_OUT')
    key(ob, 'location', f1, Vector((9, -4, z)))
    return ob


def flash(f0, dur=10, peak=0.9, color=(1, 0.97, 0.9), dist=-12):
    m = mat_emit('FlashMat', color, 2.0, alpha=0.999)
    p = plane('Flash', 30, 50, m)
    p.location = (0, dist, 0)
    mix = m.node_tree.nodes['Mix Shader']
    for f, v in ((f0 - 1, 0.0), (f0, peak), (f0 + dur, 0.0)):
        mix.inputs[0].default_value = v
        mix.inputs[0].keyframe_insert('default_value', frame=f)
    return p


# ── segments ───────────────────────────────────────────────────────────────────

def seg_open():
    """0.00-7.95 s: dark, fruit drifts past, rays rise, the title slams on the 5.99 s downbeat."""
    sc = reset()
    n = sec(7.95)
    frames(0, n - 1)
    T_SLAM = sec(5.99)
    focus = empty('Focus', (0, 0, 0))
    cam = camera(50, (0, -20, 0), dof_obj=focus, fstop=2.0)
    # world: a dark plum night that blooms into a warm sunburst at the slam
    bd = backdrop((0.16, 0.06, 0.12), (0.02, 0.01, 0.02), dist=30)
    bd2 = plane('Sunburst', 70, 110, mat_gradient('SunMat', (1.0, 0.72, 0.30), (0.78, 0.20, 0.22), radial=True, strength=1.0))
    bd2.location = (0, 29.5, 0)
    key(bd2, 'scale', T_SLAM - 1, (0.001,) * 3, 'EXPO', 'EASE_OUT')
    key(bd2, 'scale', T_SLAM + 10, (1, 1, 1))
    r, rm = rays('Rays', (0, 20, 1.0), count=12, spin_frames=(0, n), spin_deg=35, alpha=0.035)
    key(r, 'scale', T_SLAM - 1, (0.001,) * 3, 'EXPO', 'EASE_OUT')
    key(r, 'scale', T_SLAM + 8, (1, 1, 1))
    dust('Dust', 80, f_end=n)
    lights_studio(1.0)
    # fruit drifting past the lens in the dark (whoosh moments at ~1.2 s and ~2.6 s)
    rnd = random.Random(9)
    for i, (t0, side) in enumerate(((0.6, -1), (1.7, 1), (2.6, -1), (3.3, 1))):
        p = fruit_paths()[i % 6]
        c = image_card(f'Pass{i}', p, 3.2)
        f0 = sec(t0)
        key(c, 'location', f0, Vector((side * 1.5, 24, rnd.uniform(-2, 2))), 'LINEAR')
        key(c, 'location', f0 + 70, Vector((side * 5.5, -16, rnd.uniform(-3, 3))))
        key(c, 'rotation_euler', f0, Euler((0, 0, 0)), 'LINEAR')
        key(c, 'rotation_euler', f0 + 70, Euler((0, math.radians(side * 200), 0)))
    # the logo slams in on the downbeat; the game's name lands under it a beat later
    lg = logo_tile('Logo', 5.2)
    lg.location = (0, 0.4, 2.1)
    key(lg, 'scale', T_SLAM - 8, (3.0,) * 3, 'BACK', 'EASE_OUT')
    key(lg, 'scale', T_SLAM, (1, 1, 1))
    key(lg, 'location', T_SLAM - 8, Vector((0, -6, 2.1)), 'EXPO', 'EASE_OUT')
    key(lg, 'location', T_SLAM, Vector((0, 0.4, 2.1)))
    key(lg, 'rotation_euler', T_SLAM, Euler((0, math.radians(-4), 0)), 'SINE', 'EASE_IN_OUT')
    key(lg, 'rotation_euler', T_SLAM + 60, Euler((0, math.radians(3), math.radians(6))))
    key(lg, 'rotation_euler', n, Euler((0, math.radians(-2), math.radians(-4))))
    hide_before(lg, T_SLAM - 8)
    t = title('Title', (0, -1.2, -3.0), width=6.8)
    s0 = Vector(t.scale)
    T_NAME = T_SLAM + 14
    key(t, 'scale', T_NAME - 6, s0 * 2.6, 'BACK', 'EASE_OUT')
    key(t, 'scale', T_NAME, s0)
    key(t, 'rotation_euler', T_NAME, Euler((0, 0, 0)), 'CUBIC', 'EASE_IN_OUT')
    key(t, 'rotation_euler', n, Euler((math.radians(-4), 0, math.radians(3))))
    hide_before(t, T_NAME - 6)
    burst('Burst', T_SLAM, (0, 2.0, 1.0), count=30, radius=(6, 13), life=60, seed=4)
    flash(T_SLAM, 9, 0.55)
    glint_light(T_SLAM + 30, T_SLAM + 75, z=1.0)
    # camera: slow push in the dark, a kick at the slam, a whip out at the end
    key(cam, 'location', 0, Vector((0, -26, 0)), 'LINEAR')
    key(cam, 'location', T_SLAM - 1, Vector((0, -21, 0)), 'EXPO', 'EASE_OUT')
    key(cam, 'location', T_SLAM + 4, Vector((0, -19.2, 0.15)), 'SINE', 'EASE_IN_OUT')
    key(cam, 'location', n - 10, Vector((0, -18.2, 0.3)), 'EXPO', 'EASE_IN')
    key(cam, 'location', n - 1, Vector((0, -12, 4.5)))
    return sc


def hide_before(ob, frame):
    for o in [ob] + list(ob.children_recursive):
        o.hide_render = True
        o.keyframe_insert('hide_render', frame=frame - 1)
        o.hide_render = False
        o.keyframe_insert('hide_render', frame=frame)


SEGMENTS = {'open': seg_open}
exec(open(os.path.join(ROOT, 'segs_part.py'), encoding='utf-8').read())
if WIDE:
    exec(open(os.path.join(ROOT, 'segs_wide.py'), encoding='utf-8').read())

sc = SEGMENTS[SEG]()
if PREVIEW:
    sc.render.resolution_percentage = 50
    sc.eevee.taa_render_samples = 8
if '--save' in argv:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, SEG + '.blend'))
render(OUT, FRAMES)
