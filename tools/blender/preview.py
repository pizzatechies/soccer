"""Quick Cycles renders of a model from the front, side and back, for checking shapes without the game."""
import bpy, math
from mathutils import Vector

def render(obs, out, size=420):
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 12
    scene.cycles.device = 'CPU'
    scene.cycles.use_denoising = False
    scene.render.resolution_x = size
    scene.render.resolution_y = int(size * 1.3)
    world = bpy.data.worlds.new('W'); world.use_nodes = True
    world.node_tree.nodes['Background'].inputs[0].default_value = (0.25, 0.28, 0.35, 1)
    scene.world = world
    colours = {'Skin': (0.85, 0.6, 0.45), 'Shirt': (0.15, 0.35, 0.85), 'Shorts': (0.95, 0.95, 0.95),
               'Socks': (0.15, 0.35, 0.85), 'Trim': (0.95, 0.85, 0.2), 'Boot': (0.05, 0.05, 0.06), 'Sole': (0.9, 0.9, 0.9)}
    for m in bpy.data.materials:
        if m.name in colours and m.use_nodes:
            m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*colours[m.name], 1)
    sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN'))
    sun.data.energy = 3; sun.rotation_euler = (0.8, 0.2, 0.6)
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam'))
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.3
    scene.collection.objects.link(cam); scene.camera = cam
    for name, ang in (('front', 0), ('side', 90), ('back', 180)):
        a = math.radians(ang)
        cam.location = Vector((4 * math.sin(a), -4 * math.cos(a), 1.0))
        cam.rotation_euler = (math.radians(90), 0, a)
        scene.render.filepath = f'{out}-{name}.png'
        bpy.ops.render.render(write_still=True)

def render_head(obs, out, size=360):
    """The head with each hair style in turn, front and three-quarter, laid out in a row."""
    scene = bpy.context.scene
    cols = {'Skin': (0.8, 0.55, 0.42), 'Hair': (0.12, 0.08, 0.05)}
    for m in bpy.data.materials:
        if m.name in cols and m.use_nodes:
            bsdf = m.node_tree.nodes['Principled BSDF']
            bsdf.inputs['Base Color'].default_value = (*cols[m.name], 1)
            if m.name == 'Skin':
                attr = m.node_tree.nodes.new('ShaderNodeVertexColor'); attr.layer_name = 'Col'
                mix = m.node_tree.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
                mix.inputs['Factor'].default_value = 1.0
                mix.inputs[6].default_value = (*cols['Skin'], 1)
                m.node_tree.links.new(attr.outputs['Color'], mix.inputs[7])
                m.node_tree.links.new(mix.outputs[2], bsdf.inputs['Base Color'])
    for o in bpy.data.objects:
        if o.type == 'MESH': o.hide_render = True
    head = [o for o in obs if o.name == 'Head'][0]
    styles = [o for o in obs if o.name.startswith('Hair_')]
    head.hide_render = False
    for o in obs:
        if o.name in ('Brows',): o.hide_render = False
    cam = scene.camera
    cam.data.ortho_scale = 0.36
    scene.render.resolution_x = size; scene.render.resolution_y = size
    for st in styles + [None]:
        for o in styles: o.hide_render = o is not st
        beard = bpy.data.objects.get('Beard')
        if beard: beard.hide_render = st is not None and st.name != 'Hair_Buzz'
        for name, ang in (('f', 0), ('q', 40), ('s', 90)):
            a = math.radians(ang)
            cam.location = Vector((2 * math.sin(a), -2 * math.cos(a), 0.0))
            cam.rotation_euler = (math.radians(90), 0, a)
            scene.render.filepath = f'{out}-head-{st.name if st else "bald"}-{name}.png'
            bpy.ops.render.render(write_still=True)
