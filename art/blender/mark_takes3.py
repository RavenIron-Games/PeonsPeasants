"""ASSET-001 The mark a townsperson carries, ROUND 3: a ring at their feet and a glow, on the mod's own townsfolk.

    blender -b --factory-startup --python-exit-code 1 -P mark_takes3.py -- <ABSOLUTE out dir> <ring textures dir> <bodies dir> [key ...]

The owner's direction (2026-12-13, relayed by the lead from his answers): "Mark the person, not the air", and for what the
marks say, "B & D with the cicle at there feet and the glow" (B: the objects, a scroll, a tick, an hourglass, properly
drawn; D: colour and light, gold for an offer, green for a hand-in, grey for in progress). Nothing floats over a head.

What is real here and what is not:
  - THE TOWNSFOLK are the mod's own approved bodies (unity-project/Assets/PeonsPeasantsBodies/<id>.fbx with <id>_albedo.png),
    in a frame of their own Work or Walk loop. Not mannequins.
  - THE RING is drawn art (a picture model's takes on the local graphics card, three seeds), keyed and tinted by
    ring_prep.py, laid on the ground as the mod lays its placeholder: MarkRules.RingRadius 0.60 m, lifted 0.04 m.
  - THE GLOW on the body is a stand-in built here for each of three kinds (a column of light, a real light, motes and a
    rim): it shows the idea and its cost, not finished effect work.
  - THE GROUND is Blender's (procedural grass, planks, snow) and so is the light. How any of it looks under the game's own
    light, grass, fog and bloom is NOT ASSESSED until it runs there. A strip of stills is not motion.

Three wholes (a ring style with a glow kind), each in three takes (the drawn ring's seeds 11, 23, 37):
    whole-stone   a carved stone circle,          the symbol flat at the four quarters,   glow: a soft column of light
    whole-iron    an iron band inlaid with light, a small standing stone with the symbol, glow: a real light on the person
    whole-light   a rune ring of light,           the symbol flat at the four quarters,   glow: rising motes and a rim of light
"""
import json
import math
import os
import random
import sys

import bmesh
import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Matrix, Vector

RADIUS, LIFT, TURN_PER_S = 0.60, 0.04, 10.0          # Npcs/Rules/MarkRules.cs: RingRadius, Lift, TurnDegreesPerSecond
FOV_V, W, H, EYE = 65.0, 1920, 1080, 1.7
STATE = {"offer": (0.98, 0.74, 0.18), "ready": (0.30, 0.90, 0.52), "progress": (0.78, 0.82, 0.88)}
KINDS = ("offer", "ready", "progress")
BODY = {"offer": ("commoner_f", "Work"), "ready": ("smith_m", "Work"), "progress": ("robe_m", "Work")}
WHOLES = {
    "whole-stone": ("ring-stone", "column", "a carved stone circle, a column of light"),
    "whole-iron": ("ring-iron", "light", "an iron band, a standing stone, a real light"),
    "whole-light": ("ring-light", "motes", "a rune ring of light, motes and a rim"),
}
DISTANCES = (3.0, 12.0, 28.0)
FRACTIONS = ((-0.56, -0.24, 0.06), (0.30, 0.43, 0.56), (0.67, 0.77, 0.87))
ARGS = {}
_images, _bodies = {}, {}


# ---- materials -----------------------------------------------------------------------------------------------------------
def nodes_of(name):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    return mat, nt, nt.nodes["Principled BSDF"], nt.nodes["Material Output"]


def blended(mat):
    for attr, val in (("surface_render_method", "BLENDED"), ("blend_method", "BLEND")):
        try:
            setattr(mat, attr, val)
        except Exception:
            pass


def image(path, data=False):
    if path not in _images:
        img = bpy.data.images.load(path)
        if data:
            img.colorspace_settings.name = 'Non-Color'
        _images[path] = img
    return _images[path]


def lit(rgb, rough=0.9):
    mat, nt, bsdf, out = nodes_of("lit")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1)
    bsdf.inputs["Roughness"].default_value = rough
    return mat


def glow_mat(rgb, strength=1.0, alpha=1.0):
    mat, nt, bsdf, out = nodes_of("glow")
    nt.nodes.remove(bsdf)
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value, em.inputs["Strength"].default_value = (*rgb, 1), strength
    if alpha >= 0.999:
        nt.links.new(em.outputs[0], out.inputs["Surface"])
    else:
        tr, mix = nt.nodes.new("ShaderNodeBsdfTransparent"), nt.nodes.new("ShaderNodeMixShader")
        mix.inputs[0].default_value = alpha
        nt.links.new(tr.outputs[0], mix.inputs[1])
        nt.links.new(em.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs["Surface"])
        blended(mat)
    return mat


def ring_mat(tex, glow, strength):
    """The drawn ring: lit like the stone or iron it shows, see-through where the picture was black, shining where its light is."""
    mat, nt, bsdf, out = nodes_of("ring")
    col, g = nt.nodes.new("ShaderNodeTexImage"), nt.nodes.new("ShaderNodeTexImage")
    col.image, g.image = image(tex), image(glow, True)
    col.extension = g.extension = 'CLIP'
    mul = nt.nodes.new("ShaderNodeMath")
    mul.operation = 'MULTIPLY'
    mul.inputs[1].default_value = strength
    nt.links.new(g.outputs["Color"], mul.inputs[0])
    nt.links.new(col.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(col.outputs["Alpha"], bsdf.inputs["Alpha"])
    for name in ("Emission Color", "Emission"):
        if name in bsdf.inputs:
            nt.links.new(col.outputs["Color"], bsdf.inputs[name])
            break
    nt.links.new(mul.outputs[0], bsdf.inputs["Emission Strength"])
    bsdf.inputs["Roughness"].default_value = 0.85
    blended(mat)
    return mat


def column_mat(rgb):
    """A soft column of light: strongest at the ground, gone by the shoulders."""
    mat, nt, bsdf, out = nodes_of("column")
    nt.nodes.remove(bsdf)
    tc, sep = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeSeparateXYZ")
    inv, pw, mul = nt.nodes.new("ShaderNodeMath"), nt.nodes.new("ShaderNodeMath"), nt.nodes.new("ShaderNodeMath")
    inv.operation, pw.operation, mul.operation = 'SUBTRACT', 'POWER', 'MULTIPLY'
    inv.inputs[0].default_value, pw.inputs[1].default_value, mul.inputs[1].default_value = 1.0, 1.8, 0.42
    em, tr, mix = nt.nodes.new("ShaderNodeEmission"), nt.nodes.new("ShaderNodeBsdfTransparent"), nt.nodes.new("ShaderNodeMixShader")
    em.inputs["Color"].default_value, em.inputs["Strength"].default_value = (*rgb, 1), 1.6
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    nt.links.new(sep.outputs["Z"], inv.inputs[1])
    nt.links.new(inv.outputs[0], pw.inputs[0])
    nt.links.new(pw.outputs[0], mul.inputs[0])
    nt.links.new(mul.outputs[0], mix.inputs[0])
    nt.links.new(tr.outputs[0], mix.inputs[1])
    nt.links.new(em.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])
    blended(mat)
    return mat


def ground_mat(kind):
    mat, nt, bsdf, out = nodes_of("ground-" + kind)
    tc, mp = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeMapping")
    nt.links.new(tc.outputs["Object"], mp.inputs[0])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    bump = nt.nodes.new("ShaderNodeBump")
    if kind == "planks":        # a plank floor: long boards, a dark gap between them, grain along each
        brick = nt.nodes.new("ShaderNodeTexBrick")
        brick.inputs["Scale"].default_value = 1.0
        brick.inputs["Mortar Size"].default_value = 0.012
        brick.inputs["Brick Width"].default_value, brick.inputs["Row Height"].default_value = 2.6, 0.22
        brick.inputs["Color1"].default_value, brick.inputs["Color2"].default_value = (0.26, 0.16, 0.085, 1), (0.20, 0.12, 0.06, 1)
        brick.inputs["Mortar"].default_value = (0.03, 0.02, 0.012, 1)
        grain = nt.nodes.new("ShaderNodeTexNoise")
        mp.inputs["Scale"].default_value = (1.0, 1.0, 1.0)
        grain.inputs["Scale"].default_value = 60.0
        mixc = nt.nodes.new("ShaderNodeMixRGB")
        mixc.blend_type, mixc.inputs[0].default_value = 'MULTIPLY', 0.35
        nt.links.new(mp.outputs[0], brick.inputs[0])
        nt.links.new(brick.outputs["Color"], mixc.inputs[1])
        nt.links.new(grain.outputs["Fac"], mixc.inputs[2])
        nt.links.new(mixc.outputs[0], bsdf.inputs["Base Color"])
        nt.links.new(brick.outputs["Fac"], bump.inputs["Height"])
        bump.inputs["Strength"].default_value = 0.6
        bsdf.inputs["Roughness"].default_value = 0.7
    else:
        big, fine = nt.nodes.new("ShaderNodeTexNoise"), nt.nodes.new("ShaderNodeTexNoise")
        big.inputs["Scale"].default_value, fine.inputs["Scale"].default_value = 0.9, 38.0
        big.inputs["Detail"].default_value = fine.inputs["Detail"].default_value = 8.0
        add = nt.nodes.new("ShaderNodeMath")
        add.operation = 'ADD'
        nt.links.new(mp.outputs[0], big.inputs[0])
        nt.links.new(mp.outputs[0], fine.inputs[0])
        nt.links.new(big.outputs["Fac"], add.inputs[0])
        nt.links.new(fine.outputs["Fac"], add.inputs[1])
        nt.links.new(add.outputs[0], ramp.inputs[0])
        stops = ramp.color_ramp.elements
        stops[0].position, stops[1].position = 0.75, 1.25
        if kind == "snow":
            stops[0].color, stops[1].color = (0.62, 0.68, 0.80, 1), (0.92, 0.94, 0.97, 1)
            bsdf.inputs["Roughness"].default_value = 0.55
        else:
            stops[0].color, stops[1].color = (0.045, 0.085, 0.022, 1), (0.16, 0.24, 0.07, 1)
            bsdf.inputs["Roughness"].default_value = 0.95
        nt.links.new(ramp.outputs[0], bsdf.inputs["Base Color"])
        nt.links.new(fine.outputs["Fac"], bump.inputs["Height"])
        bump.inputs["Strength"].default_value = 0.35 if kind == "snow" else 0.8
    nt.links.new(bump.outputs[0], bsdf.inputs["Normal"])
    return mat


# ---- meshes --------------------------------------------------------------------------------------------------------------
def emit(bm, mat, xf, smooth=False, shadow=True, name="part"):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    if smooth:
        for p in me.polygons:
            p.use_smooth = True
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    ob.matrix_world = xf
    ob.visible_shadow = shadow
    bpy.context.scene.collection.objects.link(ob)
    return ob


def plane(size):
    """A flat square of half-size `size` in x-y, with a 0..1 UV."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    v = [bm.verts.new((x * size, y * size, 0)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    f = bm.faces.new(v)
    for loop, (u, w) in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
        loop[uv].uv = (u, w)
    return bm


def box(size):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bm.transform(Matrix.Diagonal((*size, 1)))
    return bm


def ground(kind, size=120.0, xf=None):
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=size)
    return emit(bm, ground_mat(kind), xf or Matrix.Identity(4), name="ground")


def tall_grass(centre, radius, seed, count=2600):
    """Blades of tall grass as thin leaning triangles: what hides a thing that lies on the ground."""
    rng = random.Random(seed)
    bm = bmesh.new()
    for _ in range(count):
        a, r = rng.uniform(0, 2 * math.pi), radius * math.sqrt(rng.random())
        x, y, h, w = centre[0] + r * math.cos(a), centre[1] + r * math.sin(a), rng.uniform(0.22, 0.46), rng.uniform(0.012, 0.03)
        t, lean = rng.uniform(0, math.pi), rng.uniform(-0.10, 0.10)
        dx, dy = math.cos(t) * w, math.sin(t) * w
        bm.faces.new([bm.verts.new((x - dx, y - dy, 0)), bm.verts.new((x + dx, y + dy, 0)), bm.verts.new((x + lean, y + lean, h))])
    return emit(bm, lit((0.10, 0.19, 0.05)), Matrix.Identity(4), shadow=False, name="grass")


# ---- the townsfolk: the mod's own bodies ---------------------------------------------------------------------------------
def body(body_id, action, frame):
    """Import a body (its own armature, its own albedo), give it the loop asked for, and return (armature, meshes)."""
    before, acts = set(bpy.data.objects), set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ARGS["bodies"], body_id + ".fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == 'ARMATURE')
    meshes = [o for o in new if o.type == 'MESH']
    mat, nt, bsdf, out = nodes_of("body-" + body_id)
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = image(os.path.join(ARGS["bodies"], body_id + "_albedo.png"))
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85
    for m in meshes:
        m.data.materials.clear()
        m.data.materials.append(mat)
        for p in m.data.polygons:
            p.use_smooth = True
    act = next((a for a in bpy.data.actions if a not in acts and a.name.rsplit("|", 1)[-1].split(".")[0] == action), None)
    if act is not None:
        arm.animation_data_create()
        arm.animation_data.action = act
        try:
            if getattr(act, "slots", None) and len(act.slots):
                arm.animation_data.action_slot = act.slots[0]
        except Exception:
            pass
    return arm, meshes


FACING = 0.0      # what a yaw of 0 needs so that a body faces -y (towards a camera that looks along +y); settled from a render


def stand(arm, at, yaw, up=None):
    """Put a body's feet at a point, facing a yaw. Its loop keys the armature's own place, so it is moved by a parent, never directly.
    On a slope it still stands upright, as the game's townsfolk do."""
    root = bpy.data.objects.new("stand", None)
    root.location = at
    root.rotation_euler = (0, 0, yaw + FACING)
    bpy.context.scene.collection.objects.link(root)
    arm.parent = root


# ---- one marked person ----------------------------------------------------------------------------------------------------
def marked(whole, seed, kind, at, yaw, phase, cam_at, up=Vector((0, 0, 1)), action=None, lamp_ok=True, size=1.0):
    style, glow, _ = WHOLES[whole]
    rgb = STATE[kind]
    quiet = 0.55 if kind == "progress" else 1.0
    breath = 1.0 + 0.25 * math.sin(2 * math.pi * phase * (2 if kind == "ready" else 1))
    body_id, act = BODY[kind]
    arm, meshes = body(body_id, action or act, 1 + int(phase * 40))
    stand(arm, at, yaw)
    # the ring: on the ground under the feet, leaning with it, turned as far as the moment says
    tex = os.path.join(ARGS["tex"], "%s-s%d-%s.png" % (style, seed, kind))
    lean = Vector((0, 0, 1)).rotation_difference(up).to_matrix().to_4x4()
    turn = Matrix.Rotation(math.radians(360.0 * phase / 6.0 * 1.0 + 20.0), 4, 'Z')        # a sixth of a turn across the strip (10 degrees a second for six seconds)
    xf = Matrix.Translation(Vector(at) + up * LIFT) @ lean @ turn
    emit(plane(RADIUS * size), ring_mat(tex, tex[:-4] + "-glow.png", 2.2 * quiet * breath), xf, shadow=False, name="ring")
    centre = Vector(at) + Vector((0, 0, 1.0))
    if glow == "column":            # one unlit, see-through shell round the person: no light, nothing to cap
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=False, segments=24, radius1=0.52 * size, radius2=0.40 * size, depth=1.9)
        bm.transform(Matrix.Translation((0, 0, 0.95)))
        col = emit(bm, column_mat(tuple(c * quiet * breath for c in rgb)), Matrix.Translation(Vector(at) + up * LIFT), smooth=True, shadow=False, name="column")
    elif glow == "light":           # a real light on the person (capped in the game: the nearest few only), and the symbol on a small standing stone
        if lamp_ok:
            lamp = bpy.data.objects.new("mark-light", bpy.data.lights.new("mark-light", 'POINT'))
            lamp.location, lamp.data.color, lamp.data.energy, lamp.data.shadow_soft_size = centre + Vector((0, 0, 0.15)), rgb, 22.0 * quiet * breath, 0.25
            lamp.data.use_shadow = False
            bpy.context.scene.collection.objects.link(lamp)
        to_cam = Vector((cam_at[0] - at[0], cam_at[1] - at[1], 0))
        to_cam = to_cam.normalized() if to_cam.length > 1e-4 else Vector((0, -1, 0))
        foot = Vector(at) + to_cam * (RADIUS * 0.80 * size)
        face = Matrix.Rotation(math.atan2(-to_cam.x, to_cam.y) + math.pi, 4, 'Z')
        slab = box((0.27, 0.07, 0.36))
        bmesh.ops.bevel(slab, geom=slab.edges[:], offset=0.018, segments=2, affect='EDGES')
        emit(slab, lit((0.20, 0.20, 0.21)), Matrix.Translation(foot + Vector((0, 0, 0.18))) @ face, name="stone")
        sig = os.path.join(ARGS["tex"], "sigil-s%d-%s.png" % (seed, kind))
        emit(plane(0.115), ring_mat(sig, sig, 3.0 * quiet), Matrix.Translation(foot + Vector((0, 0, 0.20)) + to_cam * 0.037) @ face @ Matrix.Rotation(math.radians(90), 4, 'X') @ Matrix.Rotation(math.pi, 4, 'Z'),
             shadow=False, name="sigil")
    else:                           # motes that rise, and a rim of light round the body (the body drawn a second time, a little larger)
        rng = random.Random(seed * 31 + KINDS.index(kind))
        mote = glow_mat(rgb, 2.4 * quiet)
        for i in range(12):
            a, r, off, s = rng.uniform(0, 2 * math.pi), rng.uniform(0.25, 0.55) * size, rng.random(), rng.uniform(0.014, 0.026)
            z = 0.10 + 1.6 * ((phase + off) % 1.0)
            bm = bmesh.new()
            v = [bm.verts.new(p) for p in ((0, 0, s * 1.6), (s, 0, 0), (0, 0, -s * 1.6), (-s, 0, 0), (0, s, 0), (0, -s, 0))]
            for f in ((0, 1, 4), (0, 4, 3), (0, 3, 5), (0, 5, 1), (2, 4, 1), (2, 3, 4), (2, 5, 3), (2, 1, 5)):
                bm.faces.new([v[k] for k in f])
            emit(bm, mote, Matrix.Translation(Vector(at) + Vector((r * math.cos(a), r * math.sin(a), z))), shadow=False, name="mote")
        rim = glow_mat(rgb, 1.8 * quiet * breath)
        rim.use_backface_culling = True
        for m in meshes:
            m.data.materials.append(rim)
            mod = m.modifiers.new("rim", 'SOLIDIFY')
            mod.thickness, mod.offset, mod.use_flip_normals, mod.material_offset = 0.9, 1.0, True, 1      # the mesh is in centimetres under its armature
            mod.use_rim = False
    return arm


# ---- scenes ---------------------------------------------------------------------------------------------------------------
def new_scene(w, h):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _images.clear()
    sc = bpy.context.scene
    for engine in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try:
            sc.render.engine = engine
            break
        except Exception:
            pass
    sc.view_settings.view_transform = 'Standard'
    sc.render.image_settings.file_format = 'PNG'
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = w, h, 100
    try:
        sc.eevee.taa_render_samples = 32
    except Exception:
        pass
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    sc.world = world
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN'))
    sun.rotation_euler = (math.radians(52), math.radians(6), math.radians(-38))
    sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.sensor_fit, cam.data.angle_y = 'VERTICAL', math.radians(FOV_V)
    cam.data.clip_start, cam.data.clip_end = 0.1, 500
    sc.collection.objects.link(cam)
    sc.camera = cam
    return sc, world, sun, cam


def daylight(world, sun, night, torch_at=None):
    bg = world.node_tree.nodes["Background"]
    if night:
        bg.inputs["Color"].default_value, bg.inputs["Strength"].default_value = (0.006, 0.010, 0.028, 1), 1.0
        sun.data.energy, sun.data.color = 0.10, (0.55, 0.65, 1.0)
    else:
        bg.inputs["Color"].default_value, bg.inputs["Strength"].default_value = (0.42, 0.60, 0.90, 1), 0.8
        sun.data.energy, sun.data.color = 2.6, (1.0, 0.95, 0.86)
    torch = bpy.data.objects.get("torch")
    if torch is None and torch_at is not None:
        torch = bpy.data.objects.new("torch", bpy.data.lights.new("torch", 'POINT'))
        torch.location, torch.data.color = torch_at, (1.0, 0.62, 0.30)
        bpy.context.scene.collection.objects.link(torch)
    if torch is not None:
        torch.data.energy = 220.0 if night else 0.0


def aim(cam, at, look):
    cam.location = at
    cam.rotation_euler = (Vector(look) - Vector(at)).to_track_quat('-Z', 'Y').to_euler()


POSE_FRAME = 14


def pose_all():
    """Every body shows the same frame of its own loop (a scene has one clock)."""
    bpy.context.scene.frame_set(POSE_FRAME)


def render(path):
    pose_all()
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def frames_nine(whole, seed, out, key):
    """Nine marked townsfolk on grass at 3 m, 12 m and 28 m, by day and by night: the frame of rounds 1 and 2, with real people."""
    sc, world, sun, cam = new_scene(W, H)
    aim(cam, (0, 0, EYE), (0, 10, 0.25))       # looking a little down, as a player does: the ground at 3 m is in the frame
    ground("grass")
    half_w = math.tan(math.radians(FOV_V) * 0.5) * W / H
    where = []
    for row, d in enumerate(DISTANCES):
        for col, kind in enumerate(KINDS):
            theta = math.atan(FRACTIONS[row][col] * half_w)
            feet = Vector((d * math.sin(theta), d * math.cos(theta), 0.0))
            marked(whole, seed, kind, feet, math.atan2(-feet.x, feet.y), 0.2 + 0.1 * col, (0, 0, EYE), lamp_ok=(row < 2))
            bpy.context.view_layer.update()
            f2 = world_to_camera_view(sc, cam, feet)
            h2 = world_to_camera_view(sc, cam, feet + Vector((0, 0, 1.7)))
            where.append({"kind": kind, "distance": d, "feet": [round(f2.x * W, 1), round((1 - f2.y) * H, 1)], "head": [round(h2.x * W, 1), round((1 - h2.y) * H, 1)],
                          "ring_px": round(2 * RADIUS * (H * 0.5) / (math.tan(math.radians(FOV_V) * 0.5) * feet.y), 1)})
    for night in (False, True):
        daylight(world, sun, night, (0.4, 2.4, 2.3))
        render(os.path.join(out, key + ("-night.png" if night else "-day.png")))
    return where, sc.render.engine


def panel(whole, seed, out, key, name):
    """One small look (640 x 540) at a case only a ring on the ground raises."""
    sc, world, sun, cam = new_scene(640, 540)
    night = False
    if name == "side":              # from the side, on a plank floor: does the symbol read when you are not in front?
        ground("planks")
        marked(whole, seed, "offer", (0, 0, 0), math.radians(90), 0.3, (0, -3.4, 1.7))
        aim(cam, (0, -3.4, 1.7), (0, 0, 0.75))
    elif name == "above":           # a steep look down, on snow
        ground("snow")
        marked(whole, seed, "ready", (0, 0, 0), 0, 0.15, (0, -1.9, 3.2))
        aim(cam, (0, -1.9, 3.2), (0, 0, 0.55))
    elif name == "crowd":           # three marked people standing close, one of them walking: the rings overlap, each goes with its person
        ground("grass")
        marked(whole, seed, "offer", (-0.62, 0.25, 0), math.radians(18), 0.2, (0, -3.6, 1.7))
        marked(whole, seed, "ready", (0.30, -0.05, 0), math.radians(-12), 0.5, (0, -3.6, 1.7))
        marked(whole, seed, "progress", (1.05, 0.55, 0), math.radians(-70), 0.7, (0, -3.6, 1.7), action="Walk")
        aim(cam, (0, -3.6, 1.7), (0.2, 0.2, 0.75))
    elif name == "slope":           # on a 20 degree slope: the ring leans with the ground, the person stands upright
        tilt = Matrix.Rotation(math.radians(20), 4, 'Y')
        ground("grass", xf=tilt)
        marked(whole, seed, "ready", (0, 0, 0), 0, 0.3, (0, -3.4, 1.5), up=(tilt @ Vector((0, 0, 1, 0))).xyz)
        aim(cam, (0, -3.4, 1.5), (0, 0, 0.7))
    elif name == "stairs":          # on a stair: the ring lies on the step the person stands on, and the next step hides part of it
        ground("planks")
        wood = lit((0.22, 0.13, 0.07), 0.75)
        for i in range(5):
            emit(box((2.4, 0.42, 0.18)), wood, Matrix.Translation((0, 0.42 * (i - 1), 0.09 + 0.18 * i)), name="step")
        marked(whole, seed, "offer", (0, 0.0, 0.36), 0, 0.3, (1.2, -3.2, 1.9))
        aim(cam, (1.2, -3.2, 1.9), (0, 0.1, 0.95))
    else:                           # tall grass, at dusk: what a thing on the ground loses, and what the glow on the body keeps
        ground("grass")
        tall_grass((0, 0.2), 2.6, seed)
        marked(whole, seed, "progress", (0, 0, 0), 0, 0.3, (0, -3.4, 1.6))
        aim(cam, (0, -3.4, 1.6), (0, 0, 0.7))
        night = True
    daylight(world, sun, night, (1.6, -1.2, 2.2))
    if night:
        world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.05, 0.07, 0.13, 1)      # dusk, not midnight
        sun.data.energy = 0.5
    render(os.path.join(out, "%s-%s.png" % (key, name)))


def strip(whole, seed, out, key):
    """Six moments, a row per mark, nothing named: the ring's slow turn and the glow's breath."""
    cols, rows, cell = 6, 3, 1.9
    sc, world, sun, cam = new_scene(1920, 960)
    cam.data.type, cam.data.ortho_scale, cam.data.sensor_fit = 'ORTHO', cols * cell, 'HORIZONTAL'
    # looked at from the front and 32 degrees above, so the ring on the ground shows
    pitch = math.radians(32)
    look = Vector((0, math.cos(pitch), -math.sin(pitch)))
    ground("grass")
    # rows are laid out along the ground so each sits in its own third of the frame
    depth = (cell * cols * 960 / 1920) / rows / math.sin(pitch)
    for r, kind in enumerate(KINDS):
        for c in range(cols):
            marked(whole, seed, kind, ((c - (cols - 1) / 2) * cell, (1 - r) * depth, 0), 0, c / cols, (0, -30, 20))
    centre = Vector((0, 0, 0.75))
    cam.location = centre - look * 40
    cam.rotation_euler = look.to_track_quat('-Z', 'Y').to_euler()
    daylight(world, sun, False)
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.10, 0.13, 0.22, 1)
    sun.data.energy = 0.9           # an overcast dusk: both the ring's stone and its light show
    render(os.path.join(out, key + "-strip.png"))


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out, ARGS["tex"], ARGS["bodies"] = args[0], args[1], args[2]
    os.makedirs(out, exist_ok=True)
    only = set(args[3:])
    for whole, (style, glow, name) in WHOLES.items():
        for seed in (11, 23, 37):
            key = "%s-s%d" % (whole, seed)
            if only and key not in only:
                continue
            where, engine = frames_nine(whole, seed, out, key)
            for name2 in ("side", "above", "crowd", "slope", "stairs", "grass"):
                panel(whole, seed, out, key, name2)
            strip(whole, seed, out, key)
            json.dump({"whole": whole, "seed": seed, "name": name, "ring": style, "glow": glow, "w": W, "h": H, "fov_v": FOV_V, "figures": where,
                       "panels": ["side", "above", "crowd", "slope", "stairs", "grass"], "blender": bpy.app.version_string, "engine": engine},
                      open(os.path.join(out, key + ".json"), "w", encoding="utf-8"), indent=1)
            print("mark_takes3: %s (%s) rendered" % (key, name))


if __name__ == "__main__":
    main()
