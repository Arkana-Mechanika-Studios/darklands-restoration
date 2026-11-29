"""Writes GridTest8.ttf: a pixel face on an 8-pixel grid for the tests of plan 16a (CJK pixel fonts in language packs).

Our own, generated: no glyph is drawn from any real font. Each character is a block pattern made from its code point, so the
tests can tell glyphs apart and measure them; nothing in it is meant to be read. At "size": 8 every font unit square is one game
pixel (units per em 800, a pixel 100 units; ascent 700, descent 100: a line 8 high, the glyphs' ink 7 high above the baseline).

  Half width (4 px advance, ink 3 x 6): the printable ASCII letters, digits and signs.
  Full width (8 px advance, ink 7 x 7): U+4E00..U+4E7F (a block of Han code points), U+3000 (the ideographic space, no ink),
  U+FF08 / U+FF09 (full-width brackets, their ink at the cell's right / left like a CJK face's), U+FF1A (the full-width colon).

Usage: python -I -B tools/fonts/grid_test_font.py <out.ttf>
"""
import struct
import sys

UNIT = 100           # font units a game pixel
EM = 8 * UNIT        # units per em: the 8-pixel grid
ASCENT, DESCENT = 7 * UNIT, UNIT


def bits(code, n):
    """A repeatable pattern of n bits from a code point (an xorshift of it)."""
    x = (code * 2654435761) & 0xFFFFFFFF or 1
    out = []
    for _ in range(n):
        x ^= (x << 13) & 0xFFFFFFFF
        x ^= x >> 17
        x ^= (x << 5) & 0xFFFFFFFF
        out.append(x & 1)
    return out


def half(code):
    """A half-width glyph: 3 x 6 pixels (rows 1..6 from the top), a column always set so each one has ink."""
    b = bits(code, 18)
    rows = [[b[r * 3 + c] for c in range(3)] for r in range(6)]
    for r in range(6):
        rows[r][0] = 1 if r in (0, 5) or rows[r][0] else rows[r][0]
    return [[0, 0, 0]] + rows, 4


def full(code):
    """A full-width glyph: 7 x 7 pixels, a frame with a pattern inside (rows 0..6 from the top)."""
    b = bits(code, 25)
    rows = [[0] * 7 for _ in range(7)]
    for i in range(7):
        rows[0][i] = rows[6][i] = rows[i][0] = rows[i][6] = 1
    for r in range(5):
        for c in range(5):
            rows[r + 1][c + 1] = b[r * 5 + c]
    return rows, 8


def bracket(opening):
    """A full-width bracket: its ink at the right of the cell for "(" and the left for ")", as a CJK face draws them."""
    rows = [[0] * 7 for _ in range(7)]
    col = 5 if opening else 1
    for r in range(7):
        rows[r][col] = 1
    rows[0][col + (1 if opening else -1)] = rows[6][col + (1 if opening else -1)] = 1
    return rows, 8


def colon():
    rows = [[0] * 7 for _ in range(7)]
    rows[2][3] = rows[5][3] = 1
    return rows, 8


def glyph_data(rows, top_row):
    """A simple glyph: each run of set pixels in a row a rectangle (clockwise), its row's top at top_row pixels above the baseline."""
    contours = []
    for r, row in enumerate(rows):
        c = 0
        while c < len(row):
            if row[c]:
                start = c
                while c < len(row) and row[c]:
                    c += 1
                y1 = (top_row - r) * UNIT
                y0 = y1 - UNIT
                x0, x1 = start * UNIT, c * UNIT
                contours.append([(x0, y0), (x0, y1), (x1, y1), (x1, y0)])
            else:
                c += 1
    if not contours:
        return b'', (0, 0, 0, 0), 0, 0
    pts = [p for cnt in contours for p in cnt]
    xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    box = (min(xs), min(ys), max(xs), max(ys))
    out = struct.pack('>hhhhh', len(contours), *box)
    end = -1
    for cnt in contours:
        end += len(cnt)
        out += struct.pack('>H', end)
    out += struct.pack('>H', 0)              # no instructions
    out += bytes([1]) * len(pts)            # every point on the curve, coordinates as 16-bit deltas
    px = py = 0
    xd, yd = b'', b''
    for x, y in pts:
        xd += struct.pack('>h', x - px)
        yd += struct.pack('>h', y - py)
        px, py = x, y
    out += xd + yd
    if len(out) % 2:
        out += b'\0'
    return out, box, len(pts), len(contours)


def build():
    codes = []
    shapes = {}
    for code in range(0x21, 0x7F):
        shapes[code] = (half(code), 7)
    for code in range(0x4E00, 0x4E80):
        shapes[code] = (full(code), 7)
    shapes[0xFF08] = (bracket(True), 7)
    shapes[0xFF09] = (bracket(False), 7)
    shapes[0xFF1A] = (colon(), 7)
    blank = {0x20: 4, 0x3000: 8}
    codes = sorted(list(shapes) + list(blank))
    glyphs = [(b'', (0, 0, 0, 0), 0, 0, 4 * UNIT)]   # .notdef: empty, half width
    for code in codes:
        if code in blank:
            glyphs.append((b'', (0, 0, 0, 0), 0, 0, blank[code] * UNIT))
        else:
            (rows, advance), top = shapes[code]
            data, box, points, contours = glyph_data(rows, top)
            glyphs.append((data, box, points, contours, advance * UNIT))
    return codes, glyphs


def cmap(codes):
    # format 4: one segment for each run of consecutive codes (their glyphs consecutive too), then the 0xFFFF end
    runs = []
    gid = 1
    for code in codes:
        if runs and runs[-1][1] == code - 1:
            runs[-1][1] = code
        else:
            runs.append([code, code, gid])
        gid += 1
    segs = [(a, b, (g - a) & 0xFFFF) for a, b, g in runs] + [(0xFFFF, 0xFFFF, 1)]
    n = len(segs)
    search = 2 ** (n.bit_length() - 1) * 2
    sub = struct.pack('>HHHHHHH', 4, 0, 0, n * 2, search, (search // 2).bit_length() - 1, n * 2 - search)
    sub += b''.join(struct.pack('>H', s[1]) for s in segs) + b'\0\0'
    sub += b''.join(struct.pack('>H', s[0]) for s in segs)
    sub += b''.join(struct.pack('>H', s[2]) for s in segs)
    sub += b'\0\0' * n
    sub = sub[:2] + struct.pack('>H', len(sub)) + sub[4:]
    return struct.pack('>HHHHI', 0, 1, 3, 1, 12) + sub


def name_table():
    names = {1: 'GridTest8', 2: 'Regular', 3: 'GridTest8 Regular', 4: 'GridTest8 Regular', 6: 'GridTest8-Regular',
             0: 'Generated for the Darklands Restoration tests (plan 16a); no glyph from any other font'}
    recs, data = [], b''
    for nid in sorted(names):
        s = names[nid].encode('utf-16-be')
        recs.append(struct.pack('>HHHHHH', 3, 1, 0x409, nid, len(s), len(data)))
        data += s
    return struct.pack('>HHH', 0, len(recs), 6 + 12 * len(recs)) + b''.join(recs) + data


def checksum(data):
    data += b'\0' * (-len(data) % 4)
    return sum(struct.unpack('>%dI' % (len(data) // 4), data)) & 0xFFFFFFFF


def main(out):
    codes, glyphs = build()
    n = len(glyphs)
    glyf, loca = b'', []
    for g in glyphs:
        loca.append(len(glyf))
        glyf += g[0]
    loca.append(len(glyf))
    xmin = min((g[1][0] for g in glyphs if g[0]), default=0)
    xmax = max((g[1][2] for g in glyphs if g[0]), default=0)
    ymin = min((g[1][1] for g in glyphs if g[0]), default=0)
    ymax = max((g[1][3] for g in glyphs if g[0]), default=0)
    tables = {
        b'head': struct.pack('>IIIIHHqqhhhhHHhhh', 0x00010000, 0x00010000, 0, 0x5F0F3CF5, 0x000B, EM, 0, 0,
                             xmin, ymin, xmax, ymax, 0, 8, 2, 1, 0),
        b'hhea': struct.pack('>IhhhHhhhhhhhhhhhH', 0x00010000, ASCENT, -DESCENT, 0, 8 * UNIT, 0, 0, xmax, 1, 0, 0,
                             0, 0, 0, 0, 0, n),
        b'maxp': struct.pack('>IHHHHHHHHHHHHHH', 0x00010000, n, max(g[2] for g in glyphs), max(g[3] for g in glyphs),
                             0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0),
        b'OS/2': struct.pack('>HhHHH' + 'h' * 11 + '10sIIII4sHHHhhhHHII', 1, 600, 400, 5, 0, 400, 400, 0, 0, 400, 400, 0,
                             400, 50, 300, 0, b'\0' * 10, 0, 0, 0, 0, b'NONE', 0x40, min(codes), min(max(codes), 0xFFFF),
                             ASCENT, -DESCENT, 0, ASCENT, DESCENT, 1, 0),
        b'hmtx': b''.join(struct.pack('>Hh', g[4], g[1][0]) for g in glyphs),
        b'cmap': cmap(codes),
        b'loca': b''.join(struct.pack('>I', o) for o in loca),
        b'glyf': glyf,
        b'name': name_table(),
        b'post': struct.pack('>IIhhIIIII', 0x00030000, 0, -UNIT, UNIT // 2, 1, 0, 0, 0, 0),
    }
    tags = sorted(tables)
    count = len(tags)
    search = 2 ** (count.bit_length() - 1)
    header = struct.pack('>IHHHH', 0x00010000, count, search * 16, search.bit_length() - 1, count * 16 - search * 16)
    offset = 12 + 16 * count
    directory, body = b'', b''
    for tag in tags:
        data = tables[tag]
        directory += struct.pack('>4sIII', tag, checksum(data), offset + len(body), len(data))
        body += data + b'\0' * (-len(data) % 4)
    font = bytearray(header + directory + body)
    # head's checkSumAdjustment: 0xB1B0AFBA minus the whole file's sum
    head_at = 12 + 16 * tags.index(b'head')
    head_offset = struct.unpack('>I', font[head_at + 8:head_at + 12])[0]
    struct.pack_into('>I', font, head_offset + 8, (0xB1B0AFBA - checksum(bytes(font))) & 0xFFFFFFFF)
    open(out, 'wb').write(bytes(font))
    print(f'{out}: {n} glyphs, {len(font)} bytes')


if __name__ == '__main__':
    main(sys.argv[1])
