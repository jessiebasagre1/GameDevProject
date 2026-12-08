
import bpy, bmesh, math, json, os, random
from mathutils import Vector, Matrix, Euler
BASE = r"C:\Users\CLienT\Documents\CorpseCharacter"
ENV = BASE + r"\Assets\Environment\Floor2"
TEX = ENV + r"\Textures"

MAT_DEFS = {
 'F2_Wall': dict(tex=1, smooth=0.12), 'F2_Floor': dict(tex=1, smooth=0.35), 'F2_Ceiling': dict(tex=1, smooth=0.08),
 'F2_Metal': dict(tex=1, smooth=0.45, metal=0.55), 'F2_Wood': dict(tex=1, smooth=0.3), 'F2_Fabric': dict(tex=1, smooth=0.08),
 'F2_Door': dict(tex=1, smooth=0.22), 'F2_Concrete': dict(tex=1, smooth=0.1), 'F2_Steel': dict(tex=1, smooth=0.6, metal=0.8),
 'F2_GenPaint': dict(tex=1, smooth=0.4, metal=0.35), 'F2_RedPaint': dict(tex=1, smooth=0.45, metal=0.25),
 'Decal_Blood': dict(tex=1, nonorm=1, alpha=1, smooth=0.7),
 'F2_Lamp': dict(color=(1.0, 0.93, 0.75), smooth=0.2, emis=(1.0, 0.88, 0.6), emis_s=2.5),
 'F2_LampDead': dict(color=(0.14, 0.14, 0.12), smooth=0.4),
 'F2_Rubber': dict(color=(0.03, 0.03, 0.03), smooth=0.25),
 'F2_Glass': dict(color=(0.2, 0.27, 0.28), smooth=0.92),
 'F2_Paper': dict(color=(0.72, 0.68, 0.56), smooth=0.08),
 'F2_Brass': dict(color=(0.62, 0.46, 0.14), smooth=0.55, metal=0.9),
 'F2_Ceramic': dict(color=(0.78, 0.76, 0.68), smooth=0.55),
 'F2_ButtonLit': dict(color=(0.9, 0.55, 0.1), smooth=0.4, emis=(1.0, 0.55, 0.1), emis_s=1.5),
 'F2_LampRed': dict(color=(0.8, 0.05, 0.04), smooth=0.4, emis=(0.9, 0.05, 0.03), emis_s=1.0),
 'F2_Dark': dict(color=(0.015, 0.015, 0.015), smooth=0.1),
 'F2_Plastic': dict(color=(0.72, 0.66, 0.4), smooth=0.5),
 'F2_BloodLiquid': dict(color=(0.16, 0.008, 0.008), smooth=0.92),
}

def get_mat(name):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    d = MAT_DEFS[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes.get('Principled BSDF')
    if d.get('tex'):
        img = bpy.data.images.load(TEX + "\\" + name + "_BaseColor.png", check_existing=True)
        img.colorspace_settings.name = 'sRGB'
        tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = img
        nt.links.new(tn.outputs['Color'], b.inputs['Base Color'])
        if d.get('alpha'):
            nt.links.new(tn.outputs['Alpha'], b.inputs['Alpha'])
            try: m.surface_render_method = 'BLENDED'
            except Exception: pass
        if not d.get('nonorm'):
            ni = bpy.data.images.load(TEX + "\\" + name + "_Normal.png", check_existing=True)
            ni.colorspace_settings.name = 'Non-Color'
            nn = nt.nodes.new('ShaderNodeTexImage'); nn.image = ni
            nm = nt.nodes.new('ShaderNodeNormalMap')
            nt.links.new(nn.outputs['Color'], nm.inputs['Color'])
            nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
        m.diffuse_color = (0.5, 0.5, 0.5, 1)
    else:
        c = d['color']
        b.inputs['Base Color'].default_value = (c[0], c[1], c[2], 1)
        m.diffuse_color = (c[0], c[1], c[2], 1)
    b.inputs['Roughness'].default_value = 1.0 - d.get('smooth', 0.2)
    b.inputs['Metallic'].default_value = d.get('metal', 0.0)
    if d.get('emis'):
        e = d['emis']
        b.inputs['Emission Color'].default_value = (e[0], e[1], e[2], 1)
        b.inputs['Emission Strength'].default_value = d.get('emis_s', 1.0)
    return m

def export_materials_json(path):
    items = []
    for n, d in MAT_DEFS.items():
        c = d.get('color', (1, 1, 1)); e = d.get('emis', (0, 0, 0))
        items.append(dict(name=n, tex=1 if d.get('tex') else 0, nonorm=1 if d.get('nonorm') else 0,
                          alpha=1 if d.get('alpha') else 0, color=list(c), smooth=d.get('smooth', 0.2),
                          metal=d.get('metal', 0.0), emis=list(e), emisS=d.get('emis_s', 0.0)))
    with open(path, 'w') as f:
        json.dump(dict(items=items), f, indent=1)

def coll(name):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name); bpy.context.scene.collection.children.link(c)
    return c

def empty(name, loc, c, kind='PLAIN_AXES', size=0.25):
    o = bpy.data.objects.new(name, None); o.empty_display_type = kind; o.empty_display_size = size
    o.location = loc; c.objects.link(o); return o

class MB:
    def __init__(self, name):
        self.name = name; self.bm = bmesh.new(); self.uvl = self.bm.loops.layers.uv.new("UVMap"); self.mats = []
    def _mi(self, m):
        if m not in self.mats: self.mats.append(m)
        return self.mats.index(m)
    def _face(self, pts, uvs, mi):
        f = self.bm.faces.new([self.bm.verts.new(p) for p in pts]); f.material_index = mi
        for l, uv in zip(f.loops, uvs): l[self.uvl].uv = uv
    def box(self, c, s, mat, tile=2.0, rot=None):
        cx, cy, cz = c; hx, hy, hz = s[0] / 2.0, s[1] / 2.0, s[2] / 2.0
        x0, x1, y0, y1, z0, z1 = cx - hx, cx + hx, cy - hy, cy + hy, cz - hz, cz + hz
        mi = self._mi(mat)
        faces = [
            ([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], 'x'),
            ([(x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)], 'x'),
            ([(x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)], 'y'),
            ([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], 'y'),
            ([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], 'z'),
            ([(x0, y1, z0), (x1, y1, z0), (x1, y0, z0), (x0, y0, z0)], 'z'),
        ]
        R = None
        if rot and any(rot):
            R = Euler([math.radians(a) for a in rot], 'XYZ').to_matrix(); cv = Vector(c)
        for pts, ax in faces:
            uvs = []
            for p in pts:
                if ax == 'x': uvs.append((p[1] / tile, p[2] / tile))
                elif ax == 'y': uvs.append((p[0] / tile, p[2] / tile))
                else: uvs.append((p[0] / tile, p[1] / tile))
            if R is not None:
                pts = [tuple(cv + R @ (Vector(p) - cv)) for p in pts]
            self._face(pts, uvs, mi)
    def cyl(self, c, r, h, mat, axis='Z', seg=12, tile=1.0, r2=None, rot=None, caps=True):
        r2 = r if r2 is None else r2; mi = self._mi(mat)
        if axis == 'Z': M = Matrix.Identity(3)
        elif axis == 'X': M = Euler((0, math.radians(90), 0)).to_matrix()
        else: M = Euler((math.radians(-90), 0, 0)).to_matrix()
        if rot and any(rot): M = Euler([math.radians(a) for a in rot], 'XYZ').to_matrix() @ M
        cv = Vector(c)
        def T(p): return tuple(cv + M @ Vector(p))
        bot = [(r * math.cos(2 * math.pi * i / seg), r * math.sin(2 * math.pi * i / seg), -h / 2) for i in range(seg)]
        top = [(r2 * math.cos(2 * math.pi * i / seg), r2 * math.sin(2 * math.pi * i / seg), h / 2) for i in range(seg)]
        circ = 2 * math.pi * max(r, r2)
        for i in range(seg):
            j = (i + 1) % seg
            u0 = i / seg * circ / tile; u1 = (i + 1) / seg * circ / tile
            self._face([T(bot[i]), T(bot[j]), T(top[j]), T(top[i])],
                       [(u0, -h / 2 / tile), (u1, -h / 2 / tile), (u1, h / 2 / tile), (u0, h / 2 / tile)], mi)
        if caps:
            self._face([T(p) for p in top], [(p[0] / tile + .5, p[1] / tile + .5) for p in top], mi)
            self._face([T(p) for p in reversed(bot)], [(p[0] / tile + .5, p[1] / tile + .5) for p in reversed(bot)], mi)
    def quad(self, pts, uvs, mat):
        self._face(pts, uvs, self._mi(mat))
    def build(self, c, loc=(0, 0, 0), rot=(0, 0, 0)):
        me = bpy.data.meshes.new(self.name); self.bm.to_mesh(me); self.bm.free()
        for m in self.mats: me.materials.append(get_mat(m))
        o = bpy.data.objects.new(self.name, me); c.objects.link(o)
        o.location = loc; o.rotation_euler = [math.radians(a) for a in rot]
        return o

def wall_y(mb, x, y0, y1, th, z0, z1, mat, gaps=(), tile=3.0):
    p = y0
    for (ya, yb, top) in sorted(gaps):
        if ya > p: mb.box((x, (p + ya) / 2, (z0 + z1) / 2), (th, ya - p, z1 - z0), mat, tile)
        if z1 > top: mb.box((x, (ya + yb) / 2, (top + z1) / 2), (th, yb - ya, z1 - top), mat, tile)
        p = yb
    if y1 > p: mb.box((x, (p + y1) / 2, (z0 + z1) / 2), (th, y1 - p, z1 - z0), mat, tile)

def wall_x(mb, y, x0, x1, th, z0, z1, mat, gaps=(), tile=3.0):
    p = x0
    for (xa, xb, top) in sorted(gaps):
        if xa > p: mb.box(((p + xa) / 2, y, (z0 + z1) / 2), (xa - p, th, z1 - z0), mat, tile)
        if z1 > top: mb.box(((xa + xb) / 2, y, (top + z1) / 2), (xb - xa, th, z1 - top), mat, tile)
        p = xb
    if x1 > p: mb.box(((p + x1) / 2, y, (z0 + z1) / 2), (x1 - p, th, z1 - z0), mat, tile)

def frame_y(mb, x, yc, w, top, mat='F2_Wood', depth=0.2, t=0.07):
    mb.box((x, yc - w / 2 - t / 2, top / 2), (depth, t, top), mat, 1.0)
    mb.box((x, yc + w / 2 + t / 2, top / 2), (depth, t, top), mat, 1.0)
    mb.box((x, yc, top + t / 2), (depth, w + 2 * t, t), mat, 1.0)

def frame_x(mb, y, xc, w, top, mat='F2_Wood', depth=0.2, t=0.07):
    mb.box((xc - w / 2 - t / 2, y, top / 2), (t, depth, top), mat, 1.0)
    mb.box((xc + w / 2 + t / 2, y, top / 2), (t, depth, top), mat, 1.0)
    mb.box((xc, y, top + t / 2), (w + 2 * t, depth, t), mat, 1.0)
