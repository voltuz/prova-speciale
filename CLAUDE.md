# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

**Prova Speciale**, a PS1-inspired simcade rally game for Windows: Godot 4.8 (.NET build), C# on .NET 10, two cars (Lancia Stratos HF Group 4, and Lancia Delta HF Integrale Evoluzione Group A with four-wheel drive and turbo). Personal project; real names and logos would need replacing or licensing before any public release.

## Commands

Run these in Git Bash from the repo root. `dotnet` and Godot may not be on PATH; `check.sh` finds both itself (override with `DOTNET` and `GODOT`).

```sh
sh check.sh                    # everything: build, physics tests, laps inside headless Godot, keyboard and menu checks. Exit 0 = all passed
sh check.sh shots <abs folder> # the same, plus pictures and a real-time sound check (opens two windows briefly)

dotnet build -v q game/RallyGame.sln           # the game
dotnet run -c Release --project tests          # physics tests only, under a second
dotnet run -c Release --project tests | grep "limiter"   # no test filter exists: all run, pick lines by name
```

`play.bat` is what the player uses: it exports `build/Prova Speciale/Prova Speciale.exe` (recipe in `game/export_presets.cfg`) if anything in `game/` or `sim/` is newer, then starts it. Exporting needs `windows_release_x86_64.exe` from the official 4.8 .NET export templates in `%APPDATA%/Godot/export_templates/4.8.stable.mono`. New data files outside Godot's import system must match `include_filter` in the recipe, or they are missing from the exe. The exe accepts the same switches as below.

Diagnostics in the test program (after `--`; put `--car delta_gra` first to measure the Delta): `--brake`, `--assists`, `--trace` print handling measurements; `--map <stage> <csv>` dumps a route and its pace notes; `--wav <folder>` renders engine sounds.

The game itself, `<godot console exe> --path game -- <switches>`. Add `--headless --fixed-fps 60` before `--` to run faster than real time:

- `--check [--track <stage>] [--tyres gravel|tarmac] [--trace] [--shots <folder>] [--portraits]`: a scripted driver does a lap or stage. `--portraits` skips the lap and photographs the car and cabin.
- `--check --track <stage> --replay [--shots <folder>] [--wav <file>] [--tape <file>]`: after the drive, watches the whole TV replay and measures it (car in the picture, bends shown, clear views, smooth panning). `--shots` photographs every shot, `--wav` writes its soundtrack. `--tape` keeps the drive in that file and, once it exists, skips the drive: use it to tune cameras or sound in seconds. Delete the file after changing `CarMoment`.
- `--check-pad [--shots <folder>]` walks the whole menu with a pretend gamepad; with `--shots` it photographs every tab in each icon style.
- `--check-input` presses real keys and clicks the menu; `--check-switch [--track <stage>]` changes between stage and test area and times the loading.
- `--check-menu <empty folder> [--shots <folder>]`: plays through the main menu, every mode, a finished stage and rally with a pretend gamepad. All saved files go to that folder.
- `--check-ghost --track <stage>`: drives behind a ghost and fails if it flickers or shakes.
- `--check-remember <file>`, run four times with the same new file: camera and window must come back as they were left (needs a window).
- `--tour <folder> --track <stage> [--at 100,900] [--crowd 0-4]`: photographs a stage without driving it (needs a window, so not `--headless`).

- `--photo <folder> --track <stage> --at 330/12/a,2500/20.5/b`: takes the wide photos of a stage for the menus (metres, hour, view: a behind, b front, c high). Start it with `--resolution 2294x960` before `--`, copy the results to `game/textures/stage_<id>_1.png` and so on (the first is the most typical, the last a dark one), import, then set lossy compression and mipmaps in their `.import` files as in the others and import again.
- `--photo-cars <folder>`: takes `car_<id>.png`, each car alone on nothing, for cards and leaderboards.
- `--hour 21.5` with any of these sets the local time (default 11:00). `--tour <folder> --track <stage> --at 100,900 --hours 12,21,23.5` photographs places at several hours from behind the car and from the driver's seat, then sun and moon, and prints frame rates and how bright the road is 20 to 90 m ahead.
- `--car delta` with any of these drives the Delta; without it, checks use the Stratos.
- `--track <stage>` on its own skips the main menu and starts a time trial with the player's settings.

Checks use default settings, stay muted and never touch the player's saved settings or best times. Without `--track` they use the test area; `--check-input` only works there.

### Generated assets

Models and textures come from scripts; edit the script, not the output. After regenerating, run Godot once with `--headless --import --path game`, or the game keeps using the old version.

```sh
blender -b --factory-startup -P tools/build_stratos.py -- [preview folder]   # body and wheel; also lists see-through holes
blender -b --factory-startup -P tools/build_cockpit.py                       # cabin, wheel, lever and game/data/cockpit.json
blender -b --factory-startup -P tools/build_delta.py -- [preview folder]     # Delta body and wheel
blender -b --factory-startup -P tools/build_delta_cockpit.py                 # Delta cabin and game/data/cockpit_delta.json
python tools/speak_notes.py    # co-driver, Qwen3-TTS; steps and requirements are at the top of the file
python tools/paint_livery.py   # Stratos; paint_delta.py and paint_delta_dash.py for the Delta; also paint_dials.py, paint_stage.py, paint_icon.py (icon, start screen, menu logo); need Pillow and Windows fonts
```

The Delta scripts end with checks: `HOLES` (seen from outside), `GAPS` (from the driver's seat the world may only show through glass, must be 0) and `FLICKER` (two surfaces in the same place, must be 0). `body().shell` in `build_delta.py` lists the panels that get an inner side in the cabin, so build the cabin again after changing the body. Blender is version 4.5, usually in `C:/Program Files/Blender Foundation/Blender 4.5`.

## Architecture

**`sim/` has no engine code.** It holds everything that can be tested without Godot: `Vehicle` (tyres, suspension, drivetrain, driving helps), `SteeringFilter`, `EngineSound`, `StageRoute` and `StageLand`. `game/` and `tests/` both reference it. It uses `System.Numerics`; warnings are errors.

**Who owns what in the physics.** `Vehicle.Step` takes the body state, driver input and an `IGround`, and returns one force and one torque. It never moves the body. In the game, `PlayerCar` (a `RigidBody3D` with a custom integrator) integrates them at 240 Hz and answers raycasts through Jolt; in the tests, `Rig` does the same with a height function. A change to one integrator must be mirrored in the other or the tests stop describing the game. Wheels and drivetrain run 8 substeps inside each step.

**Conventions.** Metres, Godot axes: +X right, +Y up, -Z forward. Steering, yaw rate and slip angle are positive to the right. The car node's origin is the centre of gravity, while the models have the front axle at z = 0 and the ground at y = 0; `CarModel.Origin` converts.

**Cars.** `Cars.All` (`Cars.cs`) lists the cars with their models, livery, dials, collision boxes, gear gate and colours; `PlayerCar.Info`, `Session.Car` and `Settings.Car` carry the choice. A new car needs an entry there, a data file, body, wheel and cabin scripts, a livery, and an engine in `EngineSound`. In `Vehicle`, a `frontShare` above 0 switches to `DriveAll` (centre, front and rear differential) and `torqueOffBoost` switches the turbo on; the rear-drive path is separate on purpose, so the Stratos stays exactly as it was. The first car in the list owns the old file names and any saved result without a car.

**Car data.** `game/data/stratos_gr4.json` and `delta_gra.json` each hold a base car plus `setups` (tarmac, gravel) whose values are laid over it: tyres, springs, ride height and brakes change together. Every value is tagged `[S]` sourced from the FIA form, `[W]` published elsewhere or `[E]` estimate; keep the tags honest. Unknown keys throw. `stratos_road.json` exists only so tests can compare the physics with published road car figures. Changing tyres creates a new `Vehicle`, so never cache `PlayerCar.Sim`. The Stratos's handbrake works through a cable (`handbrakeSlack`, `handbrakeCurve`, `handbrakeLag`), the Delta's is hydraulic and direct; the player asked for that difference.

**From menu to stage.** `Main` builds the scene in code (`main.tscn` is one node). The static `Main._next` (a `Session`: mode, track, tyres) says what to build: null is the main menu (`FrontEnd` in front of a `Showroom`), anything else a drive. `Main.Load` sets it and reloads the scene; the `Rally` under way survives in a static too. In the main menu `_world`, `_car`, `_hud` and `_run` are null, and in free drive `_run` is null.

**Places to drive.** `Main` picks a `World` from the session: `TestArea` or `StageWorld`. `World` supplies surfaces by collider, start and reset poses, the road as points for the scripted driver, and `Refine`, which adds bumps and lost grip that the collision mesh is too coarse to hold.

**Day and night.** `sim/Daylight.cs` (no engine code) turns place, date and hour into directions of sun, moon and stars and into all colours and strengths; tests hold it to tables of the US Naval Observatory. `SkyLight` owns the clock (`Hour`, real time, may pass 24) and puts it on screen: environment, `sky.gdshader`, one directional light that is first sun, then moon, and global shader values (`scene_light`, `haze_light`, `key_dir`, `key_light`, `windows_lit`, `lamps_lit`) for whatever is drawn unshaded. Anything new that is unshaded must use `scene_light`, or it glows at night. `World.Horizon` hides the sun behind hills. `World.Dark` (0 to 1) is what lamps, windows and night sounds follow. The player decided: real time only, no effect on grip, one leaderboard for all hours, rally stages `Rally.Apart` hours apart. `date`, `latitude`, `longitude` and `north` in a stage file set its sky; the date must fit the plants.

**Lamps.** `CarLights` holds the beams, glare and switch; lamp positions are in `Cars.All`. The car's own parts are on render layer 2, which its lamps leave out: call `CarLights.Claim` for new parts. Light is worked out per pixel, and `light()` in the ps1 shaders gives lamps at flat angles more than Lambert would, or the road stays black. Lamp shadows need the settings under `positional_shadow` in `project.godot` (32 bits, 4096, one quarter per beam) and the bias in `Beam`: with Godot's 16 bits, distant trees and cliffs cast flickering black shadows on themselves. Only six street lamps are real lights at a time (`LightLamps`); the mobile renderer allows eight per mesh. House fronts need a second picture `<name>_lit.png`.

**Stage pipeline.** `game/data/stages/<id>.json` lists road pieces like pace notes → `StageRoute` turns them into 2 m samples and derives the pace notes → `StageLand` computes ground height anywhere (hillsides, cliffs, river valleys) → `StageWorld` meshes land, road strip, barriers and bridges → `StageScenery` (same partial class) places village, trees, signs and people. Rivers are created where a piece has `bridge`. Ditches exist only in the road strip mesh; the land mesh ducks 3 m under that strip. So `StageLand.Height` is not the visible ground near the road: anything that stands on it must use `StageWorld.GroundHeight` or `Foot`, and the stage check drops a ray on every plant to prove it. `StageLand.Height` and `Nearest` are called hundreds of thousands of times while loading: keep them vectorised and local, or a long stage takes a minute to load. `StageRun` handles the start, splits, the ghost and saving. A stage begins in `Phase.Waiting`: the countdown runs only once `Controls.AtTheStart` holds for handbrake and clutch (the clutch only without automatic clutch), so checks that drive without an `AutoDriver` must press Space first; `Hud.DrawStartLine` shows it, with a warning when the real wheel is turned. The player wants this moment calm: one bar and nothing else while waiting, and no list of keys at the start. `FinishPanel` shows the result.

**Saved times.** `sim/Leaderboard.cs` keeps the ten best in `times_<stage>.json`; `best_<stage>.json` (Stratos) and `best_<stage>_<car>.json` hold only the best run of one car with its ghost, and `Boards.Stage` takes its time in if the list lacks it. Rally totals go in a file per number of stages, since totals over different stages don't compare. All paths go through `Settings.Folder`. That folder carries the game's name; `Settings.MoveIn` copies saved data from the folders of earlier names, so a rename needs the old one added there.

A new stage also needs a line in `Stages.All` (`Session.cs`; the order is the rally order), its photos, and its name in the stage tests in `tests/Program.cs`. Signs with place names are painted in `paint_stage.py` and chosen by `townSign` and `topSign`. `theme` (alps, coast or liguria) picks ground, rock, plants, houses and horizon; liguria is October inland, with `BuildTerraces` putting walls and level ground on hillsides with `olive` (`OnTerrace` gives the height there) and the landmark `arch` over a village street; `seaSide` and `seaBelow` add the sea; `wander`, `rolling`, `ease` and per-piece `tighten` make a road irregular. Changing the generator must not move existing roads, or saved best times and ghosts stop fitting: compare `--map` output before and after, and `--land` for the ground.

**Spectators** (`StageCrowd`): each person is built from random choices and merged into one mesh per 40 m tile. `BuildCrowd(level)` can be called again at any time; the stage check tests every level. `RoadCrowd` are the ones who stand in the road and run off one to two seconds before the car comes; `LookOut` also moves anyone the car heads for. Hard rules: nobody can ever be hit, and nobody may teleport (`Runner.Jump`). The stage check sends a car aiming at them at four speeds up to 198 km/h and fails on any contact or sudden move.

**Sound.** `EngineSound` synthesises everything sample by sample with pipe models, no recordings: "V6" or "I4 turbo", named in the car file. `CarAudio` fills the buffer from its own thread; the game thread only sets the volatile inputs through `Vehicle.Feed`.

**Pace note pictures** (`NoteIcon`): the player wants no words, distances, "+" or "-" with the notes and no split times while driving; the picture alone must say it. `--check-menu ... --shots` makes a sheet of all kinds (`notes.png`).

**Pace notes.** `StageRoute.Notes` lists every bend by shape; spectators, signs and cameras depend on it, so leave it alone. `StageRoute.Calls`, written by `sim/PaceNotes.cs`, is what the co-driver reads and the HUD shows. It computes the smoothest line through the road and the speed along it, grades bends by that speed (1 slowest to 6), leaves out flicks taken flat, joins bends driven as one, and adds at most three words, each only where the driver acts on it. The player wants them like a real crew's, not one call per bend. Tests fail if a braking point has no call or "cut" is said beside an obstacle; the stage check also feels for room beside the asphalt there.

**Co-driver.** `sim/CoDriver.cs` decides which recording comes next and when, working back from the coming bends and the player's own pace; `CoDriverVoice` plays it, shakes pitch and loudness with the wheel loads (`Ride`). The engine is never turned down for him: the player had that removed. `sim/Intercom.cs` adds what his open microphone picks up (engine, wind, breath), live in the audio thread; helmet sound and cabin echo are part of the recordings (`intercom()` in the script). The player wants him to sound like he is in the car, not like a studio. Recordings are whole calls named after the note (`in_r4_tightens2_dontcut`), each twice (`name.ogg`, `name_b.ogg`) to take turns, with lengths in `game/data/voice.json`; the wording is in `WORDS` of `tools/speak_notes.py`. Only calls that occur on a stage are recorded: after changing a stage or `PaceNotes`, build the tests, run `takes` and `choose` (new calls only), or the tests report `no recording`. Models, environment and all takes are in `voice-software/` (20 GB, git-ignored; its README has the commands). Tests drive every stage at three paces and fail if a call ends too late or a recording is missing. A new word in `PaceNotes` needs its Italian in `WORDS` and a picture in `NoteIcon`.

**Replay.** `StageRun` records a `CarMoment` 60 times a second onto a `ReplayTape` (memory only, never saved). `Replay` plays it through the real car: `PlayerCar.Show` freezes the body and `Vehicle.Show` sets the state, so wheels, gauges, brake lights and sound need no code of their own. Use `PlayerCar.Motion`, not `LinearVelocity`, for anything that is drawn or heard. Whatever new thing the car shows or sounds must go into `CarMoment`. The hour comes from `StageRun.HourAt`.

**TV cameras.** Three steps: `StageWorld.Crew` (`StageTv.cs`) finds places to stand and what can be seen from them, once per stage and crowd size, spread over frames while the results are up; `Editor` (`sim/Broadcast.cs`) picks the best order of shots for this drive; `Cameraman` turns and zooms the camera like a person. All three are deterministic, so skipping gives the same picture as playing. Anything that hides the view but has no collision shape must be added to `_screens`, or cameramen will stand behind it.

**Roadside sound.** In the TV view `CarAudio` sends the engine sound through `TrackSound`: delay line (Doppler comes from it by itself), distance, echo, and synthesised surroundings chosen by `StageWorld.Sounds`. `EngineSound.Away` and `Behind` are 0 while driving, which leaves the driving sound exactly as it was.

**Rendering.** The 3D picture is 480 lines, scaled up without smoothing; menus, icons and HUD are drawn on top in the monitor's own pixels (`Picture.cs`). The layout is measured in units of those 480 lines and as wide as the window: 854 at 16:9, 1147 on the player's 3440 x 1440 monitor. Check both. To measure or keep the picture use `Picture.Take`. All materials go through `Textures`, whose shader wobbles vertices and warps textures. Vertex colours are the actual paint on `Textures.Plain` meshes (`MeshBuffer` converts them to linear) but only shading on textured ones. Faces are single-sided.

**Driving cameras** (`CarCamera`): the player wants them steady, with just a touch of movement from accelerating and braking (the head slides half a centimetre, as the player asked, and nods half a degree) and no zoom in the cabin; `--check-input` measures it.

**Main menu.** `FrontEnd` holds the choices. Home leads to a mode (`Enter`), whose screen Drive shows stage, car and tyres with time on cards above START; Stages, Car and Ready (tyres, time, ghost) each open from there and lead straight back: accept takes the choice (`Choose`), Back restores what was before. Time trial and free drive each keep their own stage. The player asked for stage and car to be independent, so the car must never change with the stage or mode; each screen is a `MenuScreen` in `game/src/Screens` that draws itself and places its rows with `Add(row, () => rect)`. Cards side by side are one `CardRow`, so moving around works as for any row; with `Setting` a click changes a value and the selection stays, as for tyres. `Slides` shows the photos behind, `Showroom` the garage. Everything follows `Stages.All` and `Cars.All`; a new car also needs year, group and number in `Cars.cs` and its picture. Shared parts: `Look` (colours, heading font Kanit under the SIL licence in `game/fonts`, signs, plates, stripes), `Icons` (our own, as SVG text drawn at the exact size needed), `StageArt` (map and height profile). Style the player chose: rally graphics of the 70s to 90s, gold for what is selected. `--check-menu <folder> --shots <folder>` photographs every screen.

**Menu and hints.** Every menu line is a `MenuRow` that takes the focus as a whole; `MenuBase` handles keyboard and gamepad itself for every screen (`FrontEnd`, `Menu`, `FinishPanel`), and swallows the axes of wheels, pedals and levers, which Godot would otherwise take for a stick. A wheel's D-pad works like a gamepad's; its accept and back buttons are the actions `Menu accept` and `Menu back`, since wheels number their buttons differently. The settings tabs of `Menu` serve both the pause menu and the main menu, and `--check-pad` fails if a row ignores the accept button. On-screen hints must not name keys: write `{Handbrake}` or another action in a `Prompts.Text` / `PromptLabel` string and it draws the bound key or button for the device in use.

**Force feedback** goes through SDL3 on its own thread (`ForceFeedback`), because Godot only offers rumble. One instance and one thread serve the whole program: SDL cannot open a wheel again once the thread that first opened it has ended. A positive SDL level turns the wheel left. Wheels stop even an endless effect after 65 seconds without reporting it, so it is started again every 20. Tested on a Thrustmaster T300RS. While `Controls.Takeover` drives the car (after the finish) the force must stay off, since the tyres then don't follow the player's hands. `Vehicle.WheelForce` turns tyre forces into hand force; `powerSteering` in the car file keeps a heavy car from sitting at the wheel's maximum. The player likes the Stratos as it is: match other cars to it.

## Project rules

- The game is called **Prova Speciale** (Italian for special stage). Stages are numbered PS1, PS2 in rally order: show `StageInfo.Title`, not `Name`, wherever a stage is announced. Code, solution and repository keep the working name RallyGame. The logo must not look like Sony's.
- No visible engine branding: own icon, start screen, window title, exe details, and user data in `%APPDATA%/Prova Speciale`.
- Every stage should have realistic road imperfections, changing road width and a varied mix of ditches, vegetation, rivers, bridges, poles, signs, mountains, cliffs and guard rails. Not all of them everywhere.
- Roads must not feel artificial. The player likes Passo del Falco but finds its curves too well defined, with no very small bends or twisty parts. Costa dei Corvi is the model to follow: radii that change within a bend, kinks and small bends of 10 to 40 m, twisty sequences without straights between them, uneven rhythm, and "straights" that wander a little. One constant-radius arc per long piece, as in Passo del Falco, is what to avoid.
- Current focus is tarmac stages and physics. Snow was removed on purpose.
- Braking must visibly load the front and be usable to swing the tail into a bend; tests guard this.
- `reference/` (photos, FIA form) is local only: never commit or ship it.
- Versions: bump `config/version` in `game/project.godot`, add a `CHANGELOG.md` entry, tag `vX.Y.Z` and push to the private GitHub repo. Then `sh tools/release.sh publish`: the player wants every new version as a GitHub release with the finished game. It builds exactly the tagged version, tests it and uploads a zip with `THIRD-PARTY.txt`; add the licence there when a library or font is added. It refuses if the repository is public.
