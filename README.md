# Station Mast-E-r

**Draw on Kingdom Hearts II's stained glass.** Station Mast-E-r takes a whole Dive to the Heart floor (or a window, or a
party member's face icon) out of **your own copy** of KH2, saves it as one big PNG for you to paint on in any paint
program, then cuts your drawing back into the game's textures and builds an OpenKH mod.

It reads your game, never changes it. No game files come with this program or live in this repo (the screenshots
below are just that: screenshots).

![Station Mast-E-r: the first station's floor, original on the left and the same floor with a pink heart and stars drawn on it on the right](docs/window.png)

![The picture list scrolled to the party faces: Sora's forms for Halloween Town, Space Paranoids, Timeless River and Pride Lands](docs/party-faces.png)

## You need
- **Kingdom Hearts HD 1.5+2.5 ReMIX** on PC (Steam).
- **OpenKH** set up for Kingdom Hearts II (the mod manager).
- The **.NET 10 Desktop Runtime** (x64) from Microsoft: <https://dotnet.microsoft.com/download/dotnet/10.0>
- Windows 10 or 11, 64-bit.

## Download
Grab **`Station-Mast-E-r-x.y.z.zip`** from the [latest release](../../releases/latest) (not "Source code"), unzip it
anywhere and open `app\Station Mast-E-r.exe`. It isn't code-signed, so Windows may say it doesn't know the program:
**More info**, then **Run anyway**.

## How to use it
1. **Get the glass from my game.** Reads the pictures out of your KH 1.5+2.5 install (only once, about half a minute).
2. Pick a floor or window on the left and press **Save picture to draw on**. Draw on that PNG in any paint program.
   Don't crop it or change its size. A see-through layer saved on its own works too.
3. **Drag the PNG onto the window.** You see before and after. Save again in your paint program and it updates by itself.
4. **Send to OpenKH** makes the mod and opens OpenKH. Pick Kingdom Hearts II, tick your mod, then Build and Run.

Changed your mind? Untick the mod in OpenKH, then Build and Run again.

### Your own picture as a face
Pick a HUD face or a menu face and drag any picture onto the window. It's fitted into the spot, a plain background is cut away
(a photo becomes a round cut-out) and it gets its own outline. For Sora and Roxas the hurt and low HP faces are made from it, or
pick three pictures: normal, hurt, low HP. The button **on all … Sora faces** does every form, world and menu icon at once.

Coming from 1.0? Press button 1 once, so the new faces are read from your game.

Tip: the original glass is fairly dark and the game lights it, so try a bright colour (pure white) early to see how
your colours come out.

## What you can paint
- **Station floors:** the Dive to the Heart stations (tt32, tt33 green/red/blue, tt34) and The World That Never Was (eh21).
  Every floor is a plain grid of 1024x1024 pieces that overlap by 8 pixels.
- **Windows** (DXT5 textures).
- **HUD faces**, the ones in the bottom right (64 pictures): Sora in every form and world, Donald, Goofy, Riku, Roxas and the guests.
  Not in it: King Mickey, Stitch and Chicken Little.
- **Menu faces** (`menu/shopface`, 34 icons): Sora and his world outfits, Donald, Goofy, the guest party members and Roxas.

Tested in-game: station floors, and Sora's and Riku's normal HUD faces. The other HUD faces (new in 1.1), the windows and the menu faces
pass the built-in self-test but haven't been seen in-game yet. Reports welcome!

## How it writes textures
- Only changed pixels are written (a difference over 2 of 255). Untouched pieces aren't in the mod at all.
- Headers, size, format, mip count and spare end bytes are copied from the original. Alpha is never touched on the glass; faces take
  the see-through part of your picture.
- Smaller mip levels get the shrunk *change* added on top, so undrawn areas stay exactly the same.
- DXT5 windows: only touched 4x4 blocks are re-encoded, colour half only.
- A saved picture read straight back = pixel-identical, and no textures change.
- The blue floor's corner piece is half size in the game, so drawings there come out a little softer.
- Layouts (where each piece sits) are in `tools/layouts.json`: numbers only, no game art.

## Build it yourself
.NET 10 SDK, then:

```
dotnet publish src -c Release -o app -p:DebugType=None
```

`app\Station Mast-E-r.exe --selftest` runs the self-test (needs the pictures from step 1).

The Python scripts in `tools/` are how the layouts were worked out (`mapmodel.py` reads the floor meshes from KH2's
`.map` models, `match.py` and `make_layouts.py` find the overlaps). They need numpy and Pillow, and your own extracted
KH2 files: set `KH2_EXTRACT` to that folder. You don't need them to use the program.

## Made by E-Dustries
A one-person studio that fixes old games, mods games and builds little tools like this one. Station Mast-E-r was made
for a friend who wanted to paint over KH2's stained glass.

Found a bug or want another texture added? [Open an issue](../../issues). Fixed it yourself? Awesome, fix it your way:
pull requests welcome, forks too.

The code is MIT licensed (see `LICENSE`). Kingdom Hearts belongs to Square Enix and Disney; this is a fan tool and
ships none of their files. You use it with your own copy of the game.
