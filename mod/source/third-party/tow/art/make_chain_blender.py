"""The tow chain's model for the Tow mod, made in Blender.

Run (Blender 5.x, no window):
    blender -b -P make_chain_blender.py
Writes, next to the mod's sources:
    models/chain.blend   the model to open and edit by hand: collection «Model» (objects Link, Shackle at the
                         origin) and collection «Preview» (a hanging chain of copies, light, camera)
    models/chain.obj     what the mod loads (embedded into Tow.dll; UserData/Tow/chain.obj replaces it)
    art/chain_preview.png  a render of the preview

In Blender the chain runs along +Y and Z is up. The .obj is written in Unity's axes (Y up, Z along the chain):
    Strand   one piece of the steel cable (six twisted strands), its middle at the origin. Chain.cs lays the
             pieces CABLE_PITCH apart along the rope; they overlap a little.
    Eye      the cable's cast end, painted: the eye's tip at the origin (on the hull's hook), the socket toward
             the rope.
    Link     one chain link (the other look, Tow.cfg Rope = chain), long axis along the chain, flat, origin in
             its middle. Laid PITCH apart, every second one rolled the other way.
    Shackle  the chain's bow shackle: the pin through the origin across the chain, the bow toward the chain.
After editing chain.blend by hand: keep the four object names and run  blender -b models/chain.blend -P
make_chain_blender.py -- --export-only   to write chain.obj from what is in the file.
Sizes are a little larger than life (a real tow cable is a few centimetres thick) so the chain reads from the
game's camera.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, "..", "models"))

WIRE = 0.05           # the link's bar: radius
R = 0.11              # centre line: radius of the round ends
A = 0.13              # centre line: half the straight part
PITCH = 2 * (A + R - WIRE)     # 0.38 — Chain.cs has the same number

# the steel cable (what tanks really carry: a wire rope with a cast eye at each end)
CABLE_R = 0.040       # the rope's radius over its strands
CABLE_PITCH = 0.20    # one piece (Chain.cs: the same number); the pieces overlap a little
CABLE_TURN = 120.0    # the strands' turn over one pitch, degrees (6 strands: any multiple of 60 lets pieces meet)


# ---------------------------------------------------------------- shapes
def tube_mesh(name, points, radius, cyclic, resolution=5):
    """a round bar along a polyline (a curve with a bevel, turned into a mesh)"""
    cu = bpy.data.curves.new(name + "_path", "CURVE")
    cu.dimensions = "3D"
    cu.twist_mode = "MINIMUM"
    cu.bevel_depth = radius
    cu.bevel_resolution = resolution
    cu.use_fill_caps = not cyclic
    sp = cu.splines.new("POLY")
    sp.points.add(len(points) - 1)
    for p, co in zip(sp.points, points):
        p.co = (co[0], co[1], co[2], 1.0)
    sp.use_cyclic_u = cyclic
    ob = bpy.data.objects.new(name + "_path", cu)
    bpy.context.scene.collection.objects.link(ob)
    deps = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(deps))
    bpy.data.objects.remove(ob)
    bpy.data.curves.remove(cu)
    me.name = name
    return me


def stadium(r_end, half, arc=12):
    pts = []
    for k in range(arc + 1):
        t = math.pi * k / arc
        pts.append((r_end * math.cos(t), half + r_end * math.sin(t), 0.0))
    for k in range(arc + 1):
        t = math.pi + math.pi * k / arc
        pts.append((r_end * math.cos(t), -half + r_end * math.sin(t), 0.0))
    return pts


def finish(me, sharp_deg=None):
    """triangles, smooth shading (hard edges above sharp_deg stay hard)"""
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    if sharp_deg is not None:
        try:
            me.set_sharp_from_angle(angle=math.radians(sharp_deg))
        except Exception as e:                      # an older Blender: all smooth
            print("set_sharp_from_angle:", e)
    me.update()
    return me


def make_link():
    # a chain has many links: this one is kept light (about 500 triangles)
    return finish(tube_mesh("Link", stadium(R, A), WIRE, cyclic=True, resolution=3))


def make_shackle():
    """a bow shackle: the pin along X through the origin, the bow toward +Y"""
    w, leg, bar = 0.125, 0.10, 0.052           # half the gap between the ears, the straight legs, the bow's bar
    bow_r = 0.165                               # the bow is wider than the ears (an «omega»)
    cy = leg + math.sqrt(bow_r * bow_r - w * w)  # the bow circle's centre, so that it meets the legs
    a0 = math.atan2(leg - cy, w)                 # where the right leg meets the circle
    pts = [(w, 0.0, 0.0), (w, leg * 0.5, 0.0)]
    n = 28
    for k in range(n + 1):
        t = a0 + (math.pi - 2 * a0) * k / n
        pts.append((bow_r * math.cos(t), cy + bow_r * math.sin(t), 0.0))
    pts += [(-w, leg * 0.5, 0.0), (-w, 0.0, 0.0)]
    bow = tube_mesh("Shackle_bow", pts, bar, cyclic=False)

    bm = bmesh.new()
    bm.from_mesh(bow)
    bpy.data.meshes.remove(bow)
    along_x = Matrix.Rotation(math.radians(90), 4, "Y")

    def cyl(x, radius, depth, segments):
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments, radius1=radius, radius2=radius,
                              depth=depth, matrix=Matrix.Translation((x, 0.0, 0.0)) @ along_x)

    for side in (-1, 1):
        cyl(side * w, 0.092, 0.075, 28)         # the ears
    cyl(0.0, 0.043, 2 * w + 0.21, 20)           # the pin
    cyl(-(w + 0.075), 0.082, 0.05, 6)           # its head
    cyl(w + 0.07, 0.074, 0.045, 6)              # the nut
    me = bpy.data.meshes.new("Shackle")
    bm.to_mesh(me)
    bm.free()
    return finish(me, sharp_deg=40)


def make_strand():
    """one piece of wire rope along Y, its middle at the origin: six strands twisted round the core"""
    length = CABLE_PITCH * 1.14
    rings, around = 6, 24
    bm = bmesh.new()
    loops = []
    for j in range(rings + 1):
        y = -length / 2 + length * j / rings
        turn = math.radians(CABLE_TURN) * y / CABLE_PITCH
        ring = []
        for i in range(around):
            a = 2 * math.pi * i / around
            r = CABLE_R * (0.86 + 0.14 * math.cos(6 * a))       # six lobes
            ring.append(bm.verts.new((r * math.cos(a + turn), y, r * math.sin(a + turn))))
        loops.append(ring)
    for j in range(rings):
        for i in range(around):
            i2 = (i + 1) % around
            bm.faces.new((loops[j][i], loops[j][i2], loops[j + 1][i2], loops[j + 1][i]))
    bm.faces.new(list(reversed(loops[0])))
    bm.faces.new(loops[-1])
    me = bpy.data.meshes.new("Strand")
    bm.to_mesh(me)
    bm.free()
    return finish(me, sharp_deg=60)


def make_eye():
    """the cable's cast end: the hull's hook goes through the eye at the origin end, the rope into the socket (+Y)"""
    bar, half = 0.040, 0.105                    # the eye's bar, half its width (centre line)
    cy = bar + half                             # the round end's centre: the eye's tip is at y = 0
    neck_y, neck_half = cy + 0.25, 0.040        # where the two sides run into the socket
    pts = []
    n = 20
    for k in range(n + 1):
        t = math.pi + math.pi * k / n
        pts.append((half * math.cos(t), cy + half * math.sin(t), 0.0))
    pts += [(neck_half, neck_y, 0.0), (-neck_half, neck_y, 0.0)]
    loop = tube_mesh("Eye_loop", pts, bar, cyclic=True, resolution=4)
    bm = bmesh.new()
    bm.from_mesh(loop)
    bpy.data.meshes.remove(loop)
    along_y = Matrix.Rotation(math.radians(-90), 4, "X")       # the cone's axis (Z) → +Y

    def cone(y0, y1, r0, r1, segments=20):
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments, radius1=r0, radius2=r1,
                              depth=y1 - y0, matrix=Matrix.Translation((0.0, (y0 + y1) / 2, 0.0)) @ along_y)

    cone(neck_y - 0.07, neck_y + 0.02, 0.070, 0.092)           # the shoulder under the eye
    cone(neck_y + 0.02, neck_y + 0.27, 0.092, 0.062)           # the socket, narrower toward the rope
    cone(neck_y + 0.27, neck_y + 0.30, 0.066, 0.066)           # its rim
    me = bpy.data.meshes.new("Eye")
    bm.to_mesh(me)
    bm.free()
    return finish(me, sharp_deg=50)


EYE_LENGTH = 0.040 + 0.105 + 0.25 + 0.30       # tip to rim: 0.695 (Chain.cs: the rope starts a little inside the rim)


# ---------------------------------------------------------------- the file for the mod
def write_obj(objects, path):
    """Unity's axes: X = Blender X, Y (up) = Blender Z, Z (along the chain) = Blender Y"""
    lines = ["# Tow mod: the tow chain, made in Blender (art/make_chain_blender.py, models/chain.blend).",
             "# Unity axes: Y up, Z along the chain. Metres. Link pitch %.3f m." % PITCH]
    v_base = n_base = 0
    for ob in objects:
        me = ob.data
        normals = me.corner_normals
        lines.append("o " + ob.name)
        for v in me.vertices:
            co = ob.matrix_world @ v.co
            lines.append("v %.5f %.5f %.5f" % (co.x, co.z, co.y))
        rot = ob.matrix_world.to_3x3()
        index, order = {}, []
        faces = []
        for poly in me.polygons:
            if len(poly.loop_indices) != 3:
                raise RuntimeError(ob.name + ": not triangles")
            corner = []
            for li in poly.loop_indices:
                nv = (rot @ Vector(normals[li].vector)).normalized()
                key = (round(nv.x, 4), round(nv.z, 4), round(nv.y, 4))
                if key not in index:
                    index[key] = len(order)
                    order.append(key)
                corner.append((me.loops[li].vertex_index + 1 + v_base, index[key] + 1 + n_base))
            faces.append(corner)
        lines += ["vn %.4f %.4f %.4f" % k for k in order]
        # the change of axes is a mirror: two corners are swapped so that each triangle still faces its normals
        lines += ["f " + " ".join("%d//%d" % c for c in (f[0], f[2], f[1])) for f in faces]
        print("%s: %d vertices, %d normals, %d triangles" % (ob.name, len(me.vertices), len(order), len(faces)))
        v_base += len(me.vertices)
        n_base += len(order)
    with open(path, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(lines) + "\n")
    print("wrote", path)


# ---------------------------------------------------------------- the scene
def paint(name, color, metallic, roughness):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf is not None:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
    return mat


def steel():
    mat = bpy.data.materials.new("Chain steel")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf is not None:
        bsdf.inputs["Base Color"].default_value = (0.20, 0.19, 0.18, 1.0)
        bsdf.inputs["Metallic"].default_value = 0.6
        bsdf.inputs["Roughness"].default_value = 0.55
    return mat


def collection(name):
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    mat = steel()
    rope_mat = paint("Cable steel", (0.33, 0.33, 0.34), 0.75, 0.45)
    green = paint("Eye paint", (0.20, 0.25, 0.15), 0.0, 0.7)
    model = collection("Model")
    link = bpy.data.objects.new("Link", make_link())
    shackle = bpy.data.objects.new("Shackle", make_shackle())
    strand = bpy.data.objects.new("Strand", make_strand())
    eye = bpy.data.objects.new("Eye", make_eye())
    for ob, m in ((link, mat), (shackle, mat), (strand, rope_mat), (eye, green)):
        ob.data.materials.append(m)
        model.objects.link(ob)

    # the preview: the cable hanging between two hulls' hooks 4.6 m apart, 4.95 m of it; the chain's parts lie beside
    prev = collection("Preview")
    span, length, height = 4.6, 4.95, 0.9
    sag = math.sqrt(0.375 * span * (length - span))
    def curve(t):
        return Vector((0.0, span * t, max(0.06, height - sag * 4 * t * (1 - t))))
    samples = [curve(i / 2000.0) for i in range(2001)]
    dist = [0.0]
    for i in range(1, len(samples)):
        dist.append(dist[-1] + (samples[i] - samples[i - 1]).length)
    room = EYE_LENGTH - 0.08
    count = round((dist[-1] - 2 * room) / CABLE_PITCH)
    step = (dist[-1] - 2 * room) / count
    def at(d):
        for i in range(1, len(dist)):
            if dist[i] >= d:
                return samples[i], (samples[i] - samples[i - 1]).normalized()
        return samples[-1], (samples[-1] - samples[-2]).normalized()
    def place(src, name, pos, direction, roll=0.0):
        ob = bpy.data.objects.new(name, src.data)
        quat = direction.to_track_quat("Y", "Z")
        ob.matrix_world = Matrix.Translation(pos) @ quat.to_matrix().to_4x4() @ Matrix.Rotation(math.radians(roll), 4, "Y")
        prev.objects.link(ob)
    for k in range(count):
        pos, direction = at(room + (k + 0.5) * step)
        place(strand, "Preview strand %02d" % k, pos, direction)
    place(eye, "Preview eye A", samples[0], (samples[1] - samples[0]).normalized())
    place(eye, "Preview eye B", samples[-1], (samples[-2] - samples[-1]).normalized())
    for k in range(5):
        place(link, "Preview link %02d" % k, Vector((1.7, 1.0 + k * PITCH, 0.14)), Vector((0, 1, 0)), 45 if k % 2 == 0 else -45)
    place(shackle, "Preview shackle", Vector((1.7, 0.75, 0.1)), Vector((0, 1, 0)))
    # the model objects themselves are shown beside the preview
    link.location = (1.7, 3.4, 0.06)
    shackle.location = (1.7, 4.0, 0.1)
    strand.location = (2.3, 2.2, 0.05)
    eye.location = (2.3, 2.6, 0.05)

    ground_me = bpy.data.meshes.new("Ground")
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=30)
    bm.to_mesh(ground_me)
    bm.free()
    ground = bpy.data.objects.new("Ground", ground_me)
    gmat = bpy.data.materials.new("Ground")
    gmat.use_nodes = True
    g = gmat.node_tree.nodes.get("Principled BSDF")
    if g is not None:
        g.inputs["Base Color"].default_value = (0.30, 0.25, 0.17, 1.0)
        g.inputs["Roughness"].default_value = 0.95
    ground_me.materials.append(gmat)
    prev.objects.link(ground)

    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy = 4.0
    sun.data.angle = math.radians(3)
    sun.rotation_euler = (math.radians(48), math.radians(8), math.radians(35))
    prev.objects.link(sun)
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg is not None:
        bg.inputs["Color"].default_value = (0.55, 0.62, 0.72, 1.0)
        bg.inputs["Strength"].default_value = 0.9
    scene.world = world

    cam = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    cam.data.lens = 35
    cam.location = (5.2, 1.0, 2.5)
    target = Vector((0.5, span * 0.47, 0.3))
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    prev.objects.link(cam)
    scene.camera = cam
    return [link, shackle, strand, eye]


def render(path):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 64
    try:
        scene.cycles.use_denoising = True
    except Exception:
        pass
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("rendered", path)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    os.makedirs(MODELS, exist_ok=True)
    names = ["Link", "Shackle", "Strand", "Eye"]

    class AtOrigin:                                  # an object's mesh, written as if it stood at the origin
        def __init__(self, data, name): self.data, self.matrix_world, self.name = data, Matrix.Identity(4), name

    if "--export-only" in args:
        deps = bpy.context.evaluated_depsgraph_get()
        out = []
        for name in names:
            ob = bpy.data.objects.get(name)
            if ob is None:
                raise SystemExit("the file has no object named " + name)
            out.append(AtOrigin(finish(bpy.data.meshes.new_from_object(ob.evaluated_get(deps))), name))
        write_obj(out, os.path.join(MODELS, "chain.obj"))
        return
    objects = build()
    write_obj([AtOrigin(ob.data, ob.name) for ob in objects], os.path.join(MODELS, "chain.obj"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(MODELS, "chain.blend"))
    print("saved", os.path.join(MODELS, "chain.blend"))
    if "--no-render" not in args:
        render(os.path.join(HERE, "chain_preview.png"))


if __name__ == "__main__":
    main()
