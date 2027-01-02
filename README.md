<p align="center">
  <img src="docs/media/banner.webp" alt="Prova Speciale: a blue Subaru Impreza WRC98 trails dust across a Greek plateau" width="100%">
</p>

<p align="center">
  <b>A rally game that looks like 1998 and drives like a simulator that wants you to have fun.</b><br>
  Five historic rally cars, five stages on tarmac and gravel, an Italian co-driver, and crowds that jump out of the way at the last second.
</p>

<p align="center">
  <a href="https://github.com/voltuz/prova-speciale/releases/latest"><img src="https://img.shields.io/github/v/release/voltuz/prova-speciale?label=download&color=d2232a&style=for-the-badge" alt="Download the latest release"></a>
  <img src="https://img.shields.io/badge/Windows-64--bit-0b7a43?style=for-the-badge" alt="For 64-bit Windows">
  <img src="https://img.shields.io/badge/Godot%204.8-C%23-2b3a55?style=for-the-badge" alt="Made with Godot 4.8 and C#">
</p>

<p align="center">
  <a href="#play">Play</a> ·
  <a href="#the-cars">Cars</a> ·
  <a href="#the-stages">Stages</a> ·
  <a href="#what-is-in-it">Features</a> ·
  <a href="#controls">Controls</a> ·
  <a href="#build-it-yourself">Build it</a> ·
  <a href="CHANGELOG.md">Changelog</a> ·
  <a href="#licence-and-brands">Licence and brands</a>
</p>

<p align="center">
  <img src="docs/media/clip.webp" alt="Scenes from the game's own TV replays: gravel, a night stage full of flares, an Alpine village and a harbour town" width="720"><br>
  <sub>All of it comes from the game's own TV replays.</sub>
</p>

**Prova Speciale** is Italian for *special stage*. It is a free, non-commercial hobby project, inspired by the rally games of the first PlayStation.

## Play

1. Download the zip from the [latest release](https://github.com/voltuz/prova-speciale/releases/latest), about 100 MB.
2. Unpack it and start `Prova Speciale.exe`. Nothing needs to be installed.
3. The file is not signed, so Windows may ask the first time: choose *More info*, then *Run anyway*.

At every start the game looks for a newer version and can fetch it by itself, under *Settings, Updates*. Settings and best times are kept in `%APPDATA%\Prova Speciale`.

## The cars

| | Car | Power | Weight* | Drive | Difficulty |
|:-:|---|--:|--:|---|:-:|
| <img src="docs/media/car_gta.png" width="150" alt="Red Alfa Romeo GTA"> | **Alfa Romeo GTA 1300 Junior**<br>Group 2, 1969 | 158 hp | 950 kg | Rear, live axle | 6/10 |
| <img src="docs/media/car_stratos.png" width="150" alt="Lancia Stratos in green, white and red"> | **Lancia Stratos HF**<br>Group 4, 1974 | 266 hp | 1,060 kg | Rear, V6 behind the seats | 9/10 |
| <img src="docs/media/car_delta.png" width="150" alt="White Lancia Delta with stripes"> | **Lancia Delta HF Integrale Evoluzione**<br>Group A, 1992 | 330 hp | 1,280 kg | All four, turbo | 5/10 |
| <img src="docs/media/car_106.png" width="150" alt="White Peugeot 106 Rallye"> | **Peugeot 106 Rallye 1.3**<br>Group A, 1994 | 118 hp | 960 kg | Front | 3/10 |
| <img src="docs/media/car_impreza.png" width="150" alt="Blue Subaru Impreza"> | **Subaru Impreza WRC98**<br>World Rally Car, 1998 | 300 hp | 1,410 kg | All four, active differentials, anti-lag | 4/10 |
| <img src="docs/media/car_xsara.png" width="150" alt="Red and white Citroën Xsara"> | **Citroën Xsara Kit Car**<br>Kit Car (F2), 1999 | 280 hp | 1,135 kg | Front, sequential gearbox | 4/10 |

<sub>* with crew and fuel</sub>

Bodies and cabins were built after photos of real cars, and much of the technical data comes from their FIA forms. Every number in a car file says whether it is sourced, estimated or changed for the game.

<p align="center">
  <img src="docs/media/showroom.webp" alt="The showroom with the red Alfa Romeo GTA and its technical data" width="49%">
  <img src="docs/media/cabin.webp" alt="View from the driver's seat of the Delta, with spectators on both sides" width="49%">
</p>

In the showroom you can look round each car, sit in it, start the engine and read its story.

## The stages

| Stage | Surface | Length | Bends | Difficulty |
|---|---|--:|--:|:-:|
| <img src="docs/media/stage_ps1.webp" width="420" alt="Cliff road in the Alps"><br>**PS1 Passo del Falco**<br>Alpine pass: river valley, village, forest climb, four hairpins and a cliff road | Tarmac | 3.9 km | 25 | 3/10 |
| <img src="docs/media/stage_ps2.webp" width="420" alt="Coast road above the sea"><br>**PS2 Costa dei Corvi**<br>Old coast road, very twisty: cliffs above the sea, a fishing village and olive terraces | Tarmac | 4.0 km | 77 | 5/10 |
| <img src="docs/media/stage_ps3.webp" width="420" alt="Chestnut wood in October"><br>**PS3 Colle della Ronda**<br>Ligurian hills in October: olive terraces, a stone village, chestnut woods and a high pass | Tarmac | 8.0 km | 140 | 7/10 |
| <img src="docs/media/stage_ps4.webp" width="420" alt="Gravel road along a limestone cliff"><br>**PS4 Aetorachi**<br>Mountains of central Greece: firs, a bare plateau, a stream, a rocky drop and a red mine road | Gravel | 7.3 km | 105 | 9/10 |
| <img src="docs/media/stage_ps5.webp" width="420" alt="Gravel road above the Gulf of Corinth"><br>**PS5 Xeropetra**<br>Above the Gulf of Corinth: olive groves, bare rock, a fast ridge over the sea and a dry riverbed | Gravel | 6.9 km | 103 | 8/10 |

<p align="center"><img src="docs/media/menu_stages.webp" alt="Choosing a stage in the menu, with its map, height profile and difficulty" width="75%"></p>

All stages are invented. Drive one against the clock and your own ghost in a **time trial**, all five in a row as a **rally**, or go anywhere without a clock in **free drive**.

## What is in it

### Driving

<img src="docs/media/drive_gravel.webp" alt="The Impreza on red gravel between dry stone walls, with pace notes, speed and time on screen" width="100%">

- **Physics of its own**, calculated 240 times a second: tyres that depend on load and surface, suspension worked out from its real pivots, differentials, turbo lag and anti-lag.
- **Slides you can hold.** The cars behave like the real ones, with a little realism given up where it makes them more fun.
- **Gamepad first**, with full support for keyboard and steering wheels: force feedback, clutch pedal and H-shifter.
- **Help if you want it:** ABS, traction control, stability control, automatic gears and clutch, each of them optional.

### The co-driver

<p align="center"><img src="docs/media/pace_notes.png" alt="Ten pace note pictures, from hairpins with rocks outside to a ford, a jump and a bridge" width="100%"></p>

He reads real pace notes in Italian, timed to your own speed: how fast a bend is, where it tightens, where you may cut, and *"Frena!"* where you had better brake. The pictures at the top of the screen show exactly what he reads, with the metres between the bends. His voice is made with speech synthesis.

### Any hour of the day

<p align="center">
  <img src="docs/media/drive_sunset.webp" alt="The Stratos on the coast road as the sun goes down over the sea" width="49%">
  <img src="docs/media/drive_night.webp" alt="The Delta at night, lit red by a spectator's flare" width="49%">
</p>

You choose when to start. Sun, moon and stars stand where they really would at that place, date and hour, and at night you drive by your headlights. In a rally the day goes on from stage to stage.

### Spectators

<p align="center">
  <img src="docs/media/crowd_night.webp" alt="The Stratos drives through a dense crowd at night" width="49%">
  <img src="docs/media/crowd_day.webp" alt="A television crew on a bank films the Impreza on gravel" width="49%">
</p>

From nobody at all to **Group B**, with up to 35,000 people along a stage who fill the road and open just in front of your car. They wave flags, take photos with flash and light flares, which colour everything around them. Nobody can ever be hit.

### Sound and replays

- **Every engine is synthesised** while you drive, without recordings: the V6, the uneven boxer, the howling twin cam, the bangs and flames from the exhaust.
- **TV replays** of every run, with cameramen who follow the car and zoom, and an editor who picks the shots.

### That late nineties look

The picture has 480 lines, scaled up without smoothing. Wobbling corners, warped textures and dithering are as on the first PlayStation, and you can turn each of the three down or off.

## Controls

These are the defaults. Everything can be changed under *Settings, Controls*.

| | Gamepad (Xbox) | Gamepad (PlayStation) | Keyboard |
|---|---|---|---|
| Throttle, brake | RT, LT | R2, L2 | Up, Down or W, S |
| Steer | Left stick | Left stick | Left, Right or A, D |
| Handbrake | A | Cross | Space |
| Gear up, down | RB, LB | R1, L1 | E, Q |
| Clutch | Left stick pressed | L3 | Shift |
| Camera | Y | Triangle | C |
| Look back | X | Square | B |
| Headlights | D-pad down | D-pad down | L |
| Put the car back on the road | View | Create / Share | R |
| Menu | Menu | Options | Esc |

Hold the handbrake at the start line to begin the countdown. Without automatic clutch, hold the clutch as well.

## Build it yourself

You need Windows, [Godot 4.8 (.NET build)](https://godotengine.org/download) with its export templates, and the .NET 10 SDK.

```sh
play.bat                    # builds the game if something changed, then starts it
sh check.sh                 # every automatic check, in Git Bash: physics, laps in all cars, menus
sh check.sh shots <folder>  # the same, and saves pictures
```

<details>
<summary><b>What is where</b></summary>

- `sim/`: car physics, sound, pace notes and stages in plain C#, without engine code
- `tests/`: physics tests, run without Godot
- `game/`: the Godot project
- `game/data/`: one file per car. Each number is marked as sourced, estimated or changed for the game; edit it and restart to try changes.
- `game/data/stages/`: one file per stage. A stage is a list of road pieces (length, bend, gradient, width, roughness, what is on each side); the game builds land, scenery, spectators and pace notes from it.
- `tools/`: Blender and Python scripts that make the car models, cabins, liveries, signs and the co-driver's recordings
- `docs/media/`: the pictures on this page, all taken in the game
- [`CLAUDE.md`](CLAUDE.md): how everything works inside, with all commands

The version number lives in `game/project.godot` and shows in the menu. Every version has an entry in the [changelog](CHANGELOG.md) and a git tag, and since 0.11.0 the finished game is a [release](https://github.com/voltuz/prova-speciale/releases), made with `sh tools/release.sh publish`.

</details>

## Licence and brands

This is a personal hobby project. It is free and not commercial. **I have no rights to the brands, names, logos and liveries in it**, such as Alfa Romeo, Lancia, Martini, Alitalia, Subaru, 555, Peugeot, Citroën, Total, Shell, Michelin, Pirelli and other manufacturers and sponsors. They belong to their owners, who have nothing to do with this project and have not approved it. The same goes for Sony, whose PlayStation inspired the look.

You may look at my own work and play the game privately; everything else needs my permission. The full text is in [`LICENSE.txt`](LICENSE.txt). Software and fonts by others keep their own licences, see [`THIRD-PARTY.txt`](THIRD-PARTY.txt). Rights owners who want something changed or removed can [open an issue](https://github.com/voltuz/prova-speciale/issues).
