"""Renders the trailer's phone head-on as a device-frame PNG whose screen opening is exactly 1290 x 2796.

blender -b -P frame.py -- <out.png>
"""
import bpy, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mglib
from mglib import *
from mathutils import Euler

out = sys.argv[sys.argv.index('--') + 1]
sc = reset()
PX = 1290 / SCREEN_W                     # pixels per unit at the screen
RW, RH = 1500, 2990
sc.render.resolution_x, sc.render.resolution_y = RW, RH
sc.render.film_transparent = True
sc.render.image_settings.color_mode = 'RGBA'
sc.render.use_motion_blur = False
sc.eevee.taa_render_samples = 64
ph = phone('Phone', frame_color=(0.80, 0.70, 0.58))
for n in ('PhoneScreen', 'PhoneSheen', 'PhoneIsland'):
    bpy.data.objects[n].hide_render = True
lights_studio(1.0)
cd = bpy.data.cameras.new('Ortho')
cd.type = 'ORTHO'
cd.sensor_fit = 'VERTICAL'
cd.ortho_scale = RH / PX
cam = bpy.data.objects.new('Ortho', cd)
sc.collection.objects.link(cam)
cam.location = (0, -30, 0)
cam.rotation_euler = Euler((math.radians(90), 0, 0))
sc.camera = cam
# a soft environment so the titanium edge catches some light
sc.world.node_tree.nodes['Background'].inputs[0].default_value = (0.5, 0.5, 0.52, 1)
sc.world.node_tree.nodes['Background'].inputs[1].default_value = 0.6
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
print('FRAME', RW, RH, 'screen at', (RW - 1290) // 2, (RH - 2796) // 2)
