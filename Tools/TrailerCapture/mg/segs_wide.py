
# ── 16:9 layouts (exec'd after segs_part.py when --wide): phones beside headlines and captions ──
# The camera sees 0.72 x D tall and 1.28 x D wide at distance D.

def wide_world(n, top=(1.0, 0.70, 0.30), bottom=(0.80, 0.24, 0.22), rays_alpha=0.05, dust_n=70):
    bd = plane('Sun', 170, 100, mat_gradient('SunMat', top, bottom, radial=True))
    bd.location = (0, 30, 0)
    rays('Rays', (0, 22, 1.0), count=16, radius=46, spin_frames=(0, max(n, 2)), spin_deg=20, alpha=rays_alpha)
    dust('Dust', dust_n, box=((-26, 26), (-4, 26), (-14, 14)), f_end=n, color=(1.0, 0.95, 0.8), strength=4.0)
    lights_studio(1.0)


def caption(name, body, size=0.62, width=None, color=CREAM, align='CENTER'):
    """Small info line: a cream face with a dark outline, lit softly so it reads on any backdrop."""
    root = empty(name)
    mf = mat_principled(name + 'F', color, rough=0.4, emission=color, emit_strength=0.55)
    mi = mat_principled(name + 'I', (0.17, 0.06, 0.02), rough=0.6)
    t = text(name + 'T', body, size, extrude=0.03, bevel=0.0, mat_face=mf, mat_side=mf, align=align)
    t.parent = root
    k = text(name + 'K', body, size, extrude=0.03, bevel=0.0, mat_face=mi, mat_side=mi, align=align)
    k.data.offset = 0.06
    k.parent = root
    k.location = (0.03, 0.08, -0.05)
    if width:
        bpy.context.view_layer.update()
        w = max(o.dimensions.x for o in (t, k))
        if w > width:
            root.scale = (width / w,) * 3
    return root


def rise_in(ob, f_in, f_out=None, dz=0.8):
    """Captions: up and in, then away."""
    p0 = Vector(ob.location)
    s0 = Vector(ob.scale)
    key(ob, 'location', f_in, p0 - Vector((0, 0, dz)), 'BACK', 'EASE_OUT')
    key(ob, 'location', f_in + 14, p0)
    key(ob, 'scale', f_in - 1, (0.0001,) * 3, 'CONSTANT')
    key(ob, 'scale', f_in, s0 * 0.6, 'BACK', 'EASE_OUT')
    key(ob, 'scale', f_in + 12, s0)
    if f_out is not None:
        key(ob, 'scale', f_out - 6, s0, 'CUBIC', 'EASE_IN')
        key(ob, 'scale', f_out, (0.0001,) * 3)
    show_between(ob, f_in - 1, f_out)


def head(name, body, x, z, size, width, palette, f_in, f_out=None, rot=0.0):
    wd = word(name, body, size, width=width, palette=palette)
    wd.location = (x, -2.5, z)
    slam(wd, f_in, f_out, rot=rot)
    show_between(wd, f_in - 1, f_out)
    return wd


def sway(ob, n, rz=(-8, 8), rx=-5):
    key(ob, 'rotation_euler', 0, Euler((math.radians(rx), 0, math.radians(rz[0]))), 'SINE', 'EASE_IN_OUT')
    key(ob, 'rotation_euler', n - 1, Euler((math.radians(rx), 0, math.radians(rz[1]))))


def fly_in(ob, f0, frm, dur=24):
    p = Vector(ob.location)
    key(ob, 'location', f0, Vector(frm), 'EXPO', 'EASE_OUT')
    key(ob, 'location', f0 + dur, p)


def wcam(n, d0=30.5, d1=28.5, z=0.0, fstop=3.0):
    focus = empty('Focus', (0, 0, 0))
    cam = camera(50, (0, -d0, z), dof_obj=focus, fstop=fstop)
    key(cam, 'location', 0, Vector((0, -d0, z)), 'SINE', 'EASE_IN_OUT')
    key(cam, 'location', n - 1, Vector((0, -d1, z)))
    return cam


def wseg_open():
    sc = reset()
    n = sec(7.95)
    frames(0, n - 1)
    T_SLAM = sec(5.99)
    focus = empty('Focus', (0, 0, 0))
    cam = camera(50, (0, -20, 0), dof_obj=focus, fstop=2.0)
    bd = plane('Night', 170, 100, mat_gradient('NightMat', (0.16, 0.06, 0.12), (0.02, 0.01, 0.02), radial=True))
    bd.location = (0, 30, 0)
    bd2 = plane('Sunburst', 170, 100, mat_gradient('SunMat', (1.0, 0.72, 0.30), (0.78, 0.20, 0.22), radial=True))
    bd2.location = (0, 29.5, 0)
    key(bd2, 'scale', T_SLAM - 1, (0.001,) * 3, 'EXPO', 'EASE_OUT')
    key(bd2, 'scale', T_SLAM + 10, (1, 1, 1))
    r, _ = rays('Rays', (0, 20, 1.0), count=16, radius=46, spin_frames=(0, n), spin_deg=35, alpha=0.035)
    key(r, 'scale', T_SLAM - 1, (0.001,) * 3, 'EXPO', 'EASE_OUT')
    key(r, 'scale', T_SLAM + 8, (1, 1, 1))
    dust('Dust', 110, box=((-24, 24), (-4, 26), (-14, 14)), f_end=n)
    lights_studio(1.0)
    rnd = random.Random(9)
    for i, (t0, side) in enumerate(((0.6, -1), (1.7, 1), (2.6, -1), (3.3, 1))):
        c = image_card(f'Pass{i}', fruit_paths()[i % 6], 3.2)
        f0 = sec(t0)
        key(c, 'location', f0, Vector((side * 2.5, 24, rnd.uniform(-2, 2))), 'LINEAR')
        key(c, 'location', f0 + 70, Vector((side * 9.5, -16, rnd.uniform(-3, 3))))
        key(c, 'rotation_euler', f0, Euler((0, 0, 0)), 'LINEAR')
        key(c, 'rotation_euler', f0 + 70, Euler((0, math.radians(side * 200), 0)))
    # logo on the left, the name on the right
    lg = logo_tile('Logo', 6.4)
    lg.location = (-5.2, 0.4, 0.2)
    key(lg, 'scale', T_SLAM - 8, (3.0,) * 3, 'BACK', 'EASE_OUT')
    key(lg, 'scale', T_SLAM, (1, 1, 1))
    key(lg, 'location', T_SLAM - 8, Vector((-2.0, -6, 0.2)), 'EXPO', 'EASE_OUT')
    key(lg, 'location', T_SLAM, Vector((-5.2, 0.4, 0.2)))
    key(lg, 'rotation_euler', T_SLAM, Euler((0, math.radians(-4), math.radians(8))), 'SINE', 'EASE_IN_OUT')
    key(lg, 'rotation_euler', n, Euler((0, math.radians(3), math.radians(14))))
    hide_before(lg, T_SLAM - 8)
    t = title('Title', (4.6, -1.0, 0.0), width=8.6)
    s0 = Vector(t.scale)
    T_NAME = T_SLAM + 14
    key(t, 'scale', T_NAME - 6, s0 * 2.6, 'BACK', 'EASE_OUT')
    key(t, 'scale', T_NAME, s0)
    key(t, 'rotation_euler', T_NAME, Euler((0, 0, math.radians(-6))), 'CUBIC', 'EASE_IN_OUT')
    key(t, 'rotation_euler', n, Euler((math.radians(-4), 0, math.radians(-12))))
    hide_before(t, T_NAME - 6)
    burst('Burst', T_SLAM, (0, 2.0, 0.2), count=40, radius=(8, 18), life=60, seed=4)
    flash(T_SLAM, 9, 0.55)
    glint_light(T_SLAM + 30, T_SLAM + 75, z=0.2)
    key(cam, 'location', 0, Vector((0, -26, 0)), 'LINEAR')
    key(cam, 'location', T_SLAM - 1, Vector((0, -21, 0)), 'EXPO', 'EASE_OUT')
    key(cam, 'location', T_SLAM + 4, Vector((0, -19.4, 0.15)), 'SINE', 'EASE_IN_OUT')
    key(cam, 'location', n - 10, Vector((0, -18.4, 0.3)), 'EXPO', 'EASE_IN')
    key(cam, 'location', n - 1, Vector((0, -12, 4.5)))
    return sc


def wseg_swipe():
    sp = seg_spec('swipe'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = wcam(n)
    wide_world(n)
    ph = phone_clips('Phone', sp['uses'], x=-7.0, z=-0.4)
    ph.scale = (1.15,) * 3
    fly_in(ph, 0, (-7.0, 4, -18))
    sway(ph, n, (-10, -4))
    beat = sec(BAR_S)
    words = (('SWIPE', 'berry', 'Drag a fruit onto its neighbour'), ('MATCH', 'sky', 'Line up three or more of a kind'),
             ('BLAST!', 'gold', 'Pop them and chain the cascades'))
    for i, (w, pal, cap) in enumerate(words):
        f_in = i * beat + (6 if i == 0 else 0)
        f_out = (i + 1) * beat if i < 2 else n - 2
        head('W' + w, w, 6.6, 2.6, 3.0, 13.0, pal, f_in, f_out, rot=(-3, 3, -2)[i])
        c = caption('C' + w, cap, 0.95, 13.5)
        c.location = (6.6, -2.5, -1.6)
        rise_in(c, f_in + 8, f_out)
    vignette(cam)
    return sc


def wseg_specials():
    sp = seg_spec('specials'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = wcam(n, 29.5, 28.0)
    wide_world(n, top=(0.98, 0.78, 0.45), bottom=(0.85, 0.35, 0.18))
    ph = phone_clips('Phone', sp['uses'], x=7.2, z=-0.4)
    ph.scale = (1.15,) * 3
    fly_in(ph, 0, (16, 3, -0.4))
    sway(ph, n, (8, 3))
    head('Head', 'JUICY SPECIALS', -6.4, 7.0, 1.6, 15.0, 'gold', 4, None)
    rows = (('STITCHED FRUIT', 'orange_stitched', 'Match 4 in a row: it clears a whole line'),
            ('JAM JAR', 'orange_jamjar', 'Match an L or a T: jam bursts all around'),
            ('BUZZY BEE', 'orange_bee', 'Match a 2x2 square: it flies to your goal'),
            ('HARVEST BASKET', 'basket', 'Match 5 in a row: every fruit of one kind'))
    for i, (label, icon, cap) in enumerate(rows):
        u = sp['uses'][i]
        f0 = sec(u['at']); f1 = f0 + int(round(u['dur'] * FPS))
        last = i == len(rows) - 1
        ic = image_card(f'I{i}', os.path.join(A, 'fruit', icon + '.png'), 4.2)
        ic.location = (-6.4, -1.5, 2.2)
        pop_in(ic, f0 + 1, 14)
        key(ic, 'rotation_euler', f0 + 1, Euler((0, math.radians(-25), 0)), 'BACK', 'EASE_OUT')
        key(ic, 'rotation_euler', f0 + 18, Euler((0, math.radians(6), 0)))
        show_between(ic, f0, None if last else f1)
        head(f'L{i}', label, -6.4, -1.6, 1.25, 13.0, ('berry', 'gold', 'sky', 'leaf')[i], f0 + 4, None if last else f1)
        c = caption(f'C{i}', cap, 0.82, 14.0)
        c.location = (-6.4, -2.5, -3.6)
        rise_in(c, f0 + 10, None if last else f1)
    vignette(cam)
    return sc


def wseg_combos():
    sp = seg_spec('combos'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = wcam(n, 31, 29.5)
    wide_world(n, top=(0.98, 0.55, 0.62), bottom=(0.45, 0.16, 0.42))
    names = ('Stitched fruit + Jam jar', 'Stitched fruit + Stitched fruit')
    for i, u in enumerate(sp['uses']):
        x = (-7.5, 7.5)[i]
        f0 = sec(u['at'])
        f1 = f0 + int(round(u['dur'] * FPS))
        # each phone plays on its own bar (in sync with the game audio) and holds a frame otherwise
        ph = phone_clips(f'P{i}', [u], x=x, z=-1.4)
        if i:
            # until its bar, the second phone holds its clip's first frame
            st = rounded_plane(f'Hold{i}', SCREEN_W, SCREEN_H, 0.95, 20)
            st.parent = ph
            st.location = (0, -PHONE_D / 2 - 0.0095, 0)
            st.data.materials.append(mat_image(f'HoldM{i}', clip_path(u)[:-4] + '_first.png', 1.0))
            show_between(st, 0, f0)
        fly_in(ph, 4 * i, (x * 2.2, 3, -1.4))
        sway(ph, n, ((-6, 4), (6, -4))[i])
        dim = mat_emit(f'Dim{i}', (0, 0, 0), 1.0, alpha=0.999)
        dp = rounded_plane(f'Dim{i}', SCREEN_W, SCREEN_H, 0.95, 20, uv=False)
        dp.parent = ph
        dp.location = (0, -PHONE_D / 2 - 0.02, 0)
        dp.data.materials.append(dim)
        mix = dim.node_tree.nodes['Mix Shader']
        keys = ((0, 0.5), (f0 - 1, 0.5), (f0 + 6, 0.0), (f1, 0.0), (f1 + 6, 0.5)) if i else ((0, 0.0), (f1, 0.0), (f1 + 6, 0.5))
        for f, v in keys:
            mix.inputs[0].default_value = v
            mix.inputs[0].keyframe_insert('default_value', frame=max(0, f))
        c = caption(f'C{i}', names[i], 0.78, 9.0)
        c.location = (x, -2.5, -8.9)
        rise_in(c, 10 + i * sec(BAR_S), None)
        mk = f0 + 26
        flash(mk, 6, 0.22)
        burst(f'B{i}', mk, (x, -3, -0.5), count=16, radius=(5, 10), life=40, seed=10 + i)
    head('Combo', 'SPECIAL COMBOS!', 0, 8.3, 1.8, 20.0, 'gold', 6, n - 3, rot=-2)
    vignette(cam)
    return sc


def wseg_levels():
    sp = seg_spec('levels'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = wcam(n, 30, 28.5)
    wide_world(n, top=(0.55, 0.85, 1.0), bottom=(0.20, 0.45, 0.85))
    ph = phone_clips('Phone', sp['uses'], x=7.0, z=-0.4)
    ph.scale = (1.15,) * 3
    sway(ph, n, (8, 2))
    for u in sp['uses']:
        f0 = sec(u['at'])
        key(ph, 'scale', f0, (1.2,) * 3, 'BACK', 'EASE_OUT')
        key(ph, 'scale', f0 + 8, (1.15,) * 3)
    cnt = word('Count', '1,000', 3.4, width=13.0, palette='gold')
    cnt.location = (-6.6, -2.6, 5.2)
    slam(cnt, 2, None, frm=1.8)
    lv = word('Lv', 'LEVELS', 1.6, width=9.0, palette='berry')
    lv.location = (-6.6, -2.6, 1.9)
    slam(lv, 10, None)
    show_between(lv, 9, None)
    shapes = caption('Shapes', 'Hearts, donuts, islands, zigzags, steps...', 0.78, 14.5)
    shapes.location = (-6.6, -2.5, -0.9)
    rise_in(shapes, sec(0.9), None)
    worlds = word('Worlds', '4 WORLDS', 1.25, width=8.0, palette='sky')
    worlds.location = (-6.6, -2.8, -3.9)
    slam(worlds, sec(2 * BAR_S), None)
    show_between(worlds, sec(2 * BAR_S) - 1, None)
    more = caption('More', 'Rivers, conveyors and topsy-turvy gravity', 0.78, 14.5)
    more.location = (-6.6, -2.5, -6.4)
    rise_in(more, sec(2 * BAR_S) + 10, None)
    texts = [o for o in bpy.data.objects if o.name.startswith('Count') and o.type == 'FONT']
    f_end = sec(2 * BAR_S)

    def upd(scene, *_):
        f = scene.frame_current
        v = int(round(1000 * min(1.0, (max(f, 0) / f_end) ** 0.6))) if f < f_end else 1000
        for o in texts:
            o.data.body = f'{v:,}'
    bpy.app.handlers.frame_change_pre.append(upd)
    vignette(cam)
    return sc


def wseg_climax():
    sp = seg_spec('climax'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = wcam(n, 26, 24.5, fstop=2.4)
    wide_world(n, top=(1.0, 0.62, 0.30), bottom=(0.70, 0.12, 0.20), rays_alpha=0.07)
    ph = phone_clips('Phone', sp['uses'], x=0.0, z=-0.6)
    ph.scale = (1.12,) * 3
    sway(ph, n, (-4, 4), rx=-3)
    hit = sec(sp['uses'][0].get('event') or 0.45)
    flash(hit, 10, 0.5)
    shake(cam, hit, 22, 0.3)
    burst('ClimaxBurst', hit, (0, -3, 0), count=36, radius=(8, 17), life=55, seed=41)
    head('Mega', 'MEGA', -9.6, 2.2, 2.6, 9.0, 'berry', hit + 2, n - 2, rot=-4)
    head('Blast', 'BLAST!', 9.6, 2.2, 2.6, 9.5, 'gold', hit + 8, n - 2, rot=4)
    c = caption('Tip', 'Swap two harvest baskets: the whole board pops', 0.8, 8.6)
    c.location = (-8.4, -2.5, -1.2)
    rise_in(c, hit + 16, n - 2)
    vignette(cam)
    return sc


def wseg_modes():
    sp = seg_spec('modes'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = wcam(n, 34, 32.5)
    wide_world(n, top=(0.70, 0.95, 0.60), bottom=(0.20, 0.55, 0.30))
    slots = {'phoneL': (-10.0, 1.5, 12), 'phoneC': (0.0, -0.5, 0), 'phoneR': (10.0, 1.5, -12)}
    names = {'S11_liquid': 'Liquid: fill the board with juice', 'S16_gravity': 'Gravity: fruit fall up',
             'S17_freedom': 'Freedom: free the locked fruit'}
    for i, u in enumerate(sp['uses']):
        x, y, rz = slots[u['slot']]
        u2 = dict(u, at=0.0)
        ph = phone_clips(f'P{i}', [u2], x=x, z=-0.8)
        ph.location.y = y
        ph.scale = (0.9,) * 3
        fly_in(ph, 4 * i, (x, y + 8, -16))
        key(ph, 'rotation_euler', 4 * i + 24, Euler((math.radians(-4), 0, math.radians(rz))), 'SINE', 'EASE_IN_OUT')
        key(ph, 'rotation_euler', n - 1, Euler((math.radians(-4), 0, math.radians(rz * 0.6))))
        c = caption(f'N{i}', names.get(u['clip'], ''), 0.72, 8.6)
        c.location = (x, -3.0, -9.4)
        rise_in(c, 18 + 5 * i, None)
    head('Modes', '8 GAME MODES', 0, 9.2, 2.0, 22.0, 'gold', 8, n - 3)
    allm = caption('All', 'Collect   Score   Thaw   Unchain   Clean   Demolish   Freedom   Liquid', 0.7, 30.0)
    allm.location = (0, -3.0, 6.7)
    rise_in(allm, 16, n - 3)
    vignette(cam)
    return sc


def wseg_obstacles():
    sp = seg_spec('obstacles'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = wcam(n, 30, 28.5)
    wide_world(n, top=(0.75, 0.90, 1.0), bottom=(0.25, 0.40, 0.75))
    ph = phone_clips('Phone', sp['uses'], x=-7.2, z=-0.4)
    ph.scale = (1.15,) * 3
    fly_in(ph, 0, (-16, 3, -0.4))
    sway(ph, n, (-8, -3))
    head('Tricky', 'TRICKY', 6.6, 5.0, 2.4, 11.0, 'sky', 4, n - 2, rot=-3)
    head('Obst', 'OBSTACLES', 6.6, 1.6, 2.0, 13.0, 'berry', 10, n - 2, rot=2)
    c1 = caption('List', 'Honey, crates, stone, jam, ice and twine', 0.8, 13.5)
    c1.location = (6.6, -2.5, -1.6)
    rise_in(c1, 18, n - 2)
    c2 = caption('Tip', 'Specials smash what a match cannot', 0.8, 13.5)
    c2.location = (6.6, -2.5, -3.6)
    rise_in(c2, sec(BAR_S), n - 2)
    vignette(cam)
    return sc


def wseg_friends():
    sp = seg_spec('friends'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = wcam(n, 32, 30.5)
    wide_world(n, top=(1.0, 0.85, 0.55), bottom=(0.95, 0.45, 0.35))
    ph = phone_clips('Phone', sp['uses'], x=0.0, z=-1.4)
    ph.scale = (0.95,) * 3
    sway(ph, n, (-5, 5))
    chars = ['clover-chick', 'penny-piglet', 'biscuit-bunny', 'puddles-duckling', 'buzz-bee', 'maple-calf',
             'hopper-frog', 'woolly-lamb', 'scout-puppy', 'mittens-kitten', 'bramble-hedgehog', 'goldie-hen']
    rnd = random.Random(5)
    for i, c in enumerate(chars):
        side = -1 if i < 6 else 1
        k = i % 6
        x = side * (7.0 + (k % 3) * 3.6)
        z = 2.6 - (k // 3) * 6.2 + (k % 2) * 0.8
        card = image_card(f'F{i}', os.path.join(A, 'chars', c + '_full.png'), 3.6)
        card.location = (x, -2.0, z)
        f0 = 6 + i * 5
        pop_in(card, f0, 16)
        key(card, 'rotation_euler', f0 + 16, Euler((0, math.radians(rnd.uniform(-6, 6)), 0)), 'SINE', 'EASE_IN_OUT')
        key(card, 'rotation_euler', n - 1, Euler((0, math.radians(rnd.uniform(-6, 6)), 0)))
        show_between(card, f0, None)
    head('Meet', 'MEET 12 FARM FRIENDS', 0, 8.6, 1.7, 24.0, 'leaf', 4, n - 3)
    c = caption('Cap', 'They cheer you on, explain new tricks and join as you explore', 0.72, 26.0)
    c.location = (0, -3.0, -9.3)
    rise_in(c, 20, n - 3)
    vignette(cam)
    return sc


def wseg_win():
    sp = seg_spec('win'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = wcam(n, 30, 28.5)
    wide_world(n, top=(0.85, 0.65, 1.0), bottom=(0.40, 0.18, 0.62))
    ph = phone_clips('Phone', sp['uses'], x=7.2, z=-0.4)
    ph.scale = (1.15,) * 3
    fly_in(ph, 0, (16, 3, -0.4))
    sway(ph, n, (8, 3))
    f1 = sec(sp['uses'][1]['at'])
    head('Frenzy', 'FRUIT FRENZY!', -6.6, 4.0, 2.2, 14.0, 'berry', 3, f1)
    c1 = caption('C1', 'Leftover moves turn into specials', 0.85, 14.0)
    c1.location = (-6.6, -2.5, 0.8)
    rise_in(c1, 10, f1)
    head('Win', 'WIN BIG!', -6.6, 4.0, 2.4, 13.0, 'gold', f1 + 2, n - 2)
    c2 = caption('C2', 'Ribbons, stars and coins for every win', 0.85, 14.0)
    c2.location = (-6.6, -2.5, 0.8)
    rise_in(c2, f1 + 10, n - 2)
    flash(f1, 6, 0.3)
    burst('WinBurst', f1 + 4, (7.2, -4, 2.0), count=20, radius=(5, 10), life=50, seed=21)
    vignette(cam)
    return sc


def wseg_end():
    sp = seg_spec('end'); n = sp['frames']
    sc = reset(); frames(0, n - 1)
    cam = wcam(n, 31, 29.0)
    wide_world(n, rays_alpha=0.05, dust_n=90)
    ph = phone_clips('Phone', sp['uses'], x=9.6, z=-1.0)
    ph.scale = (0.95,) * 3
    fly_in(ph, 0, (20, 2, -1.0), 26)
    sway(ph, n, (10, 4))
    lg = logo_tile('Logo', 6.0)
    key(lg, 'location', 8, Vector((-11.0, 0.5, 14)), 'BACK', 'EASE_OUT')
    key(lg, 'location', 28, Vector((-11.0, 0.5, 2.0)))
    key(lg, 'rotation_euler', 28, Euler((0, math.radians(-3), math.radians(10))), 'SINE', 'EASE_IN_OUT')
    key(lg, 'rotation_euler', n - 1, Euler((0, math.radians(3), math.radians(14))))
    show_between(lg, 8, None)
    t = title('Title', (-1.0, -1.5, 2.6), width=10.0)
    s0 = Vector(t.scale)
    key(t, 'scale', 6, s0 * 3.0, 'BACK', 'EASE_OUT')
    key(t, 'scale', 14, s0)
    show_between(t, 6, None)
    tag = word('Tag', 'SWIPE. MATCH. BLAST!', 1.0, width=12.0, palette='cream')
    tag.location = (-2.5, -3.5, -3.4)
    slam(tag, sec(1.0), None, frm=1.6)
    show_between(tag, sec(1.0) - 1, None)
    chars = ['penny-piglet', 'clover-chick', 'biscuit-bunny', 'buzz-bee', 'hopper-frog', 'mittens-kitten', 'scout-puppy', 'woolly-lamb']
    for i, c in enumerate(chars):
        x = -16.5 + i * 2.6
        card = image_card(f'E{i}', os.path.join(A, 'chars', c + '_full.png'), 2.8)
        key(card, 'location', 40 + i * 4, Vector((x, -5.0, -16)), 'BACK', 'EASE_OUT')
        key(card, 'location', 58 + i * 4, Vector((x, -5.0, -8.0 + (i % 2) * 0.35)))
    hit = sec(58.49 - sp['start'])
    flash(hit, 8, 0.35)
    glint_light(hit + 2, hit + 40, z=2.6)
    burst('EndBurst', hit, (-4, -1, 2.0), count=30, radius=(8, 16), life=55, seed=31)
    fb = mat_emit('FadeMat', (0, 0, 0), 1.0, alpha=0.999)
    fp = plane('Fade', 80, 50, fb)
    fp.location = (0, -14, 0)
    mix = fb.node_tree.nodes['Mix Shader']
    for f, v in ((n - 32, 0.0), (n - 1, 1.0)):
        mix.inputs[0].default_value = v
        mix.inputs[0].keyframe_insert('default_value', frame=f)
    vignette(cam)
    return sc


SEGMENTS.update({'open': wseg_open, 'swipe': wseg_swipe, 'specials': wseg_specials, 'combos': wseg_combos,
                 'levels': wseg_levels, 'climax': wseg_climax, 'modes': wseg_modes, 'obstacles': wseg_obstacles,
                 'friends': wseg_friends, 'win': wseg_win, 'end': wseg_end})
