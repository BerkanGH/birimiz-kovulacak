"""Shared-rooms hero prop kit (Kasa Odası 14x10 m, Ortak Salon 18x14 m): 16 custom props, one FBX per model.

Run:  blender -b --factory-startup -P Art/Scripts/build_shared_kit.py [-- --no-previews] [--only KitVault,KitBell]
      [--no-export] [--export KitVault] (export only these FBX) [--preview KitVault] (only these model previews)
Outputs: Game/Assets/Game/Art/Models/Kit/<Name>.fbx, Art/Blender/shared_kit.blend,
         Art/Previews/kit/<Name>.png (two views side by side) and Art/Previews/kit/_overview.png (with a 1.7 m bean).

Conventions (bk_common / build_props): metres, Blender axes; a prop's front faces Blender -Y (Unity -Z), up = +Z.
- Floor props: pivot at the bottom centre. Wall props: pivot on the wall plane (back face at y = 0, the prop extends
  toward -Y), x centred, z = 0 at floor level (KitCamera: the wall-plate centre; KitSign: the plate's bottom edge).
- Each FBX: root empty <Name> > Body (all static geometry merged, one submesh per material) + the named driven parts,
  each a mesh whose origin is its pivot, rotation 0 / scale 1 (rotations and scales are baked into the mesh data).
  Wheel/Dial stay children of Door, Led of Head; every other part is a direct child of the root.
- Chairs follow the house chair convention (OfficeChair, RmChair): backrest toward -Y, the sitter faces +Y.
- UV quads (Screen, Surface, Header, Face, Display) carry 0..1 UVs, U right / V up seen from the front; everything
  else is box-projected in metres (the M_Rm* materials with a detail texture tile per metre).
- Materials: names from Art/palette.json + Art/palette_rooms.json (Unity remaps FBX materials by name).
Exported like build_rooms.export_room (bake_space_transform off; Unity's bakeAxisConversion converts every node, which
keeps nested parts correct).
"""
import json
import math
import os
import random
import sys
from contextlib import contextmanager

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Euler, Matrix, Vector, noise  # noqa: E402

import bk_common as bk  # noqa: E402
import map_kit  # noqa: E402

R = math.radians
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_DIR = os.path.join(bk.UNITY_MODELS, "Kit")
PREV_DIR = os.path.join(bk.PREVIEW_DIR, "kit")
BLEND_NAME = "shared_kit.blend"
OWN_UV = {"Screen", "Surface", "Header", "Face", "Display"}
TRI_LIMIT = {"KitPaperBall": 600, "KitBundle": 600, "KitBell": 600}

# materials
STEEL, STEEL_D, INNER = "M_RmCashSteel", "M_RmCashSteelDark", "M_RmCashInner"
VSTEEL = "M_RmVaultSteel"
BRASS, GOLD, CHROME = "M_RmBrass", "M_Gold", "M_Steel"
BLACK, GRAPH, RUBBER = "M_RmBlack", "M_RmGraphite", "M_Rubber"
TEAL, MUST, CREAM, CHERRY = "M_RmToonTeal", "M_RmToonMustard", "M_RmToonCream", "M_RmCherry"
WHITE, PAPER, CARD = "M_PlasticWhite", "M_Paper", "M_Cardboard"
LENS, CRT, SCREEN_OFF = "M_RmLens", "M_RmCrtBeige", "M_RmScreenOff"
BILL, BILLG, BILLP, BAND = "M_RmBill", "M_RmBillGreen", "M_RmBillPaper", "M_RmBillBand"
ALARM_OFF, ALARM_ON, GLOW = "M_RmAlarmOff", "M_RmAlarmOn", "M_RmLampGlow"
OAK, ORANGE, BLUE, RED, GREEN = "M_RmOakLight", "M_PlasticOrange", "M_PlasticBlue", "M_PlasticRed", "M_PlasticGreen"
FABRIC, FRAME_AL = "M_RmFabricTeal", "M_PanelFrame"
WALL_CREAM, WAINSCOT = "M_RmWallCream", "M_RmWainscot"
TERRA, POT_CREAM, LEAF_B, LEAF_D, SOIL = "M_RmTerracotta", "M_RmPotCream", "M_RmLeafBright", "M_RmLeafDeep", "M_Soil"

KITS = []
K = None  # the model being built


def kit(name):
    def deco(fn):
        KITS.append((name, fn))
        return fn
    return deco


class Kit:
    """One model: root empty + geometry tagged with the part it belongs to ('Body' unless inside K.on(part))."""

    def __init__(self, name):
        self.name = name
        self.c = bk.collection(name, bk.collection("SharedKit"))
        self.root = bk.empty(name, self.c)
        self.root["kit_name"] = name
        self.parts = {}
        self.order = []
        self.stack = ["Body"]

    def part(self, name, pivot, parent=None):
        self.parts[name] = (Vector(pivot), parent)
        self.order.append(name)

    @contextmanager
    def on(self, name):
        self.stack.append(name)
        try:
            yield
        finally:
            self.stack.pop()


def _reg(o):
    o["kit_part"] = K.stack[-1]
    return o


def _par(parent):
    return K.root if parent is None else parent


# ================================================================================================ geometry helpers

def bevel_mod(o, width, seg=2, angle=40):
    """Rounded edges with hardened normals (flat faces stay flat, the bevels carry the shading)."""
    b = o.modifiers.new("Bevel", "BEVEL")
    b.width = width
    b.segments = seg
    b.limit_method = "ANGLE"
    b.angle_limit = R(angle)
    b.harden_normals = True
    for p in o.data.polygons:
        p.use_smooth = True
    return b


def box(size, mat, loc, bevel=0.0, seg=2, rot=None, parent=None, name="Box"):
    o = bk.box(name, size, K.c, mat, _par(parent), loc)
    if bevel > 0:
        bevel_mod(o, bevel, seg)
    if rot:
        o.rotation_euler = rot
    return _reg(o)


def cyl(r, depth, mat, loc, rot=(0, 0, 0), seg=16, bevel=0.0, bseg=2, r_top=None, parent=None, name="Cyl"):
    o = bk.cylinder(name, r, depth, K.c, mat, _par(parent), loc, segments=seg, rotation=rot, radius_top=r_top)
    if bevel > 0:
        bevel_mod(o, bevel, bseg, 50)
    return _reg(o)


def cyl_y(r, y0, y1, mat, x, z, **kw):
    """Cylinder along Y from y0 to y1 (faces the front)."""
    return cyl(r, abs(y1 - y0), mat, (x, (y0 + y1) / 2, z), rot=(R(90), 0, 0), **kw)


def cyl_x(r, x0, x1, mat, y, z, **kw):
    return cyl(r, abs(x1 - x0), mat, ((x0 + x1) / 2, y, z), rot=(0, R(90), 0), **kw)


def sph(r, mat, loc, scale=(1, 1, 1), seg=12, rings=8, parent=None, smooth=True, name="Sph"):
    return _reg(bk.sphere(name, r, K.c, mat, _par(parent), loc, scale=scale, segments=seg, rings=rings, smooth=smooth))


def tor(major, minor, mat, loc, rot=(0, 0, 0), mseg=24, nseg=8, arc=2 * math.pi, parent=None, name="Tor"):
    return _reg(bk.torus(name, major, minor, K.c, mat, _par(parent), loc, rotation=rot, major_seg=mseg,
                         minor_seg=nseg, arc=arc))


def lathe(profile, mat, loc, rot=(0, 0, 0), seg=16, parent=None, name="Lathe"):
    o = bk.lathe(name, profile, K.c, mat, _par(parent), loc, segments=seg)
    o.rotation_euler = rot
    return _reg(o)


def dome(r, h, mat, loc, rot=(0, 0, 0), seg=16, rings=4, flat=0.0, parent=None):
    """Closed dome (base disc at local z=0, apex at z=h); rot=(R(90),0,0) makes it bulge toward -Y."""
    prof = [(0, 0), (r, 0)]
    if flat:
        prof.append((r, flat))
    for i in range(1, rings + 1):
        a = (math.pi / 2) * i / rings
        prof.append((r * math.cos(a), flat + (h - flat) * math.sin(a)))
    prof[-1] = (0, h)
    return lathe(prof, mat, loc, rot, seg, parent)


def quad(w, h, mat, loc, parent=None, name="Quad"):
    """Rectangle facing -Y with 0..1 UVs (U right, V up seen from the front)."""
    return _reg(map_kit.uv_plane(name, w, h, K.c, mat, _par(parent), loc))


def group(loc, rot=(0, 0, 0), parent=None):
    """Helper empty for tilted sub-assemblies (deleted when the model is merged)."""
    e = bk.empty("Grp", K.c, loc, _par(parent))
    e.rotation_euler = rot
    return _reg(e)


def gmat(loc, rot):
    return Matrix.Translation(Vector(loc)) @ Euler(rot).to_matrix().to_4x4()


def tube(points, r, mat, seg=8, caps=True, parent=None, name="Tube"):
    bm = bmesh.new()
    pts = [Vector(p) for p in points]
    n = len(pts)
    rings = []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        up = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
        a = d.cross(up).normalized()
        b = d.cross(a).normalized()
        rings.append([bm.verts.new(p + (a * math.cos(2 * math.pi * k / seg) + b * math.sin(2 * math.pi * k / seg)) * r)
                      for k in range(seg)])
    for i in range(n - 1):
        for k in range(seg):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % seg], rings[i + 1][(k + 1) % seg], rings[i + 1][k]))
    if caps:
        bm.faces.new(rings[0])
        bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _reg(bk.mesh_obj(name, bm, K.c, mat, _par(parent), smooth=True))


def ribbon(points, width, thick, mat, side=(1, 0, 0), parent=None, name="Ribbon"):
    """Flat strip (rectangular section) along a polyline; `side` is the width direction."""
    bm = bmesh.new()
    pts = [Vector(p) for p in points]
    s = Vector(side).normalized()
    n = len(pts)
    rings = []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        nn = d.cross(s).normalized()
        rings.append([bm.verts.new(p + s * sx * width / 2 + nn * sy * thick / 2)
                      for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    for i in range(n - 1):
        for k in range(4):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % 4], rings[i + 1][(k + 1) % 4], rings[i + 1][k]))
    bm.faces.new(rings[0])
    bm.faces.new(list(reversed(rings[-1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _reg(bk.mesh_obj(name, bm, K.c, mat, _par(parent), smooth=False))


def rrect(w, h, r, seg=4, cx=0.0, cy=0.0):
    """Rounded-rectangle outline (CCW), 4 * (seg + 1) points: rings of equal seg match point for point."""
    r = max(1e-4, min(r, w / 2 - 1e-4, h / 2 - 1e-4))
    pts = []
    for qx, qy, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180),
                       (w / 2 - r, -h / 2 + r, 270)):
        for i in range(seg + 1):
            a = R(a0 + 90.0 * i / seg)
            pts.append((cx + qx + r * math.cos(a), cy + qy + r * math.sin(a)))
    return pts


def _pt(axis, u, v, a):
    if axis == "Z":
        return (u, v, a)
    if axis == "Y":
        return (u, a, v)
    return (a, u, v)


def prism(pts, a0, a1, mat, axis="Z", bevel=0.0, seg=2, parent=None, loc=(0, 0, 0), angle=30, name="Prism"):
    """Extrude a convex 2D outline along an axis: Z -> pts are (x, y); Y -> (x, z); X -> (y, z)."""
    bm = bmesh.new()
    lo = [bm.verts.new(_pt(axis, u, v, a0)) for u, v in pts]
    hi = [bm.verts.new(_pt(axis, u, v, a1)) for u, v in pts]
    bm.faces.new(hi)
    bm.faces.new(list(reversed(lo)))
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = bk.mesh_obj(name, bm, K.c, mat, _par(parent), loc, smooth=True)
    if bevel > 0:
        bevel_mod(o, bevel, seg, angle)
    return _reg(o)


def ring(outer, inner, a0, a1, mat, axis="Y", bevel=0.0, seg=2, parent=None, loc=(0, 0, 0), front_only=True,
         name="Ring"):
    """Frame between two outlines of equal point count, extruded along an axis. front_only: bevel only the edges of
    the a1 cap (the side that faces the viewer / up)."""
    bm = bmesh.new()
    lo_o = [bm.verts.new(_pt(axis, u, v, a0)) for u, v in outer]
    hi_o = [bm.verts.new(_pt(axis, u, v, a1)) for u, v in outer]
    lo_i = [bm.verts.new(_pt(axis, u, v, a0)) for u, v in inner]
    hi_i = [bm.verts.new(_pt(axis, u, v, a1)) for u, v in inner]
    n = len(outer)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((hi_o[i], hi_o[j], hi_i[j], hi_i[i]))
        bm.faces.new((lo_o[j], lo_o[i], lo_i[i], lo_i[j]))
        bm.faces.new((lo_o[i], lo_o[j], hi_o[j], hi_o[i]))
        bm.faces.new((lo_i[j], lo_i[i], hi_i[i], hi_i[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel > 0 and front_only:
        _weight_edges(bm, set(hi_o) | set(hi_i))
    o = bk.mesh_obj(name, bm, K.c, mat, _par(parent), loc, smooth=True)
    if bevel > 0:
        b = bevel_mod(o, bevel, seg, 30)
        if front_only:
            b.limit_method = "WEIGHT"
    return _reg(o)


def _weight_edges(bm, verts):
    """Bevel weight 1 on edges whose both ends are in `verts` (for weight-limited bevels)."""
    lay = bm.edges.layers.float.get("bevel_weight_edge") or bm.edges.layers.float.new("bevel_weight_edge")
    for e in bm.edges:
        e[lay] = 1.0 if (e.verts[0] in verts and e.verts[1] in verts) else 0.0


def plate_with_hole(outline, centre, hole_r, n_hole, y0, y1, mat, bevel=0.0, name="Frame"):
    """Vertical plate (outline in x/z, extruded y0..y1) with a round hole: radial faces from each hole segment to
    the outline (ray-cast at the hole's angles, outline corners inserted), so any outline keeps clean faces."""
    cx, cz = centre
    m = len(outline)

    def ray(t):
        dx, dz = math.cos(t), math.sin(t)
        best = None
        for k in range(m):
            p, q = outline[k], outline[(k + 1) % m]
            ex, ez = q[0] - p[0], q[1] - p[1]
            den = dx * ez - dz * ex
            if abs(den) < 1e-12:
                continue
            wx, wz = p[0] - cx, p[1] - cz
            lam = (wx * ez - wz * ex) / den
            s = (wx * dz - wz * dx) / den
            if lam > 0 and -1e-9 <= s <= 1 + 1e-9:
                best = lam if best is None else min(best, lam)
        return (cx + best * dx, cz + best * dz)

    angs = [((math.atan2(p[1] - cz, p[0] - cx)) % (2 * math.pi), p) for p in outline]
    T = [2 * math.pi * i / n_hole for i in range(n_hole)] + [2 * math.pi]
    loop, idx = [], []
    for i in range(n_hole):
        idx.append(len(loop))
        loop.append(ray(T[i]))
        between = sorted((a, p) for a, p in angs if T[i] + 1e-4 < a < T[i + 1] - 1e-4)
        loop.extend(p for a, p in between)
    L = len(loop)
    bm = bmesh.new()
    of = [bm.verts.new((u, y0, v)) for u, v in loop]
    ob = [bm.verts.new((u, y1, v)) for u, v in loop]
    hole = [(cx + hole_r * math.cos(T[i]), cz + hole_r * math.sin(T[i])) for i in range(n_hole)]
    hf = [bm.verts.new((u, y0, v)) for u, v in hole]
    hb = [bm.verts.new((u, y1, v)) for u, v in hole]
    for i in range(n_hole):
        j = (i + 1) % n_hole
        k0 = idx[i]
        k1 = idx[j] if j else L
        chain = [k % L for k in range(k1, k0 - 1, -1)]
        bm.faces.new([hf[i], hf[j]] + [of[k] for k in chain])
        bm.faces.new(list(reversed([hb[i], hb[j]] + [ob[k] for k in chain])))
        bm.faces.new((hf[i], hb[i], hb[j], hf[j]))
    for k in range(L):
        k2 = (k + 1) % L
        bm.faces.new((of[k], of[k2], ob[k2], ob[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel > 0:
        front = set(of) | set(hf)
        lay = bm.edges.layers.float.new("bevel_weight_edge")
        for e in bm.edges:
            a, b = e.verts
            radial = (a in front) != (b in front)
            on_loop = a in front and b in front and ((a in hf) == (b in hf))
            e[lay] = 1.0 if on_loop and not radial else 0.0
    o = bk.mesh_obj(name, bm, K.c, mat, K.root, smooth=True)
    if bevel > 0:
        bevel_mod(o, bevel, 2, 30).limit_method = "WEIGHT"
    return _reg(o)


def rounded_outline(x0, x1, z0, z1, r_top, r_bot, seg=8):
    pts = []
    for cx, cz, r, a0 in ((x1 - r_bot, z0 + r_bot, r_bot, -90), (x1 - r_top, z1 - r_top, r_top, 0),
                          (x0 + r_top, z1 - r_top, r_top, 90), (x0 + r_bot, z0 + r_bot, r_bot, 180)):
        for i in range(seg + 1):
            a = R(a0 + 90.0 * i / seg)
            pts.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    return pts


def inner_box(x0, x1, y0, y1, z0, z1, mats, name="Chamber"):
    """Open-front box seen from inside (normals point inward): floor, ceil, back, left, right."""
    names = []
    for k in ("floor", "ceil", "back", "left", "right"):
        if mats[k] not in names:
            names.append(mats[k])
    quads = {
        "floor": [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)],
        "ceil": [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)],
        "back": [(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)],
        "left": [(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)],
        "right": [(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)],
    }
    c = Vector(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2))
    bm = bmesh.new()
    for k, q in quads.items():
        f = bm.faces.new([bm.verts.new(p) for p in q])
        f.normal_update()
        if f.normal.dot(c - f.calc_center_median()) < 0:
            f.normal_flip()
        f.material_index = names.index(mats[k])
    return _reg(bk.mesh_obj(name, bm, K.c, names, K.root, smooth=False))


def wedge_bar(size_bot, size_top, h, mat, loc, rot_z=0.0, name="GoldBar"):
    """Gold-bar trapezoid: bottom (x, y) size, top size, height."""
    bm = bmesh.new()
    (bx, by), (tx, ty) = size_bot, size_top
    v = [bm.verts.new(p) for p in ((-bx / 2, -by / 2, 0), (bx / 2, -by / 2, 0), (bx / 2, by / 2, 0), (-bx / 2, by / 2, 0),
                                   (-tx / 2, -ty / 2, h), (tx / 2, -ty / 2, h), (tx / 2, ty / 2, h), (-tx / 2, ty / 2, h))]
    for f in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
        bm.faces.new([v[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = bk.mesh_obj(name, bm, K.c, mat, K.root, loc, smooth=False)
    o.rotation_euler = (0, 0, rot_z)
    return _reg(o)


def paper_ball(r, loc, seed, subdiv=2, mat=PAPER, parent=None, name="PaperBall"):
    """Crumpled paper: a jittered icosphere with noise creases, flat shaded (faceted)."""
    rnd = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=r)
    off = Vector((rnd.uniform(-50, 50), rnd.uniform(-50, 50), rnd.uniform(-50, 50)))
    squash = Vector((rnd.uniform(0.9, 1.08), rnd.uniform(0.9, 1.08), rnd.uniform(0.85, 1.0)))
    for v in bm.verts:
        d = v.co.normalized()
        k = 1.0 + 0.2 * noise.noise(d * 2.6 + off) + rnd.uniform(-0.09, 0.09)
        v.co = Vector((d.x * squash.x, d.y * squash.y, d.z * squash.z)) * r * k
    o = bk.mesh_obj(name, bm, K.c, mat, _par(parent), loc, smooth=False)
    o.rotation_euler = (rnd.uniform(0, 6.28), rnd.uniform(0, 6.28), rnd.uniform(0, 6.28))
    return _reg(o)


def chunky_leaf(L, W, T, droop, cup, mat, loc, tilt, yaw, seg=10, rings=7, name="Leaf"):
    """Thick cartoon leaf (deformed sphere): base at loc, blade along local +Z, tilted out toward -Y by `tilt`,
    then turned by `yaw`. Tip droops further out; the edges cup toward the upper (+Y) side."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=0.5)
    for v in bm.verts:
        x, y, z = v.co
        t = z + 0.5
        f = 1.25 - 0.6 * t
        X = x * W * f
        Y = y * T * f + cup * (2 * x) ** 2 * W * 0.25 - droop * L * t * t
        v.co = Vector((X, Y, t * L))
    o = bk.mesh_obj(name, bm, K.c, mat, K.root, loc, smooth=True)
    o.rotation_euler = (tilt, 0, yaw)
    o["kit_soft"] = 1
    return _reg(o)


def rivet(x, y, z, r=0.028, h=0.018, mat=BRASS):
    return dome(r, h, mat, (x, y, z), rot=(R(90), 0, 0), seg=8, rings=2)


# ================================================================================================ 1. KitVault

@kit("KitVault")
def kit_vault():
    """Wall vault: steel frame (2.1 x 2.5 x 0.35) with a round opening (dia 1.45 at z 1.25) into a lit chamber behind
    the wall plane (x -0.8..0.8, y 0..1.0, z 0.44..2.06) with three shelves (tops at 0.55 / 1.0 / 1.45); round door
    hinged on the viewer's right (it swings away from the left lock); raised KASA letters. Two key-switch locks with
    lamps: LockL/LampL on the frame, LockR/LampR on their own steel wall plate right of the frame (x 1.55), clear of the
    door (it opens 90 degrees and comes to rest between the opening and that plate)."""
    W, H, D = 2.1, 2.5, 0.35
    CZ, HR = 1.25, 0.725
    FY = -D
    HX, HY = 0.78, -0.36  # hinge axis = Door pivot (viewer's right)
    K.part("Door", (HX, HY, CZ))
    K.part("Wheel", (0.0, -0.68, CZ), "Door")
    K.part("Dial", (-0.36, -0.68, 1.61), "Door")
    LX, PF = 1.55, -0.05  # right lock plate: centre x, front face (the plate sits on the wall plane, y 0..PF)
    LOCKS = (("LockL", "LampL", -0.88, FY), ("LockR", "LampR", LX, PF))  # name, lamp, x, mounting face y
    for nm, lamp, px, fy_ in LOCKS:
        K.part(nm, (px, fy_ - 0.015, CZ))
        K.part(lamp, (px, fy_ - 0.02, 1.53))

    # --- frame: rounded front edges, kick plate, rivets
    plate_with_hole(rounded_outline(-W / 2, W / 2, 0.0, H, 0.32, 0.06, seg=6), (0.0, CZ), HR, 36, FY, 0.0, STEEL,
                    bevel=0.045)
    box((1.9, 0.03, 0.1), STEEL_D, (0, FY - 0.008, 0.085), bevel=0.012, seg=1)
    for sx in (-1, 1):
        for z in (0.3, 2.3):
            rivet(sx * 0.9, FY, z)
    # KASA plate: dark border, mustard face, raised letters
    pz = 2.235
    prism(rrect(0.98, 0.32, 0.07, 3, 0, pz), FY + 0.002, FY - 0.03, BLACK, axis="Y", bevel=0.012, seg=1)
    prism(rrect(0.9, 0.245, 0.045, 3, 0, pz), FY - 0.03, FY - 0.04, MUST, axis="Y")
    _letters("KASA", 0.0, pz, 0.165, 0.13, 0.038, 0.195, FY - 0.04, FY - 0.06, BLACK)
    # hinge knuckles on the frame (the door's own knuckles sit between them)
    for z0, z1 in ((0.54, 0.655), (1.845, 1.96)):
        zc = (z0 + z1) / 2
        cyl(0.05, z1 - z0, STEEL_D, (HX, HY, zc), seg=12)
        box((0.17, 0.05, z1 - z0), STEEL_D, (HX + 0.07, FY - 0.02, zc), bevel=0.012, seg=1)
    dome(0.05, 0.025, CHROME, (HX, HY, 1.96), seg=12, rings=2)
    # lamp bezels
    for _, _, px, fy_ in LOCKS:
        cyl_y(0.066, fy_ + 0.002, fy_ - 0.012, BLACK, px, 1.53, seg=12)
        tor(0.064, 0.011, CHROME, (px, fy_ - 0.012, 1.53), rot=(R(90), 0, 0), mseg=12, nseg=3)
    # right lock plate on the wall (flush, y 0..PF) with rivets and a conduit into the frame side
    box((0.32, -PF, 0.72), STEEL, (LX, PF / 2, 1.35), bevel=0.018, seg=1)
    for rx_ in (LX - 0.125, LX + 0.125):
        for rz in (1.045, 1.655):
            box((0.028, 0.012, 0.028), BRASS, (rx_, PF - 0.004, rz))  # square bolt heads
    cyl_x(0.02, W / 2 - 0.01, LX - 0.155, STEEL_D, -0.028, 1.68, seg=6)

    # --- chamber behind the wall plane: steel walls, warm ceiling lights, deposit boxes, shelves, treasure
    x0, x1, y0, y1, z0, z1 = -0.8, 0.8, 0.0, 1.0, 0.44, 2.06
    inner_box(x0, x1, y0, y1, z0, z1, {"floor": INNER, "ceil": STEEL_D, "back": STEEL_D, "left": STEEL_D, "right": STEEL_D})
    for lx in (-0.3, 0.3):
        box((0.5, 0.09, 0.02), GLOW, (lx, 0.42, z1 - 0.014))
        box((0.56, 0.13, 0.012), BLACK, (lx, 0.42, z1 - 0.006))
    for ci in range(3):
        for ri in range(6):
            dz = 0.66 + ri * 0.225 + (0.0 if ri < 2 else 0.0)
            box((0.48, 0.03, 0.19), BRASS if (ci + ri) % 2 else STEEL, (-0.5 + ci * 0.5, y1 - 0.015, dz))
    for zt in (0.55, 1.0, 1.45):
        box((1.58, 0.72, 0.035), STEEL, (0, 0.38, zt - 0.0175))
        box((1.58, 0.03, 0.05), BRASS, (0, 0.03, zt - 0.02), bevel=0.008, seg=1)
        for sx in (-1, 1):
            box((0.03, 0.72, 0.05), STEEL_D, (sx * 0.785, 0.38, zt - 0.06))
    for (gx, gz, n0) in ((0.42, 1.45, 3), (-0.48, 1.0, 2)):
        for row, n in enumerate(range(n0, 0, -1)):
            for k in range(n):
                wedge_bar((0.16, 0.075), (0.125, 0.05), 0.05, GOLD,
                          (gx + (k - (n - 1) / 2) * 0.15, 0.62, gz + row * 0.05), rot_z=R(2 * (k - row)))
    _sack(-0.42, 0.66, 1.45, 1.0)
    _sack(0.5, 0.64, 0.55, 0.85)

    # --- door (hinged on the viewer's right; the hinge barrels sit on the pivot axis)
    with K.on("Door"):
        # tapered plug (front radius 0.715): the hinge-side rim clears the frame face up to ~105 degrees of opening
        cyl_y(0.775, -0.36, -0.64, STEEL_D, 0.0, CZ, seg=32, bevel=0.05, bseg=1, r_top=0.715)
        cyl_y(0.64, -0.635, -0.68, VSTEEL, 0.0, CZ, seg=32)
        tor(0.645, 0.022, BRASS, (0, -0.665, CZ), rot=(R(90), 0, 0), mseg=28, nseg=4)
        for i in range(6):
            a = 2 * math.pi * (i + 0.5) / 6
            rivet(0.59 * math.cos(a), -0.68, CZ + 0.59 * math.sin(a), 0.03, 0.022, BRASS)
        for deg in (45, 90, 135, 225, 270, 315):
            a = R(deg)
            ca, sa = math.cos(a), math.sin(a)
            tube([(0.70 * ca, -0.5, CZ + 0.70 * sa), (0.84 * ca, -0.5, CZ + 0.84 * sa)], 0.036, CHROME, seg=8)
        # hinge: barrel on the pivot axis, a 45-degree arm out to a strap on the door front (nothing of the door sits
        # in front of the barrel on the hinge side, so the swing does not cut into the frame face)
        for z0, z1 in ((0.66, 0.90), (1.62, 1.84)):
            zc = (z0 + z1) / 2
            cyl(0.05, z1 - z0 - 0.01, STEEL_D, (HX, HY, zc), seg=12)
            box((0.30, 0.07, 0.12), STEEL_D, (0.51, -0.655, zc), bevel=0.02, seg=1)
            s0, s1 = 0.035, 0.42
            sm = (s0 + s1) / 2
            box((s1 - s0, 0.08, 0.11), STEEL_D, (HX - sm * 0.7071, HY - sm * 0.7071, zc), bevel=0.02, seg=1,
                rot=(0, 0, R(45)))
        prism([(-0.024, 0.0), (0.024, 0.0), (0.0, -0.038)], -0.678, -0.69, CHERRY, axis="Y", loc=(-0.36, 0, 1.765))
        with K.on("Wheel"):
            cyl_y(0.085, -0.68, -0.79, BRASS, 0.0, CZ, seg=16)
            dome(0.065, 0.045, BRASS, (0, -0.79, CZ), rot=(R(90), 0, 0), seg=16, rings=3)
            tor(0.30, 0.036, BRASS, (0, -0.80, CZ), rot=(R(90), 0, 0), mseg=24, nseg=4)
            cyl_x(0.026, -0.37, 0.37, BRASS, -0.80, CZ, seg=8)
            cyl(0.026, 0.74, BRASS, (0, -0.80, CZ), seg=8)
            for a in (0, 90, 180, 270):
                sph(0.048, BRASS, (0.395 * math.cos(R(a)), -0.80, CZ + 0.395 * math.sin(R(a))), seg=8, rings=4)
        with K.on("Dial"):
            dx, dz = -0.36, 1.61
            cyl_y(0.12, -0.68, -0.70, STEEL_D, dx, dz, seg=20)
            cyl_y(0.105, -0.70, -0.73, BLACK, dx, dz, seg=20)
            for i in range(8):
                a = 2 * math.pi * i / 8
                ln = 0.032 if i % 4 == 0 else 0.018
                rr = 0.088 - ln / 2 + 0.006
                box((0.009, 0.004, ln), CREAM, (dx + rr * math.cos(a), -0.733, dz + rr * math.sin(a)), rot=(0, -a + R(90), 0))
            cyl_y(0.048, -0.73, -0.762, BRASS, dx, dz, seg=10, bevel=0.007, bseg=1)
            box((0.016, 0.018, 0.078), BRASS, (dx, -0.768, dz))

    # --- key-switch locks and their lamps
    for nm, lamp, px, fy_ in LOCKS:
        dy = fy_ - FY  # the lock was designed on the frame face (y = FY); shift it onto its mounting face
        with K.on(nm):
            box((0.22, 0.03, 0.30), BRASS, (px, dy - 0.365, CZ), bevel=0.014)
            box((0.17, 0.006, 0.25), STEEL_D, (px, dy - 0.381, CZ))
            cyl_y(0.045, dy - 0.383, dy - 0.392, BRASS, px, CZ - 0.02, seg=12)
            box((0.014, 0.07, 0.04), CHROME, (px, dy - 0.425, CZ - 0.02))
            cyl_x(0.054, px - 0.019, px + 0.019, CHERRY, dy - 0.49, CZ - 0.02, seg=12, bevel=0.009, bseg=1)
            cyl_x(0.018, px - 0.0195, px + 0.0195, BLACK, dy - 0.505, CZ - 0.02, seg=8)
            box((0.032, 0.006, 0.032), CHERRY, (px - 0.045, dy - 0.386, CZ + 0.098))
            box((0.032, 0.006, 0.032), "M_LEDGreen", (px + 0.045, dy - 0.386, CZ + 0.098))
        with K.on(lamp):
            sph(0.054, ALARM_OFF, (px, dy - 0.37, 1.53), scale=(1, 0.8, 1), seg=10, rings=6)


def _letters(text, cx, cz, h, w, s, pitch, y0, y1, mat):
    """Raised block letters (K, A, S) in the x/z plane, extruded from y0 to y1."""
    yc, d = (y0 + y1) / 2, abs(y1 - y0)
    n = len(text)
    for i, ch in enumerate(text):
        x = cx + (i - (n - 1) / 2) * pitch
        if ch == "K":
            box((s, d, h), mat, (x - w / 2 + s / 2, yc, cz))
            for sgn in (1, -1):
                ax, az = x - w / 2 + s * 0.9, cz
                bx, bz = x + w / 2 - s / 2, cz + sgn * (h / 2 - s / 2)
                ln = math.hypot(bx - ax, bz - az) + s * 0.4
                phi = math.atan2(bz - az, bx - ax)
                box((ln, d, s), mat, ((ax + bx) / 2, yc, (az + bz) / 2), rot=(0, -phi, 0))
        elif ch == "A":
            top = (x, cz + h / 2 - s / 2)
            for sgn in (-1, 1):
                bx, bz = x + sgn * (w / 2 - s / 2), cz - h / 2 + s / 2
                ln = math.hypot(top[0] - bx, top[1] - bz) + s
                phi = math.atan2(top[1] - bz, top[0] - bx)
                box((ln, d, s), mat, ((top[0] + bx) / 2, yc, (top[1] + bz) / 2), rot=(0, -phi, 0))
            box((w * 0.5, d, s * 0.9), mat, (x, yc, cz - h * 0.12))
        elif ch == "S":
            for zz in (cz + h / 2 - s / 2, cz, cz - h / 2 + s / 2):
                box((w, d, s), mat, (x, yc, zz))
            box((s, d, h / 2), mat, (x - w / 2 + s / 2, yc, cz + h / 4))
            box((s, d, h / 2), mat, (x + w / 2 - s / 2, yc, cz - h / 4))


def _sack(x, y, z, s):
    prof = [(0, 0), (0.1, 0), (0.15, 0.04), (0.165, 0.11), (0.14, 0.19), (0.07, 0.245), (0.04, 0.262), (0.045, 0.28),
            (0.075, 0.31), (0.03, 0.325), (0, 0.322)]
    lathe([(a * s, b * s) for a, b in prof], CARD, (x, y, z), seg=9)
    tor(0.046 * s, 0.012 * s, BAND, (x, y, z + 0.262 * s), mseg=9, nseg=3)
    # a big green "banknote" patch on the front of the sack
    box((0.11 * s, 0.01, 0.07 * s), BILLG, (x, y - 0.158 * s, z + 0.11 * s), rot=(R(-8), 0, R(4)))


# ================================================================================================ 2. KitCounter

@kit("KitCounter")
def kit_counter():
    """Bill-counting machine on a sturdy teal cabinet: feed Hopper top-left, Rollers in the mouth below it, tilted
    Display, big red start button, side crank, a receipt spilling over the back, Beacon on top, OutTray on the right
    side (bundles slide out of the side mouth down a little chute)."""
    xm, xw = -0.07, 1.10          # machine centre / width
    mz0, mz1 = 0.82, 1.20         # machine body bottom / top
    fy = -0.30                    # machine front face
    disp_loc, disp_rot = (0.15, fy, 1.10), (R(-10), 0, 0)
    disp_pivot = gmat(disp_loc, disp_rot) @ Vector((0, -0.054, 0))
    K.part("Hopper", (-0.37, -0.07, 1.235))
    K.part("Display", tuple(disp_pivot))
    K.part("Beacon", (0.25, 0.12, 1.245))
    K.part("Rollers", (-0.37, -0.305, 1.12))
    K.part("OutTray", (0.68, -0.02, 0.87))

    # --- cabinet
    box((1.22, 0.62, 0.06), BLACK, (0, 0.01, 0.03), bevel=0.012, seg=1)
    box((1.3, 0.7, 0.66), TEAL, (0, 0, 0.39), bevel=0.045)
    prism(rrect(1.34, 0.74, 0.05, 3), 0.71, 0.75, CREAM, bevel=0.012, seg=1)
    box((1.16, 0.03, 0.12), CREAM, (0, -0.352, 0.615), bevel=0.012, seg=1)
    box((0.3, 0.03, 0.035), MUST, (0, -0.372, 0.615), bevel=0.012, seg=1)
    for sx in (-1, 1):
        box((0.555, 0.03, 0.41), TEAL, (sx * 0.295, -0.352, 0.3), bevel=0.02, seg=1)        # front at -0.367
        box((0.48, 0.008, 0.34), CREAM, (sx * 0.295, -0.369, 0.3))                         # front at -0.373
        box((0.46, 0.012, 0.32), TEAL, (sx * 0.295, -0.371, 0.3), bevel=0.01, seg=1)        # front at -0.377
        sph(0.03, MUST, (sx * 0.06, -0.385, 0.4), scale=(1, 0.7, 1), seg=8, rings=5)
    cyl_y(0.085, -0.376, -0.39, MUST, 0.295, 0.3, seg=16)
    tor(0.06, 0.008, CREAM, (0.295, -0.392, 0.3), rot=(R(90), 0, 0), mseg=16, nseg=4)
    box((0.02, 0.008, 0.07), CREAM, (0.295, -0.393, 0.3))
    # --- machine body
    box((xw + 0.04, 0.64, 0.08), TEAL, (xm, 0, 0.79), bevel=0.03)
    box((xw, 0.60, mz1 - mz0), CREAM, (xm, 0, (mz0 + mz1) / 2), bevel=0.07, seg=3)
    box((xw + 0.008, 0.608, 0.03), TEAL, (xm, 0, 0.905), bevel=0.012, seg=1)
    prism(rrect(0.96, 0.48, 0.06, 3, xm, 0.02), mz1 - 0.01, mz1 + 0.015, MUST, bevel=0.008, seg=1)
    # mouths: rollers under the hopper (front), exit on the right side; speaker slots
    ring(rrect(0.40, 0.115, 0.045, 3, -0.37, 1.12), rrect(0.35, 0.075, 0.03, 3, -0.37, 1.12), fy + 0.01, fy - 0.045,
         TEAL, bevel=0.01, seg=1)
    box((0.36, 0.01, 0.085), BLACK, (-0.37, fy - 0.004, 1.12))
    for k in range(3):
        box((0.2, 0.01, 0.012), BLACK, (0.15, fy - 0.003, 0.955 - k * 0.025))
    ring(rrect(0.3, 0.11, 0.04, 3, -0.03, 1.02), rrect(0.26, 0.07, 0.025, 3, -0.03, 1.02), xm + xw / 2 - 0.01,
         xm + xw / 2 + 0.035, TEAL, axis="X", bevel=0.01, seg=1)
    box((0.01, 0.27, 0.08), BLACK, (xm + xw / 2 + 0.004, -0.03, 1.02))
    box((0.2, 0.26, 0.018), MUST, (0.56, -0.03, 0.965), bevel=0.006, seg=1, rot=(0, R(28), 0))
    # big red start button + two small ones
    cyl_y(0.078, fy + 0.005, fy - 0.022, MUST, -0.42, 0.985, seg=18, bevel=0.008, bseg=1)
    dome(0.06, 0.05, CHERRY, (-0.42, fy - 0.022, 0.985), rot=(R(90), 0, 0), seg=16, rings=4, flat=0.012)
    for bx, bm_ in ((-0.27, TEAL), (-0.19, MUST)):
        cyl_y(0.026, fy + 0.005, fy - 0.022, bm_, bx, 0.975, seg=12, bevel=0.006, bseg=1)
    # display housing (tilted back 10 degrees)
    g = group(disp_loc, disp_rot)
    box((0.53, 0.07, 0.225), TEAL, (0, -0.012, 0), bevel=0.025, parent=g)
    ring(rrect(0.5, 0.195, 0.02, 2), rrect(0.465, 0.165, 0.008, 2), -0.046, -0.062, CREAM, parent=g)
    # side crank (comedy)
    lx = xm - xw / 2
    cyl_x(0.07, lx + 0.01, lx - 0.04, MUST, 0.06, 1.02, seg=16, bevel=0.01, bseg=1)
    box((0.03, 0.03, 0.2), MUST, (lx - 0.055, 0.06 + 0.05, 1.02 - 0.075), bevel=0.01, seg=1, rot=(R(-34), 0, 0))
    cyl_x(0.022, lx - 0.06, lx - 0.15, CHERRY, 0.17, 0.94, seg=10, bevel=0.008, bseg=1)
    sph(0.032, CHERRY, (lx - 0.16, 0.17, 0.94), seg=8, rings=6)
    # receipt: out of a slot on the top, over the back edge, hanging down the back
    rx = 0.0
    ribbon([(rx, 0.17, mz1 + 0.004), (rx, 0.175, mz1 + 0.05), (rx, 0.2, mz1 + 0.085), (rx, 0.25, mz1 + 0.095),
            (rx, 0.29, mz1 + 0.07), (rx, 0.312, mz1 + 0.02), (rx, 0.318, mz1 - 0.06), (rx, 0.318, mz1 - 0.15),
            (rx, 0.33, mz1 - 0.21), (rx, 0.36, mz1 - 0.24)], 0.075, 0.004, PAPER)
    box((0.11, 0.03, 0.012), BLACK, (rx, 0.17, mz1 + 0.012))
    # beacon collar + cage
    cyl(0.07, 0.03, BLACK, (0.25, 0.12, 1.23), seg=16, bevel=0.006, bseg=1)
    for a in (0, 90):
        tor(0.062, 0.0055, BLACK, (0.25, 0.12, 1.245), rot=(R(90), 0, R(a)), arc=math.pi, mseg=10, nseg=4)
    # tray support on the cabinet top
    box((0.12, 0.3, 0.085), TEAL, (0.585, -0.02, 0.79), bevel=0.012, seg=1)

    with K.on("Hopper"):
        hx, hy, hz = -0.37, -0.07, 1.235
        prism(rrect(0.42, 0.28, 0.04, 3, hx, hy), hz - 0.025, hz, TEAL, bevel=0.008, seg=1)
        ring(rrect(0.42, 0.28, 0.04, 3, hx, hy), rrect(0.37, 0.23, 0.018, 3, hx, hy), hz - 0.005, hz + 0.065, TEAL,
             axis="Z", bevel=0.008, seg=1)
        box((0.42, 0.035, 0.09), TEAL, (hx, hy + 0.125, hz + 0.08), bevel=0.012, seg=1)
        box((0.3, 0.03, 0.004), BLACK, (hx, hy - 0.085, hz + 0.002))
    with K.on("Rollers"):
        rx_, ry, rz = -0.37, -0.305, 1.12
        cyl_x(0.029, rx_ - 0.165, rx_ + 0.165, RUBBER, ry, rz, seg=12)
        for k in range(6):
            a = 2 * math.pi * k / 6
            box((0.32, 0.012, 0.012), MUST if k % 2 else CREAM, (rx_, ry + 0.029 * math.sin(a), rz + 0.029 * math.cos(a)),
                rot=(a, 0, 0))
        for ex in (rx_ - 0.165, rx_ + 0.165):
            cyl_x(0.02, ex - 0.008, ex + 0.008, MUST, ry, rz, seg=10)
    with K.on("Display"):
        quad(0.46, 0.16, SCREEN_OFF, (0, -0.054, 0), parent=g)
    with K.on("Beacon"):
        dome(0.058, 0.07, ALARM_OFF, (0.25, 0.12, 1.245), seg=14, rings=4, flat=0.01)
    with K.on("OutTray"):
        tx, ty, tz = 0.68, -0.02, 0.87
        prism(rrect(0.36, 0.38, 0.05, 3, tx, ty), tz - 0.022, tz, MUST, bevel=0.006, seg=1)
        ring(rrect(0.36, 0.38, 0.05, 3, tx, ty), rrect(0.32, 0.34, 0.03, 3, tx, ty), tz - 0.005, tz + 0.075, MUST,
             axis="Z", bevel=0.008, seg=1)


# ================================================================================================ 3. KitCamera

@kit("KitCamera")
def kit_camera():
    """Comic security camera on an L wall bracket. Root pivot = wall-plate centre on the wall plane (mount it high).
    Head swivels at the joint 0.27 m out; lens looks along -Y, tilted 25 degrees down."""
    PJ = (0.0, -0.27, -0.06)
    tilt = (R(25), 0, 0)
    M = gmat(PJ, tilt)
    led_local = Vector((0.072, -0.283, -0.062))
    K.part("Head", PJ)
    K.part("Led", tuple(M @ led_local), "Head")
    box((0.17, 0.035, 0.25), GRAPH, (0, -0.0175, 0), bevel=0.014, seg=3)
    for sx in (-1, 1):
        for sz in (-1, 1):
            rivet(sx * 0.05, -0.035, sz * 0.085, 0.013, 0.008, CHROME)
    box((0.07, 0.25, 0.07), GRAPH, (0, -0.16, 0.0), bevel=0.022, seg=3)
    sph(0.045, GRAPH, (0, -0.27, 0.0), seg=14, rings=8)
    cyl(0.042, 0.03, TEAL, (0, -0.27, -0.04), seg=18, bevel=0.006)
    with K.on("Head"):
        g = group(PJ, tilt)
        sph(0.03, GRAPH, (0, 0, 0), parent=g, seg=12, rings=8)
        cyl(0.026, 0.06, GRAPH, (0, 0, -0.03), parent=g, seg=12)
        box((0.21, 0.42, 0.17), CREAM, (0, -0.07, -0.13), bevel=0.055, seg=3, parent=g)
        box((0.215, 0.05, 0.175), TEAL, (0, 0.045, -0.13), bevel=0.05, seg=3, parent=g)
        box((0.17, 0.04, 0.13), GRAPH, (0, 0.145, -0.13), bevel=0.02, parent=g)
        # sun visor (a cap brim over the lens)
        prism(rrect(0.27, 0.48, 0.05, 4, 0, -0.115), -0.045, -0.022, TEAL, bevel=0.009, parent=g)
        # big glossy lens with a white ring and a cartoon glint
        cyl_y(0.082, -0.27, -0.315, GRAPH, 0, -0.13, seg=24, bevel=0.012, parent=g)
        dome(0.068, 0.03, LENS, (0, -0.31, -0.13), rot=(R(90), 0, 0), seg=24, rings=4, parent=g)
        tor(0.071, 0.009, WHITE, (0, -0.315, -0.13), rot=(R(90), 0, 0), mseg=28, nseg=6, parent=g)
        sph(0.017, WHITE, (-0.026, -0.338, -0.1), scale=(1, 0.45, 1), seg=10, rings=6, parent=g)
        sph(0.008, WHITE, (-0.006, -0.342, -0.092), scale=(1, 0.45, 1), seg=8, rings=5, parent=g)
        cyl_y(0.022, -0.27, -0.283, GRAPH, 0.072, -0.062, seg=12, bevel=0.003, parent=g)
        # cable loop out of the back
        tube([(0, 0.16, -0.16), (0, 0.2, -0.2), (0.0, 0.15, -0.25), (0, 0.09, -0.22)], 0.009, BLACK, seg=6, parent=g)
        with K.on("Led"):
            sph(0.018, ALARM_ON, tuple(led_local + Vector((0, -0.004, 0))), scale=(1, 0.7, 1), seg=12, rings=8,
                parent=g)


# ================================================================================================ 4. KitMonitorDesk

@kit("KitMonitorDesk")
def kit_monitor_desk():
    """Small security desk with a chunky beige CRT (Screen = the camera-feed quad), keyboard, mug, GÜVENLİK strip."""
    top = 0.74
    K.part("Screen", (0.0, -0.2135, 1.05))
    prism(rrect(0.95, 0.6, 0.05, 4), top - 0.04, top, OAK, bevel=0.012)
    for sy in (-1, 1):
        cyl(0.028, top - 0.04, TEAL, (-0.4, sy * 0.24, (top - 0.04) / 2), seg=14, r_top=0.022)
        cyl(0.034, 0.02, BRASS, (-0.4, sy * 0.24, 0.01), seg=14, bevel=0.005)
    box((0.62, 0.02, 0.3), TEAL, (-0.12, 0.25, 0.52), bevel=0.006)
    box((0.32, 0.54, 0.67), TEAL, (0.29, 0.0, 0.035 + 0.335), bevel=0.02)
    box((0.3, 0.5, 0.035), BLACK, (0.29, 0.0, 0.0175))
    for k, z in enumerate((0.16, 0.38, 0.58)):
        hh = 0.2 if k < 2 else 0.17
        box((0.28, 0.02, hh), CREAM, (0.29, -0.275, z), bevel=0.012)
        box((0.11, 0.025, 0.025), MUST, (0.29, -0.29, z + hh / 2 - 0.045), bevel=0.01)
    # CRT
    box((0.26, 0.24, 0.025), CRT, (0, 0.05, top + 0.0125), bevel=0.008)
    box((0.15, 0.12, 0.03), CRT, (0, 0.05, top + 0.035))
    zc = 1.015
    box((0.5, 0.15, 0.45), CRT, (0, -0.125, zc), bevel=0.045, seg=3)
    _frustum((0.44, 0.38), (0.28, 0.24), -0.06, 0.3, 0.0, zc - 0.02, CRT, bevel=0.03)
    for k in range(4):
        box((0.16, 0.01, 0.01), GRAPH, (0, 0.1 + k * 0.045, zc + 0.192 - k * 0.012))
    prism(rrect(0.40, 0.31, 0.035, 4, 0, 1.05), -0.198, -0.207, SCREEN_OFF, axis="Y", bevel=0.006)
    ring(rrect(0.445, 0.355, 0.05, 4, 0, 1.05), rrect(0.40, 0.31, 0.035, 4, 0, 1.05), -0.195, -0.222, CRT, bevel=0.006)
    box((0.25, 0.008, 0.04), MUST, (-0.05, -0.202, 0.845), bevel=0.003)
    for kx in (0.15, 0.195):
        cyl_y(0.017, -0.199, -0.216, GRAPH, kx, 0.845, seg=12, bevel=0.004)
    sph(0.009, "M_LEDGreen", (-0.205, -0.202, 0.845), seg=8, rings=6)
    note = box((0.075, 0.004, 0.075), "M_Sticky", (-0.19, -0.227, 1.185))
    note.rotation_euler = (0, R(8), 0)
    # keyboard (beige) with key rows
    kb = group((-0.06, -0.235, top), (0, 0, R(4)))
    box((0.42, 0.13, 0.024), CRT, (0, 0, 0.012), bevel=0.008, parent=kb)
    for r_ in range(4):
        box((0.36 - (0.06 if r_ == 3 else 0), 0.022, 0.012), CREAM if r_ % 2 else "M_RmKeys",
            (0, -0.04 + r_ * 0.027, 0.028), bevel=0.003, parent=kb)
    tube([(-0.0, 0.065, 0.012), (0.02, 0.12, 0.01), (0.05, 0.2, 0.02)], 0.005, GRAPH, seg=5, parent=kb)
    # mug
    mx, my = 0.36, -0.16
    lathe([(0, 0), (0.042, 0), (0.045, 0.006), (0.045, 0.095), (0.039, 0.095), (0.037, 0.01), (0, 0.01)], CHERRY,
          (mx, my, top), seg=18)
    h = tor(0.028, 0.008, CHERRY, (mx + 0.046, my, top + 0.05), rot=(R(90), 0, 0), arc=math.pi * 1.2, mseg=10, nseg=6)
    h.rotation_euler = (R(90), R(108), 0)
    cyl(0.038, 0.006, "M_Coffee", (mx, my, top + 0.08), seg=18)
    with K.on("Screen"):
        quad(0.36, 0.27, SCREEN_OFF, (0.0, -0.2135, 1.05))


def _frustum(front, back, y0, y1, x, zc, mat, bevel=0.0):
    bm = bmesh.new()
    (fw, fh), (bw, bh) = front, back
    v = [bm.verts.new(p) for p in ((x - fw / 2, y0, zc - fh / 2), (x + fw / 2, y0, zc - fh / 2), (x + fw / 2, y0, zc + fh / 2),
                                   (x - fw / 2, y0, zc + fh / 2), (x - bw / 2, y1, zc - bh / 2), (x + bw / 2, y1, zc - bh / 2),
                                   (x + bw / 2, y1, zc + bh / 2), (x - bw / 2, y1, zc + bh / 2))]
    for f in ((0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)):
        bm.faces.new([v[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = bk.mesh_obj("Frustum", bm, K.c, mat, K.root, smooth=True)
    if bevel:
        bevel_mod(o, bevel, 3, 20)
    return _reg(o)


# ================================================================================================ 5. KitBoard

@kit("KitBoard")
def kit_board():
    """Roster whiteboard 3.4 x 1.9 (bottom edge at 0.75): chunky mustard frame, teal Header band (top 0.34 m), white
    Surface below, marker tray with three fat markers and an eraser. Wall prop."""
    z0, z1 = 0.75, 2.65
    zc = (z0 + z1) / 2
    K.part("Surface", (0.0, -0.032, 1.51))
    K.part("Header", (0.0, -0.032, 2.38))
    box((3.3, 0.024, 1.8), CREAM, (0, -0.012, zc))  # backing 8 mm behind the quads (no z-fighting at range)
    ring(rrect(3.4, 1.9, 0.13, 5, 0, zc), rrect(3.2, 1.7, 0.035, 5, 0, zc), 0.0, -0.085, MUST, bevel=0.028, seg=3)
    box((3.2, 0.016, 0.04), MUST, (0, -0.036, 2.19), bevel=0.006)
    for sx in (-1, 1):
        for sz in (-1, 1):
            rivet(sx * 1.6, -0.085, zc + sz * 0.85, 0.022, 0.012, BRASS)
    # magnets
    for (mx, mz, mm) in ((-1.45, 2.06, CHERRY), (-1.32, 2.06, BLUE), (1.42, 2.05, GREEN), (1.42, 0.97, MUST)):
        cyl_y(0.032, -0.032, -0.058, mm, mx, mz, seg=16, bevel=0.008)
    # marker tray
    box((1.9, 0.15, 0.03), TEAL, (0, -0.15, 0.8), bevel=0.01)
    box((1.9, 0.025, 0.06), TEAL, (0, -0.215, 0.82), bevel=0.01)
    for sx in (-1, 1):
        box((0.025, 0.15, 0.06), TEAL, (sx * 0.9375, -0.15, 0.82), bevel=0.008)
    for i, (mm, mx) in enumerate(((RED, -0.62), (BLUE, -0.38), (GREEN, -0.14))):
        my, mz = -0.145, 0.815 + 0.026
        rot = R((-6, 4, -2)[i])
        cyl_x(0.026, mx - 0.075, mx + 0.065, WHITE, my, mz, seg=14, bevel=0.006)
        cyl_x(0.0275, mx + 0.065, mx + 0.115, mm, my, mz, seg=14, bevel=0.008)
        cyl_x(0.0275, mx - 0.085, mx - 0.07, mm, my, mz, seg=14, bevel=0.004)
        cyl_x(0.016, mx - 0.115, mx - 0.085, mm, my, mz, seg=10, r_top=0.006)
        box((0.06, 0.004, 0.024), mm, (mx - 0.01, my - 0.026, mz))
    box((0.17, 0.075, 0.025), GRAPH, (0.42, -0.15, 0.828), bevel=0.006)
    box((0.165, 0.07, 0.045), CHERRY, (0.42, -0.15, 0.862), bevel=0.016, seg=3)
    with K.on("Surface"):
        quad(3.2, 1.32, "M_RmWhiteboard", (0, -0.032, 1.51))
    with K.on("Header"):
        quad(3.2, 0.34, TEAL, (0, -0.032, 2.38))


# ================================================================================================ 6. KitHoop

@kit("KitHoop")
def kit_hoop():
    """Trash-bin basketball: blue office bin (dia 0.4 x 0.5) at the pivot, pole + mini backboard behind it (+Y),
    orange Rim (inner dia 0.32) right above the bin at 1.45 m, cartoony Net hanging from it."""
    RZ = 1.45
    K.part("Rim", (0, 0, RZ))
    K.part("Net", (0, 0, RZ))
    lathe([(0, 0), (0.17, 0), (0.178, 0.008), (0.2, 0.49), (0.2, 0.5), (0.188, 0.5), (0.168, 0.016), (0, 0.016)], BLUE,
          (0, 0, 0), seg=28)
    tor(0.195, 0.013, BLUE, (0, 0, 0.5), mseg=28, nseg=6)
    tor(0.181, 0.008, WHITE, (0, 0, 0.18), mseg=28, nseg=5)
    cyl(0.18, 0.01, PAPER, (0, 0, 0.33), seg=20)
    for i, (bx, by, bz, br) in enumerate(((-0.07, -0.05, 0.37, 0.06), (0.08, 0.03, 0.37, 0.058), (0.0, 0.09, 0.36, 0.055),
                                          (0.02, -0.07, 0.42, 0.055), (-0.06, 0.06, 0.43, 0.05), (0.1, -0.08, 0.36, 0.05))):
        paper_ball(br, (bx, by, bz), 300 + i)
    # pole + base behind the bin
    prism(rrect(0.34, 0.16, 0.05, 4, 0, 0.28), 0.0, 0.03, GRAPH, bevel=0.01)
    cyl(0.026, 1.6, GRAPH, (0, 0.28, 0.03 + 0.8), seg=14)
    box((0.08, 0.05, 0.12), GRAPH, (0, 0.26, 1.58), bevel=0.012)
    # backboard
    bz = 1.6
    prism(rrect(0.6, 0.42, 0.045, 4, 0, bz), 0.24, 0.215, WHITE, axis="Y", bevel=0.008)
    ring(rrect(0.6, 0.42, 0.045, 4, 0, bz), rrect(0.53, 0.35, 0.02, 4, 0, bz), 0.215, 0.207, CHERRY)
    ring(rrect(0.25, 0.17, 0.012, 2, 0, 1.53), rrect(0.2, 0.125, 0.006, 2, 0, 1.53), 0.215, 0.207, CHERRY)
    box((0.16, 0.012, 0.09), GRAPH, (0, 0.209, RZ - 0.005), bevel=0.004)
    with K.on("Rim"):
        tor(0.176, 0.016, ORANGE, (0, 0, RZ), mseg=32, nseg=8)
        box((0.1, 0.05, 0.022), ORANGE, (0, 0.2, RZ), bevel=0.006)
        for k in range(12):
            a = 2 * math.pi * (k + 0.5) / 12
            if abs(math.sin(a) - 1) < 0.05:
                continue
            box((0.012, 0.012, 0.018), ORANGE, (0.176 * math.cos(a), 0.176 * math.sin(a), RZ - 0.02))
    with K.on("Net"):
        n = 12
        for k in range(n):
            for sgn in (1, -1):
                pts = []
                for j in range(5):
                    t = j / 4
                    a = 2 * math.pi * (k + 0.5) / n + sgn * t * (2 * math.pi / n) * 1.5
                    rad = 0.172 - 0.06 * t
                    pts.append((rad * math.cos(a), rad * math.sin(a), RZ - 0.018 - 0.26 * t + 0.02 * math.sin(math.pi * t)))
                tube(pts, 0.0045, WHITE, seg=4, caps=False)
        tor(0.113, 0.006, WHITE, (0, 0, RZ - 0.278), mseg=20, nseg=4)
        tor(0.145, 0.005, WHITE, (0, 0, RZ - 0.14), mseg=20, nseg=4)


# ================================================================================================ 7-9. small items

@kit("KitPaperBall")
def kit_paper_ball():
    """Crumpled paper ball, dia 0.13, pivot at its centre."""
    paper_ball(0.065, (0, 0, 0), 7, subdiv=3)


@kit("KitBell")
def kit_bell():
    """Service desk bell (dia 0.12): black base, brass dome, Plunger on top (pivot at its base)."""
    K.part("Plunger", (0, 0, 0.0715))
    lathe([(0, 0), (0.057, 0), (0.0598, 0.003), (0.0605, 0.011), (0.0585, 0.018), (0.054, 0.0225), (0, 0.0225)], BLACK,
          (0, 0, 0), seg=20)
    lathe([(0, 0.021), (0.05, 0.021), (0.0505, 0.025), (0.049, 0.035), (0.045, 0.046), (0.038, 0.056), (0.027, 0.064),
           (0.013, 0.069), (0, 0.0705)], BRASS, (0, 0, 0), seg=20)
    with K.on("Plunger"):
        cyl(0.0045, 0.016, CHROME, (0, 0, 0.0715 + 0.008), seg=8)
        sph(0.011, BLACK, (0, 0, 0.0715 + 0.019), scale=(1, 1, 0.75), seg=8, rings=5)


@kit("KitBundle")
def kit_bundle():
    """Chunky banknote bundle 0.24 x 0.11 x 0.08: green sheets with cream paper edges, bill art (M_RmBill, own UVs)
    on top and bottom, mustard band. Pivot at the bottom centre."""
    L, Wd = 0.2376, 0.104  # + up to 1.2 mm layer jiggle per side = 0.24
    mats = [BILL, BILLG, BILLP, BAND]
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    rnd = random.Random(5)
    layers = []
    z = 0.003
    for k in range(9):
        th = 0.012 if k % 2 == 0 else 0.0035
        layers.append((z, z + th, 1 if k % 2 == 0 else 2))
        z += th
    top_z = z
    for k, (za, zb, mi) in enumerate(layers):
        jx, jy = rnd.uniform(-0.0012, 0.0012), rnd.uniform(-0.001, 0.001)
        ext = 0.0 if mi == 1 else -0.0008
        faces = map_kit.add_box_to_bm(bm, (jx, jy, (za + zb) / 2), (L + ext * 2, Wd + ext * 2, zb - za), mi)
        for f in faces:
            f.normal_update()
            if (k == len(layers) - 1 and f.normal.z > 0.5) or (k == 0 and f.normal.z < -0.5):
                f.material_index = 0
                for lp in f.loops:
                    u = (lp.vert.co.x + L / 2) / L
                    v = (lp.vert.co.y + Wd / 2) / Wd
                    if f.normal.z < 0:
                        u = 1 - u
                    lp[uv].uv = (min(max(u, 0), 1), min(max(v, 0), 1))
    map_kit.add_box_to_bm(bm, (-0.008, 0, 0.04), (0.046, 0.11, 0.08), 3)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    _reg(bk.mesh_obj("BundleMesh", bm, K.c, mats, K.root))


# ================================================================================================ 10-12. architecture-ish

@kit("KitColumn")
def kit_column():
    """Square office column 0.6 x 0.6 x 3.0: teal plinth + cream base moulding, cream shaft with a teal band at
    wainscot height, stepped cream crown with a teal band."""
    box((0.72, 0.72, 0.16), WAINSCOT, (0, 0, 0.08), bevel=0.025, seg=3)
    box((0.67, 0.67, 0.07), CREAM, (0, 0, 0.195), bevel=0.03, seg=3)
    box((0.6, 0.6, 2.56), WALL_CREAM, (0, 0, 0.2 + 1.28), bevel=0.035, seg=3)
    box((0.625, 0.625, 0.1), WAINSCOT, (0, 0, 1.0), bevel=0.02, seg=2)
    box((0.66, 0.66, 0.07), CREAM, (0, 0, 2.765), bevel=0.028, seg=3)
    box((0.685, 0.685, 0.1), WAINSCOT, (0, 0, 2.85), bevel=0.02, seg=2)
    box((0.74, 0.74, 0.1), CREAM, (0, 0, 2.95), bevel=0.035, seg=3)


@kit("KitPartition")
def kit_partition():
    """Office partition 2.0 w x 2.05 h x 0.1 d: rounded aluminium frame, teal fabric, two sled feet (tiles side by
    side: the frame spans exactly x = -1.0 .. 1.0)."""
    zc, hh = 1.075, 1.95
    ring(rrect(2.0, hh, 0.07, 5, 0, zc), rrect(1.88, hh - 0.12, 0.02, 5, 0, zc), -0.05, 0.05, FRAME_AL, bevel=0.018)
    box((1.89, 0.07, hh - 0.11), FABRIC, (0, 0, zc), bevel=0.01)
    for sx in (-1, 1):
        box((0.07, 0.42, 0.05), GRAPH, (sx * 0.7, 0, 0.025), bevel=0.018, seg=3)
        box((0.045, 0.045, 0.08), FRAME_AL, (sx * 0.7, 0, 0.08))
    # a pinned memo and a sticky note on the front
    m = box((0.21, 0.004, 0.28), PAPER, (0.45, -0.037, 1.35))
    m.rotation_euler = (0, R(-4), 0)
    for k in range(4):
        box((0.15, 0.002, 0.012), GRAPH, (0.45 + 0.004 * k, -0.04, 1.42 - k * 0.04)).rotation_euler = (0, R(-4), 0)
    sph(0.013, CHERRY, (0.44, -0.042, 1.47), seg=8, rings=6)
    s = box((0.1, 0.004, 0.1), "M_Sticky", (-0.5, 0.037, 1.12))
    s.rotation_euler = (0, R(7), 0)
    s2 = box((0.1, 0.004, 0.1), "M_StickyPink", (-0.38, 0.037, 1.2))
    s2.rotation_euler = (0, R(-5), 0)


@kit("KitPaperBasket")
def kit_paper_basket():
    """Wire paper basket (dia 0.38, 0.36 h) brimming with crumpled paper balls. Pivot at the bottom centre."""
    h = 0.36
    cyl(0.165, 0.012, GRAPH, (0, 0, 0.006), seg=24)
    for z, r in ((0.012, 0.166), (0.13, 0.172), (0.25, 0.181)):
        tor(r, 0.006, GRAPH, (0, 0, z), mseg=28, nseg=5)
    tor(0.188, 0.011, GRAPH, (0, 0, h), mseg=32, nseg=6)
    n = 26
    for k in range(n):
        a = 2 * math.pi * k / n
        tube([(0.166 * math.cos(a), 0.166 * math.sin(a), 0.008), (0.188 * math.cos(a), 0.188 * math.sin(a), h)], 0.0045,
             GRAPH, seg=4, caps=False)
    # dark core (reads as shadow between the balls), crumpled balls packed against the wire, a heap on top
    lathe([(0, 0.012), (0.1, 0.012), (0.1, 0.33), (0, 0.34)], GRAPH, (0, 0, 0), seg=10)
    rnd = random.Random(12)
    balls = []
    for ri, (z, n) in enumerate(((0.085, 8), (0.18, 8), (0.27, 9))):
        wall = 0.166 + 0.022 * z / h
        for k in range(n):
            a = 2 * math.pi * (k + 0.5 * ri) / n + rnd.uniform(-0.12, 0.12)
            br = rnd.uniform(0.053, 0.062)
            rr = wall - br - 0.004
            balls.append((rr * math.cos(a), rr * math.sin(a), z + rnd.uniform(-0.008, 0.008), br))
    balls.append((0, 0, 0.385, 0.066))
    for k in range(7):
        a = 2 * math.pi * k / 7 + 0.3
        balls.append((0.118 * math.cos(a), 0.118 * math.sin(a), 0.35 + rnd.uniform(-0.01, 0.015), rnd.uniform(0.052, 0.062)))
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.9
        balls.append((0.055 * math.cos(a), 0.055 * math.sin(a), 0.425 + rnd.uniform(-0.01, 0.01), rnd.uniform(0.05, 0.056)))
    for i, (bx, by, bz, br) in enumerate(balls):
        paper_ball(br, (bx, by, bz), 100 + i, mat=PAPER if i % 4 else "M_RmLabel")


# ================================================================================================ 13. KitChair

@kit("KitChair")
def kit_chair():
    """Cartoony swivel chair (house chair convention: backrest toward -Y, the sitter faces +Y). Seat = cushion +
    back + armrests, spins about the gas-lift top (pivot). Body = five-star base, fat casters, gas lift."""
    PZ = 0.37
    K.part("Seat", (0, 0, PZ))
    cyl(0.06, 0.06, GRAPH, (0, 0, 0.12), seg=18, bevel=0.012)
    for i in range(5):
        a = 2 * math.pi * i / 5 + R(90)
        ca, sa = math.cos(a), math.sin(a)
        leg = box((0.27, 0.06, 0.045), GRAPH, (ca * 0.165, sa * 0.165, 0.1), bevel=0.018, seg=3)
        leg.rotation_euler = (0, R(6), a)
        cx, cy = ca * 0.3, sa * 0.3
        box((0.04, 0.05, 0.05), BLACK, (cx, cy, 0.085), bevel=0.012).rotation_euler = (0, 0, a)
        w = cyl(0.042, 0.042, BLACK, (cx, cy, 0.042), seg=16, bevel=0.012)
        w.rotation_euler = (R(90), 0, a)
        cyl(0.02, 0.045, CHROME, (cx, cy, 0.042), seg=10).rotation_euler = (R(90), 0, a)
    cyl(0.04, 0.13, GRAPH, (0, 0, 0.21), seg=16, bevel=0.008)
    cyl(0.026, 0.1, CHROME, (0, 0, 0.32), seg=14)
    with K.on("Seat"):
        box((0.22, 0.24, 0.04), GRAPH, (0, 0, PZ + 0.02), bevel=0.012)
        prism(rrect(0.54, 0.5, 0.16, 5), PZ + 0.03, 0.49, ORANGE, bevel=0.035, seg=3)
        box((0.1, 0.03, 0.012), GRAPH, (0.2, 0.13, PZ + 0.02)).rotation_euler = (0, 0, R(30))
        # back: spine + cushion (tilted back 10 degrees)
        box((0.07, 0.05, 0.26), GRAPH, (0, -0.25, 0.52), bevel=0.018).rotation_euler = (R(-6), 0, 0)
        g = group((0, -0.27, 0.6), (R(-10), 0, 0))
        prism(rrect(0.48, 0.5, 0.16, 5), -0.02, -0.11, ORANGE, axis="Y", bevel=0.035, seg=3, parent=g, loc=(0, 0, 0.26))
        box((0.1, 0.015, 0.04), CREAM, (0, -0.012, 0.33), bevel=0.006, parent=g)
        for sx in (-1, 1):
            box((0.04, 0.04, 0.17), GRAPH, (sx * 0.29, -0.06, 0.55), bevel=0.012)
            box((0.07, 0.28, 0.045), BLACK, (sx * 0.29, 0.0, 0.645), bevel=0.02, seg=3)
            box((0.03, 0.3, 0.03), GRAPH, (sx * 0.25, -0.08, PZ + 0.06), bevel=0.01)


# ================================================================================================ 14. KitSign

@kit("KitSign")
def kit_sign():
    """Door-top sign plate 1.6 x 0.35: dark border, mustard face; Face = text quad. Pivot on the wall plane at the
    plate's bottom centre (not the floor)."""
    zc = 0.175
    K.part("Face", (0.0, -0.057, zc))
    prism(rrect(1.6, 0.35, 0.07, 4, 0, zc), 0.0, -0.04, BLACK, axis="Y", bevel=0.012, seg=3)
    prism(rrect(1.5, 0.27, 0.045, 4, 0, zc), -0.04, -0.051, MUST, axis="Y", bevel=0.006)
    for sx in (-1, 1):
        rivet(sx * 0.775, -0.04, zc, 0.014, 0.009, BRASS)
    with K.on("Face"):
        quad(1.42, 0.21, MUST, (0, -0.057, zc))


# ================================================================================================ 15. KitShelfUnit

@kit("KitShelfUnit")
def kit_shelf_unit():
    """Tall bright open shelf unit 1.4 x 0.45 x 2.0 with a back panel, packed with binders and boxes (blocks sight)."""
    W, D, H = 1.4, 0.45, 2.0
    for sx in (-1, 1):
        box((0.05, D, H), TEAL, (sx * (W / 2 - 0.025), 0, H / 2), bevel=0.016, seg=3)
    box((W, D, 0.05), TEAL, (0, 0, H - 0.025), bevel=0.016, seg=3)
    box((W - 0.1, D - 0.06, 0.06), BLACK, (0, 0.0, 0.03))
    box((W - 0.1, 0.02, H - 0.1), CREAM, (0, D / 2 - 0.025, H / 2))
    boards = (0.06, 0.52, 0.98, 1.44)
    for zb in boards:
        box((W - 0.1, D - 0.04, 0.04), CREAM, (0, -0.01, zb + 0.02), bevel=0.006)
        box((W - 0.1, 0.012, 0.03), MUST, (0, -D / 2 + 0.006, zb + 0.02))
    rnd = random.Random(21)
    colors = ["M_RmBinderRed", "M_RmBinderBlue", "M_RmBinderGreen", "M_RmBinderMustard", TEAL, CHERRY]
    for ci, zb in enumerate(boards):
        z = zb + 0.04
        top = (boards[ci + 1] if ci + 1 < len(boards) else H - 0.05) - 0.03
        x = -W / 2 + 0.06
        xe = W / 2 - 0.06
        while x < xe - 0.05:
            kind = rnd.random()
            if kind < 0.62:
                n = rnd.randint(3, 7)
                col = rnd.choice(colors)
                for k in range(n):
                    bw = rnd.uniform(0.055, 0.075)
                    if x + bw > xe:
                        break
                    bh = min(rnd.uniform(0.3, 0.34), top - z)
                    m = col if rnd.random() < 0.7 else rnd.choice(colors)
                    box((bw - 0.004, 0.3, bh), m, (x + bw / 2, -0.04, z + bh / 2))
                    box((bw * 0.62, 0.004, 0.075), "M_RmLabel", (x + bw / 2, -0.192, z + bh * 0.72))
                    cyl_y(bw * 0.18, -0.19, -0.194, BLACK, x + bw / 2, z + bh * 0.32, seg=8)
                    x += bw
                if rnd.random() < 0.4 and x < xe - 0.12:
                    bw, bh = 0.065, min(0.32, top - z)
                    lean = R(rnd.choice((-1, 1)) * 14)
                    b = box((bw - 0.004, 0.3, bh), rnd.choice(colors), (x + 0.07, -0.04, z + bh / 2 * math.cos(lean) + 0.012))
                    b.rotation_euler = (0, lean, 0)
                    x += 0.11
            elif kind < 0.85 and x < xe - 0.3:
                bw = rnd.uniform(0.26, 0.3)
                bh = min(rnd.uniform(0.2, 0.25), top - z)
                box((bw, 0.32, bh), CARD, (x + bw / 2, -0.03, z + bh / 2), bevel=0.006)
                box((bw + 0.008, 0.33, 0.035), CARD, (x + bw / 2, -0.03, z + bh - 0.0175), bevel=0.006)
                box((0.07, 0.004, 0.025), BLACK, (x + bw / 2, -0.192, z + bh * 0.55))
                box((0.1, 0.003, 0.06), "M_RmLabel", (x + bw / 2, -0.191, z + bh * 0.3))
                x += bw + 0.015
            elif x < xe - 0.32:
                for k in range(rnd.randint(2, 4)):
                    th = 0.06
                    box((0.3, 0.3, th - 0.004), rnd.choice(colors), (x + 0.16, -0.04, z + th / 2 + k * th),
                        rot=(0, 0, R(rnd.uniform(-4, 4))))
                x += 0.34
            else:
                x += 0.05
    # a few things on top
    box((0.32, 0.3, 0.2), CARD, (-0.35, 0.0, H + 0.1), bevel=0.006)
    box((0.33, 0.31, 0.03), CARD, (-0.35, 0.0, H + 0.185), bevel=0.006)
    lathe([(0, 0), (0.07, 0), (0.085, 0.12), (0, 0.12)], TERRA, (0.35, 0.0, H), seg=14)
    for k in range(6):
        a = 2 * math.pi * k / 6
        chunky_leaf(0.16, 0.08, 0.02, 0.2, 0.3, LEAF_B, (0.35, 0.0, H + 0.11), R(35), a, seg=8, rings=5)


# ================================================================================================ 16. KitPlantBig

@kit("KitPlantBig")
def kit_plant_big():
    """Big cartoony potted plant (~1.8 m): terracotta pot with a cream band, chunky glossy leaves on three stems."""
    lathe([(0, 0), (0.2, 0), (0.215, 0.02), (0.265, 0.43), (0.29, 0.44), (0.295, 0.52), (0.28, 0.53), (0.255, 0.53),
           (0.25, 0.47), (0, 0.47)], TERRA, (0, 0, 0), seg=28)
    # painted bands: thin collars proud of the conical wall, ends tucked into it
    def pot_r(z):
        return 0.215 + 0.05 * (z - 0.02) / 0.41
    for z0, z1 in ((0.13, 0.155), (0.2, 0.3)):
        lathe([(pot_r(z0) - 0.002, z0), (pot_r(z0) + 0.007, z0 + 0.005), (pot_r(z1) + 0.007, z1 - 0.005),
               (pot_r(z1) - 0.002, z1)], POT_CREAM, (0, 0, 0), seg=28)
    cyl(0.256, 0.02, SOIL, (0, 0, 0.48), seg=24)
    rnd = random.Random(5)
    stems = [
        [(0, 0, 0.47), (0.02, 0.01, 0.8), (0.0, 0.03, 1.15), (0.03, 0.0, 1.42)],
        [(0.03, 0.02, 0.47), (0.12, 0.08, 0.75), (0.2, 0.12, 1.0), (0.22, 0.16, 1.18)],
        [(-0.03, -0.02, 0.47), (-0.12, -0.06, 0.7), (-0.2, -0.1, 0.92), (-0.24, -0.14, 1.06)],
        [(0.0, -0.03, 0.47), (0.05, -0.12, 0.68), (0.1, -0.2, 0.86)],
        [(-0.02, 0.03, 0.47), (-0.1, 0.1, 0.78), (-0.14, 0.16, 1.05), (-0.13, 0.2, 1.26)],
    ]
    for s in stems:
        tube(s, 0.022, LEAF_D, seg=7)
    leaves = []
    for si, s in enumerate(stems):
        top = Vector(s[-1])
        nl = (7, 5, 5, 4, 5)[si]
        for k in range(nl):
            yaw = rnd.uniform(0, 2 * math.pi) if k else math.atan2(top.x, -top.y)
            if si == 0 and k < 3:
                tilt = R(rnd.uniform(8, 25))
            else:
                tilt = R(rnd.uniform(35, 70))
            ln = rnd.uniform(0.42, 0.58) * (1.08 if si == 0 else 1.0)
            leaves.append((top + Vector((rnd.uniform(-0.03, 0.03), rnd.uniform(-0.03, 0.03), rnd.uniform(-0.05, 0.0))),
                           tilt, yaw, ln))
    # extra low leaves around the pot rim so the silhouette is full
    for k in range(7):
        a = 2 * math.pi * k / 7 + 0.4
        leaves.append((Vector((0.08 * math.cos(a), 0.08 * math.sin(a), 0.5)), R(rnd.uniform(55, 72)),
                       a + math.pi / 2, rnd.uniform(0.4, 0.5)))
    for i, (p, tilt, yaw, ln) in enumerate(leaves):
        chunky_leaf(ln, ln * 0.52, 0.045, 0.32, 0.5, (LEAF_B, "M_LeafLight", LEAF_D)[i % 3], tuple(p), tilt, yaw)


# ================================================================================================ pipeline

def load_palettes():
    pal = bk.palette()["materials"]
    for f in ("palette_rooms.json",):
        with open(os.path.join(bk.ROOT, "Art", f), encoding="utf-8") as fh:
            pal.update(json.load(fh)["materials"])


def hierarchy(root):
    out, stack = [], [root]
    while stack:
        o = stack.pop()
        out.append(o)
        stack.extend(o.children)
    return out


def _override(objs, active):
    return bpy.context.temp_override(active_object=active, object=active, selected_objects=objs,
                                     selected_editable_objects=objs)


def merge_kit(kt):
    """Collapse the model to root > Body + parts: bake modifiers, bake every transform into the mesh (rotation 0,
    scale 1), join per part, put each part's origin on its pivot."""
    bpy.context.view_layer.update()
    root = kt.root
    meshes = [o for o in hierarchy(root) if o.type == "MESH"]
    helpers = [o for o in hierarchy(root) if o.type != "MESH" and o is not root]
    dg = bpy.context.evaluated_depsgraph_get()
    for o in meshes:
        if not o.modifiers and not o.get("kit_soft") and any(p.use_smooth for p in o.data.polygons):
            o.data.set_sharp_from_angle(angle=R(61))
    dg = bpy.context.evaluated_depsgraph_get()
    for o in meshes:
        if o.modifiers:
            me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
            o.modifiers.clear()
            old = o.data
            o.data = me
            if old.users == 0:
                bpy.data.meshes.remove(old)
    for o in meshes:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_parent_inverse = Matrix.Identity(4)
        o.matrix_world = mw
    for h in helpers:
        bpy.data.objects.remove(h)
    bpy.context.view_layer.update()
    with _override(meshes, meshes[0]):
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True, properties=False)
    groups = {}
    for o in meshes:
        groups.setdefault(o.get("kit_part", "Body"), []).append(o)
    unknown = set(groups) - set(kt.parts) - {"Body"}
    if unknown:
        raise RuntimeError(kt.name + ": geometry tagged with unregistered parts " + str(unknown))
    made = {}
    for pname in ["Body"] + kt.order:
        objs = groups.get(pname)
        if not objs:
            raise RuntimeError(kt.name + ": part without geometry: " + pname)
        target = objs[0]
        if len(objs) > 1:
            with _override(objs, target):
                bpy.ops.object.join()
        pivot, parent = (Vector((0, 0, 0)), None) if pname == "Body" else kt.parts[pname]
        target.data.transform(Matrix.Translation(-pivot))
        ppiv = Vector((0, 0, 0)) if parent is None else kt.parts[parent][0]
        target.parent = root if parent is None else made[parent]
        target.matrix_parent_inverse = Matrix.Identity(4)
        target.location = pivot - ppiv
        target.rotation_euler = (0, 0, 0)
        target.scale = (1, 1, 1)
        target.name = pname
        target.data.name = kt.name + "_" + pname
        target["kit_name"] = pname
        target["kit_part"] = pname
        made[pname] = target
    bpy.context.view_layer.update()
    return made


def box_uv(obj, skip_mat=None):
    """Box-projected UVs in metres from model space (roots sit at the origin while building)."""
    me = obj.data
    mw = obj.matrix_world
    rot = mw.to_3x3()
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.verify()
    skip = None
    if skip_mat is not None:
        names = [m.name if m else "" for m in me.materials]
        skip = names.index(skip_mat) if skip_mat in names else None
    for f in bm.faces:
        if skip is not None and f.material_index == skip:
            continue
        n = rot @ f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for lp in f.loops:
            co = mw @ lp.vert.co
            lp[uv].uv = (co.x, co.y) if ax == 2 else (co.y, co.z) if ax == 0 else (co.x, co.z)
    bm.to_mesh(me)
    bm.free()


def uv_kit(kt):
    for o in hierarchy(kt.root):
        if o.type != "MESH" or o.get("kit_name") in OWN_UV:
            continue
        box_uv(o, skip_mat=BILL)


def export_kit(kt, path):
    """FBX export with exact node names (Blender suffixes the other models' 'Body' objects; swap temporarily)."""
    swaps = []
    for o in hierarchy(kt.root):
        want = o.get("kit_name")
        if want and o.name != want:
            holder = bpy.data.objects.get(want)
            if holder is not None:
                holder.name = want + "__swap"
                swaps.append((holder, want))
            old = o.name
            o.name = want
            swaps.append((o, old))
    try:
        os.makedirs(os.path.dirname(path), exist_ok=True)
        bk.select_hierarchy(kt.root)
        bpy.ops.export_scene.fbx(
            filepath=path, use_selection=True, object_types={"EMPTY", "MESH"}, use_mesh_modifiers=True,
            mesh_smooth_type="FACE", use_tspace=False, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
            axis_forward="-Z", axis_up="Y", add_leaf_bones=False, bake_space_transform=False, bake_anim=False,
            use_custom_props=False, path_mode="STRIP")
    finally:
        for obj, name in reversed(swaps):
            obj.name = name


def report(kt):
    bpy.context.view_layer.update()
    pts = []
    for o in hierarchy(kt.root):
        if o.type == "MESH":
            pts.extend(o.matrix_world @ v.co for v in o.data.vertices)
    lo = Vector([min(p[i] for p in pts) for i in range(3)])
    hi = Vector([max(p[i] for p in pts) for i in range(3)])
    tris = map_kit.tri_count(kt.root)
    lim = TRI_LIMIT.get(kt.name, 6000)
    print("KIT %-15s tris %5d%s  size(x,y,z) %.3f x %.3f x %.3f  min %s max %s" % (
        kt.name, tris, " OVER " + str(lim) if tris > lim else "", hi.x - lo.x, hi.y - lo.y, hi.z - lo.z,
        tuple(round(c, 3) for c in lo), tuple(round(c, 3) for c in hi)))
    for o in hierarchy(kt.root):
        if o is kt.root:
            continue
        p = o.parent.get("kit_name", o.parent.name)
        l = o.location
        w = o.matrix_world.to_translation()
        mats = [m.name for m in o.data.materials] if o.type == "MESH" else []
        print("   %-8s parent %-8s local(B) (%.3f, %.3f, %.3f) world(B) (%.3f, %.3f, %.3f) tris %d mats %s" % (
            o.get("kit_name", o.name), p, l.x, l.y, l.z, w.x, w.y, w.z,
            sum(len(pp.vertices) - 2 for pp in o.data.polygons) if o.type == "MESH" else 0, mats))
    return tris, lo, hi


def build(only=None):
    global K
    bk.reset_scene()
    bpy.context.preferences.filepaths.save_version = 0
    load_palettes()
    kits = []
    for name, fn in KITS:
        if only and name not in only:
            continue
        K = Kit(name)
        fn()
        if K.root.name != name:
            raise RuntimeError("root name taken: " + K.root.name)
        kits.append(K)
    K = None
    for kt in kits:
        merge_kit(kt)
        uv_kit(kt)
    return kits


def _arg_set(flag):
    return set(ARGS[ARGS.index(flag) + 1].split(",")) if flag in ARGS else None


def main():
    only = _arg_set("--only")            # build only these models (no blend save, no overview)
    exp_only = _arg_set("--export")      # export only these FBX files (default: every built model)
    pv_only = _arg_set("--preview")      # render only these per-model previews (the overview still renders)
    kits = build(only)
    for kt in kits:
        report(kt)
    if "--no-export" not in ARGS:
        for kt in kits:
            if exp_only is None or kt.name in exp_only:
                export_kit(kt, os.path.join(OUT_DIR, kt.name + ".fbx"))
        if not only:
            bk.save_blend(BLEND_NAME)
    if "--no-previews" not in ARGS:
        render_previews(kits, pv_only)
    print("KIT_DONE", len(kits))


# ================================================================================================ previews

def _pv_mat(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = (rgb[0], rgb[1], rgb[2], 1.0)
    return m


def _pv_box(name, size, loc, mat, coll):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0] + loc[0], v.co.y * size[1] + loc[1], v.co.z * size[2] + loc[2]))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    o = bpy.data.objects.new(name, me)
    coll.objects.link(o)
    return o


def _pv_wall(coll, x0, x1, holes=(), name="PvWall", h=3.2, t=0.2, y0=0.0):
    """Wall slab behind y = y0 (y0..y0 + t) with rectangular holes (x0, x1, z0, z1)."""
    mat = _pv_mat("PV_Wall", (0.86, 0.8, 0.7))
    objs = []
    xs = sorted({x0, x1} | {hx for hh in holes for hx in (hh[0], hh[1])})
    for i in range(len(xs) - 1):
        a, b = xs[i], xs[i + 1]
        zs = [(0.0, h)]
        for (hx0, hx1, hz0, hz1) in holes:
            if hx0 <= a and b <= hx1:
                zs = [(0.0, hz0), (hz1, h)]
        for z0, z1 in zs:
            if z1 - z0 > 1e-4:
                objs.append(_pv_box(name, (b - a, t, z1 - z0), ((a + b) / 2, y0 + t / 2, (z0 + z1) / 2), mat, coll))
    return objs


def _pv_bean(coll, loc):
    skin = _pv_mat("PV_Bean", (0.29, 0.56, 0.89))
    eye = _pv_mat("PV_Eye", (1, 1, 1))
    pup = _pv_mat("PV_Pupil", (0.05, 0.05, 0.06))
    out = []
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=16, radius=0.34)
    for v in bm.verts:
        v.co.z = v.co.z * 1.0 + (0.51 if v.co.z > 0 else -0.51) * 1.0
        v.co.z += 0.85
    me = bpy.data.meshes.new("PvBean")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(skin)
    for p in me.polygons:
        p.use_smooth = True
    o = bpy.data.objects.new("PvBean", me)
    o.location = loc
    coll.objects.link(o)
    out.append(o)
    for sx in (-1, 1):
        for r, m, dy in ((0.07, eye, -0.3), (0.035, pup, -0.355)):
            bm = bmesh.new()
            bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=r)
            me = bpy.data.meshes.new("PvEye")
            bm.to_mesh(me)
            bm.free()
            me.materials.append(m)
            e = bpy.data.objects.new("PvEye", me)
            e.location = (loc[0] + sx * 0.11, loc[1] + dy, loc[2] + 1.36)
            coll.objects.link(e)
            out.append(e)
    return out


def _pv_instance(kt, coll, loc, rot_z=0.0, scale=1.0):
    """Preview copy of a model (shares mesh data)."""
    out = []
    M = Matrix.Translation(Vector(loc)) @ Matrix.Rotation(rot_z, 4, "Z") @ Matrix.Scale(scale, 4)
    for o in hierarchy(kt.root):
        if o.type != "MESH":
            continue
        c = bpy.data.objects.new("Pv_" + o.name, o.data)
        c.matrix_world = M @ o.matrix_world
        coll.objects.link(c)
        out.append(c)
    return out


def _pv_setup(res):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    sh = scene.display.shading
    sh.light = "STUDIO"
    sh.studio_light = "outdoor.sl"
    sh.color_type = "TEXTURE"
    sh.show_shadows = False  # Workbench stencil shadows streak on open (non-manifold) meshes
    sh.shadow_intensity = 0.4
    sh.show_cavity = True
    sh.cavity_type = "BOTH"
    sh.cavity_ridge_factor = 0.6
    sh.cavity_valley_factor = 0.8
    sh.show_object_outline = True
    sh.object_outline_color = (0.08, 0.08, 0.1)
    sh.show_specular_highlight = True
    sh.show_backface_culling = True
    scene.display.light_direction = (0.35, -0.45, 0.82)
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = False
    scene.render.image_settings.file_format = "PNG"
    w = bpy.data.worlds.get("PvWorld") or bpy.data.worlds.new("PvWorld")
    w.color = (0.74, 0.79, 0.84)
    scene.world = w
    sh.background_type = "WORLD"


_CAM = {}


def _pv_render(path, target, dist, az, el, lens=50):
    scene = bpy.context.scene
    cam = _CAM.get("c")
    if cam is None:
        cd = bpy.data.cameras.new("PvCam")
        cam = bpy.data.objects.new("PvCam", cd)
        scene.collection.objects.link(cam)
        _CAM["c"] = cam
    cam.data.lens = lens
    cam.data.clip_start = 0.05
    cam.data.clip_end = 300
    a, e = R(az), R(el)
    t = Vector(target)
    cam.location = t + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist
    cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def _compose(paths, out):
    import numpy as np
    arrs = []
    for p in paths:
        im = bpy.data.images.load(p)
        w, h = im.size
        a = np.empty(w * h * 4, dtype=np.float32)
        im.pixels.foreach_get(a)
        arrs.append(a.reshape(h, w, 4))
        bpy.data.images.remove(im)
    sep = np.ones((arrs[0].shape[0], 6, 4), dtype=np.float32)
    sep[:, :, :3] = 0.25
    parts = []
    for i, a in enumerate(arrs):
        if i:
            parts.append(sep)
        parts.append(a)
    img = np.concatenate(parts, axis=1)
    hh, ww = img.shape[0], img.shape[1]
    o = bpy.data.images.new("Compose", ww, hh, alpha=False)
    o.pixels.foreach_set(img.ravel())
    o.filepath_raw = out
    o.file_format = "PNG"
    o.save()
    bpy.data.images.remove(o)


def _bounds(objs):
    bpy.context.view_layer.update()
    pts = []
    for o in objs:
        if o.type == "MESH":
            pts.extend(o.matrix_world @ Vector(c) for c in o.bound_box)
    lo = Vector([min(p[i] for p in pts) for i in range(3)])
    hi = Vector([max(p[i] for p in pts) for i in range(3)])
    return lo, hi


def _show(visible):
    vis = set(o.name for o in visible)
    for o in bpy.data.objects:
        if o.type in ("MESH", "EMPTY"):
            o.hide_render = o.name not in vis


# per-model preview views: (azimuth, elevation, zoom, pose); zoom < 1 = closer
VIEWS = {
    "KitVault": [(-28, 12, 1.0, "closed"), (32, 8, 0.95, "open")],
    "KitCounter": [(-30, 22, 1.0, "bundles"), (38, 26, 0.85, "bundles")],
    "KitCamera": [(-35, -18, 1.0, None), (55, -8, 1.0, "turn")],
    "KitMonitorDesk": [(-30, 20, 1.0, None), (-8, 8, 0.6, "screen")],
    "KitBoard": [(-25, 8, 1.0, None), (-30, 18, 0.45, "tray")],
    "KitHoop": [(-30, 12, 1.0, None), (-80, 8, 1.0, None)],
    "KitPaperBall": [(-30, 25, 1.0, None), (120, 50, 1.0, None)],
    "KitBell": [(-30, 25, 1.0, None), (40, 8, 1.0, None)],
    "KitBundle": [(-30, 35, 1.0, None), (20, 12, 1.0, None)],
    "KitColumn": [(-30, 12, 1.0, None), (-30, 20, 0.45, "base")],
    "KitPartition": [(-30, 15, 1.0, "tiled"), (35, 12, 1.0, None)],
    "KitPaperBasket": [(-30, 25, 1.0, None), (40, 45, 1.0, None)],
    "KitChair": [(150, 15, 1.0, None), (-35, 18, 1.0, "spin")],
    "KitSign": [(-25, -8, 1.0, None), (-55, -4, 0.8, None)],
    "KitShelfUnit": [(-30, 12, 1.0, None), (150, 12, 1.0, None)],
    "KitPlantBig": [(-30, 12, 1.0, None), (60, 30, 1.0, None)],
}
WALL_PROPS = {"KitVault", "KitBoard", "KitCamera", "KitSign", "KitHoop"}
VAULT_CUT = (-0.8, 0.8, 0.44, 2.06)  # wall hole behind the vault = chamber cross-section (the frame covers it)


def _pv_textures():
    """Preview only (after export / save): show the banknote texture on M_RmBill in Workbench TEXTURE mode."""
    m = bpy.data.materials.get(BILL)
    path = os.path.join(bk.ROOT, "Game", "Assets", "Game", "Art", "Textures", "Rooms", "Bill.png")
    if m is None or not os.path.exists(path):
        return
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.image = bpy.data.images.load(path, check_existing=True)
    if bsdf:
        nt.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
    nt.nodes.active = tn


def render_previews(kits, pv_only=None):
    os.makedirs(PREV_DIR, exist_ok=True)
    import tempfile
    tmp = os.environ.get("KIT_TMP") or tempfile.mkdtemp(prefix="kit_previews_")
    os.makedirs(tmp, exist_ok=True)
    by = {kt.name: kt for kt in kits}
    pv = bk.collection("Preview")
    _pv_textures()
    _pv_setup((760, 760))
    floor = _pv_box("PvFloor", (60, 60, 0.02), (0, 0, -0.01), _pv_mat("PV_Floor", (0.62, 0.6, 0.57)), pv)
    for kt in kits:
        name = kt.name
        if pv_only is not None and name not in pv_only:
            continue
        objs = hierarchy(kt.root)
        extra = [floor]
        lo, hi = _bounds(objs)
        if name in WALL_PROPS:
            holes = [VAULT_CUT] if name == "KitVault" else []
            extra += _pv_wall(pv, -4, 4, holes, y0=0.36 if name == "KitHoop" else 0.0)
        if name == "KitPartition":
            for sx in (-2.0, 2.0):
                extra += _pv_instance(kt, pv, (sx, 0, 0))
        if name == "KitCamera":
            kt.root.location = (0, 0, 2.4)
        if name == "KitPaperBall":
            kt.root.location = (0, 0, 0.065)
        if name == "KitSign":
            kt.root.location = (0, 0, 1.9)
        size = (hi - lo).length
        centre = (lo + hi) / 2
        if name == "KitCamera":
            centre = Vector((0, -0.2, 2.25))
        if name == "KitSign":
            centre = Vector((0, -0.03, 2.075))
        paths = []
        for i, (az, el, zoom, pose) in enumerate(VIEWS.get(name, [(-30, 20, 1.0, None), (40, 20, 1.0, None)])):
            parts = {o.get("kit_name"): o for o in objs}
            target = centre.copy()
            if pose == "open":
                parts["Door"].rotation_euler = (0, 0, R(90))  # = Unity local Y -90
            if pose == "turn":
                parts["Head"].rotation_euler = (0, 0, R(35))
            if pose == "spin":
                parts["Seat"].rotation_euler = (0, 0, R(35))
            if pose == "screen":
                target = Vector((0, -0.2, 0.95))
            if pose == "tray":
                target = Vector((0, -0.15, 0.95))
            if pose == "base":
                target = Vector((0, 0, 0.4))
            if pose == "tiled":
                target = Vector((0, 0, 1.0))
            _show(objs + extra)
            dist = max(size, 0.25) * 1.55 * zoom * (2.0 if pose == "tiled" else 1.0)
            p = os.path.join(tmp, "%s_%d.png" % (name, i))
            _pv_render(p, target, dist, az, el)
            paths.append(p)
            for o in objs:
                if o is not kt.root:
                    o.rotation_euler = (0, 0, 0)
        kt.root.location = (0, 0, 0)
        _compose(paths, os.path.join(PREV_DIR, name + ".png"))
        for o in extra:
            if o is not floor:
                bpy.data.objects.remove(o)
    if len(kits) == len(KITS):
        render_overview(by, pv, floor)


def render_overview(by, pv, floor):
    """All models in one scene: wall props on a back wall (vault door open), floor props in
    front, small items on the counter / desk, and a 1.7 m bean for scale."""
    place = {
        "KitBoard": (-4.3, 0.0, 0.0, 0.0),
        "KitVault": (0.0, 0.0, 0.0, 0.0),
        "KitSign": (3.0, 0.0, 2.25, 0.0),
        "KitCamera": (1.55, 0.0, 2.55, 0.0),
        "KitHoop": (2.2, -0.37, 0.0, 0.0),
        "KitColumn": (5.0, -0.6, 0.0, 0.0),
        "KitShelfUnit": (6.6, -0.5, 0.0, 0.0),
        "KitPartition": (-7.6, -0.7, 0.0, 0.0),
        "KitPlantBig": (-6.1, -1.1, 0.0, 0.0),
        "KitCounter": (-2.0, -2.0, 0.0, 0.0),
        "KitMonitorDesk": (3.3, -2.2, 0.0, R(-15)),
        "KitChair": (3.3, -2.95, 0.0, R(-15)),
        "KitPaperBasket": (1.0, -1.6, 0.0, 0.0),
        "KitBell": (-1.55, -2.0, 0.75, 0.0),
        "KitPaperBall": (0.85, -2.2, 0.065, 0.0),
        "KitBundle": (-2.35, -2.0, 0.75, R(10)),
    }
    extra = [floor] + _pv_wall(pv, -9, 9, [VAULT_CUT], h=3.4)
    for name, (x, y, z, rz) in place.items():
        kt = by[name]
        kt.root.location = (x, y, z)
        kt.root.rotation_euler = (0, 0, rz)
    for o in hierarchy(by["KitVault"].root):
        if o.get("kit_name") == "Door":
            o.rotation_euler = (0, 0, R(62))
    ball = by["KitPaperBall"]
    for (bx, by_) in ((1.6, -1.2), (2.5, -0.9), (1.9, -2.6)):
        extra += _pv_instance(ball, pv, (bx, by_, 0.065))
    extra += _pv_bean(pv, (-3.3, -2.4, 0.0))
    extra += _pv_bean(pv, (4.1, -1.4, 0.0))
    _pv_setup((2400, 950))
    objs = []
    for kt in by.values():
        objs += hierarchy(kt.root)
    _show(objs + extra)
    _pv_render(os.path.join(PREV_DIR, "_overview.png"), (-0.6, -1.0, 1.35), 17.5, -6, 18, lens=40)


if __name__ == "__main__":
    main()
