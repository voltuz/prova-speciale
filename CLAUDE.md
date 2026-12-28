# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

PS1-inspired simcade rally game for Windows: Godot 4.8 (.NET build), C# on .NET 10, one car (Lancia Stratos HF Group 4). Personal project; real names and logos would need replacing or licensing before any public release.

## Commands

Run these in Git Bash from the repo root. `dotnet` and Godot may not be on PATH; `check.sh` finds both itself (override with `DOTNET` and `GODOT`).

```sh
sh check.sh                    # everything: build, physics tests, laps inside headless Godot, keyboard and menu checks. Exit 0 = all passed
sh check.sh shots <abs folder> # the same, plus pictures and a real-time sound check (opens two windows briefly)

dotnet build -v q game/RallyGame.sln           # the game
dotnet run -c Release --project tests          # physics tests only, under a second
dotnet run -c Release --project tests | grep "limiter"   # no test filter exists: all run, pick lines by name
```

`play.bat` is what the player uses: it exports `build/Rally Game/Rally Game.exe` (recipe in `game/export_presets.cfg`) if anything in `game/` or `sim/` is newer, then starts it. Exporting needs `windows_release_x86_64.exe` from the official 4.8 .NET export templates in `%APPDATA%/Godot/export_templates/4.8.stable.mono`. New data files outside Godot's import system must match `include_filter` in the recipe, or they are missing from the exe. The exe accepts the same switches as below.

Diagnostics in the test program (after `--`): `--brake`, `--assists`, `--trace` print handling measurements; `--map <stage> <csv>` dumps a route and its pace notes; `--wav <folder>` renders engine sounds.

The game itself, `<godot console exe> --path game -- <switches>`. Add `--headless --fixed-fps 60` before `--` to run faster than real time:

- `--check [--track <stage>] [--tyres gravel|tarmac] [--trace] [--shots <folder>] [--portraits]`: a scripted driver does a lap or stage. `--portraits` skips the lap and photographs the car and cabin.
- `--check-pad [--shots <folder>]` walks the whole menu with a pretend gamepad; with `--shots` it photographs every tab in each icon style.
- `--check-input` presses real keys and clicks the menu; `--check-switch` changes between stage and test area.
- `--check-ghost --track <stage>`: drives behind a ghost and fails if it flickers or shakes.
- `--check-remember <file>`, run four times with the same new file: camera and window must come back as they were left (needs a window).
- `--tour <folder> --track <stage> [--at 100,900] [--crowd 0-4]`: photographs a stage without driving it (needs a window, so not `--headless`).

Checks use default settings, stay muted and never touch the player's saved settings or best times. Without `--track` they use the test area; `--check-input` only works there.

### Generated assets

Models and textures come from scripts; edit the script, not the output. After regenerating, run Godot once with `--headless --import --path game`, or the game keeps using the old version.

```sh
blender -b --factory-startup -P tools/build_stratos.py -- [preview folder]   # body and wheel; also lists see-through holes
blender -b --factory-startup -P tools/build_cockpit.py                       # cabin, wheel, lever and game/data/cockpit.json
python tools/paint_livery.py   # also paint_dials.py, paint_stage.py, paint_icon.py; need Pillow and Windows fonts
```

## Architecture

**`sim/` has no engine code.** It holds everything that can be tested without Godot: `Vehicle` (tyres, suspension, drivetrain, driving helps), `SteeringFilter`, `EngineSound`, `StageRoute` and `StageLand`. `game/` and `tests/` both reference it. It uses `System.Numerics`; warnings are errors.

**Who owns what in the physics.** `Vehicle.Step` takes the body state, driver input and an `IGround`, and returns one force and one torque. It never moves the body. In the game, `PlayerCar` (a `RigidBody3D` with a custom integrator) integrates them at 240 Hz and answers raycasts through Jolt; in the tests, `Rig` does the same with a height function. A change to one integrator must be mirrored in the other or the tests stop describing the game. Wheels and drivetrain run 8 substeps inside each step.

**Conventions.** Metres, Godot axes: +X right, +Y up, -Z forward. Steering, yaw rate and slip angle are positive to the right. The car node's origin is the centre of gravity, while the models have the front axle at z = 0 and the ground at y = 0; `CarModel.Origin` converts.

**Car data.** `game/data/stratos_gr4.json` is a base car plus `setups` (tarmac, gravel) whose values are laid over it: tyres, springs, ride height and brakes change together. Every value is tagged `[S]` sourced from the FIA form, `[W]` published elsewhere or `[E]` estimate; keep the tags honest. Unknown keys throw. `stratos_road.json` exists only so tests can compare the physics with published road car figures. Changing tyres creates a new `Vehicle`, so never cache `PlayerCar.Sim`.

**Places to drive.** `Main` builds the scene in code (`main.tscn` is one node) and picks a `World` from `Settings.Track`: `TestArea` or `StageWorld`. `World` supplies surfaces by collider, start and reset poses, the road as points for the scripted driver, and `Refine`, which adds bumps and lost grip that the collision mesh is too coarse to hold.

**Stage pipeline.** `game/data/stages/<id>.json` lists road pieces like pace notes → `StageRoute` turns them into 2 m samples and derives the pace notes → `StageLand` computes ground height anywhere (hillsides, cliffs, river valleys) → `StageWorld` meshes land, road strip, barriers and bridges → `StageScenery` (same partial class) places village, trees, signs and people. Rivers are created where a piece has `bridge`. Ditches exist only in the road strip mesh; the land mesh ducks 3 m under that strip. So `StageLand.Height` is not the visible ground near the road: anything that stands on it must use `StageWorld.GroundHeight` or `Foot`, and the stage check drops a ray on every plant to prove it. `StageRun` handles countdown, splits, results and the ghost.

A new stage also needs its button in `Menu` and its name in the stage tests in `tests/Program.cs`. Signs with place names are painted in `paint_stage.py` and chosen by `townSign` and `topSign`. `theme` (alps or coast) picks ground, rock, plants, houses and horizon; `seaSide` and `seaBelow` add the sea; `wander`, `rolling`, `ease` and per-piece `tighten` make a road irregular. Changing the generator must not move existing roads, or saved best times and ghosts stop fitting: compare `--map` output before and after.

**Spectators** (`StageCrowd`): each person is built from random choices and merged into one mesh per 40 m tile. `BuildCrowd(level)` can be called again at any time; the stage check tests every level. `RoadCrowd` are the ones who stand in the road and run at the last second. Hard rule: nobody can ever be hit. The stage check sends a car aiming at them at three speeds and fails on any contact.

**Sound.** `EngineSound` synthesises everything sample by sample with pipe models, no recordings. `CarAudio` fills the buffer from its own thread; the game thread only sets the volatile inputs through `Vehicle.Feed`.

**Rendering.** The picture is 480 lines, scaled up. All materials go through `Textures`, whose shader wobbles vertices and warps textures. Vertex colours are the actual paint on `Textures.Plain` meshes (`MeshBuffer` converts them to linear) but only shading on textured ones. Faces are single-sided.

**Menu and hints.** Every menu line is a `MenuRow` that takes the focus as a whole; `Menu._Input` handles keyboard and gamepad itself, and `--check-pad` fails if a row ignores the accept button. On-screen hints must not name keys: write `{Handbrake}` or another action in a `Prompts.Text` / `PromptLabel` string and it draws the bound key or button for the device in use.

**Force feedback** goes through SDL3 on its own thread (`ForceFeedback`), because Godot only offers rumble. It has never been tested on a real wheel.

## Project rules

- No visible engine branding: own icon, start screen, window title, exe details, and user data in `%APPDATA%/Rally Game`.
- Every stage should have realistic road imperfections, changing road width and a varied mix of ditches, vegetation, rivers, bridges, poles, signs, mountains, cliffs and guard rails. Not all of them everywhere.
- Roads must not feel artificial. The player likes Passo del Falco but finds its curves too well defined, with no very small bends or twisty parts. Costa dei Corvi is the model to follow: radii that change within a bend, kinks and small bends of 10 to 40 m, twisty sequences without straights between them, uneven rhythm, and "straights" that wander a little. One constant-radius arc per long piece, as in Passo del Falco, is what to avoid.
- Current focus is tarmac stages and physics. Snow was removed on purpose.
- Braking must visibly load the front and be usable to swing the tail into a bend; tests guard this.
- `reference/` (photos, FIA form) is local only: never commit or ship it.
- Versions: bump `config/version` in `game/project.godot`, add a `CHANGELOG.md` entry, tag `vX.Y.Z` and push to the private GitHub repo.
