# Adds KH2's faces to Station Mast-E-r's layouts.json: the HUD faces (inside obj/<model>.a.us) and the menu icons (menu/shopface/*.bin).
# Numbers and names only. Run: py -3 -I tools/add_faces.py tools/layouts.json <folder with original/ and remastered/, as OpenKH's extractor makes them>
# "slots" = the spots for a new face in the picture. HUD: Sora has three (normal, hurt, low HP), the others one. The middle of each spot is the middle of the
# round HP gauge: the .a.us file has the game's own 2D layout (SEQD: which part of the picture goes where on screen, 1 unit = 4 HD pixels). The lower edge is
# where the original face ends. Menu icons have no such layout there, so their spot is the original face's box.
# "also" = other game files with exactly the same picture; the mod gets a copy for each. "who" = whose face, for "put it on all of them".
import json, os, struct, sys
import numpy as np
path, game = sys.argv[1], sys.argv[2]

FORMS = [("", 8, ""), ("_BTLF", 4, "Valor Form"), ("_MAGF", 2, "Wisdom Form"), ("_KH1F", 9, "Limit Form"), ("_TRIF", 5, "Master Form"), ("_ULTF", 10, "Final Form"), ("_HTLF", 3, "Anti Form")]
WORLDS = [("P_EX100", ""), ("P_EX100_NM", "Halloween Town"), ("P_EX100_XM", "Christmas Town"), ("P_EX100_TR", "Space Paranoids"), ("P_EX100_WI", "Timeless River")]
huds = []  # file, texture, who, title, group, same picture elsewhere
for f, world in WORLDS:
    for tail, tex, form in FORMS:
        t = ", ".join(x for x in ("Sora", world, form) if x)
        huds.append((f + tail, tex, "Sora", t, "HUD: Sora" + (", " + world if world else ""), [("P_EX100_AL_CARPET", 8)] if f + tail == "P_EX100" else []))
huds[7:7] = [("P_EX120", 8, "Sora", "Sora, old clothes (start of the game)", "HUD: Sora", []), ("P_LM100", 0, "Sora", "Sora, Atlantica", "HUD: Sora", []), ("P_LK100", 5, "Sora", "Sora, Pride Lands", "HUD: Sora", [])]
R, D = "HUD: Riku, Roxas and guests", "HUD: Donald and Goofy"
for who, n, tex in (("Donald", "20", 6), ("Goofy", "30", 2)):
    for f, w in (("P_EX0" + n, ""), ("P_EX0" + n + "_NM", "Halloween Town"), ("P_EX0" + n + "_XM", "Christmas Town"), ("P_EX0" + n + "_TR", "Space Paranoids"), ("P_WI0" + n, "Timeless River"), ("P_LK0" + n, "Pride Lands")):
        huds.append((f, tex, who, who + (", " + w if w else ""), D, []))
huds += [
    ("P_EH000", 6, "Riku", "Riku", R, [("P_EH000_LAST", 6), ("P_EH000_SIDECAR", 0)]), ("P_EX110", 0, "Roxas", "Roxas", R, [("P_EX110_BTLF", 0)]),
    ("P_AL000", 2, "Aladdin", "Aladdin", R, []), ("P_HE000", 3, "Auron", "Auron", R, []), ("P_BB000", 6, "Beast", "Beast", R, []),
    ("P_CA000", 0, "Jack Sparrow", "Jack Sparrow", R, [("P_CA000_HUMAN", 0), ("P_CA000_HUMAN_LOW", 5), ("P_CA000_LOW", 5)]),
    ("P_NM000", 5, "Jack Skellington", "Jack Skellington", R, []), ("P_NM000_SANTA", 5, "Jack Skellington", "Jack Skellington, Sandy Claws", R, []),
    ("P_MU000", 4, "Mulan", "Mulan", R, []), ("P_MU010", 0, "Ping", "Ping", R, []), ("P_LK000", 8, "Simba", "Simba", R, []), ("P_TR000", 3, "Tron", "Tron", R, []),
    ("P_AL010", 21, "Genie", "Genie", R, []), ("P_EX330", 10, "Peter Pan", "Peter Pan", R, []),
]
menu = [  # file, who, title (read off a contact sheet)
    ("p_ex100", "Sora", "Sora"), ("p_ex120", "Sora", "Sora, old clothes (start of the game)"), ("p_ex100_10", "Sora", "Sora, Halloween Town"), ("p_xm100", "Sora", "Sora, Christmas Town"),
    ("p_ex100_20", "Sora", "Sora, Space Paranoids"), ("p_ex100_30", "Sora", "Sora, Timeless River"), ("p_lk100", "Sora", "Sora, Pride Lands"), ("p_ex110", "Roxas", "Roxas"),
    ("p_ex020", "Donald", "Donald"), ("p_ex020_10", "Donald", "Donald, Halloween Town"), ("p_xm020", "Donald", "Donald, Christmas Town"), ("p_ex020_20", "Donald", "Donald, Space Paranoids"),
    ("p_wi020", "Donald", "Donald, Timeless River"), ("p_lk020", "Donald", "Donald, Pride Lands"), ("p_lm020", "Donald", "Donald, Atlantica"),
    ("p_ex030", "Goofy", "Goofy"), ("p_ex030_10", "Goofy", "Goofy, Halloween Town"), ("p_xm030", "Goofy", "Goofy, Christmas Town"), ("p_ex030_20", "Goofy", "Goofy, Space Paranoids"),
    ("p_wi030", "Goofy", "Goofy, Timeless River"), ("p_lk030", "Goofy", "Goofy, Pride Lands"), ("p_lm030", "Goofy", "Goofy, Atlantica"),
    ("p_eh000", "Riku", "Riku"), ("p_al000", "Aladdin", "Aladdin"), ("p_he000", "Auron", "Auron"), ("p_bb000", "Beast", "Beast"), ("p_ca000", "Jack Sparrow", "Jack Sparrow"),
    ("p_nm000", "Jack Skellington", "Jack Skellington"), ("p_nm000_10", "Jack Skellington", "Jack Skellington, Sandy Claws"),
    ("p_mu000", "Mulan", "Mulan"), ("p_mu010", "Ping", "Ping"), ("p_lk000", "Simba", "Simba"), ("p_tr000", "Tron", "Tron"), ("p_ex330", "Peter Pan", "Peter Pan"),
]

def dds(asset, tex):
    d = open(os.path.join(game, "remastered", asset, f"-{tex}.dds"), "rb").read(); h, w = struct.unpack("<II", d[12:20])
    assert d[84:88] == b"\0\0\0\0" and struct.unpack("<I", d[88:92])[0] == 32 and struct.unpack("<I", d[28:32])[0] <= 1, asset
    return np.frombuffer(d, np.uint8, w * h * 4, 128).reshape(h, w, 4)

def layout(asset):      # the face's sprites and where they go on screen, in the order they sit in the picture
    d = open(os.path.join(game, "original", asset), "rb").read(); n = struct.unpack("<I", d[4:8])[0]
    for i in range(n):
        of, sz = struct.unpack("<II", d[24 + i * 16:32 + i * 16]); b = d[of:of + sz]
        if b[:4] != b"SEQD": continue
        (ns, os_), (np_, op) = struct.unpack("<II", b[8:16]), struct.unpack("<II", b[16:24])
        spr = [struct.unpack("<4i", b[os_ + k * 0x2C + 4:os_ + k * 0x2C + 20]) for k in range(ns)]; prt = [struct.unpack("<5i", b[op + k * 0x14:op + k * 0x14 + 20]) for k in range(np_)]
        return sorted({spr[q[4]]: q[:4] for q in prt}.items(), key=lambda x: (x[0][1] // 40, x[0][0]))
    raise SystemExit("no layout in " + asset)

def spots(a, asset, faces):
    solid = a[..., 3] > 8; out = []; big = faces == 3; seq = layout(asset)
    assert len(seq) == faces, (asset, seq)
    for (l, t, r, b), (pl, pt, pr, pb) in seq:
        l, t, r, b = l * 4, t * 4, min(r * 4, a.shape[1]), min(b * 4, a.shape[0]); rows = np.where(solid[t:b, l:r].any(1))[0]; low = t + int(rows[-1]) + 1
        cx = l + (r - l) * -pl / (pr - pl); want, tall = (131, 325) if big else (75, 150) if a.shape[1] == 192 else (110, 215)
        half = int(min(want, cx - l - 1, r - cx - 1)); top = max(t + 1, low - tall); out.append([round(cx) - half, top, 2 * half, low - top])
    return out

def box(a):
    ys, xs = np.where(a[..., 3] > 8); return [[int(xs.min()), int(ys.min()), int(xs.max() - xs.min()) + 1, int(ys.max() - ys.min()) + 1]]

data = [d for d in json.load(open(path, encoding="utf-8")) if d.get("kind") != "face"]
def add(id, asset, tex, who, title, group, faces, also, tone):
    a = dds(asset, tex); h, w = a.shape[:2]
    for f, t in also: assert np.array_equal(dds(f, t), a), (asset, f)
    e = {"id": id, "kind": "face", "asset": asset, "title": title, "group": group, "who": who, "width": w, "height": h,
         "pieces": [{"tex": tex, "x": 0, "y": 0, "w": w, "h": h}], "slots": spots(a, asset, faces) if asset.startswith("obj/") else box(a)}
    if also: e["also"] = [{"asset": f, "tex": t} for f, t in also]
    if tone: e["tone"] = tone
    data.append(e)
for f, tex, who, title, group, also in huds:
    tone = "dark" if f.endswith("_HTLF") else "grey" if "_WI" in f else ""
    add("hud-" + f.lower(), f"obj/{f}.a.us", tex, who, title, group, 3 if who in ("Sora", "Roxas") else 1, [(f"obj/{x}.a.us", t) for x, t in also], tone)
for f, who, title in menu:
    add("face-" + f, f"menu/shopface/{f}.bin", 0, who, title, "Menu faces", 1, [], "grey" if f in ("p_ex100_30", "p_wi020", "p_wi030") else "")
assert len({d["id"] for d in data}) == len(data)
text = json.dumps(data, indent=1); open(path, "w", encoding="utf-8", newline="\n").write(text)
print(len(data), "entries,", len(huds), "HUD,", len(menu), "menu")
