# SolciteEngine

[![CI](https://github.com/Rolbubx/SolciteEngine/actions/workflows/ci.yml/badge.svg)](https://github.com/Rolbubx/SolciteEngine/actions/workflows/ci.yml)

SolciteEngine is a 3D game engine and map editor written in C# on .NET 8 and OpenGL. Build a scene in the editor, script
it in C#, and ship a game that contains only the runtime it needs.

## Features

- **Map editor**: hierarchy, inspector, transform gizmos, terrain sculpting and painting, multiple scenes, prefabs, a
  game UI designer (HUDs and menus) and live C# script compilation.
- **Rendering**: physically based sky with volumetric clouds and image-based lighting (the sky lights and reflects on objects) and reflection probes (shiny surfaces reflect the real scene), sun with time of day, cascaded shadows, point and spot
  lights, FFT ocean water with reflections, instanced grass, rain, volumetric fog, decals (lit images and normal maps
  projected onto any surface), MSAA, frustum and occlusion culling.
- **Post-processing**: SSAO, screen-space global illumination, screen-space reflections, contact shadows, TAA, motion blur, lens flare, bloom, depth of field, sun shafts, FXAA, vignette, chromatic aberration, film grain, colour grading, and
  your own effects and screen shaders.
- **Materials**: metallic-roughness PBR (GGX, Fresnel) with glTF maps (metallic-roughness, occlusion, emissive), normal maps.
- **Assets**: FBX, glTF/GLB, OBJ and DAE models (Assimp), PNG/JPG textures, WAV/MP3/OGG audio.
- **Gameplay**: scene graph, collisions (`MoveAndSlide`, BVH mesh collision), scripting API, positional audio, a game
  UI system.
- **Physics**: rigid bodies on [BepuPhysics](https://github.com/bepu/bepuphysics2) (`Rigidbody`: mass, friction, bounce,
  kinematic bodies, triggers), hinge / ball / fixed / spring joints, raycasts and sphere casts, fixed-step simulation with
  interpolation.
- **Animation**: skeletal animation with GPU skinning (up to 4 bones per vertex): clips from FBX, glTF and DAE models,
  cross-fading, events and bone positions through the `Animator` script.
- **Navigation**: a navigation mesh baked from the colliders (slopes, steps, headroom, agent radius), A* pathfinding with
  path smoothing, and a `NavMeshAgent` that walks to a destination around obstacles.
- **Animation projects**: choose *Animation* when you create a project and the editor opens with a single script,
  `Sequenceur.cs`, that moves the camera and objects over time. **Play** previews it; **Render** draws every frame slowly
  (fixed 1/fps steps, higher resolution, several samples per frame, all effects at full quality) and writes an `.mp4`
  (needs [ffmpeg](https://ffmpeg.org) on the PATH).
- **Packages**: drop a `SolcitePackage_<name>.zip` on the editor to import shared scripts, shaders and assets.
- **Projects**: each game is a self-contained folder with its scripts, assets and saved map.
- **Lean shipping**: a built game contains the game and the engine runtime only, never the editor.

## Requirements

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- A GPU and driver with OpenGL 4.1 core support (Windows, Linux and macOS)
- Linux: `libglfw3` and `libassimp5` (or the equivalent for your distribution)

## Getting started

```bash
git clone https://github.com/Rolbubx/SolciteEngine.git
cd SolciteEngine
dotnet run --project SolciteEngine -c Editor
```

The first time the editor starts it runs a short **setup** (see below), then opens the **project launcher**. Create a project, or open an existing project folder (type its path, or drop
the folder onto the window). In Rider, the shared run configurations **SolciteEngine Editor** and **SolciteEngine Game**
are in `.run/`.

### Windows installer (MSI)

Each release has `SolciteEngine-Editor-win-x64.msi`, a Windows Installer package of the editor. It installs for the
current user (no admin rights) into `%LocalAppData%\Programs\SolciteEngine`, adds Start menu and desktop shortcuts and
an entry in *Apps & features* (uninstall, repair), and replaces any SolciteEngine it finds. It needs the .NET 8 runtime
(or newer). Silent install: `msiexec /i SolciteEngine-Editor-win-x64.msi /qn`. Build one locally with
`./installer/build-msi.ps1` (WiX v5, restored by `dotnet`; output in `installer/bin/Release`).

### First launch

On its first start, and again after a graphics driver update, the editor shows a setup screen that:

1. checks the graphics driver (OpenGL 4.1 or newer is required) and reports the renderer and the anti-aliasing available;
2. checks the native libraries it needs (GLFW, Skia, Assimp) and tells you what to install if one is missing;
3. compiles every engine shader once and stores the linked GPU programs in a **shader cache**;
4. prepares the per-user folders and records the result in `setup.json`.

The shader cache (`shader-cache/<driver>/` in the engine's user data folder: `%LocalAppData%/SolciteEngine` on Windows,
`~/.local/share/SolciteEngine` on Linux) is keyed by the shader source and the exact driver, so later starts load the
programs from disk instead of compiling them, and a new driver gets a fresh cache. Games use the same cache. Delete the
folder at any time to rebuild it, or start the editor with `--setup` to run the setup again. (OpenGL itself is the
driver's: the engine uses it through OpenTK, so there is nothing to compile for it.)

### Projects

A project is a `Project-<name>` folder, laid out like a Unity project:

```
Project-MyGame/
  infos.json                 name, engine and creation date: marks the folder as a project
  assets/                    everything you author
    Scripts/                 C# scripts, compiled live by the editor
    Models/ Textures/ Sounds/ Skybox/ Prefabs/ Shaders/Custom/
    tree.glb
    tree.glb.reference       the asset's identity (GUID, type), next to every asset
  generated-game/            what Compile writes: the whole game (scenes, UI) as a small C# project
  cache/                     asset index and editor settings; rebuilt by the editor, safe to delete
```

Every file in `assets/` gets a `<file>.reference` companion with a stable GUID and its type, created and kept up to date
by the editor (orphans are removed, and `cache/asset-index.json` maps GUIDs to paths). Move or rename an asset together
with its `.reference` file to keep its identity. References are not shipped with a game.

**Compile** saves the map into `generated-game/`. Reopening the project compiles it in memory and shows the map as it was
left. The folder button in the toolbar returns to the launcher. Recent projects are stored in
`recent-projects.json` in the same user data folder.

### Version control

Each project can live in a git repository (GitHub or any other remote). In the editor, the toolbar's **up-arrow** button
opens the version control panel: start a repository (`cache/` and the build folders are ignored), commit all changes with
a message, set the GitHub remote URL, then pull and push. It needs `git` on the PATH, and git signed in to GitHub
(credential manager or SSH key). Press **Compile** before committing: the map is saved only by Compile.

### MCP server (drive the editor from an AI client)

Start the editor with `--mcp [port]` (default `8765`) and it serves twelve tools over MCP (JSON-RPC over HTTP, localhost only,
`http://127.0.0.1:8765/mcp`). The calls run on the editor's thread, on the open scene:

| Tool | Arguments | What it does |
|---|---|---|
| `execute_script` | `content` | Compiles a C# snippet (method body, `scene` and `print(...)` in scope) and runs it |
| `create_object` | `type`, `name`, `properties` | Adds a Cube/Sphere/Plane/Cylinder/Cone/Capsule/Torus/Decal, PointLight or SpotLight; `properties` sets `position`, `rotation` (degrees), `scale`, `color` and any other public property |
| `set_properties` | `path`, `properties`, `component` | Changes an existing object or light, or with `component` one of its scripts (`Decal`, `Rigidbody`, your own...) or its `Material`; all values are checked first, so a bad one changes nothing |
| `delete_object` | `name` | Deletes an object (or light, sound) by name or `Parent/Child` path |
| `get_tree` | | The scene as JSON: objects, transforms, scripts, lights, available script types |
| `attach_component` | `type`, `path`, `where` | Attaches a script class (or a PointLight/SpotLight) to the object at `path`; `where` is `self` (default) or `children` |
| `create_script` | `content`, `name` | Writes `Scripts/<name>.cs` in the project and compiles the scripts (errors are returned) |
| `compile_game` | | Same as the Compile button: scripts, then the game into `generated-game/` |
| `set_camera` | `position`, `target`, `fov` | Moves the editor's camera; any argument left out keeps its value |
| `focus_object` | `name`, `from`, `distance` | Frames an object or light, like the F key; `from` is the direction to look from (e.g. `[0,1,1]`) |
| `screenshot` | `ui`, `width`, `position`, `target`, `focus` | A PNG of the 3D view (no panels), or of the whole window with `ui: true`; can move the camera first. Returned as an MCP image, at most `width` pixels wide (default 1024) |
| `get_logs` | `level`, `since`, `contains`, `limit` | The editor's recent log lines (the last 1000 are kept): compile errors, warnings, scripts' `Game.Log(...)` lines. Each line has an id; pass the last one as `since` to get only new lines |

Claude Code: `claude mcp add --transport http solcite http://127.0.0.1:8765/mcp`.

### Screenshots of editor menus

`--menu <projects|vcs|settings|build>` opens that toolbar menu at start; it works with `--frames` and `--screenshot`, e.g.
`dotnet run --project SolciteEngine -c Editor -- --project Project-MyGame --menu vcs --frames 10 --screenshot vcs.png`.

### Running and shipping a game

```bash
dotnet run --project Project-MyGame/generated-game                    # play it
dotnet publish Project-MyGame/generated-game -c Release -r win-x64   # ship it
```

A shipped game (with the Build window's *Assets* set to a pack, the assets are in one compressed `Assets.pak`) contains the game code, the engine runtime (without the editor or Roslyn), the shaders, the UI fonts, the
game's own assets and the native libraries (OpenGL/GLFW, OpenAL, Skia, Assimp) of **one** platform. The publish step
produces a trimmed, precompiled single executable with the native libraries beside it. Without `-r`, the build targets
the current machine only.

The editor itself ships no game: the `Editor` configuration leaves the generated game out of the program, and CI fails if
it ever contains one.

### The Build window

The **Build** button next to Compile opens a window with the settings of the shipped game. They are saved in `build.json` in
the project folder (commit it) and applied by **Compile**:

| Setting | Choices |
|---|---|
| Compilation type | `ReadyToRun` (trimmed single-file exe, the default), `Native AOT` (machine code, nothing to decompile, needs the C++ build tools to publish), `Standard` (plain .NET, the player needs the .NET 8 runtime) |
| Assets | `Loose files` (the default: one file each in `Assets/Game`), `Compressed pack, fast` or `Compressed pack, smallest`: one `Assets.pak` (Brotli, every file compressed on its own). The game **streams** it: a file is unpacked the first time it is asked for (a model with its textures at once) into a cache folder in the user's local app data, and with *Unpack in the background* spare threads unpack the rest while the game runs. The next start finds the cache ready, and a new version of the game replaces the old cache. Already compressed files (png, jpg, ogg, mp3) are stored as they are. Compile reuses the last pack when no asset changed. |
| Executable name | the name of the exe (`MyGame` gives `MyGame.exe`); empty keeps `GeneratedGame` |
| Icon | a png / jpg / ico (drop it on the icon frame): the Windows exe's icon (an `.ico` with every size is made for you) and the game window's icon on every platform |
| Splash screen | the SolciteEngine splash, your own picture (drop a png / jpg on the window while Build is open), or none |

**Build game** (top of the window) compiles, then runs `dotnet publish` of the generated game for the chosen platform (Windows
x64, Linux x64, macOS Apple silicon or Intel) into `builds/<name>-<platform>/` in the project, showing the output as it
comes; **Cancel** stops it and **Open folder** shows the result. It needs the .NET 8 SDK on the PATH and the engine sources
(the game is built against them). ReadyToRun and Native AOT build for the system the editor runs on; Standard builds for any
platform. From the command line, `--build-game` does the same and closes with exit code 0 (built) or 1 (failed):
`dotnet run --project SolciteEngine -c Editor -- --project Project-MyGame --build-game`.

More options will land here later.

## Build configurations

| Configuration | Purpose |
|---|---|
| `Editor` | the map editor (debug build); starts on the project launcher |
| `Game` | the game runtime without the editor (optimised) |
| `Debug` / `Release` | the default builds; `--editor` / `--game` choose the mode |

```bash
dotnet build SolciteEngine -c Editor
dotnet build SolciteEngine -c Game
SolciteEngine/publish-game.ps1            # Windows: Native AOT executable (needs the Visual Studio C++ build tools)
SolciteEngine/publish-game.ps1 -NoAot     # Windows: trimmed ReadyToRun single-file executable
```

### Command line

| Option | Effect |
|---|---|
| `--editor` / `--game` | force editor or game mode |
| `--project <folder>` | open a project without the launcher |
| `--mcp [port]` | editor: serve the MCP tools on `http://127.0.0.1:<port>/mcp` (default 8765) |
| `--sandbox` | open the engine's own folder as a project |
| `--setup` | run the first-launch setup again |
| `--launcher` | show the launcher even with `--frames` |
| `--frames N` | close after N frames (smoke tests) |
| `--screenshot <file.png>` | with `--frames`: save the last frame |
| `--camera x,y,z,tx,ty,tz` | fix the view (screenshots) |
| `--new-project <folder> <name>` | the editor: create a project in `<folder>` and open it (with `--animation`: an Animation project) |
| `--render` | the editor: render the open Animation project to `renders/*.mp4`, then close. Overrides: `--render-size 1280x720`, `--render-fps N`, `--render-seconds S`, `--render-samples N`, `--render-supersampling N` |
| `--testroom` | a closed cubic test room (red / green / blue / white walls, a red and a green ball, one white light) for lighting tests; `--camera` still overrides the view |
| `--novsync` | uncap the frame rate |
| `--nosplash` | game: start without the start-up screen |
| `--build-game` | editor: build the game like the Build window's button, then close (exit code 0 or 1) |
| `--debug` | enable the debug flag |

## Continuous integration

GitHub Actions (`.github/workflows/`):

- **CI/CD** (`ci.yml`) runs on every push and pull request. It builds the `Editor` and `Game` configurations on
  Ubuntu and Windows, builds the generated game project, checks that the editor build contains no game, and runs the
  tests (`tests/SolciteEngine.Tests`, xUnit).
- On a push to `main` (or a `v*` tag, or a manual run on `main`) it then publishes the editor and the game for `win-x64`
  and `linux-x64`, plus an installer (the `SolciteEngine-Editor-win-x64.msi` package on Windows, the downloader on
  Linux), and attaches them to a GitHub release, **only
  if the test gate passes**: at least 97% of all tests pass and **no critical test fails**. A tag `v1.2.3` gives release
  `v1.2.3`; a push to `main` gives `v<Version>.<run number>` (e.g. `v0.1.0.42`, `<Version>` from `SolciteEngine.csproj`).
- Critical tests are marked `[Fact, Trait(Critical.Category, Critical.Value)]` (start-up, loading and saves). The gate is
  `.github/scripts/test_gate.py`; it reads the TRX reports and writes a summary on the workflow run. Run the tests
  locally with `dotnet test tests/SolciteEngine.Tests` (critical only: add `--filter Category=Critical`).

## Documentation

The [reference](docs/REFERENCE.md) covers the editor, scenes, scripting, importing models, custom shaders, prefabs,
terrain, grass, sky and clouds, water and post-processing.

## Dependencies

[OpenTK](https://opentk.net/) (windowing, OpenGL, OpenAL), [Silk.NET.Assimp](https://github.com/dotnet/Silk.NET)
(model import), [StbImageSharp](https://github.com/StbSharp/StbImageSharp) (textures),
[SkiaSharp](https://github.com/mono/SkiaSharp) (UI rendering), [NLayer](https://github.com/naudio/NLayer) and
[NVorbis](https://github.com/NVorbis/NVorbis) (audio decoding), and Roslyn (`Microsoft.CodeAnalysis.CSharp`) for the
editor's live script compilation. The bundled fonts, Inter and JetBrains Mono, keep their own licenses in
`SolciteEngine/Assets/Fonts/`.
