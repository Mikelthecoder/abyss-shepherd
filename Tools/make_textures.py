"""Процедурные бесшовные текстуры 2048x2048 для песка, скал и кораллов (цвет + карта нормалей).
Запуск: python Tools/make_textures.py"""
import numpy as np, os
from PIL import Image
from scipy.spatial import cKDTree
N = 2048
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'AbyssShepherd', 'Assets', 'Resources', 'Textures')
rng = np.random.default_rng(231337)
fx, fy = np.meshgrid(np.fft.fftfreq(N) * N, np.fft.rfftfreq(N) * N, indexing='ij')
R = np.hypot(fx, fy); R[0, 0] = 1

def noise(beta, lo=1, hi=N / 2):
    """Периодический шум со спектром 1/f^beta: края стыкуются без шва."""
    s = np.fft.rfft2(rng.standard_normal((N, N))) * R ** (-beta) * ((R >= lo) & (R <= hi))
    a = np.fft.irfft2(s, s=(N, N)); a -= a.min(); return a / a.max()

def cells(n):
    p = rng.random((n, 2)); t = cKDTree(p, boxsize=1)
    g = (np.stack(np.meshgrid(np.arange(N), np.arange(N), indexing='ij'), -1).reshape(-1, 2) + .5) / N
    d, _ = t.query(g, k=2, workers=6); return d[:, 0].reshape(N, N) * n ** .5, d[:, 1].reshape(N, N) * n ** .5

def save(name, h, rgb, strength):
    Image.fromarray((np.clip(rgb, 0, 1) * 255).astype('uint8')).save(os.path.join(OUT, name + '_c.jpg'), quality=93, subsampling=0)
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength; dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    n = np.stack([-dx, dy, np.ones_like(h)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True)
    Image.fromarray(((n * .5 + .5) * 255).astype('uint8')).save(os.path.join(OUT, name + '_n.jpg'), quality=95, subsampling=0)

def tint(v, a, b): return np.asarray(a) * (1 - v[..., None]) + np.asarray(b) * v[..., None]

y = np.arange(N)[:, None] / N; x = np.arange(N)[None, :] / N
w = noise(2.2); grain = noise(.3, 200)
rip = .5 + .5 * np.sin(2 * np.pi * (14 * y + 3 * x) + (w - .5) * 16); h = rip * .55 + w * .5 + grain * .16
save('sand', h, tint(np.clip(.25 + .5 * rip + .5 * (grain - .5) * 1.4 + (w - .5) * .7, 0, 1), (.62, .60, .55), (1, .99, .94)), 20)
f1, f2 = cells(260); crack = np.clip((f2 - f1) * 3.2, 0, 1); b = noise(1.9); f = noise(1.0, 20)
h = crack ** .6 * .5 + b * .7 + f * .35
save('rock', h, tint(np.clip(crack ** .5 * .55 + (b - .5) * .9 + (f - .5) * 1.0 + .25, 0, 1), (.42, .45, .5), (1, 1, .97)), 26)
f1, f2 = cells(1500); pol = np.clip(1 - f1 * 1.15, 0, 1); b = noise(1.7)
h = np.sin(np.clip(pol, 0, 1) * np.pi * .9) * .6 + b * .3
save('coral', h, tint(np.clip(.95 - pol ** 3 * .75 + (b - .5) * .5, 0, 1), (.5, .46, .5), (1, 1, 1)), 16)
