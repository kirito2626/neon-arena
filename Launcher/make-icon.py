import struct, math

S = 64
# pixel RGBA buffer
def make(size):
    px = []
    c = size / 2.0
    r_ring = size * 0.36
    w_ring = size * 0.085
    for y in range(size):
        for x in range(size):
            dx = (x + 0.5) - c
            dy = (y + 0.5) - c
            d = math.sqrt(dx*dx + dy*dy)
            # base: dark navy disc
            a = 0.0
            r,g,b = 0,0,0
            # outer glow ring
            ring = math.exp(-((d - r_ring) / w_ring) ** 2)
            inner = math.exp(-((d - r_ring * 0.55) / (w_ring * 0.45)) ** 2) * 0.85
            core = max(0.0, 1.0 - d / (size * 0.20))
            core = core ** 1.5
            # disc background
            disc = 0.0
            if d < size * 0.47:
                disc = 1.0
            if disc > 0:
                r,g,b = 8, 12, 26
                a = 1.0
            glow = min(1.0, ring * 1.0 + inner * 0.5)
            r = min(255, int(r + glow * 40 + core * 160))
            g = min(255, int(g + glow * 210 + core * 220))
            b = min(255, int(b + glow * 255 + core * 255))
            if disc == 0 and glow < 0.02:
                a = 0.0
            px.append((r,g,b,int(a*255)))
    return px

def bmp(px, size):
    # BITMAPINFOHEADER + data bottom-up BGRA, AND mask zeroed
    hdr = struct.pack('<IiiHHIIiiII', 40, size, size*2, 1, 32, 0, size*size*4, 0,0,0,0)
    rows = []
    for yy in range(size-1, -1, -1):
        row = bytearray()
        for xx in range(size):
            r,g,b,a = px[yy*size+xx]
            row += bytes((b,g,r,a))
        rows.append(bytes(row))
    mask = bytes(((size//8 + 3)//4*4 if False else ((size + 31)//32)*4) * size)
    return hdr + b''.join(rows) + mask

imgs = [(64, make(64)), (48, make(48)), (32, make(32)), (16, make(16))]
datas = [(sz, bmp(px, sz)) for sz,px in imgs]
# ICO header
out = struct.pack('<HHH', 0, 1, len(datas))
offset = 6 + 16*len(datas)
for sz, data in datas:
    out += struct.pack('<BBBBHHII', sz if sz < 256 else 0, sz if sz < 256 else 0, 0, 0, 1, 32, len(data), offset)
    offset += len(data)
for sz, data in datas:
    out += data
open(r'E:\game\Launcher\neon.ico','wb').write(out)
print('ico bytes', len(out))
