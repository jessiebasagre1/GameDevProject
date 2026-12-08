
import numpy as np, zlib, struct, os, math
BASE = r"C:\Users\CLienT\Documents\CorpseCharacter"
ENV = BASE + r"\Assets\Environment\Floor2"
TEX = ENV + r"\Textures"

def sstep(a, b, x):
    t = np.clip((x - a) / (b - a + 1e-12), 0.0, 1.0)
    return t * t * (3 - 2 * t)

def fbm(n, beta=2.5, seed=0):
    r = np.random.default_rng(seed)
    fx = np.fft.fftfreq(n)
    k = np.sqrt(fx[:, None] ** 2 + fx[None, :] ** 2)
    k[0, 0] = 1.0
    amp = k ** (-beta / 2.0)
    amp[0, 0] = 0.0
    o = np.real(np.fft.ifft2(np.fft.fft2(r.standard_normal((n, n))) * amp))
    o -= o.min(); o /= (o.max() + 1e-9)
    return o

def fbm1(n, beta, seed):
    r = np.random.default_rng(seed)
    k = np.abs(np.fft.fftfreq(n)); k[0] = 1.0
    sp = np.fft.fft(r.standard_normal(n)) * k ** (-beta / 2.0); sp[0] = 0
    o = np.real(np.fft.ifft(sp)); o -= o.min(); o /= (o.max() + 1e-9)
    return o

def blur(a, sigma):
    n = a.shape[0]; fx = np.fft.fftfreq(n)
    k2 = fx[:, None] ** 2 + fx[None, :] ** 2
    return np.real(np.fft.ifft2(np.fft.fft2(a) * np.exp(-2 * (math.pi * sigma) ** 2 * k2)))

def cracks(n, seed, count=6, length=300, step=1.6):
    r = np.random.default_rng(seed); m = np.zeros((n, n))
    for _ in range(count):
        x, y = r.uniform(0, n, 2); a = r.uniform(0, 6.283)
        for i in range(length):
            a += r.normal(0, 0.25); x += math.cos(a) * step; y += math.sin(a) * step
            m[int(y) % n, int(x) % n] = 1.0
    m = np.maximum(m, np.roll(m, 1, 0) * 0.7); m = np.maximum(m, np.roll(m, 1, 1) * 0.7)
    return m

def normal_map(h, strength=1.0):
    k = strength * 25.0
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * k
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * k
    ln = np.sqrt(gx * gx + gy * gy + 1.0)
    return np.stack([(-gx / ln) * 0.5 + 0.5, (-gy / ln) * 0.5 + 0.5, (1.0 / ln) * 0.5 + 0.5], -1)

def write_png(path, arr):
    a = (np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8)
    if a.shape[2] == 3:
        a = np.concatenate([a, np.full(a.shape[:2] + (1,), 255, np.uint8)], 2)
    a = a[::-1]
    h, w, _ = a.shape
    raw = np.concatenate([np.zeros((h, 1), np.uint8), a.reshape(h, w * 4)], 1).tobytes()
    def chunk(t, d):
        return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    png = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0)) \
          + chunk(b'IDAT', zlib.compress(raw, 6)) + chunk(b'IEND', b'')
    with open(path, 'wb') as f:
        f.write(png)

def C(*v):
    return np.array(v, dtype=float)

# ------------------------------------------------------------------ surface textures
def tex_wall(n=1024):
    yy, xx = np.mgrid[0:n, 0:n] / float(n)
    m = fbm(n, 2.4, 11); g = fbm(n, 1.2, 111)
    col = C(0.62, 0.63, 0.52) * (0.72 + 0.5 * m[..., None]) * (0.94 + 0.12 * g[..., None])
    dado = sstep(0.385, 0.36, yy)
    dcol = C(0.26, 0.34, 0.31) * (0.7 + 0.6 * m[..., None])
    col = col * (1 - dado[..., None]) + dcol * dado[..., None]
    col *= (1 - 0.35 * np.exp(-((yy - 0.372) / 0.005) ** 2))[..., None]
    d = fbm(n, 3.2, 12)
    damp = sstep(0.52, 0.72, d + 0.45 * (1 - yy) ** 4 + 0.25 * yy ** 6)
    col = col * (1 - 0.55 * damp[..., None]) + C(0.22, 0.15, 0.07) * 0.55 * damp[..., None]
    st = fbm1(n, 1.6, 13)[None, :]
    col *= (1 - 0.5 * sstep(0.55, 0.8, st) * sstep(0.25, 1.0, yy) * 0.5)[..., None]
    peel = sstep(0.60, 0.64, fbm(n, 2.2, 14)) * (1 - dado)
    col = col * (1 - peel[..., None]) + C(0.40, 0.36, 0.30) * (0.7 + 0.5 * g[..., None]) * peel[..., None]
    cr = cracks(n, 15, 7, 320)
    col *= (1 - 0.8 * cr)[..., None]
    h = 0.5 + 0.12 * m - 0.35 * peel + 0.05 * g - 0.4 * cr
    return np.clip(col, 0, 1), h

def tex_floor(n=1024):
    r = np.random.default_rng(21)
    yy, xx = np.mgrid[0:n, 0:n]; T = n // 4
    ix = (xx // T).astype(int); iy = (yy // T).astype(int)
    chk = ((ix + iy) % 2).astype(float)
    tint = r.uniform(0.85, 1.12, (4, 4))[iy, ix]
    col = (C(0.47, 0.44, 0.36) * (1 - chk[..., None]) + C(0.27, 0.30, 0.27) * chk[..., None]) * tint[..., None]
    fx = xx % T; fy = yy % T
    e = np.minimum(np.minimum(fx, T - 1 - fx), np.minimum(fy, T - 1 - fy)).astype(float)
    grout = sstep(5.0, 1.5, e)
    m = fbm(n, 2.2, 22); dirt = fbm(n, 2.8, 23)
    col *= (0.65 + 0.5 * m[..., None])
    col *= (1 - 0.45 * sstep(0.55, 0.8, dirt))[..., None]
    col *= (1 - 0.25 * sstep(24, 0, e))[..., None]
    col = col * (1 - grout[..., None]) + C(0.08, 0.08, 0.07) * grout[..., None]
    col *= (1 - 0.25 * sstep(0.72, 0.78, fbm(n, 1.0, 24)))[..., None]
    cr = cracks(n, 25, 5, 250, 1.4)
    col *= (1 - 0.85 * cr)[..., None]
    h = 0.6 - 0.5 * grout + 0.04 * m - 0.5 * cr
    return np.clip(col, 0, 1), h

def tex_ceiling(n=1024):
    yy, xx = np.mgrid[0:n, 0:n]; T = n // 4
    fx = xx % T; fy = yy % T
    e = np.minimum(np.minimum(fx, T - 1 - fx), np.minimum(fy, T - 1 - fy)).astype(float)
    m = fbm(n, 2.4, 31); sp = fbm(n, 0.2, 32)
    col = C(0.74, 0.72, 0.64) * (0.75 + 0.4 * m[..., None])
    col *= (1 - 0.3 * sstep(0.6, 0.66, sp))[..., None]
    frame = sstep(6, 2, e)
    col = col * (1 - frame[..., None]) + C(0.55, 0.55, 0.52) * frame[..., None] * (0.8 + 0.3 * m[..., None])
    st = fbm(n, 3.0, 33); stain = sstep(0.60, 0.68, st)
    ring = np.exp(-((st - 0.60) / 0.012) ** 2)
    col = col * (1 - 0.5 * stain[..., None]) + C(0.35, 0.24, 0.08) * 0.5 * stain[..., None]
    col *= (1 - 0.35 * ring)[..., None]
    h = 0.6 - 0.4 * frame + 0.1 * (1 - sstep(0.6, 0.66, sp))
    return np.clip(col, 0, 1), h

def tex_metal(n=1024):
    yy, xx = np.mgrid[0:n, 0:n] / float(n)
    m = fbm(n, 2.0, 41); g = fbm(n, 1.0, 42)
    col = C(0.76, 0.77, 0.72) * (0.8 + 0.3 * m[..., None])
    rust = sstep(0.58, 0.66, fbm(n, 2.6, 43) + 0.25 * g - 0.1)
    col = col * (1 - rust[..., None]) + C(0.40, 0.19, 0.08) * (0.6 + 0.8 * g[..., None]) * rust[..., None]
    dr = sstep(0.6, 0.8, fbm1(n, 1.4, 44))[None, :] * sstep(0.0, 1.0, yy) * 0.5
    col *= (1 - 0.4 * dr)[..., None]
    sc = cracks(n, 45, 12, 150, 2.0) * 0.6
    col *= (1 - 0.35 * sc)[..., None]
    h = 0.5 + 0.05 * m - 0.15 * rust - 0.2 * sc
    return np.clip(col, 0, 1), h

def tex_wood(n=1024):
    yy, xx = np.mgrid[0:n, 0:n] / float(n)
    g1 = fbm1(n, 1.2, 51)[None, :]; g2 = fbm(n, 2.0, 52)
    rings = np.sin((xx * 14 + g1 * 6 + g2 * 1.5) * 2 * np.pi) * 0.5 + 0.5
    t = 0.5 * rings + 0.5 * g2
    col = C(0.20, 0.12, 0.07) + (C(0.36, 0.22, 0.12) - C(0.20, 0.12, 0.07)) * t[..., None]
    col *= (1 - 0.5 * sstep(0.5, 0.8, fbm(n, 2.8, 53)))[..., None]
    cr = cracks(n, 54, 8, 140, 1.8) * 0.5
    col *= (1 - 0.5 * cr)[..., None]
    h = 0.5 + 0.1 * rings - 0.3 * cr
    return np.clip(col, 0, 1), h

def tex_fabric(n=1024):
    m = fbm(n, 2.2, 61); w = fbm(n, 0.1, 62)
    col = C(0.64, 0.60, 0.48) * (0.8 + 0.3 * m[..., None]) * (0.93 + 0.14 * w[..., None])
    yel = sstep(0.55, 0.75, fbm(n, 3.0, 63))
    col = col * (1 - 0.5 * yel[..., None]) + C(0.5, 0.38, 0.14) * 0.5 * yel[..., None]
    bl = fbm(n, 3.4, 64); b = sstep(0.70, 0.73, bl); halo = sstep(0.66, 0.70, bl)
    col = col * (1 - 0.6 * halo[..., None]) + C(0.32, 0.15, 0.08) * 0.6 * halo[..., None]
    col = col * (1 - b[..., None]) + C(0.20, 0.025, 0.02) * b[..., None]
    h = 0.5 + 0.08 * w
    return np.clip(col, 0, 1), h

def tex_door(n=1024):
    yy, xx = np.mgrid[0:n, 0:n] / float(n)
    m = fbm(n, 2.2, 71); g = fbm(n, 1.5, 72)
    paint = C(0.34, 0.42, 0.36) * (0.75 + 0.45 * m[..., None])
    wood = C(0.20, 0.12, 0.07) * (0.8 + 0.5 * g[..., None])
    chip = sstep(0.64, 0.69, fbm(n, 2.0, 73))
    col = paint * (1 - chip[..., None]) + wood * chip[..., None]
    col *= (1 - 0.4 * sstep(0.55, 0.8, fbm1(n, 1.5, 74))[None, :] * sstep(0.2, 1.0, yy))[..., None]
    cr = cracks(n, 75, 6, 240)
    col *= (1 - 0.7 * cr)[..., None]
    h = 0.5 - 0.2 * chip + 0.05 * m - 0.3 * cr
    return np.clip(col, 0, 1), h

def tex_concrete(n=1024):
    m = fbm(n, 2.0, 81); g = fbm(n, 0.8, 82)
    col = C(0.47, 0.47, 0.44) * (0.7 + 0.5 * m[..., None]) * (0.92 + 0.16 * g[..., None])
    pit = sstep(0.7, 0.72, fbm(n, 0.6, 83))
    col *= (1 - 0.3 * pit)[..., None]
    col *= (1 - 0.35 * sstep(0.58, 0.74, fbm(n, 3.0, 84)))[..., None]
    cr = cracks(n, 85, 6, 320)
    col *= (1 - 0.8 * cr)[..., None]
    h = 0.5 + 0.1 * m - 0.2 * pit - 0.4 * cr
    return np.clip(col, 0, 1), h

def tex_steel(n=1024):
    yy, xx = np.mgrid[0:n, 0:n] / float(n)
    s = fbm1(n, 1.0, 91)[:, None]; s2 = fbm(n, 2.0, 92)
    col = C(0.55, 0.57, 0.58) * (0.75 + 0.35 * s + 0.2 * s2)[..., None]
    col *= (1 - 0.45 * sstep(0.55, 0.8, fbm(n, 3.0, 93)))[..., None]
    rust = sstep(0.68, 0.76, fbm(n, 2.6, 94)) * (1 - yy)
    col = col * (1 - rust[..., None]) + C(0.38, 0.19, 0.09) * rust[..., None]
    sc = cracks(n, 95, 14, 90, 2.0) * 0.5
    col *= (1 - 0.3 * sc)[..., None]
    h = 0.5 + 0.06 * s - 0.15 * rust
    return np.clip(col, 0, 1), h

def tex_paint(n, base, seed, wear_th=0.60):
    yy, xx = np.mgrid[0:n, 0:n] / float(n)
    m = fbm(n, 2.0, seed); g = fbm(n, 1.0, seed + 1)
    paint = np.array(base) * (0.8 + 0.35 * m[..., None])
    wear = sstep(wear_th, wear_th + 0.07, fbm(n, 2.6, seed + 2))
    metal = C(0.36, 0.33, 0.30) * (0.7 + 0.6 * g[..., None])
    rust = sstep(0.62, 0.7, fbm(n, 3.0, seed + 3))
    col = paint * (1 - wear[..., None]) + metal * wear[..., None]
    rw = (rust * wear)[..., None]
    col = col * (1 - rw) + C(0.38, 0.17, 0.07) * rw
    oil = sstep(0.65, 0.78, fbm1(n, 1.4, seed + 4))[None, :] * sstep(0.1, 0.9, 1 - yy) * 0.5
    col *= (1 - 0.5 * oil)[..., None]
    h = 0.5 + 0.05 * m - 0.2 * wear
    return np.clip(col, 0, 1), h

SURFACES = {
    'F2_Wall': (tex_wall, 1.0), 'F2_Floor': (tex_floor, 1.0), 'F2_Ceiling': (tex_ceiling, 0.8),
    'F2_Metal': (tex_metal, 0.8), 'F2_Wood': (tex_wood, 0.8), 'F2_Fabric': (tex_fabric, 0.6),
    'F2_Door': (tex_door, 0.9), 'F2_Concrete': (tex_concrete, 1.0), 'F2_Steel': (tex_steel, 0.5),
    'F2_GenPaint': (lambda n=1024: tex_paint(n, (0.72, 0.55, 0.10), 101), 0.7),
    'F2_RedPaint': (lambda n=1024: tex_paint(n, (0.60, 0.07, 0.05), 111, 0.66), 0.7),
}

# ------------------------------------------------------------------ blood / grime decal atlas
def _grid(n):
    yy, xx = np.mgrid[0:n, 0:n] / float(n - 1)
    return xx, yy

def _cap(xx, yy, x0, y0, x1, y1, w0, w1):
    dx, dy = x1 - x0, y1 - y0; L2 = dx * dx + dy * dy + 1e-9
    t = np.clip(((xx - x0) * dx + (yy - y0) * dy) / L2, 0, 1)
    d = np.hypot(xx - (x0 + t * dx), yy - (y0 + t * dy)); w = w0 * (1 - t) + w1 * t
    return 1 - sstep(w * 0.75, w * 1.05, d)

def _disk(xx, yy, cx, cy, r):
    return 1 - sstep(r * 0.8, r * 1.05, np.hypot(xx - cx, yy - cy))

def _blob(xx, yy, cx, cy, r, seed, amt=0.25):
    q = np.random.default_rng(seed)
    ang = np.arctan2(yy - cy, xx - cx); d = np.hypot(xx - cx, yy - cy)
    rr = r * (1 + amt * (np.sin(3 * ang + q.uniform(0, 6.3)) * 0.6 + np.sin(5 * ang + q.uniform(0, 6.3)) * 0.4
                         + np.sin(8 * ang + q.uniform(0, 6.3)) * 0.25))
    return 1 - sstep(rr * 0.92, rr * 1.04, d)

def cell_splat(n, seed, size):
    r = np.random.default_rng(seed); xx, yy = _grid(n)
    a = _blob(xx, yy, 0.5, 0.5, 0.05 + 0.08 * size, seed, 0.3)
    for i in range(r.integers(16, 26)):
        t = r.uniform(0, 6.283); L = r.uniform(0.10, 0.12 + 0.28 * size); w = r.uniform(0.006, 0.016)
        ex, ey = 0.5 + L * math.cos(t), 0.5 + L * math.sin(t)
        a = np.maximum(a, _cap(xx, yy, 0.5 + 0.05 * math.cos(t), 0.5 + 0.05 * math.sin(t), ex, ey, w, w * 0.25))
        if r.random() < 0.6: a = np.maximum(a, _disk(xx, yy, ex, ey, w * 0.9))
    for i in range(r.integers(25, 50)):
        t = r.uniform(0, 6.283); dd = r.uniform(0.15, 0.47); rad = r.uniform(0.003, 0.011)
        a = np.maximum(a, _disk(xx, yy, 0.5 + dd * math.cos(t), 0.5 + dd * math.sin(t), rad))
    return a

def cell_pool(n, seed, big):
    r = np.random.default_rng(seed); xx, yy = _grid(n)
    rad = 0.34 if big else 0.22
    a = _blob(xx, yy, 0.5, 0.5, rad, seed, 0.3)
    for i in range(3):
        a = np.maximum(a, _blob(xx, yy, 0.5 + r.uniform(-0.12, 0.12), 0.5 + r.uniform(-0.12, 0.12), rad * 0.6, seed + i + 1, 0.35))
    for i in range(r.integers(8, 18)):
        t = r.uniform(0, 6.283); dd = r.uniform(rad * 1.05, 0.47)
        a = np.maximum(a, _disk(xx, yy, 0.5 + dd * math.cos(t), 0.5 + dd * math.sin(t), r.uniform(0.004, 0.015)))
    return a

def cell_smear(n, seed, wide=1.0):
    r = np.random.default_rng(seed); xx, yy = _grid(n); a = np.zeros((n, n))
    ys = 0.5 + r.uniform(-0.05, 0.05); ph = r.uniform(0, 6)
    for i in range(30):
        off = r.normal(0, 0.045 * wide); ln = r.uniform(0.5, 0.9); x0 = 0.05 + r.uniform(0, 0.08)
        w = r.uniform(0.008, 0.02)
        for k in range(3):
            xa = x0 + k * ln / 3; xb = x0 + (k + 1) * ln / 3
            ya = ys + off + 0.05 * math.sin(k * 1.5 + ph); yb = ys + off + 0.05 * math.sin((k + 1) * 1.5 + ph)
            a = np.maximum(a, _cap(xx, yy, xa, ya, xb, yb, w, w * (0.5 if k == 2 else 0.9)))
    a = np.maximum(a, 0.85 * _cap(xx, yy, 0.08, ys, 0.45, ys + 0.03, 0.05, 0.03))
    return np.clip(a, 0, 1)

def cell_hand(n, seed, mirror):
    r = np.random.default_rng(seed); xx, yy = _grid(n)
    if mirror: xx = 1 - xx
    pal = 1 - sstep(0.85, 1.05, np.hypot((xx - 0.5) / 0.17, (yy - 0.36) / 0.15))
    a = pal
    for dx, ang, L in ((-0.12, 14, 0.30), (-0.04, 5, 0.36), (0.04, -3, 0.34), (0.12, -12, 0.26)):
        t = math.radians(90 + ang)
        a = np.maximum(a, _cap(xx, yy, 0.5 + dx, 0.45, 0.5 + dx + L * math.cos(t), 0.45 + L * math.sin(t), 0.038, 0.03))
    a = np.maximum(a, _cap(xx, yy, 0.35, 0.33, 0.17, 0.50, 0.05, 0.035))
    f = fbm(n, 2.5, seed)
    a = a * (0.7 + 0.3 * sstep(0.3, 0.5, f)) * (1 - 0.8 * (1 - sstep(0.22, 0.30, f)))
    return np.clip(a, 0, 1)

def cell_drips(n, seed):
    r = np.random.default_rng(seed); xx, yy = _grid(n)
    a = _cap(xx, yy, 0.04, 0.93, 0.96, 0.92, 0.035, 0.03)
    for i in range(8):
        x = r.uniform(0.08, 0.92); L = r.uniform(0.2, 0.8); w = r.uniform(0.008, 0.02)
        a = np.maximum(a, _cap(xx, yy, x, 0.93, x + r.uniform(-0.01, 0.01), 0.93 - L, w, w * 0.7))
        a = np.maximum(a, _disk(xx, yy, x, 0.93 - L, w * 1.35))
    return np.clip(a, 0, 1)

def cell_claw(n, seed):
    r = np.random.default_rng(seed); xx, yy = _grid(n); a = np.zeros((n, n))
    for i in range(4):
        x0 = 0.25 + i * 0.1 + r.uniform(-0.01, 0.01)
        for k in range(6):
            xa = x0 + 0.04 * math.sin(k * 0.7); xb = x0 + 0.04 * math.sin((k + 1) * 0.7)
            ya = 0.92 - k * 0.15; yb = 0.92 - (k + 1) * 0.15
            a = np.maximum(a, _cap(xx, yy, xa + k * 0.015, ya, xb + (k + 1) * 0.015, yb, 0.009, 0.004))
    return a

def cell_arc(n, seed):
    r = np.random.default_rng(seed); xx, yy = _grid(n); a = np.zeros((n, n))
    for k in range(34):
        t = math.radians(8 + k * 2.3 + r.uniform(-1, 1)); R = 0.45 + r.uniform(-0.03, 0.03)
        px, py = 0.08 + R * math.cos(t), 0.1 + R * math.sin(t)
        s = 0.018 * (1 - k / 40.0) + 0.004
        tx, ty = -math.sin(t), math.cos(t)
        a = np.maximum(a, _cap(xx, yy, px, py, px + tx * s * 4, py + ty * s * 4, s, s * 0.3))
    return a

def cell_foot(n, seed, mirror):
    r = np.random.default_rng(seed); xx, yy = _grid(n)
    if mirror: xx = 1 - xx
    sole = 1 - sstep(0.85, 1.05, np.hypot((xx - 0.5) / 0.13, (yy - 0.42) / 0.26))
    heel = 1 - sstep(0.85, 1.05, np.hypot((xx - 0.52) / 0.1, (yy - 0.12) / 0.1))
    a = np.maximum(sole, heel)
    for i, (dx, dy, rad) in enumerate(((-0.08, 0.76, 0.045), (-0.03, 0.8, 0.035), (0.02, 0.8, 0.032), (0.06, 0.77, 0.03), (0.095, 0.72, 0.026))):
        a = np.maximum(a, _disk(xx, yy, 0.5 + dx, dy, rad))
    f = fbm(n, 2.5, seed)
    return np.clip(a * (0.75 + 0.25 * sstep(0.25, 0.5, f)), 0, 1)

def cell_damp(n, seed):
    xx, yy = _grid(n); f = fbm(n, 2.5, seed)
    d = np.hypot(xx - 0.5, yy - 0.5) / 0.5
    return sstep(0.45, 0.85, f * 0.6 + (1 - d) * 0.8) * 0.6

def cell_mould(n, seed):
    xx, yy = _grid(n); d = np.hypot(xx - 0.5, yy - 0.5) / 0.5
    return sstep(0.55, 0.62, fbm(n, 1.2, seed)) * sstep(0.0, 0.35, 1 - d) * 0.85

BLOOD_B = C(0.42, 0.035, 0.03); BLOOD_D = C(0.13, 0.005, 0.005)

def blood_color(a, seed):
    f = fbm(a.shape[0], 2.0, seed)
    t = np.clip(0.55 * a + 0.45 * f - 0.1, 0, 1)
    return BLOOD_B * (1 - t[..., None]) + BLOOD_D * t[..., None], a * 0.92

def make_atlas(n=512):
    cells = [
        ('b', cell_splat(n, 201, 1.0)), ('b', cell_splat(n, 202, 0.6)), ('b', cell_splat(n, 203, 0.2)),
        ('b', cell_smear(n, 204)), ('b', cell_hand(n, 205, False)), ('b', cell_hand(n, 206, True)),
        ('b', cell_drips(n, 207)), ('b', cell_pool(n, 208, True)), ('b', cell_pool(n, 209, False)),
        ('b', cell_foot(n, 210, False)), ('b', cell_smear(n, 211, 1.6)), ('b', cell_claw(n, 212)),
        ('b', cell_arc(n, 213)), ('b', cell_splat(n, 214, 0.5)),
        ('d', cell_damp(n, 215)), ('m', cell_mould(n, 216)),
    ]
    atlas = np.zeros((4 * n, 4 * n, 4))
    for i, (k, a) in enumerate(cells):
        if k == 'b': col, al = blood_color(a, 300 + i)
        elif k == 'd': col, al = np.ones((n, n, 3)) * C(0.12, 0.09, 0.05), a
        else: col, al = np.ones((n, n, 3)) * C(0.05, 0.07, 0.045), a
        cx, cy = i % 4, i // 4
        atlas[cy * n:(cy + 1) * n, cx * n:(cx + 1) * n, :3] = col
        atlas[cy * n:(cy + 1) * n, cx * n:(cx + 1) * n, 3] = al
    return atlas

def make_all():
    out = {}
    for name, (fn, ns) in SURFACES.items():
        col, h = fn()
        write_png(TEX + "\\" + name + "_BaseColor.png", col)
        write_png(TEX + "\\" + name + "_Normal.png", normal_map(h, ns))
        out[name] = float(col.mean())
    write_png(TEX + "\\Decal_Blood_BaseColor.png", make_atlas())
    return out
