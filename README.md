# RIDE 4 mod installers

C# source code of the Windows installers for three free RIDE 4 mods by Klaus The Jackal. The interface and the code comments are in Portuguese.

| Folder | Mod | Published file | SHA-256 of the .exe |
|---|---|---|---|
| `pilotagem-arcade` | [Pilotagem Arcade 1.0](https://www.nexusmods.com/ride4/mods/2) | `Instalador RIDE 4 Pilotagem Arcade.exe` | `CD1FA133C03690D54EA3556C61F47CFCD0E6457159E221844E793834D18852A4` |
| `nmax-160` | [Yamaha NMAX 160 ABS 1.3](https://www.nexusmods.com/ride4/mods/3) | `Instalador RIDE 4 NMAX 160.exe` | `9B4E52DE6FE8AAC5C395B4C9E75A810E658FF56F294B7E006F3025F009879E1F` |
| `zontes-350e` | [Zontes 350E 1.0](https://www.nexusmods.com/ride4/mods/4) | `Instalador RIDE 4 Zontes 350E.exe` | `1C4A7B7E061C57D487633B4CB5FAE09897CC4E45833768BFC21CE4A48C0E74DB` |

## What the installers do

1. Find the RIDE 4 folder by reading the Steam paths in the registry, or let the player pick it.
2. Read the game's `.pak` files and check their hashes. The original files are never changed.
3. Build one new `.pak` for the mod and place it in `ride4\Content\Paks`. Parts that are the same as in the game are copied from the player's own files, so the installer does not include the game's files.
4. Uninstall by deleting that `.pak`.

The two motorcycle installers also copy the save folder once before the first install, and look in the save to warn the player if the motorcycle is still in the garage before uninstalling.

Both motorcycles change the same game lists, and the game uses the ones in the Zontes `.pak`. When the Zontes is installed, the NMAX installer (1.3 and later) rewrites that `.pak` so its lists include the NMAX, and takes it out again on uninstall. The result is checked by SHA-256 and is identical to the file the Zontes installer builds. A Zontes version it does not know is left alone.

They run without administrator rights. They have no network code, do not write to the registry, do not start other programs and do not run in the background.

## How to build

You need Windows 10 or 11, 64-bit. The C# compiler that comes with Windows (.NET Framework 4) is enough.

1. Download the mod's zip and extract the `.exe`.
2. Open PowerShell in this folder and run, for example:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Mod zontes-350e -PublishedExe "C:\Downloads\Instalador RIDE 4 Zontes 350E.exe"
```

`-Mod` takes `pilotagem-arcade`, `nmax-160` or `zontes-350e`. The result goes to `build\<mod>`.

The images, the icon and the mod data (`pacote.bin`, `novos.bin` for the motorcycles and `zontes.bin` for the NMAX) are not in this repository because of their size and because the RIDE 4 logo belongs to Milestone. The script reads them from the published `.exe`, which it loads without running.

## How to compare with the published file

The script prints both hashes and the byte ranges that differ. This compiler writes the build time and a random id into every file, so the hashes never match. There should be exactly three small ranges: the build time, the random id, and the same id written as text. Everything else is identical.

## What the data files are

`pacote.bin` is the recipe: file names, expected hashes and a list of copy operations. `novos.bin` holds the bytes made for the mod (3D model, textures and tables), compressed with LZMA. `zontes.bin` (51 KB) is the recipe for changing the lists in the Zontes `.pak`. The code that reads them is in `Instalador.cs`, in the classes `Pacote`, `Lzma`, `Novos` and `Motor`. The tools used to create the 3D models are not included here.

Fan-made and not affiliated with Milestone, Yamaha or Zontes.
