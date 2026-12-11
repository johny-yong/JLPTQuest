"""
Cuts the Gemini images of Ryu into rig layers for the Unity-only rig (ArtGemini/).
Run it in the folder with ryu_g_base.png, ryu_g_bald.png, ryu_g_blink.png, ryu_g_sleepy.png,
ryu_g_cheer.png, ryu_g_worried.png, ryu_g_mouth_ah.png and ryu_g_brush.png (all 765x1024, flat green
background). Writes out/Ryu2_*.png, out/rig.json and comp.png (the layers put back together, to compare).
Needs numpy, opencv-python-headless and Pillow. Positions (jaw line, eye boxes, tail edge) are for this one image.
"""
import json, os
import numpy as np, cv2
from PIL import Image

def load(name):
    return np.asarray(Image.open(f'ryu_g_{name}.png').convert('RGB')).astype(np.float32)

def key(rgb, lo=25.0, hi=70.0):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    gr = g - np.maximum(r, b)
    a = np.clip((hi - gr) / (hi - lo), 0, 1)
    out = rgb.copy()
    # despill: pull green down to the larger of red/blue where it sticks out
    cap = np.maximum(r, b)
    spill = g > cap
    out[..., 1] = np.where(spill, cap + (g - cap) * 0.15, g)
    return out, a

def save_rgba(path, rgb, a):
    arr = np.dstack([np.clip(rgb, 0, 255), np.clip(a * 255, 0, 255)]).astype(np.uint8)
    Image.fromarray(arr, 'RGBA').save(path)

def checker(rgba, size=16):
    h, w = rgba.shape[:2]
    yy, xx = np.mgrid[:h, :w]
    c = np.where(((yy // size + xx // size) % 2) == 0, 200, 150)[..., None].repeat(3, 2).astype(np.float32)
    a = rgba[..., 3:4] / 255.0
    return (rgba[..., :3] * a + c * (1 - a)).astype(np.uint8)


H, W = 1024, 765
SKIN = np.array([247., 213., 188.])
HAIR_FILL = np.array([34., 32., 38.])

base = load('base'); bald = load('bald')
ob, ab = key(base); ol, al = key(bald)
V = {n: key(load(n))[0] for n in ['blink', 'sleepy', 'cheer', 'worried', 'mouth_ah']}
yy, xx = np.mgrid[:H, :W]

def dil(m, r):
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * r + 1, 2 * r + 1))
    return cv2.dilate(m.astype(np.uint8), k).astype(bool)

def fill_holes(m):
    m8 = m.astype(np.uint8)
    ff = m8.copy(); mask = np.zeros((H + 2, W + 2), np.uint8)
    cv2.floodFill(ff, mask, (0, 0), 1)
    return m | (ff == 0)

luma = base.mean(2)
A = ab > 0.5

# Head zone: above the jaw line (chin at 384,236), only around the head
jaw = 238.5 - 0.35 * np.minimum(np.abs(xx - 384), 20)
head_zone = (yy < jaw) & (xx > 270) & (xx < 500)

# Horns (base): grey, above the hairline, plus their outline
horn_core = A & (yy < 140) & (luma > 70) & (np.abs(base - SKIN).sum(2) > 60)
n, lab, st, _ = cv2.connectedComponentsWithStats(horn_core.astype(np.uint8), 8)
keep = np.zeros_like(horn_core)
for i in range(1, n):
    if st[i, 4] > 150: keep |= lab == i
horns = dil(keep, 2) & A & (yy < 145)

# Hair: what the bald version doesn't have, above the shoulders
head_cols = (xx > 270) & (xx < 500) & (yy < 246)
diff_hair = (np.abs(base - bald).sum(2) > 60) & A & head_cols
n, lab, st, _ = cv2.connectedComponentsWithStats(diff_hair.astype(np.uint8), 8)
for i in range(1, n):
    if st[i, 4] < 5: diff_hair[lab == i] = False
skull0 = (al > 0.5) & head_zone
skull_inside = cv2.erode(skull0.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
hair = (diff_hair | (A & head_cols & ~skull_inside & (yy < 196) & head_zone) | (A & head_cols & (yy < 140))) & ~horns
# pin-holes inside strands (where the bald redraw happens to match) belong to the hair too
hair |= cv2.morphologyEx(hair.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8)).astype(bool) & A & ~horns
n, lab, st, _ = cv2.connectedComponentsWithStats(hair.astype(np.uint8), 8)
for i in range(1, n):
    if st[i, 4] < 150: hair[lab == i] = False  # specks where the bald redraw differs a little (eyes, lashes)

# Skull: the bald head (no horns), above the jaw
horns_bald = (al > 0.5) & (yy < 150) & (np.abs(bald - SKIN).sum(2) > 60) & ~dil((np.abs(bald - SKIN).sum(2) <= 60) & (yy > 95), 1)
skull = (al > 0.5) & head_zone & ~dil(horns_bald & (yy < 135), 1)
skull = cv2.morphologyEx(skull.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)).astype(bool)

front_hair = hair & dil(skull, 3)
hull = fill_holes(hair | horns | (skull & A)) & (yy < 246) & A & ~horns

# Eye and mouth patches
boxes = {'EyeL': (336, 144, 379, 191), 'EyeR': (389, 144, 432, 191), 'Mouth': (362, 199, 406, 226)}
def inbox(b):
    x0, y0, x1, y1 = b
    return (xx >= x0) & (xx < x1) & (yy >= y0) & (yy < y1)

def nonskin(img):
    return np.abs(img - SKIN).sum(2) > 45

# Normal eyes: base where no hair, bald (which has no hair) under the hair
eyes_clean = np.where(hair[..., None], ol, ob)
def unhair(img):
    # under the bangs nothing is known, so use the bald face there (it only shows if the hair shifts)
    return np.where(hair[..., None], ol, img)

variants = {
    'EyeL': {'Normal': eyes_clean, 'Closed': unhair(V['blink']), 'Half': unhair(V['sleepy']), 'Happy': unhair(V['cheer']), 'Worried': unhair(V['worried'])},
    'Mouth': {'Normal': unhair(ob), 'Open': unhair(V['mouth_ah']), 'Grin': unhair(V['cheer']), 'Frown': unhair(V['worried'])},
}
variants['EyeR'] = variants['EyeL']

patch_masks = {}
for part, b in boxes.items():
    m = np.zeros((H, W), bool)
    for img in variants[part].values():
        m |= nonskin(img) & ~hair
    m |= nonskin(ol) & inbox(b)  # whatever the bald face has there, including under the bangs
    m = dil(m & inbox(b), 3) & inbox(b)
    patch_masks[part] = m

# Face: the bald head where skin shows (plus a margin under the hair), eyes and mouth blanked to skin
visible_skin = A & ~hair & ~horns & head_zone
face = (al > 0.5) & head_zone & ~horns_bald & (dil(visible_skin, 10) | patch_masks['EyeL'] | patch_masks['EyeR'] | patch_masks['Mouth'])
face &= ~dil(horns, 1) | visible_skin
face &= (yy > 100) & ~((yy < 150) & ((xx < 336) | (xx > 432)))
face_rgb = ol.copy()
blank = patch_masks['EyeL'] | patch_masks['EyeR'] | patch_masks['Mouth']
face_rgb[blank] = SKIN

# Tail: right of the sleeve / haori edge
edge_pts = [(0, 586), (520, 586), (527, 584), (540, 575), (550, 565), (560, 554), (566, 552), (1024, 552)]
ey = np.array([p[0] for p in edge_pts], float); ex = np.array([p[1] for p in edge_pts], float)
edge = np.interp(np.arange(H), ey, ex)[:, None]
tail = A & (xx > edge) & (yy > 230) & (yy < 700)
body = A & ~tail & ~(head_zone & (hair | horns | face | skull)) & ~hair & ~horns

# Under-fills, hidden at rest
tail_rgb = ob.copy(); tail_a = tail.astype(np.float32)
tail_under = A & ~tail & (xx > 528) & (xx <= edge) & (yy > 528) & (yy < 628)
tail_rgb[tail_under] = np.array([46., 44., 46.]); tail_a[tail_under] = 1
body_rgb = ob.copy(); body_a = body.astype(np.float32)
neck_under = (xx >= 365) & (xx <= 400) & (yy >= 196) & (yy < jaw + 1) & ~body
body_rgb[neck_under] = np.array([247., 212., 185.]); body_a[neck_under] = 1
back_rgb = np.where(hair[..., None], ob, HAIR_FILL); back_a = hull.astype(np.float32)

# Hair edges against the face are a blend of hair and skin. Unmix them: take the colour of the nearest
# pure hair pixel and turn the blend into transparency, so no pale fringe shows when the layers slide apart
warm = hair & ((ob[..., 0] - ob[..., 2]) > 22) & (ob.mean(2) > 80)
core = hair & ~warm
_, idx = cv2.distanceTransformWithLabels((~core).astype(np.uint8), cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
cy, cx = np.where(core)
lab_to = np.zeros(idx.max() + 1, np.int64); lab_to[idx[cy, cx]] = cy * W + cx
near = lab_to[idx].reshape(-1)
hair_col = ob.reshape(-1, 3)[near].reshape(H, W, 3)
d = hair_col - SKIN
t = np.clip(((ob - SKIN) * d).sum(2) / np.maximum((d * d).sum(2), 1), 0, 1)
hair_rgb = np.where(warm[..., None], hair_col, ob)
hair_a = np.where(warm, t, 1.0) * ab
back_rgb = np.where(warm[..., None], hair_col, back_rgb)

def feather(m, s=0.8):
    return cv2.GaussianBlur(m.astype(np.float32), (0, 0), s)

layers = {}
def add(name, rgb, a):
    layers[name] = (rgb, np.clip(a, 0, 1))

add('Tail', tail_rgb, tail_a * ab.clip(0, 1) + tail_under)
add('BackHair', back_rgb, back_a * np.where(hair, ab, 1))
add('Body', body_rgb, np.maximum(body_a * ab, neck_under))
add('Horns', ob, horns * ab)
add('Face', face_rgb, face * al)
add('Hair', hair_rgb, front_hair * hair_a)
for part in ['EyeL', 'EyeR', 'Mouth']:
    fa = feather(patch_masks[part]) * patch_masks[part]
    for vname, img in variants[part].items():
        add(part + ('' if vname == 'Normal' else vname), img, fa)

# Brush: tip down, scaled, floating on her right-hand side (viewer's left)
bo, ba = key(load('brush'))
ys, xs = np.where(ba > 0.5)
crop = np.dstack([bo, ba * 255])[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
crop = np.rot90(crop, 2)
img = Image.fromarray(np.clip(crop, 0, 255).astype(np.uint8), 'RGBA')
s = 470 / img.height
img = img.resize((round(img.width * s), round(img.height * s)), Image.LANCZOS)
bw, bh = img.size
arr = np.asarray(img).astype(np.float32)
fade = np.clip(np.arange(bh) / 90.0, 0, 1)[:, None]  # the cut shaft end dissolves
arr[..., 3] *= fade
bx, by = 120 - bw // 2, 330
brush_rgb = np.zeros((H, W, 3), np.float32); brush_a = np.zeros((H, W), np.float32)
brush_rgb[by:by + bh, bx:bx + bw] = arr[..., :3]; brush_a[by:by + bh, bx:bx + bw] = arr[..., 3] / 255
add('Brush', brush_rgb, brush_a)

# Save cropped layers and rects
os.makedirs('out', exist_ok=True)
rects = {}
pad = 2
for name, (rgb, a) in layers.items():
    ys, xs = np.where(a > 0.004)
    x0, y0 = max(0, xs.min() - pad), max(0, ys.min() - pad)
    x1, y1 = min(W, xs.max() + 1 + pad), min(H, ys.max() + 1 + pad)
    rgb_c = np.clip(rgb, 0, 255)[y0:y1, x0:x1].copy(); a_c = a[y0:y1, x0:x1]
    # bleed edge colours into the clear pixels, so filtering never blends in a stray colour
    solid = a_c > 0.5
    if solid.any() and (~solid).any():
        _, lab2 = cv2.distanceTransformWithLabels((~solid).astype(np.uint8), cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
        sy, sx = np.where(solid)
        to = np.zeros(lab2.max() + 1, np.int64); to[lab2[sy, sx]] = sy * rgb_c.shape[1] + sx
        src = to[lab2].reshape(-1)
        flat = rgb_c.reshape(-1, 3)
        clear = (a_c < 0.02).reshape(-1)
        flat[clear] = flat[src[clear]]
        rgb_c = flat.reshape(rgb_c.shape)
    rgba = np.dstack([rgb_c, a_c * 255]).astype(np.uint8)
    # keep colour under transparent edges so filtering doesn't darken them
    Image.fromarray(rgba, 'RGBA').save(f'out/Ryu2_{name}.png')
    rects[name] = [int(x0), int(y0), int(x1 - x0), int(y1 - y0)]

order = ['Tail', 'BackHair', 'Body', 'Horns', 'Face',
         'EyeL', 'EyeLHalf', 'EyeLClosed', 'EyeLHappy', 'EyeLWorried',
         'EyeR', 'EyeRHalf', 'EyeRClosed', 'EyeRHappy', 'EyeRWorried',
         'Mouth', 'MouthOpen', 'MouthGrin', 'MouthFrown', 'Hair', 'Brush']
marks = {
    'neck': [384, 238], 'faceCentre': [384, 178], 'faceRadius': [56], 'hip': [384, 560], 'feet': [384, 1005],
    'tailRoot': [560, 585], 'tailLength': [300], 'hand': [120, 565], 'floatingBrush': [1],
    'mouthCentre': [384, 215], 'lidL': [180], 'lidR': [180],
    'hairTop': [105], 'hairLength': [135], 'chestBottom': [430], 'chestSpan': [180], 'bodyCentreX': [384],
    'sleeveTop': [420], 'sleeveLength': [240], 'sleeveLeft': [300, 200], 'sleeveRight': [470, 570],
}
with open('out/rig.json', 'w') as f:
    f.write('{\n "size": [765, 1024],\n "landmarks": {\n')
    f.write(',\n'.join(f'  "{k}": {v}' for k, v in marks.items()))
    f.write('\n },\n "parts": {\n')
    f.write(',\n'.join(f'  "{k}": {rects[k]}' for k in order))
    f.write('\n }\n}\n')

# Preview: everything composited back in order, next to the base
comp = np.zeros((H, W, 3), np.float32); ca = np.zeros((H, W), np.float32)
for name in ['Tail', 'BackHair', 'Body', 'Horns', 'Face', 'EyeL', 'EyeR', 'Mouth', 'Hair', 'Brush']:
    rgb, a = layers[name]
    comp = rgb * a[..., None] + comp * (1 - a[..., None]); ca = a + ca * (1 - a)
np.save('masks.npy', {'hair': hair, 'front': front_hair, 'skull': skull, 'horns': horns, 'face': face, 'tail': tail})
pv = checker(np.dstack([comp, ca * 255]).astype(np.uint8))
Image.fromarray(pv).save('comp.png')
print(json.dumps(rects))
