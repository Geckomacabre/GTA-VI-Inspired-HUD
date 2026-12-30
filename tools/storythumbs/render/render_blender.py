"""Render the story clothes on their own, from the game's models and textures (run inside Blender 5 with Sollumz 2.8).

    blender --background --python render_blender.py -- <plan.json> <out folder> [--only <key prefix>] [--size 192]

For each picture of plan.py's plan: the piece's model (.ydd, imported by Sollumz in its bind pose), lit like
Lucia's luth_ pictures, seen through an orthographic camera fitted to it, rendered on a transparent background
to <out>/<dict>/<texture>.png. finish.py lays it on the grey and makes the 96 x 96 picture.

No body: a story character's skin is painted into his clothes' textures (a vest's arms and shoulders are part of
the vest). A texel is skin when its colour is the character's (his face in head_diff_000_a, within a Mahalanobis
distance of 4, 6 for a piece in 3+ colours) and, for a piece that comes in several colours, it is the same in all of
them (skin doesn't change with the colour). Faces whose corners are mostly on skin are taken out of the model before rendering.
"""
import json
import math
import os
import sys

import bpy
import mathutils
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
PLAN, OUT = os.path.abspath(argv[0]), os.path.abspath(argv[1])
ONLY = argv[argv.index("--only") + 1] if "--only" in argv else ""
SIZE = int(argv[argv.index("--size") + 1]) if "--size" in argv else 192
MASK = 512

# view per body part: degrees round to the piece's left (yaw) and from above (pitch), and the margin
VIEW = {
    "c6": (55.0, 18.0, 1.06),    # shoes: from the side and a little above, as Lucia's
    "p0": (30.0, 14.0, 1.06),    # hats
    "p1": (20.0, 5.0, 1.08),     # glasses
    "p2": (0.0, 0.0, 1.10),      # earrings: both
    "c2": (30.0, 8.0, 1.06),     # hair
    "c1": (20.0, 0.0, 1.08),     # beards
}
FRONT = (0.0, 4.0, 1.06)         # shirts, jackets, trousers, outfits


def log(*a):
    print("[thumbs]", *a, flush=True)


def clear():
    for coll in (bpy.data.meshes, bpy.data.armatures, bpy.data.materials, bpy.data.images):
        for b in list(coll):
            if b.users == 0:
                coll.remove(b)


def img_array(path, size=MASK):
    im = bpy.data.images.load(path, check_existing=False)
    im.scale(size, size)
    a = np.array(im.pixels[:], np.float32).reshape(size, size, 4)[::-1]   # rows from the top
    bpy.data.images.remove(im)
    return a


_skin_models = {}


def skin_model(head_png):
    if head_png not in _skin_models:
        h = img_array(head_png, 256)[:, :, :3] * 255.0
        face = h[150:220, 60:200].reshape(-1, 3)          # cheeks, jaw and neck
        mu = face.mean(0)
        ic = np.linalg.inv(np.cov(face.T) + np.eye(3) * 20.0)
        _skin_models[head_png] = (mu, ic)
    return _skin_models[head_png]


def skin_mask(part, head_png):
    """True where the piece's texture is the character's skin (rows from the top of the texture)."""
    if not head_png:
        return None
    mu, ic = skin_model(head_png)
    V = np.stack([img_array(p)[:, :, :3] * 255.0 for p in part["variants"][:16]])
    d = V[0].reshape(-1, 3) - mu
    dist = np.sqrt(np.einsum("ij,jk,ik->i", d, ic, d)).reshape(MASK, MASK)
    if len(V) > 2:   # unchanged across 3+ colours guards it: shaded skin (a calf under shorts) counts too
        return (dist < 6.0) & (V.std(0).mean(2) < 6.0)
    if len(V) == 2:
        return (dist < 4.0) & (V.std(0).mean(2) < 6.0)
    return dist < 4.0


def import_part(part):
    before = set(bpy.data.objects)
    d, f = os.path.split(part["ydd"])
    bpy.ops.sollumz.import_assets(directory=d, files=[{"name": f}])
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == "MESH" and not o.hide_render]
    return new, meshes


def islands(bm):
    seen, out = set(), []
    for f in bm.faces:
        if f.index in seen:
            continue
        group, stack = [], [f]
        seen.add(f.index)
        while stack:
            g = stack.pop()
            group.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen:
                        seen.add(h.index)
                        stack.append(h)
        out.append(group)
    return out


def big_clusters(box, area, gap, from_top=False):
    """Clusters: pieces (min xyz + max xyz boxes) whose bounds come within `gap` of each other. True for the pieces
    of each cluster with at least 45 % of the biggest cluster's surface (both shoes); the others are bits a
    piece leaves once its skin is out (socks under briefs, a cuff beside a waistcoat, an earring's back)."""
    n = len(box)
    near = np.all((box[:, None, :3] - gap <= box[None, :, 3:]) & (box[None, :, :3] - gap <= box[:, None, 3:]), axis=2)
    label = -np.ones(n, int)
    for i in range(n):
        if label[i] < 0:
            label[i] = i
            todo = [i]
            while todo:
                k = todo.pop()
                for m in np.where(near[k] & (label < 0))[0]:
                    label[m] = i
                    todo.append(m)
    size = {}
    for a, l in zip(area, label):
        size[l] = size.get(l, 0.0) + a
    if from_top:   # trousers: only what hangs from the waistband (the highest piece's cluster)
        waist = label[int(np.argmax(box[:, 5]))]
        return [l == waist for l in label]
    top = max(size.values())
    return [size[l] >= 0.45 * top for l in label]


def drop_faces(obj, mask, one_side=False, from_top=False):
    """Take out the faces whose corners are mostly on skin, then what's left of the skin: bits under 1.5 % of the
    model, apart from the rest (a fingertip, the edge of a shoulder). one_side: only the bits on one side (x > 0),
    for earrings: one ear."""
    import bmesh
    me = obj.data
    kill = np.zeros(0, int)
    if mask is not None and me.uv_layers:
        uv = np.zeros(len(me.loops) * 2, np.float32)
        me.uv_layers[0].data.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2)
        col = np.clip((uv[:, 0] % 1.0) * MASK, 0, MASK - 1).astype(int)
        row = np.clip((1.0 - (uv[:, 1] % 1.0)) * MASK, 0, MASK - 1).astype(int)
        on = mask[row, col].astype(np.float32)
        starts = np.zeros(len(me.polygons), np.int32)
        totals = np.zeros(len(me.polygons), np.int32)
        me.polygons.foreach_get("loop_start", starts)
        me.polygons.foreach_get("loop_total", totals)
        frac = np.add.reduceat(on, starts) / totals
        kill = np.where(frac >= 0.5)[0]
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    n = len(kill)
    if n:
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in kill], context="FACES")
    bm.faces.ensure_lookup_table()
    bm.faces.index_update()
    total = len(bm.faces)
    if not one_side and total:
        # bits under 10 % of the faces whose centre lies outside the bulk of the piece (its faces' 2nd to 98th
        # percentile, plus 10 %): a fingertip or a cuff left floating once the skin is out. Not by size alone:
        # add-on models (Jason) are thousands of loose pieces.
        groups = islands(bm)
        small = []
        if len(groups) <= 4000:
            # clusters of pieces (see big_clusters)
            box = np.array([[min(v.co[a] for f in g for v in f.verts) for a in range(3)] +
                            [max(v.co[a] for f in g for v in f.verts) for a in range(3)] for g in groups])
            gap = (box[:, 3:].max(0) - box[:, :3].min(0)).max() * 0.02
            area = np.array([sum(f.calc_area() for f in g) for g in groups])
            keep = big_clusters(box, area, gap, from_top)
            small = [f for g, k in zip(groups, keep) if not k for f in g]
        else:
            fc = np.array([tuple(f.calc_center_median()) for f in bm.faces])
            lo, hi = np.percentile(fc, 2, axis=0), np.percentile(fc, 98, axis=0)
            pad = (hi - lo) * 0.1
            for g in groups:
                if len(g) < 0.1 * total:
                    c = np.array(tuple(sum((f.calc_center_median() for f in g), mathutils.Vector()) / len(g)))
                    if np.any(c < lo - pad) or np.any(c > hi + pad):
                        small.extend(g)
        if small and len(small) < total:
            log("    %s: %d skin faces, %d in small or stray bits, of %d" % (obj.name, len(kill), len(small), len(kill) + total))
            n += len(small)
            bmesh.ops.delete(bm, geom=small, context="FACES")
    else:
        # the pieces' centres spread most along the axis between the ears: keep the + side
        groups = islands(bm)
        if len(groups) > 1:
            cs = np.array([sum((f.calc_center_median() for f in g), mathutils.Vector()) / len(g) for g in groups])
            ax = int(np.argmax(cs.std(0)))
            mid = (cs[:, ax].min() + cs[:, ax].max()) / 2
            other = [f for g, c in zip(groups, cs) if c[ax] < mid for f in g]
            if other and len(other) < total:
                bmesh.ops.delete(bm, geom=other, context="FACES")
            # then the earring's own small bits (its back)
            bm.faces.ensure_lookup_table()
            bm.faces.index_update()
            groups = islands(bm)
            if len(groups) > 1:
                box = np.array([[min(v.co[a] for f in g for v in f.verts) for a in range(3)] +
                                [max(v.co[a] for f in g for v in f.verts) for a in range(3)] for g in groups])
                gap = (box[:, 3:].max(0) - box[:, :3].min(0)).max() * 0.02
                keep = big_clusters(box, np.array([sum(f.calc_area() for f in g) for g in groups]), gap)
                drop = [f for g, k in zip(groups, keep) if not k for f in g]
                if drop:
                    bmesh.ops.delete(bm, geom=drop, context="FACES")
    bm.to_mesh(me)
    bm.free()
    return n


def tex_size(path):
    im = bpy.data.images.load(path, check_existing=True)
    return max(im.size)


def drop_outliers(meshes):
    """The same clusters across a picture's separate models: hide the small ones lying apart."""
    meshes = [o for o in meshes if len(o.data.polygons)]
    if len(meshes) < 2:
        return meshes
    box, area = [], []
    for o in meshes:
        vs = np.array([tuple(o.matrix_world @ v.co) for v in o.data.vertices])
        box.append(list(vs.min(0)) + list(vs.max(0)))
        area.append(sum(p.area for p in o.data.polygons))
    box = np.array(box)
    gap = (box[:, 3:].max(0) - box[:, :3].min(0)).max() * 0.02
    keep = big_clusters(box, np.array(area), gap)
    for o, k in zip(meshes, keep):
        if not k:
            o.hide_render = True
    return [o for o, k in zip(meshes, keep) if k]


def thumb_material(name):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = 0.75
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.name = "diffuse"
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    # alpha tested at a half, as the game draws hair and cut-outs: thin strands, not sheets
    cut = nt.nodes.new("ShaderNodeMath")
    cut.operation = "GREATER_THAN"
    cut.inputs[1].default_value = 0.5
    nt.links.new(tex.outputs["Alpha"], cut.inputs[0])
    nt.links.new(cut.outputs[0], bsdf.inputs["Alpha"])
    mat.surface_render_method = "DITHERED"
    return mat


def set_texture(mat, path):
    img = bpy.data.images.load(path, check_existing=True)
    img.alpha_mode = "STRAIGHT"
    mat.node_tree.nodes["diffuse"].image = img


def setup_scene():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.film_transparent = True
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.render.resolution_x = sc.render.resolution_y = SIZE
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    w = bpy.data.worlds.new("thumbs")
    sc.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.38, 0.38, 0.40, 1.0)
    bg.inputs[1].default_value = 0.7
    cam = bpy.data.cameras.new("thumbs")
    cam.type = "ORTHO"
    co = bpy.data.objects.new("thumbs_cam", cam)
    sc.collection.objects.link(co)
    sc.camera = co
    lights = []
    for name, energy in (("key", 3.2), ("fill", 1.1), ("rim", 2.2)):
        l = bpy.data.lights.new(name, "SUN")
        l.energy = energy
        l.angle = math.radians(20)
        lo = bpy.data.objects.new(name, l)
        sc.collection.objects.link(lo)
        lights.append(lo)
    return co, lights


def aim(cam, lights, meshes, slot):
    yaw, pitch, margin = VIEW.get(slot, FRONT)
    yr, pr = math.radians(yaw), math.radians(pitch)
    # the models face -Y; the camera turns round to the piece's left (+X side) and up
    d = mathutils.Vector((math.sin(yr) * math.cos(pr), -math.cos(yr) * math.cos(pr), math.sin(pr)))
    rot = (-d).to_track_quat("-Z", "Y")
    inv = rot.to_matrix().transposed()
    pts = []
    for o in meshes:
        mw = o.matrix_world
        pts.extend(inv @ (mw @ v.co) for v in o.data.vertices)
    if len(pts) < 3:
        return False
    P = np.array([tuple(p) for p in pts])
    lo, hi = P.min(0), P.max(0)
    centre_cam = mathutils.Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, hi[2] + 5.0))
    cam.location = rot.to_matrix() @ centre_cam
    cam.rotation_euler = rot.to_euler()
    cam.data.ortho_scale = max(hi[0] - lo[0], hi[1] - lo[1]) * margin
    cam.data.clip_end = (hi[2] - lo[2]) + 20.0
    target = rot.to_matrix() @ mathutils.Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2))
    for lo_, off in zip(lights, ((-1.6, -2.4, 2.2), (2.2, -1.8, 0.4), (0.5, 2.6, 2.0))):
        q = mathutils.Quaternion((0, 0, 1), yr)
        pos = target + q @ mathutils.Vector(off)
        lo_.rotation_euler = (target - pos).to_track_quat("-Z", "Y").to_euler()
    return True


def main():
    plan = [j for j in json.load(open(PLAN)) if j["key"].startswith(ONLY)]
    log(len(plan), "pictures")
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    cam, lights = setup_scene()
    loaded_key, objs, mats = None, [], []
    done = 0
    for j in plan:
        key = tuple(p["ydd"] for p in j["parts"])
        if key != loaded_key:
            for name in objs:
                o = bpy.data.objects.get(name)
                if o is not None:
                    bpy.data.objects.remove(o, do_unlink=True)
            clear()
            objs, mats, meshes = [], [], []
            for i, part in enumerate(j["parts"]):
                new, ms = import_part(part)
                objs.extend(o.name for o in new)
                if tex_size(part["tex"]) <= 8:
                    # a 4 x 4 stand-in texture: an empty slot (clean shave, no decal); nothing to show
                    for o in ms:
                        o.hide_render = True
                    mats.append(None)
                    continue
                mask = skin_mask(part, j["skin"])
                mat = thumb_material("thumb%d" % i)
                for o in ms:
                    n = drop_faces(o, mask, one_side=j["slot"] == "p2", from_top=j["slot"] == "c4")
                    o.data.materials.clear()
                    o.data.materials.append(mat)
                    if n:
                        log("  %s: %d skin faces out" % (os.path.basename(part["ydd"]), n))
                meshes.extend(ms)
                mats.append(mat)
            loaded_key = key
            meshes = drop_outliers(meshes)
            ok = aim(cam, lights, meshes, j["slot"])
        if not ok:
            log("nothing left to render:", j["key"])
            continue
        for mat, part in zip(mats, j["parts"]):
            if mat is not None:
                set_texture(mat, part["tex"])
        out = os.path.join(OUT, j["dict"], j["name"] + ".png")
        os.makedirs(os.path.dirname(out), exist_ok=True)
        bpy.context.scene.render.filepath = out
        bpy.ops.render.render(write_still=True)
        done += 1
        if done % 50 == 0:
            log(done, "rendered")
    log("over:", done)


main()
