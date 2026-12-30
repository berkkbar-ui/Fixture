"""Quick pictures of arrays in Blender, for whoever makes models: clay in daylight, each figure in a column and each angle in a row."""
import math
import numpy as np


def clay(figures, out, angles=(0,), wide=420, high=None, middle=.93, tall=1.98, smooth=True, turns=None, lens=95, close=None):
    """figures: lists of (vertices, faces, colour) or (vertices, faces, colour, roughness). angles: degrees around him, 0 from in front. close: a point to look at and the
    height of the picture there, instead of the whole man."""
    import bpy
    from mathutils import Vector
    from PIL import Image
    high = high or round(wide * 2.0)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y, scene.render.film_transparent = wide, high, False
    scene.view_settings.view_transform = "AgX"
    world = scene.world = bpy.data.worlds.new("sky")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (.42, .50, .62, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = .75
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.data.angle, sun.rotation_euler = 4.2, .03, (math.radians(50), 0, math.radians(180 + 38))
    scene.collection.objects.link(sun)
    camera = scene.camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    camera.data.lens = lens
    camera.data.sensor_fit, camera.data.sensor_height = "VERTICAL", 36
    scene.collection.objects.link(camera)
    # A floor that catches the shadow.
    floor = bpy.data.meshes.new("floor")
    floor.from_pydata([(-9, -9, 0), (9, -9, 0), (9, 9, 0), (-9, 9, 0)], [], [(0, 1, 2, 3)])
    ground = bpy.data.objects.new("floor", floor)
    ground.data.materials.append(paint(bpy, (.10, .17, .05), .9))
    scene.collection.objects.link(ground)
    # Few pictures stand in one row.
    row_of = lambda k, a: (k * len(angles) + a, 0) if len(figures) * len(angles) <= 6 else (k, a)
    spots = [row_of(k, a) for k in range(len(figures)) for a in range(len(angles))]
    sheet = Image.new("RGB", (wide * (max(x for x, _ in spots) + 1), high * (max(y for _, y in spots) + 1)))
    for k, pieces in enumerate(figures):
        made = []
        for piece in pieces:
            v, faces, colour, rough = (*piece, .6)[:4]
            mesh = bpy.data.meshes.new("piece")
            mesh.from_pydata(np.asarray(v, float).tolist(), [], [tuple(map(int, f)) for f in faces])
            if smooth:
                mesh.shade_smooth()
            mesh.materials.append(paint(bpy, colour, rough))
            obj = bpy.data.objects.new("piece", mesh)
            scene.collection.objects.link(obj)
            made.append(obj)
        for row, angle in enumerate(angles):
            a = math.radians(angle)
            target = Vector(close[0]) if close else Vector((0, 0, middle))
            size = close[1] if close else tall
            far = size / 2 / math.tan(math.atan(36 / 2 / lens))
            camera.location = target + Vector((math.sin(a) * far, math.cos(a) * far, far * .05))
            camera.rotation_euler = (target - camera.location).to_track_quat("-Z", "Y").to_euler()
            scene.render.filepath = str(out) + ".part.png"
            bpy.ops.render.render(write_still=True)
            x, y = row_of(k, row)
            sheet.paste(Image.open(str(out) + ".part.png").convert("RGB"), (x * wide, y * high))
        for obj in made:
            bpy.data.objects.remove(obj)
    import os
    os.remove(str(out) + ".part.png")
    sheet.save(out)
    print("drawn", out, flush=True)


def paint(bpy, colour, rough):
    material = bpy.data.materials.new("paint")
    material.use_nodes = True
    node = material.node_tree.nodes["Principled BSDF"]
    node.inputs["Base Color"].default_value = (*colour, 1)
    node.inputs["Roughness"].default_value = rough
    return material
