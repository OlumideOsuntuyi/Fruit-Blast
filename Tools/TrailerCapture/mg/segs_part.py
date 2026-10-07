
# ── shared segment pieces ──────────────────────────────────────────────────────

BAR_S = 60 / 122.70 * 4


def seg_spec(name):
    return next(x for x in EDL if x['name'] == name)


def clip_path(u):
    return os.path.join(CLIPS, u['file'])


PALETTES = {
    # face top, face bottom, sides
    'gold': ((1.0, 0.95, 0.42), (1.0, 0.50, 0.05), (0.72, 0.22, 0.03)),
    'berry': ((1.0, 0.62, 0.70), (0.90, 0.08, 0.22), (0.45, 0.02, 0.10)),
    'sky': ((0.78, 0.96, 1.0), (0.12, 0.52, 0.96), (0.04, 0.18, 0.50)),
    'leaf': ((0.82, 1.0, 0.50), (0.22, 0.72, 0.14), (0.05, 0.32, 0.05)),
    'cream': ((1.0, 1.0, 0.97), (1.0, 0.80, 0.55), (0.70, 0.30, 0.10)),
}


def candy_face(name, top, bottom, glow=0.0):
    """Glossy two-tone face: bright at the top of the letters, deep at the bottom."""
    m, nt, out = mglib._mat(name)
    b = nt.nodes.new('ShaderNodeBsdfPrincipled')
    b.inputs['Roughness'].default_value = 0.14
    b.inputs['Coat Weight'].default_value = 1.0
    b.inputs['Coat Roughness'].default_value = 0.04
    tc = nt.nodes.new('ShaderNodeTexCoord')
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(tc.outputs['Generated'], sep.inputs[0])
    ramp = nt.nodes.new('ShaderNodeValToRGB')
    ramp.color_ramp.elements[0].position = 0.25
    ramp.color_ramp.elements[0].color = srgb(bottom)
    ramp.color_ramp.elements[1].position = 0.78
    ramp.color_ramp.elements[1].color = srgb(top)
    nt.links.new(sep.outputs[1], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], b.inputs['Base Color'])
    if glow:
        nt.links.new(ramp.outputs[0], b.inputs['Emission Color'])
        b.inputs['Emission Strength'].default_value = glow
    nt.links.new(b.outputs[0], out.inputs[0])
    return m


def word(name, body, size=1.4, width=None, palette='gold', font=FONT_DISPLAY, glow=0.0, tilt=-11.0, **_):
    """Candy-style 3D word: two-tone glossy face, deep bevelled sides, a white candy rim, a thick dark
    outline and a dropped shadow behind, tilted back a touch so the depth reads."""
    top, bottom, side = PALETTES[palette]
    root = empty(name)
    mf = candy_face(name + 'F', top, bottom, glow)
    ms = mat_principled(name + 'S', side, rough=0.25, coat=0.6, emission=side if glow else None, emit_strength=glow * 0.5)
    mr = mat_principled(name + 'R', (1.0, 0.98, 0.93), rough=0.3, emission=(1.0, 0.98, 0.93) if glow else None, emit_strength=glow * 0.7)
    mi = mat_principled(name + 'I', (0.17, 0.06, 0.02), rough=0.5)
    t = text(name + 'T', body, size, font=font, extrude=0.22, bevel=0.045, mat_face=mf, mat_side=ms)
    t.parent = root
    r = text(name + 'R', body, size, font=font, extrude=0.18, bevel=0.0, mat_face=mr, mat_side=mr)
    r.data.offset = 0.055
    r.parent = root
    r.location = (0, 0.06, 0)
    k = text(name + 'K', body, size, font=font, extrude=0.16, bevel=0.0, mat_face=mi, mat_side=mi)
    k.data.offset = 0.13
    k.parent = root
    k.location = (0, 0.14, 0)
    d = text(name + 'D', body, size, font=font, extrude=0.1, bevel=0.0, mat_face=mi, mat_side=mi)
    d.data.offset = 0.13
    d.parent = root
    d.location = (0.05, 0.3, -0.16)
    root.rotation_euler = Euler((math.radians(tilt), 0, 0))
    if width:
        bpy.context.view_layer.update()
        w = max(o.dimensions.x for o in (t, r, k, d))
        if w > width:
            root.scale = (width / w,) * 3
    return root


def slam(ob, f_in, f_out=None, frm=2.6, rot=0.0):
    """In with a punch (big -> size, overshoot), out with a quick shrink."""
    s0 = Vector(ob.scale)
    r0 = Euler(ob.rotation_euler)
    key(ob, 'scale', f_in - 1, (0.0001,) * 3, 'CONSTANT')
    key(ob, 'scale', f_in, s0 * frm, 'BACK', 'EASE_OUT')
    key(ob, 'scale', f_in + 9, s0)
    key(ob, 'rotation_euler', f_in, Euler((r0.x, r0.y + math.radians(rot * 2), r0.z)), 'BACK', 'EASE_OUT')
    key(ob, 'rotation_euler', f_in + 12, Euler((r0.x, r0.y + math.radians(rot), r0.z)))
    if f_out is not None:
        key(ob, 'scale', f_out - 7, s0, 'BACK', 'EASE_IN')
        key(ob, 'scale', f_out, (0.0001,) * 3)


def show_between(ob, f0, f1):
    for o in [ob] + list(ob.children_recursive):
        o.hide_render = True
        o.keyframe_insert('hide_render', frame=0)
        if f0 > 0:
            o.keyframe_insert('hide_render', frame=f0 - 1)
        o.hide_render = False
        o.keyframe_insert('hide_render', frame=max(0, f0))
        if f1 is not None:
            o.keyframe_insert('hide_render', frame=f1 - 1)
            o.hide_render = True
            o.keyframe_insert('hide_render', frame=f1)
        o.hide_render = f0 > 0
        if o.animation_data and o.animation_data.action:
            for fc in mglib._fcurves(o.animation_data.action):
                if fc.data_path == 'hide_render':
                    for kp in fc.keyframe_points:
                        kp.interpolation = 'CONSTANT'


def warm_world(n, top=(1.0, 0.70, 0.30), bottom=(0.80, 0.24, 0.22), rays_alpha=0.05, dust_n=50):
    bd = plane('Sun', 70, 110, mat_gradient('SunMat', top, bottom, radial=True))
    bd.location = (0, 30, 0)
    rays('Rays', (0, 22, 2.0), count=12, spin_frames=(0, max(n, 2)), spin_deg=20, alpha=rays_alpha)
    dust('Dust', dust_n, f_end=n, color=(1.0, 0.95, 0.8), strength=4.0)
    lights_studio(1.0)


def phone_clips(name, uses, x=0.0, z=0.0, frame_color=(0.80, 0.70, 0.58)):
    """A phone whose screen cuts between the given clip uses (each starts at its 'at' second)."""
    root = phone(name, frame_color=frame_color)
    scr = bpy.data.objects[name + 'Screen']
    scr.hide_render = True
    for i, u in enumerate(uses):
        f0 = sec(u['at'])
        n = int(round(u['dur'] * FPS))
        pl = rounded_plane(f'{name}V{i}', SCREEN_W, SCREEN_H, 0.95, 20)
        pl.parent = root
        pl.location = (0, -PHONE_D / 2 - 0.009, 0)
        pl.data.materials.append(mat_image(f'{name}VM{i}', clip_path(u), 1.0, movie=True, frame_start=f0, duration=n + 2))
        last = i == len(uses) - 1
        show_between(pl, f0, None if last else sec(uses[i + 1]['at']))
    root.location = (x, 0, z)
    return root


def fullbleed(cam, uses, dist=12.0, zoom=1.06):
    """Footage filling the frame width (top and bottom trimmed), parented to the camera."""
    h = frame_height_at(cam, dist)
    w = h * W / H
    vh = w * 2796 / 1290
    planes = []
    for i, u in enumerate(uses):
        f0 = sec(u['at'])
        n = int(round(u['dur'] * FPS))
        pl = plane(f'FB{i}', w, vh, mat_image(f'FBM{i}', clip_path(u), 1.0, movie=True, frame_start=f0, duration=n + 2))
        pl.parent = cam
        pl.location = (0, 0.15, -dist)
        pl.rotation_euler = Euler((math.radians(-90), 0, 0))
        key(pl, 'scale', f0, (1, 1, 1), 'SINE', 'EASE_OUT')
        key(pl, 'scale', f0 + n, (zoom,) * 3)
        last = i == len(uses) - 1
        show_between(pl, f0, None if last else sec(uses[i + 1]['at']))
        planes.append(pl)
    return planes


def vignette(cam, dist=4.0, strength=0.55):
    h = frame_height_at(cam, dist)
    m, nt, out = mglib._mat('VignetteMat')
    tc = nt.nodes.new('ShaderNodeTexCoord')
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(tc.outputs['UV'], sep.inputs[0])
    dx = nt.nodes.new('ShaderNodeMath'); dx.operation = 'SUBTRACT'; dx.inputs[1].default_value = 0.5
    dy = nt.nodes.new('ShaderNodeMath'); dy.operation = 'SUBTRACT'; dy.inputs[1].default_value = 0.5
    nt.links.new(sep.outputs[0], dx.inputs[0])
    nt.links.new(sep.outputs[1], dy.inputs[0])
    vec = nt.nodes.new('ShaderNodeCombineXYZ')
    nt.links.new(dx.outputs[0], vec.inputs[0])
    nt.links.new(dy.outputs[0], vec.inputs[1])
    ln = nt.nodes.new('ShaderNodeVectorMath'); ln.operation = 'LENGTH'
    nt.links.new(vec.outputs[0], ln.inputs[0])
    mr = nt.nodes.new('ShaderNodeMapRange')
    mr.inputs['From Min'].default_value = 0.42
    mr.inputs['From Max'].default_value = 0.78
    mr.inputs['To Min'].default_value = 0.0
    mr.inputs['To Max'].default_value = strength
    nt.links.new(ln.outputs['Value'], mr.inputs['Value'])
    e = nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value = (0, 0, 0, 1)
    t = nt.nodes.new('ShaderNodeBsdfTransparent')
    mix = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(mr.outputs['Result'], mix.inputs[0])
    nt.links.new(t.outputs[0], mix.inputs[1])
    nt.links.new(e.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs[0])
    m.surface_render_method = 'BLENDED'
    v = plane('Vignette', h * W / H * 1.02, h * 1.02, m)
    v.parent = cam
    v.location = (0, 0, -dist)
    v.rotation_euler = Euler((math.radians(-90), 0, 0))
    return v


def hud_light(cam):
    if cam.get('hud_light'):
        return
    ld = bpy.data.lights.new('HudKey', 'AREA')
    ld.energy = 900
    ld.size = 3.0
    ld.color = (1.0, 0.96, 0.9)
    ob = link(bpy.data.objects.new('HudKey', ld), cam)
    ob.location = (-2.5, 3.5, -4.0)
    ob.rotation_euler = Euler((math.radians(-35), math.radians(-25), 0))
    cam['hud_light'] = True


def hud_word(cam, name, body, f_in, f_out, z, size=1.0, dist=9.0, width=6.0, **kw):
    """A kinetic word fixed in screen space (parented to the camera)."""
    kw.setdefault('glow', 0.3)
    for drop in ('face', 'side', 'plate_off', 'ink_off'):
        kw.pop(drop, None)
    hud_light(cam)
    wd = word(name, body, size, width=width, **kw)
    wd.parent = cam
    wd.location = (0, z, -dist)
    # under the camera the text needs no stand-up rotation: it faces the lens already
    for c in wd.children:
        c.rotation_euler = Euler((0, 0, 0))
        c.location = (c.location.x, c.location.z, -c.location.y)
    wd.rotation_euler = Euler((math.radians(-14), 0, 0))
    slam(wd, f_in, f_out)
    show_between(wd, f_in - 1, f_out)
    return wd


def shake(cam, f0, dur=18, amp=0.35):
    base = Vector(cam.location)
    rnd = random.Random(f0)
    key(cam, 'location', f0 - 1, base, 'LINEAR')
    for i in range(1, dur, 2):
        a = amp * (1 - i / dur)
        key(cam, 'location', f0 + i, base + Vector((rnd.uniform(-a, a), 0, rnd.uniform(-a, a))), 'LINEAR')
    key(cam, 'location', f0 + dur, base, 'LINEAR')


# ── gameplay segments ──────────────────────────────────────────────────────────

def seg_swipe():
    sp = seg_spec('swipe'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    focus = empty('Focus', (0, 0, 0))
    cam = camera(50, (0, -30, 0.4), dof_obj=focus, fstop=2.2)
    warm_world(n)
    ph = phone_clips('Phone', sp['uses'], z=-2.0)
    ph.scale = (0.86,) * 3
    key(ph, 'location', 0, Vector((0, 4, -16)), 'EXPO', 'EASE_OUT')
    key(ph, 'location', 22, Vector((0, 0, -2.0)))
    key(ph, 'rotation_euler', 0, Euler((math.radians(-40), 0, math.radians(25))), 'EXPO', 'EASE_OUT')
    key(ph, 'rotation_euler', 22, Euler((math.radians(-6), 0, math.radians(-8))))
    key(ph, 'rotation_euler', n - 12, Euler((math.radians(-3), 0, math.radians(7))), 'EXPO', 'EASE_IN')
    key(ph, 'rotation_euler', n - 1, Euler((math.radians(10), 0, math.radians(70))))
    key(ph, 'location', n - 12, Vector((0, 0, -2.0)), 'EXPO', 'EASE_IN')
    key(ph, 'location', n - 1, Vector((-14, 0, -0.5)))
    key(cam, 'location', 22, Vector((0, -30, 0.4)), 'SINE', 'EASE_IN_OUT')
    key(cam, 'location', n - 1, Vector((0, -28, 0.6)))
    beat = sec(BAR_S)
    for i, (w, rot) in enumerate((('SWIPE', -4), ('MATCH', 3), ('BLAST!', -2))):
        wd = word('W' + w, w, 2.0, width=8.6, palette=('berry', 'sky', 'gold')[i])
        wd.location = (0, -2.0, 7.8)
        f_in = i * beat + (6 if i == 0 else 0)
        f_out = (i + 1) * beat if i < 2 else n - 4
        slam(wd, f_in, f_out, rot=rot)
        show_between(wd, f_in - 1, f_out)
    vignette(cam)
    return sc


def seg_specials():
    sp = seg_spec('specials'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = camera(50, (0, -20, 0))
    fullbleed(cam, sp['uses'])
    vignette(cam, strength=0.45)
    lights_studio(1.0)
    names = (('STITCHED FRUIT', 'orange_stitched'), ('JAM JAR', 'orange_jamjar'), ('BUZZY BEE', 'orange_bee'), ('HARVEST BASKET', 'basket'))
    for i, (label, icon) in enumerate(names):
        u = sp['uses'][i]
        f0 = sec(u['at']); f1 = f0 + int(round(u['dur'] * FPS))
        hud_word(cam, f'L{i}', label, f0 + 4, f1, 2.35, size=0.62, width=3.0, palette='gold')
        ic = image_card(f'I{i}', os.path.join(A, 'fruit', icon + '.png'), 0.95)
        ic.parent = cam
        ic.rotation_euler = Euler((math.radians(-90), 0, 0))
        ic.location = (0, 1.45, -8.7)
        s0 = Vector(ic.scale)
        key(ic, 'scale', f0 + 1, (0.0001,) * 3, 'BACK', 'EASE_OUT')
        key(ic, 'scale', f0 + 12, s0)
        key(ic, 'rotation_euler', f0 + 1, Euler((math.radians(-90), 0, math.radians(-25))), 'BACK', 'EASE_OUT')
        key(ic, 'rotation_euler', f0 + 16, Euler((math.radians(-90), 0, math.radians(6))))
        show_between(ic, f0, f1)
    return sc


def seg_combos():
    sp = seg_spec('combos'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    focus = empty('Focus', (0, 0, 0))
    cam = camera(50, (0, -30, 0.2), dof_obj=focus, fstop=2.0)
    warm_world(n, top=(0.98, 0.55, 0.62), bottom=(0.45, 0.16, 0.42))
    ph = phone_clips('Phone', sp['uses'], z=-1.9)
    ph.scale = (0.84,) * 3
    key(ph, 'rotation_euler', 0, Euler((math.radians(-10), 0, math.radians(14))), 'SINE', 'EASE_IN_OUT')
    key(ph, 'rotation_euler', sec(BAR_S), Euler((math.radians(-4), 0, math.radians(-10))), 'SINE', 'EASE_IN_OUT')
    key(ph, 'rotation_euler', n - 1, Euler((math.radians(-8), 0, math.radians(8))))
    key(cam, 'location', 0, Vector((0, -31, 0.2)), 'SINE', 'EASE_IN_OUT')
    key(cam, 'location', n - 1, Vector((0, -28, 0.0)))
    wd = word('Combo', 'SPECIAL COMBOS!', 1.5, width=9.4, palette='gold')
    wd.location = (0, -2.5, 7.9)
    slam(wd, 6, n - 3, rot=-3)
    show_between(wd, 5, n - 3)
    for i, u in enumerate(sp['uses']):
        mk = sec(u['at']) + 26
        flash(mk, 6, 0.28)
        burst(f'B{i}', mk, (0, -3, -0.5), count=16, radius=(5, 10), life=40, seed=10 + i)
    vignette(cam)
    return sc


def seg_levels():
    sp = seg_spec('levels'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    focus = empty('Focus', (0, 0, -0.5))
    cam = camera(50, (0, -30, 0), dof_obj=focus, fstop=2.4)
    warm_world(n, top=(0.55, 0.85, 1.0), bottom=(0.20, 0.45, 0.85))
    ph = phone_clips('Phone', sp['uses'], z=-3.1)
    ph.scale = (0.78,) * 3
    key(ph, 'rotation_euler', 0, Euler((math.radians(-5), 0, math.radians(-12))), 'SINE', 'EASE_IN_OUT')
    key(ph, 'rotation_euler', n - 1, Euler((math.radians(-5), 0, math.radians(12))))
    for u in sp['uses']:
        f0 = sec(u['at'])
        key(ph, 'scale', f0, (0.815,) * 3, 'BACK', 'EASE_OUT')
        key(ph, 'scale', f0 + 8, (0.78,) * 3)
    cnt = word('Count', '1,000', 2.4, width=7.0, palette='gold')
    cnt.location = (0, -2.6, 8.4)
    slam(cnt, 2, None, frm=1.8)
    lv = word('Lv', 'LEVELS', 1.2, width=5.6, palette='berry')
    lv.location = (0, -2.6, 6.45)
    slam(lv, 10, None)
    show_between(lv, 9, None)
    worlds = word('Worlds', '4 WORLDS', 0.9, width=4.0, palette='sky')
    worlds.location = (0, -2.8, 4.75)
    slam(worlds, sec(2 * BAR_S), n - 2)
    show_between(worlds, sec(2 * BAR_S) - 1, n - 2)
    texts = [o for o in bpy.data.objects if o.name.startswith('Count') and o.type == 'FONT']
    f_end = sec(2 * BAR_S)

    def upd(scene, *_):
        f = scene.frame_current
        v = int(round(1000 * min(1.0, (max(f, 0) / f_end) ** 0.6))) if f < f_end else 1000
        s = f'{v:,}'
        for o in texts:
            o.data.body = s
    bpy.app.handlers.frame_change_pre.append(upd)
    vignette(cam)
    return sc


def seg_climax():
    sp = seg_spec('climax'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = camera(50, (0, -20, 0))
    fullbleed(cam, sp['uses'], zoom=1.12)
    lights_studio(1.0)
    hit = sec(sp['uses'][0].get('event') or 0.45)
    flash(hit, 10, 0.6, dist=-19.5)
    shake(cam, hit, 22, 0.25)
    hud_word(cam, 'Mega', 'MEGA', hit + 2, n - 2, 2.55, size=1.0, width=2.4, palette='berry')
    hud_word(cam, 'Blast', 'BLAST!', hit + 8, n - 2, 1.75, size=1.1, width=3.0, palette='gold')
    vignette(cam, strength=0.5)
    return sc


def seg_modes():
    sp = seg_spec('modes'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    focus = empty('Focus', (0, 0, -0.6))
    cam = camera(50, (0, -36, 0.6), dof_obj=focus, fstop=3.5)
    warm_world(n, top=(0.70, 0.95, 0.60), bottom=(0.20, 0.55, 0.30))
    slots = {'phoneL': (-5.0, 3.0, 16), 'phoneC': (0.0, -1.0, 0), 'phoneR': (5.0, 3.0, -16)}
    for i, u in enumerate(sp['uses']):
        x, y, rz = slots[u['slot']]
        u2 = dict(u, at=0.0)
        ph = phone_clips(f'P{i}', [u2], x=x, z=-2.0)
        ph.scale = (0.62,) * 3
        key(ph, 'location', 4 * i, Vector((x, y + 8, -15)), 'EXPO', 'EASE_OUT')
        key(ph, 'location', 4 * i + 24, Vector((x, y, -2.0)))
        key(ph, 'rotation_euler', 4 * i + 24, Euler((math.radians(-4), 0, math.radians(rz))), 'SINE', 'EASE_IN_OUT')
        key(ph, 'rotation_euler', n - 1, Euler((math.radians(-4), 0, math.radians(rz * 0.6))))
    key(cam, 'location', 0, Vector((0, -37, 0.6)), 'SINE', 'EASE_IN_OUT')
    key(cam, 'location', n - 1, Vector((0, -34, 0.4)))
    wd = word('Modes', '8 GAME MODES', 2.0, width=11.0, palette='gold')
    wd.location = (0, -6, 7.9)
    slam(wd, 8, n - 3)
    show_between(wd, 7, n - 3)
    vignette(cam)
    return sc


def seg_obstacles():
    sp = seg_spec('obstacles'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = camera(50, (0, -20, 0))
    fullbleed(cam, sp['uses'])
    lights_studio(1.0)
    hud_word(cam, 'Tricky', 'TRICKY', 4, n - 2, 2.6, size=0.8, width=2.6, palette='sky')
    hud_word(cam, 'Obst', 'OBSTACLES', 10, n - 2, 1.95, size=0.8, width=3.1, palette='sky')
    vignette(cam, strength=0.45)
    return sc


def seg_friends():
    sp = seg_spec('friends'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    focus = empty('Focus', (0, 0, 0))
    cam = camera(50, (0, -30, 0.5), dof_obj=focus, fstop=4.0)
    warm_world(n, top=(1.0, 0.85, 0.55), bottom=(0.95, 0.45, 0.35))
    ph = phone_clips('Phone', sp['uses'], z=-2.4)
    ph.scale = (0.6,) * 3
    key(ph, 'rotation_euler', 0, Euler((math.radians(-4), 0, math.radians(-10))), 'SINE', 'EASE_IN_OUT')
    key(ph, 'rotation_euler', n - 1, Euler((math.radians(-4), 0, math.radians(8))))
    chars = ['clover-chick', 'penny-piglet', 'biscuit-bunny', 'puddles-duckling', 'buzz-bee', 'maple-calf',
             'hopper-frog', 'woolly-lamb', 'scout-puppy', 'mittens-kitten', 'bramble-hedgehog', 'goldie-hen']
    rnd = random.Random(5)
    for i, c in enumerate(chars):
        side = -1 if i < 6 else 1
        k = i % 6
        x = side * (4.35 + (0.45 if k % 2 else -0.15))
        z = 4.3 - k * 2.4
        card = image_card(f'F{i}', os.path.join(A, 'chars', c + '_full.png'), 2.3)
        card.location = (x, -2.5 + (k % 2) * 0.5, z)
        f0 = 6 + i * 6
        pop_in(card, f0, 16)
        key(card, 'rotation_euler', f0 + 16, Euler((0, math.radians(rnd.uniform(-6, 6)), 0)), 'SINE', 'EASE_IN_OUT')
        key(card, 'rotation_euler', n - 1, Euler((0, math.radians(rnd.uniform(-6, 6)), 0)))
        show_between(card, f0, None)
    wd = word('Meet', 'MEET 12', 1.6, width=6.0, palette='gold')
    wd.location = (0, -6, 8.4)
    slam(wd, 4, n - 3)
    show_between(wd, 3, n - 3)
    wd2 = word('FF', 'FARM FRIENDS', 1.35, width=8.0, palette='leaf')
    wd2.location = (0, -6, 6.5)
    slam(wd2, 12, n - 3)
    show_between(wd2, 11, n - 3)
    vignette(cam)
    return sc


def seg_win():
    sp = seg_spec('win'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = camera(50, (0, -20, 0))
    fullbleed(cam, sp['uses'], zoom=1.05)
    lights_studio(1.0)
    f1 = sec(sp['uses'][1]['at'])
    hud_word(cam, 'Frenzy', 'FRUIT FRENZY!', 3, f1, 2.6, size=0.85, width=3.2, palette='berry')
    flash(f1, 6, 0.3, dist=-19.5)
    burst('WinBurst', f1 + 4, (0, -6, 1.5), count=18, radius=(5, 9), life=50, seed=21)
    vignette(cam, strength=0.45)
    return sc


def seg_end():
    sp = seg_spec('end'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    focus = empty('Focus', (0, 0, 0))
    cam = camera(50, (0, -30, 0.3), dof_obj=focus, fstop=3.0)
    warm_world(n, rays_alpha=0.05, dust_n=70)
    ph = phone_clips('Phone', sp['uses'], z=-6.2)
    ph.scale = (0.46,) * 3
    key(ph, 'location', 0, Vector((0, 2, -20)), 'EXPO', 'EASE_OUT')
    key(ph, 'location', 26, Vector((0, 2, -6.2)))
    key(ph, 'rotation_euler', 26, Euler((math.radians(-6), 0, math.radians(-8))), 'SINE', 'EASE_IN_OUT')
    key(ph, 'rotation_euler', n - 1, Euler((math.radians(-6), 0, math.radians(6))))
    t = title('Title', (0, -1.5, 2.5), width=8.4)
    s0 = Vector(t.scale)
    key(t, 'scale', 6, s0 * 3.0, 'BACK', 'EASE_OUT')
    key(t, 'scale', 14, s0)
    show_between(t, 6, None)
    lg = logo_tile('Logo', 4.6)
    key(lg, 'location', 10, Vector((0, 0.5, 14)), 'BACK', 'EASE_OUT')
    key(lg, 'location', 30, Vector((0, 0.5, 7.0)))
    key(lg, 'rotation_euler', 30, Euler((0, math.radians(-3), 0)), 'SINE', 'EASE_IN_OUT')
    key(lg, 'rotation_euler', n - 1, Euler((0, math.radians(3), math.radians(4))))
    show_between(lg, 10, None)
    chars = ['penny-piglet', 'clover-chick', 'biscuit-bunny', 'buzz-bee', 'hopper-frog', 'mittens-kitten']
    for i, c in enumerate(chars):
        x = -4.6 + i * 1.85
        card = image_card(f'E{i}', os.path.join(A, 'chars', c + '_full.png'), 2.7)
        key(card, 'location', 40 + i * 5, Vector((x, -5.0, -14)), 'BACK', 'EASE_OUT')
        key(card, 'location', 58 + i * 5, Vector((x, -5.0, -8.1 + (i % 2) * 0.35)))
    tag = word('Tag', 'SWIPE. MATCH. BLAST!', 0.9, width=8.6, palette='cream')
    tag.location = (0, -3.5, -0.75)
    slam(tag, sec(1.0), None, frm=1.6)
    show_between(tag, sec(1.0) - 1, None)
    hit = sec(58.49 - sp['start'])
    flash(hit, 8, 0.35)
    glint_light(hit + 2, hit + 40, z=2.6)
    burst('EndBurst', hit, (0, -1, 2.5), count=24, radius=(6, 12), life=55, seed=31)
    fb = mat_emit('FadeMat', (0, 0, 0), 1.0, alpha=0.999)
    fp = plane('Fade', 40, 60, fb)
    fp.location = (0, -14, 0)
    mix = fb.node_tree.nodes['Mix Shader']
    for f, v in ((n - 32, 0.0), (n - 1, 1.0)):
        mix.inputs[0].default_value = v
        mix.inputs[0].keyframe_insert('default_value', frame=f)
    key(cam, 'location', 0, Vector((0, -31, 0.3)), 'SINE', 'EASE_IN_OUT')
    key(cam, 'location', n - 1, Vector((0, -28.5, 0.6)))
    vignette(cam)
    return sc


SEGMENTS.update({'swipe': seg_swipe, 'specials': seg_specials, 'combos': seg_combos, 'levels': seg_levels,
                 'climax': seg_climax, 'modes': seg_modes, 'obstacles': seg_obstacles, 'friends': seg_friends,
                 'win': seg_win, 'end': seg_end})
