"""Motion-graphics building blocks for the Fruit Blast trailer (Blender 5.2, EEVEE)."""
import bpy, bmesh, math, os, random
from mathutils import Vector, Euler

W, H, FPS = 1080, 1920, 60
ROOT = os.path.dirname(os.path.abspath(__file__))
A = os.path.join(os.environ['WORK'], 'mg', 'assets')
CLIPS = os.path.join(os.environ['WORK'], 'mg', 'clips')
FONT_DISPLAY = os.path.join(A, 'fFeelingSoon.ttf')
FONT_ALT = os.path.join(A, 'October Night.ttf')

# Fruit Stand palette
CREAM = (1.0, 0.94, 0.80)
JAM = (0.85, 0.16, 0.12)
CITRUS = (1.0, 0.62, 0.08)
LEAF = (0.25, 0.62, 0.22)
SKY = (0.45, 0.72, 0.98)
INK = (0.18, 0.10, 0.05)
CRATE = (0.11, 0.20, 0.42)


def srgb(c):
    """sRGB 0..1 -> linear, for colours picked by eye."""
    return tuple(((x + 0.055) / 1.055) ** 2.4 if x > 0.04045 else x / 12.92 for x in c[:3]) + ((c[3],) if len(c) > 3 else (1.0,))


# ── scene ──────────────────────────────────────────────────────────────────────

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x, sc.render.resolution_y = W, H
    sc.render.resolution_percentage = 100
    sc.render.fps = FPS
    sc.render.use_motion_blur = True
    sc.render.motion_blur_shutter = 0.5
    sc.render.dither_intensity = 1.0
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGB'
    sc.render.image_settings.color_depth = '8'
    for vt in ('Standard', 'Filmic', 'AgX'):
        try:
            sc.view_settings.view_transform = vt
            break
        except TypeError:
            continue
    try:
        sc.view_settings.look = 'None'
    except TypeError:
        pass
    sc.view_settings.exposure = 0.0
    sc.view_settings.gamma = 1.0
    sc.eevee.taa_render_samples = 32
    sc.eevee.use_raytracing = True
    sc.eevee.motion_blur_steps = 1
    sc.world = bpy.data.worlds.new('World')
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes['Background']
    bg.inputs[0].default_value = srgb((0.06, 0.04, 0.03))
    bg.inputs[1].default_value = 1.0
    return sc


def frames(start, end):
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = start, end


def camera(lens=50.0, loc=(0, -20, 0), dof_obj=None, fstop=2.8):
    cd = bpy.data.cameras.new('Cam')
    cd.lens = lens
    cd.sensor_fit = 'VERTICAL'
    cd.sensor_height = 36.0
    cd.clip_end = 500
    cam = bpy.data.objects.new('Cam', cd)
    bpy.context.scene.collection.objects.link(cam)
    cam.location = loc
    cam.rotation_euler = Euler((math.radians(90), 0, 0))
    bpy.context.scene.camera = cam
    if dof_obj is not None:
        cd.dof.use_dof = True
        cd.dof.focus_object = dof_obj
        cd.dof.aperture_fstop = fstop
    return cam


def frame_height_at(cam, dist):
    """World height the camera sees at a distance (vertical sensor fit)."""
    return 2 * dist * math.tan(cam.data.angle_y / 2)


def empty(name, loc=(0, 0, 0), parent=None):
    e = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(e)
    e.location = loc
    if parent:
        e.parent = parent
    return e


def link(obj, parent=None):
    bpy.context.scene.collection.objects.link(obj)
    if parent:
        obj.parent = parent
    return obj


# ── materials ──────────────────────────────────────────────────────────────────

def _mat(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    return m, nt, out


def mat_principled(name, color, metallic=0.0, rough=0.4, coat=0.0, emission=None, emit_strength=0.0, spec=0.5):
    m, nt, out = _mat(name)
    b = nt.nodes.new('ShaderNodeBsdfPrincipled')
    b.inputs['Base Color'].default_value = srgb(color)
    b.inputs['Metallic'].default_value = metallic
    b.inputs['Roughness'].default_value = rough
    b.inputs['Coat Weight'].default_value = coat
    b.inputs['Specular IOR Level'].default_value = spec
    if emission is not None:
        b.inputs['Emission Color'].default_value = srgb(emission)
        b.inputs['Emission Strength'].default_value = emit_strength
    nt.links.new(b.outputs[0], out.inputs[0])
    return m


def mat_emit(name, color, strength=1.0, alpha=1.0):
    m, nt, out = _mat(name)
    e = nt.nodes.new('ShaderNodeEmission')
    e.inputs[0].default_value = srgb(color)
    e.inputs[1].default_value = strength
    if alpha < 1.0:
        t = nt.nodes.new('ShaderNodeBsdfTransparent')
        mix = nt.nodes.new('ShaderNodeMixShader')
        mix.inputs[0].default_value = alpha
        nt.links.new(t.outputs[0], mix.inputs[1])
        nt.links.new(e.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs[0])
        m.surface_render_method = 'BLENDED'
    else:
        nt.links.new(e.outputs[0], out.inputs[0])
    return m


def mat_image(name, path, strength=1.0, movie=False, frame_start=1, duration=1, extend=True):
    """Unlit image (or movie) with alpha: game art and footage keep their exact colours."""
    m, nt, out = _mat(name)
    tex = nt.nodes.new('ShaderNodeTexImage')
    img = bpy.data.images.load(path, check_existing=True)
    tex.image = img
    tex.interpolation = 'Cubic' if not movie else 'Linear'
    tex.extension = 'EXTEND' if extend else 'CLIP'
    if movie:
        img.source = 'MOVIE'
        tex.image_user.frame_duration = duration
        tex.image_user.frame_start = frame_start
        tex.image_user.frame_offset = 0
        tex.image_user.use_auto_refresh = True
        tex.image_user.use_cyclic = False
    e = nt.nodes.new('ShaderNodeEmission')
    e.inputs[1].default_value = strength
    nt.links.new(tex.outputs['Color'], e.inputs[0])
    t = nt.nodes.new('ShaderNodeBsdfTransparent')
    mix = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(tex.outputs['Alpha'], mix.inputs[0])
    nt.links.new(t.outputs[0], mix.inputs[1])
    nt.links.new(e.outputs[0], mix.inputs[2])
    # a fade control (node "Fade": 1 = visible)
    fade = nt.nodes.new('ShaderNodeMixShader')
    fade.name = 'Fade'
    fade.inputs[0].default_value = 1.0
    t2 = nt.nodes.new('ShaderNodeBsdfTransparent')
    nt.links.new(t2.outputs[0], fade.inputs[1])
    nt.links.new(mix.outputs[0], fade.inputs[2])
    nt.links.new(fade.outputs[0], out.inputs[0])
    m.surface_render_method = 'BLENDED'
    m.use_backface_culling = False
    return m


def mat_gradient(name, top, bottom, radial=False, strength=1.0, center=(0.5, 0.55)):
    """Emissive vertical (or radial) gradient for backdrops."""
    m, nt, out = _mat(name)
    tc = nt.nodes.new('ShaderNodeTexCoord')
    ramp = nt.nodes.new('ShaderNodeValToRGB')
    ramp.color_ramp.elements[0].color = srgb(bottom)
    ramp.color_ramp.elements[1].color = srgb(top)
    ramp.color_ramp.interpolation = 'EASE'
    if radial:
        sep = nt.nodes.new('ShaderNodeSeparateXYZ')
        nt.links.new(tc.outputs['UV'], sep.inputs[0])
        dx = nt.nodes.new('ShaderNodeMath'); dx.operation = 'SUBTRACT'; dx.inputs[1].default_value = center[0]
        dy = nt.nodes.new('ShaderNodeMath'); dy.operation = 'SUBTRACT'; dy.inputs[1].default_value = center[1]
        nt.links.new(sep.outputs[0], dx.inputs[0]); nt.links.new(sep.outputs[1], dy.inputs[0])
        sy = nt.nodes.new('ShaderNodeMath'); sy.operation = 'MULTIPLY'; sy.inputs[1].default_value = 0.56
        nt.links.new(dy.outputs[0], sy.inputs[0])
        vec = nt.nodes.new('ShaderNodeCombineXYZ')
        nt.links.new(dx.outputs[0], vec.inputs[0]); nt.links.new(sy.outputs[0], vec.inputs[1])
        ln = nt.nodes.new('ShaderNodeVectorMath'); ln.operation = 'LENGTH'
        nt.links.new(vec.outputs[0], ln.inputs[0])
        inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1.0
        sc = nt.nodes.new('ShaderNodeMath'); sc.operation = 'MULTIPLY'; sc.inputs[1].default_value = 1.6
        nt.links.new(ln.outputs['Value'], sc.inputs[0]); nt.links.new(sc.outputs[0], inv.inputs[1])
        nt.links.new(inv.outputs[0], ramp.inputs[0])
    else:
        sep = nt.nodes.new('ShaderNodeSeparateXYZ')
        nt.links.new(tc.outputs['UV'], sep.inputs[0])
        nt.links.new(sep.outputs[1], ramp.inputs[0])
    e = nt.nodes.new('ShaderNodeEmission')
    e.inputs[1].default_value = strength
    nt.links.new(ramp.outputs[0], e.inputs[0])
    nt.links.new(e.outputs[0], out.inputs[0])
    return m


def set_fade(mat, frame, value):
    node = mat.node_tree.nodes.get('Fade')
    if node is None:
        return
    node.inputs[0].default_value = value
    node.inputs[0].keyframe_insert('default_value', frame=frame)


# ── geometry ───────────────────────────────────────────────────────────────────

def rounded_rect_verts(w, h, r, seg=12):
    pts = []
    corners = [(w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)]
    for cx, cy, a0 in corners:
        for i in range(seg + 1):
            a = math.radians(a0 + 90 * i / seg)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def rounded_plane(name, w, h, r, seg=12, uv=True):
    """A flat rounded rectangle in the XZ plane (facing -Y, toward the camera), UVs 0..1 over w x h."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    vs = [bm.verts.new((x, 0, y)) for x, y in rounded_rect_verts(w, h, r, seg)]
    f = bm.faces.new(vs)
    f.normal_update()
    if f.normal.y > 0:
        f.normal_flip()
    if uv:
        lay = bm.loops.layers.uv.new()
        for loop in f.loops:
            co = loop.vert.co
            loop[lay].uv = ((co.x + w / 2) / w, (co.z + h / 2) / h)
    bm.to_mesh(me)
    bm.free()
    return link(bpy.data.objects.new(name, me))


def rounded_slab(name, w, h, d, r, seg=16, bevel=0.0):
    """A rounded-rectangle slab, depth along Y, centred."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    vs = [bm.verts.new((x, -d / 2, y)) for x, y in rounded_rect_verts(w, h, r, seg)]
    f = bm.faces.new(vs)
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [e for e in ext['geom'] if isinstance(e, bmesh.types.BMVert)]:
        v.co.y += d
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    ob = link(bpy.data.objects.new(name, me))
    if bevel > 0:
        mod = ob.modifiers.new('Bevel', 'BEVEL')
        mod.width = bevel
        mod.segments = 6
        mod.limit_method = 'ANGLE'
        mod.angle_limit = math.radians(60)
        mod.harden_normals = False
    for p in me.polygons:
        p.use_smooth = True
    return ob


def plane(name, w, h, mat=None):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    vs = [bm.verts.new(v) for v in [(-w / 2, 0, -h / 2), (w / 2, 0, -h / 2), (w / 2, 0, h / 2), (-w / 2, 0, h / 2)]]
    f = bm.faces.new(vs)
    lay = bm.loops.layers.uv.new()
    for loop, uv in zip(f.loops, [(0, 0), (1, 0), (1, 1), (0, 1)]):
        loop[lay].uv = uv
    bm.to_mesh(me)
    bm.free()
    ob = link(bpy.data.objects.new(name, me))
    if mat:
        ob.data.materials.append(mat)
    return ob


def image_card(name, path, height, strength=1.0, parent=None):
    img = bpy.data.images.load(path, check_existing=True)
    aspect = img.size[0] / max(1, img.size[1])
    ob = plane(name, height * aspect, height, mat_image(name + 'Mat', path, strength))
    if parent:
        ob.parent = parent
    return ob


def text(name, body, size=1.0, font=FONT_DISPLAY, extrude=0.08, bevel=0.02, align='CENTER', mat_face=None, mat_side=None, spacing=1.0):
    cu = bpy.data.curves.new(name, 'FONT')
    cu.body = body
    cu.font = bpy.data.fonts.load(font, check_existing=True)
    cu.size = size
    cu.align_x = align
    cu.align_y = 'CENTER'
    cu.extrude = extrude
    cu.bevel_depth = bevel
    cu.bevel_resolution = 4
    cu.space_character = spacing
    ob = link(bpy.data.objects.new(name, cu))
    ob.rotation_euler = Euler((math.radians(90), 0, 0))
    if mat_face:
        cu.materials.append(mat_face)
    if mat_side:
        cu.materials.append(mat_side)
    return ob


# ── the phone (iPhone Pro Max proportions: 76.7 x 159.9 mm, 1290 x 2796 screen) ─

PHONE_W, PHONE_H, PHONE_D = 7.67, 15.99, 0.83
SCREEN_W, SCREEN_H = 7.12, 7.12 * 2796 / 1290


def phone(name, video=None, frame_start=1, duration=1, still=None, frame_color=(0.78, 0.70, 0.60)):
    root = empty(name)
    body = rounded_slab(name + 'Body', PHONE_W, PHONE_H, PHONE_D, 1.25, 20, bevel=0.22)
    body.parent = root
    body.data.materials.append(mat_principled(name + 'Ti', frame_color, metallic=1.0, rough=0.28))
    glass = rounded_plane(name + 'Glass', PHONE_W - 0.12, PHONE_H - 0.12, 1.18, 20, uv=False)
    glass.parent = root
    glass.location = (0, -PHONE_D / 2 - 0.004, 0)
    glass.data.materials.append(mat_principled(name + 'GlassMat', (0.01, 0.01, 0.012), rough=0.04, coat=1.0, spec=0.8))
    scr = rounded_plane(name + 'Screen', SCREEN_W, SCREEN_H, 0.95, 20)
    scr.parent = root
    scr.location = (0, -PHONE_D / 2 - 0.008, 0)
    if video:
        scr.data.materials.append(mat_image(name + 'Video', video, 1.0, movie=True, frame_start=frame_start, duration=duration))
    elif still:
        scr.data.materials.append(mat_image(name + 'Still', still, 1.0))
    # a whisper of glass reflection over the screen
    sheen = rounded_plane(name + 'Sheen', SCREEN_W, SCREEN_H, 0.95, 20, uv=False)
    sheen.parent = root
    sheen.location = (0, -PHONE_D / 2 - 0.012, 0)
    sm, nt, out = _mat(name + 'SheenMat')
    gl = nt.nodes.new('ShaderNodeBsdfGlossy'); gl.inputs['Roughness'].default_value = 0.05
    tr = nt.nodes.new('ShaderNodeBsdfTransparent')
    fr = nt.nodes.new('ShaderNodeLayerWeight'); fr.inputs[0].default_value = 0.08
    mix = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(fr.outputs['Fresnel'], mix.inputs[0]); nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(gl.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs[0])
    sm.surface_render_method = 'BLENDED'
    sheen.data.materials.append(sm)
    # Dynamic Island: 126 x 37 pt, 11 pt from the top of the screen
    px = SCREEN_W / 1290
    isl = rounded_plane(name + 'Island', 378 * px, 111 * px, 55 * px, 12, uv=False)
    isl.parent = root
    isl.location = (0, -PHONE_D / 2 - 0.016, SCREEN_H / 2 - (33 + 55) * px)
    isl.data.materials.append(mat_principled(name + 'IslandMat', (0.0, 0.0, 0.0), rough=0.2))
    # side buttons
    for z, l in ((3.4, 1.6), (1.4, 1.0)):
        btn = rounded_slab(name + 'Btn', 0.12, l, 0.3, 0.05, 6)
        btn.parent = root
        btn.location = (-PHONE_W / 2 - 0.03, 0, z)
        btn.data.materials.append(body.data.materials[0])
    return root


# ── animation ──────────────────────────────────────────────────────────────────

def key(ob, path, frame, value, interp='BEZIER', easing='AUTO', index=-1):
    setattr(ob, path, value) if index < 0 else getattr(ob, path).__setitem__(index, value)
    ob.keyframe_insert(path, frame=frame, index=index)
    ad = ob.animation_data
    if ad and ad.action:
        for fc in _fcurves(ad.action):
            if fc.data_path == path:
                for kp in fc.keyframe_points:
                    if abs(kp.co.x - frame) < 0.01:
                        kp.interpolation = interp
                        kp.easing = easing


def _fcurves(action):
    if hasattr(action, 'fcurves') and action.fcurves is not None:
        try:
            return list(action.fcurves)
        except Exception:
            pass
    out = []
    for layer in getattr(action, 'layers', []):
        for strip in layer.strips:
            for bag in getattr(strip, 'channelbags', []):
                out.extend(bag.fcurves)
    return out


def pop_in(ob, f0, dur=18, scale=1.0, overshoot='BACK'):
    key(ob, 'scale', f0, (0.001, 0.001, 0.001), 'BACK', 'EASE_OUT')
    key(ob, 'scale', f0 + dur, (scale, scale, scale))


def pop_out(ob, f0, dur=10, scale=1.0):
    key(ob, 'scale', f0, (scale, scale, scale), 'BACK', 'EASE_IN')
    key(ob, 'scale', f0 + dur, (0.001, 0.001, 0.001))


def lights_studio(strength=1.0):
    """Key, fill and rim lights for the 3D pieces (title, phone)."""
    def area(name, loc, rot, energy, size, color=(1, 1, 1)):
        ld = bpy.data.lights.new(name, 'AREA')
        ld.energy = energy * strength
        ld.size = size
        ld.color = color
        ob = link(bpy.data.objects.new(name, ld))
        ob.location = loc
        ob.rotation_euler = Euler(tuple(math.radians(a) for a in rot))
        return ob
    area('Key', (-8, -14, 10), (55, 0, -30), 2600, 8, (1.0, 0.95, 0.88))
    area('Fill', (10, -12, -2), (95, 0, 40), 900, 10, (0.85, 0.9, 1.0))
    area('Rim', (0, 10, 12), (-40, 0, 180), 2200, 6, (1.0, 0.85, 0.6))


def fruit_paths():
    return [os.path.join(A, 'fruit', n + '.png') for n in ('apple', 'orange', 'blueberry', 'grapes', 'pineapple', 'cucumber')]


def burst(name, f0, center, count=26, radius=(6, 14), size=(0.9, 1.8), depth=(-6, 4), life=50, seed=1, spin=540, parent=None):
    """Game fruit flung out from a point, tumbling, with motion blur."""
    rnd = random.Random(seed)
    paths = fruit_paths()
    cards = []
    for i in range(count):
        p = paths[i % len(paths)]
        c = image_card(f'{name}{i}', p, rnd.uniform(*size), parent=parent)
        a = rnd.uniform(0, math.tau)
        r = rnd.uniform(*radius)
        end = Vector(center) + Vector((math.cos(a) * r, rnd.uniform(*depth), math.sin(a) * r * 1.2 - 2.0))
        delay = rnd.randint(0, 6)
        key(c, 'location', f0 + delay, Vector(center), 'EXPO', 'EASE_OUT')
        key(c, 'location', f0 + delay + life, end)
        a0 = rnd.uniform(-1, 1)
        key(c, 'rotation_euler', f0 + delay, Euler((0, a0, 0)), 'LINEAR')
        key(c, 'rotation_euler', f0 + delay + life, Euler((0, a0 + math.radians(rnd.uniform(-spin, spin)), 0)))
        key(c, 'scale', f0 + delay - 1, (0.001,) * 3, 'BACK', 'EASE_OUT')
        key(c, 'scale', f0 + delay + 8, (1, 1, 1))
        cards.append(c)
    return cards


def render(out_dir, frames_list=None):
    sc = bpy.context.scene
    os.makedirs(out_dir, exist_ok=True)
    if frames_list:
        for f in frames_list:
            sc.frame_set(f)
            sc.render.filepath = os.path.join(out_dir, f'f{f:05d}.png')
            bpy.ops.render.render(write_still=True)
    else:
        sc.render.filepath = os.path.join(out_dir, 'f')
        bpy.ops.render.render(animation=True)
