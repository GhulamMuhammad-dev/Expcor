# Stylized security camera for Expcor: model + rig + UVs + baked stylized texture, exported to FBX.
# Usage: blender -b --python security_camera.py -- <outDir> [previewDir]
# Camera looks along +X (Unreal forward). Units: metres (FBX export converts to cm).
import bpy, bmesh, sys, os, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(os.path.dirname(__file__), "out")
PREV = argv[1] if len(argv) > 1 else OUT
os.makedirs(OUT, exist_ok=True); os.makedirs(PREV, exist_ok=True)
TEX = 2048

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene

# ---------------------------------------------------------------- materials
# each stylized material: base colour, optional two-tone pattern, edge highlight, AO, top light; plus glow mask
PAL = {
    "Shell":   dict(col=(0.80, 0.76, 0.66), col2=(0.05, 0.42, 0.45), pattern="band", glow=0.0),
    "Hood":    dict(col=(0.07, 0.20, 0.23), glow=0.0),
    "Metal":   dict(col=(0.16, 0.17, 0.19), glow=0.0, edge=0.45),
    "Dark":    dict(col=(0.035, 0.037, 0.042), glow=0.0, edge=0.25),
    "Hazard":  dict(col=(0.95, 0.62, 0.05), col2=(0.03, 0.03, 0.03), pattern="stripe", glow=0.0),
    "Glass":   dict(col=(0.10, 0.95, 1.00), glow=1.0, edge=0.0, ao=False),
    "LED":     dict(col=(1.00, 0.12, 0.08), glow=1.0, edge=0.0, ao=False),
}
mats = {}
for name, p in PAL.items():
    m = bpy.data.materials.new("M_" + name); m.use_nodes = True
    mats[name] = (m, p)


def build_bake_nodes(m, p, mode):
    """mode 'color' -> stylized colour into Emission; 'mask' -> glow mask."""
    nt = m.node_tree; nt.nodes.clear()
    N = nt.nodes.new; L = nt.links.new
    out = N("ShaderNodeOutputMaterial"); emi = N("ShaderNodeEmission"); L(emi.outputs[0], out.inputs[0])
    if mode == "mask":
        emi.inputs["Color"].default_value = (p["glow"],) * 3 + (1,)
    else:
        base = N("ShaderNodeRGB"); base.outputs[0].default_value = p["col"] + (1,)
        col = base.outputs[0]
        if p.get("pattern"):
            tc = N("ShaderNodeTexCoord"); sep = N("ShaderNodeSeparateXYZ"); L(tc.outputs["Object"], sep.inputs[0])
            c2 = N("ShaderNodeRGB"); c2.outputs[0].default_value = p["col2"] + (1,)
            mask = N("ShaderNodeMath")
            if p["pattern"] == "stripe":   # diagonal hazard stripes
                add = N("ShaderNodeMath"); add.operation = "ADD"; L(sep.outputs[1], add.inputs[0]); L(sep.outputs[2], add.inputs[1])
                mul = N("ShaderNodeMath"); mul.operation = "MULTIPLY"; mul.inputs[1].default_value = 22.0; L(add.outputs[0], mul.inputs[0])
                fr = N("ShaderNodeMath"); fr.operation = "FRACT"; L(mul.outputs[0], fr.inputs[0])
                mask.operation = "GREATER_THAN"; mask.inputs[1].default_value = 0.5; L(fr.outputs[0], mask.inputs[0])
            else:                          # teal accent band around the shell
                off = N("ShaderNodeMath"); off.operation = "ADD"; off.inputs[1].default_value = -(TILTZ - 0.02 - 0.0); L(sep.outputs[2], off.inputs[0])
                ab = N("ShaderNodeMath"); ab.operation = "ABSOLUTE"; L(off.outputs[0], ab.inputs[0])
                mask.operation = "LESS_THAN"; mask.inputs[1].default_value = 0.012; L(ab.outputs[0], mask.inputs[0])
            mix = N("ShaderNodeMix"); mix.data_type = "RGBA"
            L(mask.outputs[0], mix.inputs["Factor"]); L(col, mix.inputs["A"]); L(c2.outputs[0], mix.inputs["B"])
            col = mix.outputs["Result"]
        # top light: 0.72 .. 1.12 by world normal Z
        geo = N("ShaderNodeNewGeometry"); sn = N("ShaderNodeSeparateXYZ"); L(geo.outputs["Normal"], sn.inputs[0])
        tl = N("ShaderNodeMapRange"); tl.inputs["From Min"].default_value = -1; tl.inputs["From Max"].default_value = 1
        tl.inputs["To Min"].default_value = 0.72; tl.inputs["To Max"].default_value = 1.12; L(sn.outputs[2], tl.inputs["Value"])
        m1 = N("ShaderNodeMix"); m1.data_type = "RGBA"; m1.blend_type = "MULTIPLY"; m1.inputs["Factor"].default_value = 1
        L(col, m1.inputs["A"]); L(tl.outputs["Result"], m1.inputs["B"]); col = m1.outputs["Result"]
        # ambient occlusion
        if p.get("ao", True):
            ao = N("ShaderNodeAmbientOcclusion"); ao.samples = 24; ao.inputs["Distance"].default_value = 0.06
            aor = N("ShaderNodeMapRange"); aor.inputs["To Min"].default_value = 0.45; L(ao.outputs["AO"], aor.inputs["Value"])
            m2 = N("ShaderNodeMix"); m2.data_type = "RGBA"; m2.blend_type = "MULTIPLY"; m2.inputs["Factor"].default_value = 1
            L(col, m2.inputs["A"]); L(aor.outputs["Result"], m2.inputs["B"]); col = m2.outputs["Result"]
        # stylized edge highlight from bevel normal vs true normal
        e = p.get("edge", 0.35)
        if e > 0:
            bev = N("ShaderNodeBevel"); bev.samples = 8; bev.inputs["Radius"].default_value = 0.006
            dot = N("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"; L(bev.outputs[0], dot.inputs[0]); L(geo.outputs["Normal"], dot.inputs[1])
            er = N("ShaderNodeMapRange"); er.inputs["From Min"].default_value = 0.985; er.inputs["From Max"].default_value = 0.85
            L(dot.outputs["Value"], er.inputs["Value"])
            em = N("ShaderNodeMath"); em.operation = "MULTIPLY"; em.inputs[1].default_value = e; L(er.outputs["Result"], em.inputs[0])
            m3 = N("ShaderNodeMix"); m3.data_type = "RGBA"; m3.blend_type = "SCREEN"
            m3.inputs["B"].default_value = (1, 0.96, 0.85, 1); L(em.outputs[0], m3.inputs["Factor"]); L(col, m3.inputs["A"])
            col = m3.outputs["Result"]
        L(col, emi.inputs["Color"])
    img = N("ShaderNodeTexImage"); img.name = "BakeTarget"
    return img


# ---------------------------------------------------------------- geometry helpers
parts = []  # (object, bone)


def finish(o, mat, bone, bevel=0.0, segs=3, smooth=True):
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if bevel > 0:
        b = o.modifiers.new("Bevel", "BEVEL"); b.width = bevel; b.segments = segs; b.limit_method = "ANGLE"
        bpy.ops.object.modifier_apply(modifier="Bevel")
    if smooth:
        bpy.ops.object.shade_auto_smooth(angle=math.radians(40))
    o.data.materials.append(mats[mat][0])
    vg = o.vertex_groups.new(name=bone); vg.add(list(range(len(o.data.vertices))), 1.0, "REPLACE")
    o.select_set(False)
    parts.append(o)
    return o


def box(name, loc, size, mat, bone, bevel=0.008, segs=3):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.active_object; o.name = name; o.scale = size
    return finish(o, mat, bone, bevel, segs)


def cyl(name, loc, r, depth, mat, bone, axis="Z", verts=32, bevel=0.004, segs=2):
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=depth, vertices=verts, location=loc)
    o = bpy.context.active_object; o.name = name
    if axis == "X": o.rotation_euler = (0, math.radians(90), 0)
    if axis == "Y": o.rotation_euler = (math.radians(90), 0, 0)
    return finish(o, mat, bone, bevel, segs)


def sphere(name, loc, r, mat, bone):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=loc, segments=16, ring_count=8)
    o = bpy.context.active_object; o.name = name
    return finish(o, mat, bone)


PIVX, PANZ, TILTZ = 0.20, 0.06, -0.045
# --- static mount (Root)
box("WallPlate", (0.0, 0, 0.02), (0.035, 0.17, 0.24), "Metal", "Root", 0.01)
box("HazardPanel", (0.019, 0, 0.02), (0.006, 0.13, 0.19), "Hazard", "Root", 0.003)
for y in (-0.065, 0.065):
    for z in (-0.075, 0.115):
        cyl("Screw", (0.022, y, z), 0.009, 0.012, "Dark", "Root", axis="X", verts=12, bevel=0.002)
box("Arm", (0.10, 0, PANZ + 0.035), (0.17, 0.05, 0.05), "Metal", "Root", 0.012)
box("ArmBrace", (0.06, 0, PANZ - 0.005), (0.08, 0.035, 0.035), "Metal", "Root", 0.008)
cyl("PanCap", (PIVX, 0, PANZ + 0.035), 0.05, 0.05, "Metal", "Root", bevel=0.008)
# --- pan yoke (Pan)
cyl("PanRing", (PIVX, 0, PANZ - 0.005), 0.048, 0.03, "Dark", "Pan", bevel=0.005)
box("YokeTop", (PIVX, 0, PANZ - 0.03), (0.06, 0.17, 0.022), "Metal", "Pan", 0.008)
for y in (-0.078, 0.078):
    box("YokeArm", (PIVX, y, (PANZ - 0.03 + TILTZ) / 2), (0.05, 0.016, (PANZ - 0.03) - TILTZ + 0.02), "Metal", "Pan", 0.006)
    cyl("TiltHub", (PIVX, y * 1.08, TILTZ), 0.026, 0.02, "Dark", "Pan", axis="Y", bevel=0.004)
# --- camera head (Tilt)
box("Body", (PIVX + 0.09, 0, TILTZ), (0.30, 0.12, 0.105), "Shell", "Tilt", 0.022, 4)
box("BackCap", (PIVX - 0.072, 0, TILTZ), (0.03, 0.105, 0.09), "Hood", "Tilt", 0.012)
cyl("Gland", (PIVX - 0.095, 0, TILTZ - 0.02), 0.012, 0.03, "Dark", "Tilt", axis="X", verts=12)
box("Hood", (PIVX + 0.12, 0, TILTZ + 0.066), (0.34, 0.15, 0.014), "Hood", "Tilt", 0.006)
for y in (-0.071, 0.071):
    box("HoodSide", (PIVX + 0.21, y, TILTZ + 0.035), (0.16, 0.01, 0.06), "Hood", "Tilt", 0.004)
cyl("LensBarrel", (PIVX + 0.255, 0, TILTZ), 0.043, 0.05, "Dark", "Tilt", axis="X", bevel=0.006)
cyl("LensRing", (PIVX + 0.283, 0, TILTZ), 0.047, 0.012, "Metal", "Tilt", axis="X", bevel=0.003)
cyl("LensGlass", (PIVX + 0.286, 0, TILTZ), 0.033, 0.01, "Glass", "Tilt", axis="X", bevel=0.003)
for i in range(4):
    for y in (-0.0605, 0.0605):
        box("Vent", (PIVX + 0.0 + i * 0.026, y, TILTZ - 0.012), (0.011, 0.006, 0.05), "Dark", "Tilt", 0.002, 1)
sphere("LED", (PIVX + 0.19, 0.061, TILTZ + 0.03), 0.009, "LED", "Tilt")
cyl("Antenna", (PIVX - 0.03, -0.04, TILTZ + 0.11), 0.004, 0.1, "Dark", "Tilt", verts=8, bevel=0.0)
sphere("AntennaTip", (PIVX - 0.03, -0.04, TILTZ + 0.16), 0.008, "LED", "Tilt")

# ---------------------------------------------------------------- join + UV
for o in parts: o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
mesh = bpy.context.active_object; mesh.name = "SK_SecurityCamera"
tri = mesh.modifiers.new("Tri", "TRIANGULATE"); bpy.ops.object.modifier_apply(modifier="Tri")
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.006, area_weight=0.0, scale_to_bounds=True)
bpy.ops.uv.pack_islands(margin=0.004, rotate=True)
bpy.ops.object.mode_set(mode="OBJECT")

# ---------------------------------------------------------------- bake stylized textures (Cycles)
scn.render.engine = "CYCLES"; scn.cycles.device = "CPU"; scn.cycles.samples = 32
scn.render.bake.margin = 12; scn.render.bake.use_clear = True


def bake(mode, fname):
    img = bpy.data.images.new(fname, TEX, TEX, alpha=False)
    for m, p in mats.values():
        n = build_bake_nodes(m, p, mode); n.image = img
        m.node_tree.nodes.active = n
    bpy.ops.object.select_all(action="DESELECT"); mesh.select_set(True); bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.bake(type="EMIT")
    img.filepath_raw = os.path.join(OUT, fname + ".png"); img.file_format = "PNG"; img.save()
    return img


col_img = bake("color", "T_SecurityCamera_BaseColor")
bake("mask", "T_SecurityCamera_Emissive")

# preview materials: baked texture on a principled BSDF
pm = bpy.data.materials.new("M_Preview"); pm.use_nodes = True
pn = pm.node_tree.nodes; pb = pn["Principled BSDF"]; ti = pn.new("ShaderNodeTexImage"); ti.image = col_img
pm.node_tree.links.new(ti.outputs[0], pb.inputs["Base Color"]); pb.inputs["Roughness"].default_value = 0.55

# ---------------------------------------------------------------- rig
bpy.ops.object.armature_add(location=(0, 0, 0))
arm = bpy.context.active_object; arm.name = "Armature"
bpy.ops.object.mode_set(mode="EDIT")
eb = arm.data.edit_bones
root = eb[0]; root.name = "Root"; root.head = (0, 0, 0); root.tail = (0, 0, 0.1)
pan = eb.new("Pan"); pan.head = (PIVX, 0, PANZ); pan.tail = (PIVX, 0, PANZ + 0.1); pan.parent = root
tilt = eb.new("Tilt"); tilt.head = (PIVX, 0, TILTZ); tilt.tail = (PIVX + 0.1, 0, TILTZ); tilt.parent = pan
muz = eb.new("Muzzle"); muz.head = (PIVX + 0.30, 0, TILTZ); muz.tail = (PIVX + 0.36, 0, TILTZ); muz.parent = tilt
bpy.ops.object.mode_set(mode="OBJECT")
mesh.parent = arm
md = mesh.modifiers.new("Armature", "ARMATURE"); md.object = arm

# ---------------------------------------------------------------- export (export materials as one slot)
export_mat = bpy.data.materials.new("M_SecurityCamera")
mesh.data.materials.clear(); mesh.data.materials.append(export_mat)
bpy.ops.object.select_all(action="DESELECT"); arm.select_set(True); mesh.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "SK_SecurityCamera.fbx"), use_selection=True,
                         object_types={"ARMATURE", "MESH"}, add_leaf_bones=False, bake_anim=False,
                         apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="FACE",
                         use_tspace=True, primary_bone_axis="Y", secondary_bone_axis="X")

# ---------------------------------------------------------------- preview renders
mesh.data.materials.clear(); mesh.data.materials.append(pm)
w = bpy.data.worlds.new("W"); scn.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.02, 0.025, 0.03, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 1
bpy.ops.object.light_add(type="AREA", location=(0.8, -0.7, 0.9)); L1 = bpy.context.active_object; L1.data.energy = 120; L1.data.size = 1
L1.rotation_euler = (math.radians(50), 0, math.radians(45))
bpy.ops.object.light_add(type="AREA", location=(-0.3, 0.8, 0.4)); L2 = bpy.context.active_object; L2.data.energy = 40; L2.data.size = 1
L2.rotation_euler = (math.radians(70), 0, math.radians(200))
scn.render.resolution_x = 900; scn.render.resolution_y = 700; scn.cycles.samples = 48
for i, (loc, tgt) in enumerate([((0.75, -0.55, 0.25), (0.18, 0, 0.0)), ((0.6, 0.45, -0.25), (0.2, 0, 0.0))]):
    bpy.ops.object.camera_add(location=loc); c = bpy.context.active_object
    d = Vector(tgt) - Vector(loc); c.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    c.data.lens = 50; scn.camera = c
    scn.render.filepath = os.path.join(PREV, "preview_%d.png" % i)
    bpy.ops.render.render(write_still=True)
# also pose test: pan 60 deg, tilt -20 deg
pb_ = arm.pose.bones
pb_["Pan"].rotation_mode = "XYZ"; pb_["Pan"].rotation_euler = (0, math.radians(60), 0)
pb_["Tilt"].rotation_mode = "XYZ"; pb_["Tilt"].rotation_euler = (math.radians(-20), 0, 0)
scn.render.filepath = os.path.join(PREV, "preview_pose.png"); bpy.ops.render.render(write_still=True)
print("DONE", len(mesh.data.vertices), "verts")
