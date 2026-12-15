# Adds the KH2 party face icons (menu/shopface/*.bin, texture -0) to Station Mast-E-r's layouts.json. Numbers and names only.
import json, sys
path = sys.argv[1]
faces = [  # file, title, size (titles read off a contact sheet of Bard's own game)
    ("p_ex100", "Sora", 384), ("p_ex100_10", "Sora, Halloween Town", 192), ("p_ex100_20", "Sora, Space Paranoids", 384),
    ("p_ex100_30", "Sora, Timeless River", 384), ("p_lk100", "Sora, Pride Lands", 384), ("p_xm100", "Sora, Christmas Town", 384),
    ("p_ex120", "Sora (second copy)", 384), ("p_ex110", "Roxas", 384),
    ("p_ex020", "Donald", 384), ("p_ex020_10", "Donald, Halloween Town", 192), ("p_ex020_20", "Donald, Space Paranoids", 384),
    ("p_lk020", "Donald, Pride Lands", 384), ("p_lm020", "Donald, Atlantica", 192), ("p_wi020", "Donald, Timeless River", 384),
    ("p_xm020", "Donald, Christmas Town", 384),
    ("p_ex030", "Goofy", 384), ("p_ex030_10", "Goofy, Halloween Town", 192), ("p_ex030_20", "Goofy, Space Paranoids", 384),
    ("p_lk030", "Goofy, Pride Lands", 384), ("p_lm030", "Goofy, Atlantica", 192), ("p_wi030", "Goofy, Timeless River", 384),
    ("p_xm030", "Goofy, Christmas Town", 384),
    ("p_al000", "Aladdin", 384), ("p_bb000", "Beast", 384), ("p_ca000", "Jack Sparrow", 384), ("p_eh000", "Riku", 384),
    ("p_he000", "Auron", 384), ("p_lk000", "Simba", 384), ("p_mu000", "Ping", 384), ("p_mu010", "Mulan", 384),
    ("p_nm000", "Jack Skellington", 384), ("p_nm000_10", "Jack Skellington, Sandy Claws", 384), ("p_tr000", "Tron", 384),
    ("p_ex330", "Peter Pan", 256),
]
huds = [  # HUD face sheets inside the character's obj/<model>.a.us: file, texture number, title, w, h (normal / hurt / low HP)
    ("P_EX100", 8, "HUD faces: Sora", 1024, 512),
    ("P_EH000", 6, "HUD face: Riku", 192, 192),
    ("P_EH000_LAST", 6, "HUD face: Riku, final fight", 192, 192),
]
data = json.load(open(path, encoding="utf-8"))
data = [d for d in data if d.get("kind") != "face"]
for f, tex, t, w, h in huds:
    data.append({"id": "hud-" + f.lower(), "kind": "face", "asset": f"obj/{f}.a.us", "title": f"{t} ({f})",
                 "width": w, "height": h, "pieces": [{"tex": tex, "x": 0, "y": 0, "w": w, "h": h}]})
for f, t, s in faces:
    data.append({"id": "face-" + f, "kind": "face", "asset": f"menu/shopface/{f}.bin", "title": f"{t} ({f})",
                 "width": s, "height": s, "pieces": [{"tex": 0, "x": 0, "y": 0, "w": s, "h": s}]})
json.dump(data, open(path, "w", encoding="utf-8", newline="\n"), indent=1)
print(len(data), "entries")
