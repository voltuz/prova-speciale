# Prova Speciale

A PS1-inspired simcade rally game with five cars, the Lancia Stratos HF Group 4, the Lancia Delta HF Integrale Evoluzione Group A, the Subaru Impreza WRC98, the Peugeot 106 Rallye 1.3 Group A and the Alfa Romeo Giulia GTA 1300 Junior Group 2, on three tarmac and two gravel stages. Personal, non-commercial fan project; the brands in it belong to their owners, see [Licence and brands](#licence-and-brands).

- **Play:** double-click `play.bat`. It builds `build/Prova Speciale/Prova Speciale.exe` when something changed, then starts it. The exe also works on its own.
- **Update:** the finished game looks for a newer release at every start and fetches it under Settings, Updates. No account or other program is needed. Versions up to 0.27.0 still needed GitHub's command line tool; whoever has one of those without it downloads the [newest version](https://github.com/voltuz/prova-speciale/releases/latest) by hand once.
- **Check everything:** `sh check.sh` in Git Bash. Add `shots <folder>` to save pictures too.

## Modes
- **Time trial:** one stage against your ghost. **Rally:** all stages in a row. **Free drive:** any stage or the test area, no clock.
- Settings, best times and leaderboards are kept in `%APPDATA%/Prova Speciale`.

## Layout
- `sim/`: car physics in plain C#, no engine code
- `tests/`: physics tests, run without Godot
- `game/`: the Godot 4.8 project
- `game/data/stratos_gr4.json`, `delta_gra.json`, `impreza_wrc98.json`: the cars' numbers. Each one is marked as sourced or estimated; edit and restart to try changes.
- `game/data/stages/`: one file per stage. A stage is a list of road pieces (length, bend, gradient, width, roughness, what is on each side); the game builds land, scenery, spectators and pace notes from it.
- `game/textures/stage_*.png`: the photos in the stage menu, taken by the game itself (command in `CLAUDE.md`).
- `tools/paint_stage.py`: paints the road, ground, house and sign textures.
- `tools/build_stratos.py`: builds the car model. Rerun it in Blender after changing a shape (command at the top of the file).
- `tools/build_cockpit.py` and `tools/paint_dials.py`: build the cabin and draw its gauges.
- `tools/build_delta.py`, `build_delta_cockpit.py`, `paint_delta.py`, `paint_delta_dash.py`: the same for the Delta.
- `tools/build_impreza.py`, `build_impreza_cockpit.py`, `paint_impreza.py`, `paint_impreza_dash.py`: the same for the Impreza. Its measured surfaces are in `impreza_shape.py`; `match_photos.py` lays any of the three cars over its photos to compare. `delta_shape.py` and `stratos_shape.py` hold the measured surfaces of the other two, `shapekit.py` what they share.
- `tools/paint_livery.py`: draws the Stratos livery (needs Python with Pillow).
- `tools/paint_icon.py`: draws the app icon and start screen.
- `reference/`: photos and the FIA forms. Local only, never committed or shipped.

## Versions
The number lives in `game/project.godot` (`config/version`) and shows in the menu. Each version has an entry in `CHANGELOG.md` and a git tag such as `v0.0.1`. From 0.11.0 on, the finished game of each version is a release on GitHub, made with `sh tools/release.sh publish`.

## Licence and brands
This is a personal hobby project. It is free and not commercial. **I have no rights to the brands, names, logos and liveries in it**, such as Lancia, Martini, Alitalia, Subaru, 555, Peugeot, Pirelli and other manufacturers and sponsors. They belong to their owners, who have nothing to do with this project and have not approved it.

You may look at my own work and play the game privately; everything else needs my permission. The full text is in [`LICENSE.txt`](LICENSE.txt). Software and fonts by others keep their own licences, see [`THIRD-PARTY.txt`](THIRD-PARTY.txt). Rights owners who want something changed or removed can open an issue.
