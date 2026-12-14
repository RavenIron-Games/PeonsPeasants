"""probe_body.py -- <fbx>: what a body's FBX holds (objects, size, bones, actions), before a preview is built on it."""
import sys
import bpy
from mathutils import Vector

fbx = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
for ob in bpy.data.objects:
    print("OBJ", ob.type, ob.name, "scale", tuple(round(s, 3) for s in ob.scale), "rot", tuple(round(r, 2) for r in ob.rotation_euler), "parent", ob.parent.name if ob.parent else None)
    if ob.type == 'MESH':
        pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        print("   mesh tris", sum(len(p.vertices) - 2 for p in ob.data.polygons), "bounds", tuple(round(v, 2) for v in lo), tuple(round(v, 2) for v in hi),
              "materials", [m.name for m in ob.data.materials], "uv", [u.name for u in ob.data.uv_layers])
    if ob.type == 'ARMATURE':
        print("   bones", len(ob.data.bones), [b.name for b in ob.data.bones][:40])
print("ACTIONS", [(a.name, tuple(a.frame_range)) for a in bpy.data.actions])
