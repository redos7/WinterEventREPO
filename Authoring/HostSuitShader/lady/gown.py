"""The skirt: satin from the waist to a train on the floor, its front edge drawn up into a clasp above the slit.  python3 gown.py work-dir"""
import sys, time
from pathlib import Path
import numpy as np
from math import pi, tau, sin, cos, radians
sys.path.insert(0, str(Path(__file__).resolve().parent))
from cloth import *
W = Path(sys.argv[1]); W.mkdir(exist_ok=True, parents=True); T = time.time()
sm = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1))
SLIT = radians(-33); TOP = .800
M, N = 28, 57
p = np.linspace(0, 1, N); t = np.linspace(0, 1, M)
A = SLIT + radians(2) + p * (tau - radians(4))
back = np.clip(-np.cos(A), 0, 1); side = np.abs(np.sin(A)); right = np.clip(np.sin(A), 0, 1)
left_edge = np.exp(-((A - SLIT - tau) / .9) ** 2); front_edge = np.exp(-((A - SLIT) / .5) ** 2)
long_ = .86 + .09 * side ** 1.5 + .24 * back ** 1.3 + .06 * left_edge + .46 * np.exp(-((A - SLIT) / .75) ** 2)
wide = .318 + .02 * side                                            # half width at the hip
Y = t[:, None] * long_[None]
# How wide the cloth is cut at each height: close to the hip, then a full circle's worth and more.
cut = 1.03 + (1.05 + .75 * back + .45 * side) * sm(.12, 1.0, Y)
# Below the clasp the edges part: the front one goes across to her right, the other one back round the hip.
open_ = sm(.10, .75, Y)
A0 = A; A = A0 + radians(34) * open_ * (1 - p) ** 2.2 - radians(50) * open_ * p ** 5
r0 = .300 + .026 * sm(0, .14, Y)
arc = np.diff(A, axis=1) * (r0[:, 1:] + r0[:, :-1]) / 2 * (cut[:, 1:] + cut[:, :-1]) / 2
al = np.diff(Y, axis=0)
rng = np.random.default_rng(3)
f = sum(a * np.sin(A0 * k + q) for a, k, q in ((.5, 6, .4), (.4, 9, 2.1), (.3, 13, 4.)))
r = r0 + (cut - 1) * .30 * sm(.1, .7, Y) + .03 * sm(.15, .8, Y) * f
y = TOP - .985 * Y; low = np.maximum(0, .03 - y); y = np.maximum(y, .03); r = r + low
P = np.stack((r * np.sin(A), y, r * np.cos(A)), -1)
pin = np.zeros((M, N)); pin[0] = 1
g = int(M * .40); K = np.array((.350 * sin(SLIT + .05), .742, .350 * cos(SLIT + .05)))
goal1 = P.copy()
for i in range(1, g):                                              # the front edge goes up into the clasp in small pleats
    u = i / (g - 1)
    goal1[i, 0] = K + np.array((.012 * (-1) ** i, .030 - .085 * u, .012 * (i % 3) - .004)); pin[i, 0] = 1
for i in range(1, 5):
    goal1[i, -1] = K + np.array((-.020, .020 - .02 * i, -.012)); pin[i, -1] = 1
# Its hem is laid out by hand: the two corners of the slit, and the train.
def lay(j, a, q, up=.012):
    goal1[-1, j] = (q * sin(a), up, q * cos(a)); pin[-1, j] = 1
lay(0, radians(4), .47); lay(1, radians(8), .465)
lay(N - 1, radians(-74), .60); lay(N - 2, radians(-78), .605)
for j in range(5, N - 5, 3):
    a = float(np.arctan2(np.sin(A[-1, j]), np.cos(A[-1, j]))); c = max(0., -cos(a)); sd = abs(sin(a))
    q = .44 + .20 * sd ** 1.4 + .34 * c ** 1.3 + (.035 if j % 2 else -.03) * (.4 + c)
    lay(j, a, q, .010 + .012 * (j % 2))
goal0 = P.copy()
s = Sheet(P, al, arc, pin, bend=.10, shear=.25)
ease = lambda u: sm(0, .7, u)
settle(s, robot, 1.9, goal=lambda u: goal0 + (goal1 - goal0) * ease(u), n=4, log=f'coarse {M}x{N}')
settle(s, robot, 1.5, n=4, log='hang')
for k, (sec, b, n) in enumerate(((.9, .07, 4), (.45, .05, 5))):
    s = s.finer(); s.bend = b; s.goal = s.P.copy()
    settle(s, robot, sec, h=1 / 300, n=n, log=f'finer {s.P.shape[:2]} {time.time() - T:.0f} s')
s.V[:] = 0; settle(s, robot, .1, h=1 / 300, n=8)
np.savez_compressed(W / 'gown.npz', P=s.P, la=s.la, lc=s.lc)
print('gown', s.P.min((0, 1)).round(3), s.P.max((0, 1)).round(3), f'{time.time() - T:.0f} s')
