# SolciteEngine reference

Detailed documentation of the editor and the engine API. For installation, projects and the build, see the [README](../README.md).

> **Paths.** In a project (`Project-<name>/`), scripts are in `assets/Scripts/`, prefabs in `assets/Prefabs/`, custom shaders in
> `assets/Shaders/Custom/` and the game the editor writes in `generated-game/`. The engine's own sandbox keeps the older
> `Scripts/`, `Prefabs/` and `Generated/GeneratedGame/` folders; paths below use the sandbox names.

| Key / mouse | Action |
|---|---|
| WASD, Q/E (or Ctrl/Space), Shift | move, down/up, sprint |
| Right mouse (hold) or **F1** | mouse look / toggle mouse capture |
| Scroll | zoom (FOV) |
| Left click | select the object under the cursor (editor, or with the debug window open) |
| **F2** | show/hide the debug window (hidden by default in the game) |
| **F5** | hot-reload shaders |
| Esc | quit (in the editor: deselect) |

## Source layout

```
SolciteEngine/
  Program.cs            entry point: command line, editor or game start-up
  Core/                 window and render loop, scene graph, materials, models, lights, sky, clouds, water, terrain,
                        grass, collisions, NavMesh (navigation mesh and pathfinding), Skeleton, AnimationClip and SkeletonPose (skeletal animation), post-processing base classes
  Effects/              BloomEffect, DepthOfFieldEffect, SunRaysEffect, VignetteEffect, ChromaticAberrationEffect,
                        FilmGrainEffect, ColorGradingEffect, ColorCorrectionEffect, FxaaEffect, SsrEffect, SsgiEffect, SsaoEffect, ContactShadowsEffect, TaaEffect, MotionBlurEffect, LensFlareEffect
  Core/Physics/         PhysicsWorld: the BepuPhysics simulation behind Rigidbody (fixed step, static world, queries)
  Scripting/            Script (base class), Game (the API for scripts), Rigidbody and the joints, NavMeshSurface and NavMeshAgent, Animator, ScriptCompiler (Roslyn, editor only)
  Player/Data/          SaveData: game saves (DataSave, DataLoad, DataUpdate, DataDelete), one JSON file per save
  Editor/               the map editor, project launcher and loader, exporter (Compile), importers, gizmos
  Gui/                  the immediate-mode UI toolkit (SkiaSharp)
  UI/                   debug panels, parameter editor, the game's own UI (HUD, menus)
  Utils/                primitives, asset helpers, logging, maths
  Shaders/              GLSL shaders and custom shaders (.shader)
  Assets/               fonts and engine assets copied next to the executable
  Generated/            the engine's own saved game (Compile output)
```

## The map editor and the generated map

Start the editor with the **Editor** build configuration (or `--editor`; `--game` forces game mode). It opens the
project launcher, then the chosen project (see the README for projects).

**Workflow:** build the map in the editor, press **Play** to try it (**Stop** restores the scene), press **Compile**,
run the game (`dotnet run --project Generated/GeneratedGame`). Compile (1) compiles `Scripts/*.cs` and reports errors, and (2) writes the whole scene to
`Generated/GeneratedGame/`, a small game project (a `.csproj` and one C# file) that rebuilds it: terrain heights and paint, every object with its model,
material, texture, transform, collision mode and attached scripts, water, sun, sky, clouds and lights. Models and
textures from anywhere on your disk are copied into the project so it is self-contained. When a project is opened again,
the editor compiles the saved game in memory and shows the map as it was left.

| In the editor | |
|---|---|
| **Fly** | hold the right mouse button and use WASD / QE, Shift to sprint, scroll to zoom |
| **Import models** | drop `.fbx` `.gltf` `.glb` `.obj` `.dae` files from your file manager onto the window; they load from where they are and are copied into `Assets/Models/` on Compile |
| **Add things** | the **+** button of the **Hierarchy** (shapes, point light, water, player, camera, sound), or drag a tile from the **Project** panel into the viewport (it lands where the mouse points) |
| **Select** | click an object or light in the viewport, or pick anything in the **Hierarchy**: objects, lights, water, sounds, the scene's **Volume** (post-processing) and **Environment** (sun, sky, rain, fog). The **Inspector** edits whatever is selected |
| **Move / Rotate / Scale** | tools **W / E / R** (Q = select). **Drag an object itself** to slide it over the ground (Shift + drag = up/down; works with Q and W). Arrows move along one axis, rings rotate, cube handles scale per axis and the centre cube scales uniformly. The toolbar switches World/Local axes and turns on **Snap** (moves land on the grid; steps in the gear menu) |
| **Player and camera** | **Hierarchy > + > Player** adds a capsule tagged `Player` that walks with WASD/arrows (Shift runs, Space jumps), plus a **Camera** that follows it; **Camera** adds one on its own. Pick the camera's **Mode** in the Inspector: ThirdPerson, FirstPerson, TopDown or Fixed |
| **Player view** | **Play** looks through the game camera; **Free view** in the toolbar flies around while the game runs, **Player view** goes back. Stop puts your editor camera back |
| **Lighting** | select **Environment** in the Hierarchy for the sun (time of day, latitude, season), ambient, physical sky, clouds, rain and fog; every point/spot light is in the Hierarchy too, with a marker in the viewport you can pick and move |
| **Render** | the scene's **Volume** (Hierarchy) holds tone mapping, exposure and every post-processing effect; the **Render** tab next to the Inspector has shadows, skybox, VSync and quality |
| **Lights** | **+ > Point light** (up to 8) or **+ > Spot light** (up to 4: position, direction, cone angles, range in the Inspector) |
| **Attach / parent** | in the Hierarchy, drag an object onto another to make it its child (it then moves, turns and scales with it), or drag a light or sound onto an object to attach it; it stays where it is in the world. Drag it onto *Drop here: back to the scene* (shown while dragging) to undo. In code: `obj.SetParent(parent)`, `light.AttachTo(obj)`, `sound.AttachTo(obj)` |
| **Delete / Duplicate / Focus** | `Del` / `Ctrl+D` / `F` (or double-click in the Hierarchy) |
| **Scripts** | **Project > Scripts** (bottom panel) creates scripts and opens them in your own editor (below); drag a script onto an object, in the viewport or the Hierarchy, to attach it |
| **Scenes** | the scene button at the top of the Hierarchy opens, adds, renames and deletes scenes (below) |
| **Game UI** | the **UI** tab next to the Hierarchy designs the game's HUD and menus (below) |
| **Terrain** | the Terrain tool (below) |

Like Unity, the **Hierarchy** is on the left, the **Inspector** on the right, and the **Project** browser (shapes, models,
prefabs, scripts, shaders, sounds), the **Console** and the **API** reference along the bottom; drag the thin bars between
them to resize.

### Scenes

A game has one or more scenes, each with its own environment, objects, sounds and **Volume** (post-processing). The scene
button at the top of the Hierarchy switches between them, adds new ones, renames them and picks the one the game starts
with. Compile writes every scene (`Generated/GeneratedGame/Scenes/<Name>/`). Scripts switch scenes like Unity's
SceneManager; the new scene starts fresh at the end of the frame:

```csharp
Game.LoadScene("Level 2");     // Game.ReloadScene() starts the current one again
Game.Log(Game.SceneName);      // Game.SceneNames lists them all
```

`dotnet run -c Game -- --scene "Level 2"` starts the compiled game in another scene, to test it.

### Editing scripts in Visual Studio Code

The editor has no code editor of its own. **Open project in editor** and double-clicking a script open it in Visual Studio
Code (`code`, which must be on the PATH, as the VS Code installer does by default). Save the file there and the editor
recompiles the scripts automatically and swaps the new code onto every object (turn this off in the gear menu). Change
the program in the gear menu: `rider`, `notepad`, ... or `default` for the system's own choice for `.cs` files; if the
program is not found the system default is used. Settings are kept in `editor.settings.json` next to the project file.
The check for saved files runs while the editor window is drawn, so it recompiles as soon as you switch back to it.

### Designing the game's UI

Open the **UI** tab next to the Hierarchy. Add a Panel, Label, Button, Progress bar, Slider, Check box, Text box, Image, Image button or Shape (or a
ready-made HUD / Menu preset), click it in the viewport to select it, drag it to move it and drag its corner to resize it
(`Snap` rounds to 8 px). Elements nest inside panels and are placed from an **anchor** of their parent (corners, edges,
centre or stretch) plus an offset, so they stay in place at any window size; *UI scale* enlarges everything. The properties
tab sets text, font size, colours, border, corners, value range, image and what a button does. Drop an image file on the
window to use it (it is copied to `Assets/UI` on Compile).

A button's **Action** is `quit`, `show:Name`, `hide:Name`, `toggle:Name`, `cursor:on`, `cursor:off`, or any other text,
which reaches your code. Play shows the UI working; Compile writes it into the generated game, which builds it at
start. Scripts reach it by name:

```csharp
Game.Ui.Find("HealthBar").Value = 0.4f;               // progress bar / slider value
Game.Ui.Find("Score").Text = $"Score {score}";        // label text
Game.Ui.Find("PauseMenu").Visible = true;
Game.Ui.ActionTriggered += e => { if (e.Action == "start") { /* ... */ } };   // custom button actions
Game.Ui.Find("Volume").Changed += e => volume = e.Value;                      // slider / checkbox / text box changes
```

#### Building UI in code

Scripts can also create the UI themselves with typed elements (no `using` needed):

| Class | What it is |
|---|---|
| `Frame` | a box that holds other elements (background, border, corners) |
| `TextLabel` | a piece of text |
| `TextButton` | a button with text (`Clicked` event or an `Action`) |
| `Image` | a picture from `ImagePath`, tinted by `Tint` |
| `ImageButton` | a clickable picture (`Clicked` / `Action`, like a `TextButton`) |
| `BasicObject` | a simple shape: `UiShape.Line`, `Rectangle`, `Ellipse`, `Triangle` in the colour `Fill` (`Filled = false` outlines it with `Thickness`) |

**Props** modify an element's look; add them to `Props` (or with `AddProp`):

- `CornerProp(radius)` rounds the corners (overrides `CornerRadius`).
- `GradientProp(from, to, rotation)` fills the background with a gradient (0° = left to right, 90° = top to bottom); on a
  `BasicObject` it replaces the `Fill` colour.

```csharp
var card = Game.Ui.Add(new Frame
{
    Anchor = UiAnchor.Center, Size = new Vector2(360f, 220f),
    Props = { new CornerProp(20f), new GradientProp(new Color4(0.1f, 0.1f, 0.3f, 0.95f), new Color4(0.5f, 0.1f, 0.4f, 0.95f), 45f) },
});
card.Add(new TextLabel("Game over") { Name = "Title", Offset = new Vector2(16f, 12f), FontSize = 26f, Bold = true });
card.Add(BasicObject.Line(new Vector2(16f, 52f), new Vector2(344f, 52f), 2f));   // a separator, in pixels inside the card
var retry = card.Add(new TextButton("Retry") { Offset = new Vector2(16f, 150f), Props = { new CornerProp(22f) } });
retry.Clicked += _ => Game.ReloadScene();
card.Add(new ImageButton("Assets/UI/home.png") { Anchor = UiAnchor.BottomRight, Offset = new Vector2(-16f, -16f), Size = new Vector2(48f, 48f) });

Game.Ui.Find<TextLabel>("Title")!.Text = "You win!";   // Find<T> returns the element as its class
```

The game's UI is written in **Liberation Sans**, the default font of Unity's TextMeshPro (LiberationSans SDF), shipped in
`Assets/Fonts` (SIL Open Font License); the editor's own interface keeps Inter. `Bold = true` uses Liberation Sans Bold.

The editor's UI tab adds the same elements (ImageButton and Shape buttons included) and has a **Props** section to add or
remove a CornerProp and a GradientProp on the selected element; Compile writes them into the generated game.

Not saved in the map: C# lambdas set in code (`OnUpdate`, `OnKeyDown`...). Each scene's Volume (post-processing settings) is saved; the effects themselves are added in
`Program.cs`. Everything else in the scene is written, including objects you created in code.

## Importing models (FBX, glTF, OBJ...) and collisions

`LoadModel("Assets/Models/thing.fbx")`, `Model.Load(path)` and the editor all use the same importer (Assimp):

- Textures are found wherever the model keeps them: next to it, in sub-folders, under the **absolute path of the
  artist's machine** (it falls back to searching for the file name near the model), or **embedded in the file**
  (`.glb`, many FBX). Diffuse/base-colour, normal (or bump) and specular maps are used, plus material colour and opacity.
  glTF metallic-roughness maps are not (the shading is Blinn-Phong).
- The editor sizes an import: a model that looks like centimetres (larger than 40 units) is scaled by 0.01. Animated models keep their
  skeleton and clips (see *Skeletal animation* below).
- Supported: glTF/GLB (embedded and external textures), OBJ + MTL and FBX, all through Assimp.

Every object is solid by default. `obj.Collision` is `None`, `Box`, `Sphere`, `Capsule` or `Mesh` (exact triangles, accelerated by a
BVH that is built when a model is imported). `MoveAndSlide` (below) is for characters you steer yourself; for things that
fall, tumble and get pushed, use the **rigid-body physics** that follows it.

```csharp
// A player: gravity + sliding along walls and over terrain and imported models.
var result = self.MoveAndSlide(velocity * dt, radius: 0.5f);        // moves the object like a sphere
if (result.Grounded && Game.WasKeyPressed(Keys.Space)) velocity.Y = 6f;
scene.MoveAndSlide(position, delta, radius, ignore: self);          // the same without an object
scene.OverlapSphere(center, radius);                                // which solid objects are near
obj.OnCollision = (self, other, normal) => { ... };                 // and scripts get OnCollision(other, normal)
```

## Scripts

A script is a C# class in `Scripts/` that inherits `Script`; attach it to any object in the Inspector or with
`obj.AddScript(new Spin { DegreesPerSecond = 90f })`.

```csharp
public class Spin : Script
{
    public float DegreesPerSecond = 45f;                  // public fields/properties of simple types show in the editor
    public override void OnUpdate(float deltaTime) => Self.RotateY(DegreesPerSecond * deltaTime);
}
```

Hooks: `OnStart`, `OnUpdate(dt)`, `OnLateUpdate(dt)` (after every object updated: cameras), `OnKeyDown/OnKeyHeld/OnKeyUp(key, mouseWorld, cameraPosition)`,
`OnCollision(other, normal)`, `OnDestroy`. Properties: `Self` (the object), `Scene`, `Game`, `Enabled`.
`Game` is the small API (the editor's Code > API tab lists all of it, with descriptions):

- **Time**: `Time`, `DeltaTime`, `UnscaledDeltaTime`, `TimeScale` (0.5 = slow motion), `Paused`.
- **Input**: `IsKeyDown`, `WasKeyPressed`, `WasKeyReleased`, `IsMouseDown`, `WasMousePressed`, `WasMouseReleased`,
  `MousePosition`, `MouseDelta`, `MouseScroll`, `IsMouseOverUi`, `MouseWorldPosition`, `MouseHit`, `CursorLocked`,
  `FreeCamera` (false = WASD no longer flies the camera).
- **Objects**: `Find(name)`, `FindByTag(tag)`, `Spawn("cube", position, color)`, `SpawnModel(file, position)`,
  `Instantiate(original, position)`, `Destroy(obj)`, `Destroy(obj, seconds)`.
- **Queries**: `Raycast(origin, direction, maxDistance)` (a `RaycastHit` with `Object`, `Point`, `Distance`),
  `OverlapSphere(center, radius)`, `GroundHeight(x, z)`.
- **Timers**: `After(seconds, action)`, `Every(seconds, action)`; both return a `GameTimer` you can `Cancel()` or pause.
- **World**: `StartRain`, `StopRain`, `Rain`, `Sun`, `SetTimeOfDay`, `Fog`, `AddLight(position, color, intensity, range)`,
  `RemoveLight`, `PlaySound`, `FindSound`, `Ui`, `Camera`, `Scene`.
- **Other**: `Random(min, max)`, `Chance(p)`, `RandomPointAround(center, radius)`, `Log(text)`.
- **Saves** (on the script itself, see [Game saves](#game-saves-solciteengineplayerdata)): `DataSave`, `DataLoad`, `DataUpdate`, `DataDelete`, `DataExists`, `DataList`.

```csharp
public class Spawner : Script
{
    public float Interval = 2f;
    public override void OnStart() => Game.Every(Interval, () =>
    {
        var ball = Game.Spawn("sphere", Game.RandomPointAround(Self.Position, 5f) + Vector3.UnitY * 8f, Color4.Orange);
        Game.Destroy(ball, 10f);
    });

    public override void OnUpdate(float dt)
    {
        if (Game.WasMousePressed(MouseButton.Left) && !Game.IsMouseOverUi && Game.MouseHit is { } hit)
            Game.Log($"Clicked {hit.Object.Name} at {hit.Point}");
        if (Game.WasKeyPressed(Keys.P)) Game.Paused = !Game.Paused;
    }
}
```

When the editor stops playing, timers are cancelled and `TimeScale`, `FreeCamera`, the cursor and the lights added
with `AddLight` are put back.

`Scripts/_Usings.cs` gives every script the engine, scripting and OpenTK maths namespaces and `Keys`. Two examples are
included (`Spin`, `PlayerController`, `GameCamera`). In the editor scripts are compiled live with **Roslyn**
(`Microsoft.CodeAnalysis.CSharp`; only the editor uses it) when you press Compile or save a script file, and the new version replaces the old one on every object, keeping its settings. The game build compiles the
same files normally. Scripts only run while the editor is playing (always in the game). A script that throws is
disabled and the error is logged.

### The start-up screen (`Game.SplashScreen`)

The shipped game opens with the SolciteEngine splash (logo, status line, progress bar). The game starts underneath it,
so a script can end or shorten it:

```csharp
public override void OnStart()
{
    Game.SplashScreen.IsActive = false;   // gone at once (it cannot come back)
    // Game.SplashScreen.Duration = 0.5f; // or keep it for 0.5 s only (default 2 s, counted from the window opening)
    // Game.SplashScreen.Status = "Welcome"; // replaces "Loading engine..." / "Loading assets..."
}
```

The splash itself is chosen in the editor's **Build** window (the engine's, your own picture, or none), which also
sets the compilation type; see the README. A script's `Game.SplashScreen` then adjusts it at run time.

The first frame of the splash is always drawn (the window needs something while the game loads), then it disappears
when a script turns it off. `--nosplash` on the command line starts the game without it at all. The editor has its own
start-up screen and ignores `Game.SplashScreen`.

## Rigid-body physics (BepuPhysics)

Add a **`Rigidbody`** to an object (Inspector > *Add script*, or **Create > Physics** for a ready crate, ball or capsule, or
*Crate pyramid + ball*) and press Play: it falls, collides with everything solid, tumbles, stacks, slides, bounces and can be
pushed from scripts. Everything solid **without** a Rigidbody (the ground, walls, imported models, the terrain) is the static
world it collides with. It runs on [BepuPhysics v2](https://github.com/bepu/bepuphysics2) (pure C#, so nothing native to ship;
it works in the Native AOT game build).

```csharp
// A crate that jumps when you press Space
public class Jumper : Script
{
    public override void OnUpdate(float dt)
    {
        var body = Self.GetScript<Rigidbody>();
        if (Game.WasKeyPressed(Keys.Space)) body.AddForce(Vector3.UnitY * 6f, ForceMode.VelocityChange);
    }
}
```

**The shape** comes from `obj.Collision`: `Box` (the model's bounding box), `Sphere` (radius = the largest half-size),
`Capsule` (upright along Y: characters, barrels) or `Mesh`. A *moving* body with `Mesh` becomes the **convex hull** of the
model (a mesh cannot be simulated exactly); a *static* object with `Mesh` keeps its exact triangles. Triangle meshes are
one-sided, so use closed models (or a thin `Box`) for walls. The editor outlines the selected object's collider in green
(Rigidbody) or blue (static).

**Rigidbody settings** (all in the Inspector, saved with the map and prefabs):

| Setting | Meaning |
|---|---|
| `Mass` | kilograms: heavier bodies are harder to push and push lighter ones |
| `Drag`, `AngularDrag` | air resistance on speed and spin |
| `Friction` | grip, 0 = ice, 1 = rubber (the two surfaces are averaged) |
| `Bounciness` | speed that comes back after a hit, 0 = dead stop, 1 = perfect ball (the higher of the two surfaces) |
| `UseGravity` | false for balloons and ships; the scene's gravity is `scene.Gravity` (default 9.81 down) |
| `IsKinematic` | you move it (its Transform); it pushes bodies aside and carries them, nothing pushes it: lifts, platforms, a player moved with `MoveAndSlide` |
| `IsTrigger` | a zone: nothing bumps into it, but it reports who enters and leaves |
| `LockRotation` | keeps it upright |
| `FastMoving` | continuous collision detection, for bullets that would otherwise tunnel through walls |

**From scripts**

```csharp
var body = Self.GetScript<Rigidbody>();
body.Velocity = new Vector3(0, 5, 0);                 // m/s, world space (also AngularVelocity in rad/s)
body.AddForce(force);                                 // ForceMode.Force (default), Impulse, Acceleration or VelocityChange
body.AddForceAtPosition(force, worldPoint);           // off-centre pushes make it spin too
body.AddTorque(Vector3.UnitY * 3f, ForceMode.Impulse);
bool resting = body.IsSleeping;                       // bodies at rest fall asleep and wake up when hit
```

Setting `obj.Position` / `obj.Rotation` **teleports** the body. Scripts get these callbacks (both objects hear about a contact):

```csharp
public override void OnFixedUpdate(float fixedDt) { }               // before every physics step, 60 times a second: push bodies here
public override void OnCollisionEnter(GameObject other, Vector3 normal) { }
public override void OnCollisionExit(GameObject other) { }
public override void OnTriggerEnter(GameObject other) { }           // on the object whose Rigidbody has IsTrigger
public override void OnTriggerExit(GameObject other) { }
```

The simulation runs at a fixed 60 Hz whatever the frame rate, and what is drawn is **interpolated** between steps, so
movement stays smooth on a 144 Hz screen. Triggers sense other Rigidbodies (dynamic or kinematic), never the static ground.

**Queries** go through the physics world (they see bodies and every solid object; triggers are skipped; `ignore` leaves out one
object, usually the shooter):

```csharp
var hit = Game.PhysicsRaycast(origin, direction, maxDistance: 50f, ignore: Self);   // PhysicsHit?: Object, Point, Normal, Distance
var fat = Game.PhysicsSphereCast(origin, 0.3f, direction, 50f);                      // a sphere swept along the ray
var near = Game.PhysicsOverlapSphere(center, 2f);                                    // exact shapes, unlike OverlapSphere
```

**Joints** connect the object's Rigidbody to the Rigidbody of another object (`Target` = its name) or, with an empty `Target`,
to the world. Put the joint on the object that moves and place both objects as you want them: the joint is made already
satisfied when the game starts. `Anchor` is the joint point in the object's own space (a door's hinge is at its edge).

| Joint | What it does |
|---|---|
| `HingeJoint` | turns around `Axis` only (doors, wheels). `UseLimits` + `MinAngle`/`MaxAngle` stop it (soft stops: a very hard hit goes a few degrees past); `UseMotor` + `MotorSpeed` (deg/s) + `MotorForce` turn it by itself |
| `BallJoint` | ball-and-socket: free to turn, cannot come off the anchor (ropes, chains, wrecking balls) |
| `FixedJoint` | glues the two together (or the object to the world), keeping their placement from the start |
| `SpringJoint` | a spring: `RestLength` (negative = how far apart they start), `Frequency` (stiffness) and `Damping` |

Scripts can have `string` settings (that is how a joint names its `Target`); they show as text fields in the Inspector.

`Scene.Physics` is the simulation itself (`BodyCount`, `StaticCount`) and exists only while a Rigidbody (or a physics query)
needs it. The MCP `attach_component` tool also attaches `Rigidbody` and the joints.

## Reflections

Screen-space reflections show only the objects that have **Cast Reflection** ticked (Inspector > Rendering, or `obj.CastReflection = true`; off by default).
How strongly a surface mirrors them is its **Reflection** slider (Inspector > Material, or `obj.Material.Reflection`): 0 = none, 1 = mirror, -1 = automatic from Metallic and Roughness.
Water, wet-ground puddles and reflection probes are not affected by these two settings.

## Puddles

Place a **Puddle** (Project panel > Shapes, or the Add menu > World). Where it touches flat ground, that ground turns wet and reflective.
Move it to move the water, scale X and Z to resize it. In the Inspector, the Puddle component has **Reflection**, **Reach** (how far the
ground may be above or below the object) and **Irregularity** (how ragged the shore is). Like other reflective surfaces it mirrors the
objects that have **Cast Reflection** ticked, plus the sky. Up to 16 show at once.

## Decals

A **Decal** projects an image onto whatever lies inside its box: the ground, walls, models, the terrain. Graffiti, posters,
blood, bullet holes, cracks, footprints, road markings. It is blended into the surface before lighting, so it takes the
light, shadows, fog, rain and reflections of what it lies on. Place one from the Add menu > World (it lands where the camera
looks) or Project panel > Shapes; the box itself is not drawn, only its selection outline.

- **Where it projects**: from the top of the box downwards (local −Y). The image's width runs along local X and its top
  along local −Z. Scale X and Z to size it, scale Y to set how deep it reaches (keep it thin so it does not spill onto
  what lies behind). Rotate it to put it on a wall: rotation X = 90 projects onto a wall facing +Z, upright.
- **Inspector**: **Texture** (`Assets/Textures/...png`; its alpha cuts the shape out; empty = a plain rectangle),
  **Normal Map** (relief: cracks, dents), **Color** (tint), **Opacity** (0 keeps only the relief and material),
  **Normal Strength**, **Roughness** / **Metallic** / **Material Strength** (the material it gives the surface: low roughness
  for fresh paint or blood), **Glow** (shines by itself: neon signs), **Angle Limit** (surfaces turned further than this many
  degrees from the projection fade out), **Order** (higher is drawn on top where decals overlap), **Lifetime** / **Fade Out**
  (seconds, in a running game; 0 = for ever).
- **Receive decals** (Inspector > Rendering, or `obj.ReceiveDecals = false`): untick it on characters and moving things
  so the decals around them stay on the ground.
- **Limits**: the 64 closest decals in view show at once; up to 32 different images (decal colour images and normal maps
  together). Images are scaled to 1024×1024 while there are 8 or fewer, 512×512 above that, so keep the aspect with the box's
  X/Z scale. Each object only tests the decals whose box touches it.

From code, `Decal.Spawn` adds one where a ray hit, facing out of the surface:

```csharp
if (Scene.PhysicsRaycast(origin, direction, 100f, out var hit))   // the physics raycast also gives the surface's normal
{
    var hole = Decal.Spawn(Scene, "Assets/Textures/bullet_hole.png", hit.Point, hit.Normal, size: 0.12f,
        spin: Random.Shared.Next(360));
    hole.Lifetime = 30f;   // fades and is deleted after 30 s
}
```

`Decal.Orientation(normal, spin)` gives the rotation alone, to place a decal object of your own.

The images are shipped with the game by Compile and with a prefab when one is saved. The MCP `create_object` tool takes
`type: "Decal"`, and its `properties` may also set the decal's settings (`Texture`, `Color`, `Opacity`...); to change
them later, `set_properties` with `component: "Decal"`. `screenshot` (with `focus` to frame it) shows the result.

## Skeletal animation

Import a model with bones and animations (FBX, glTF/GLB or DAE, from Mixamo or Blender for instance) and its animations come
with it: put an **`Animator`** on the object and press Play. The skinning (bending the mesh with its bones) runs on the GPU,
shadows and reflections included. Models without bones load exactly as before; a model with only animated parts (a fan, a door)
keeps its node tree so its animation plays too.

| Setting | |
|---|---|
| `Clip` | the animation played at start (empty: the first one) |
| `Speed`, `Loop`, `Paused` | playback; a negative speed plays backwards |
| `FadeTime` | seconds spent blending when you switch clips |
| `PlayOnStart` | start `Clip` when the scene starts |

```csharp
public class Hero : Script
{
    public override void OnStart()
    {
        var animator = Self.GetScript<Animator>();
        animator.AddEvent("Run", 0.25f, () => Game.Log("left foot"));   // runs whenever the clip passes 0.25 s
        animator.ClipFinished += clip => { if (clip == "Attack") animator.Play("Idle"); };
    }

    public override void OnUpdate(float dt)
    {
        var animator = Self.GetScript<Animator>();
        if (Game.IsKeyDown(Keys.Space)) animator.Play("Attack", loop: false);
        else if (animator.CurrentClip != "Attack" || !animator.IsPlaying) animator.Play(Game.IsKeyDown(Keys.W) ? "Run" : "Idle");
    }
}
```

`Play(name, fade, loop)` cross-fades from the clip playing (asking for the one already playing does nothing); `Stop()` returns
to the rest pose, `Seek(seconds)` jumps, `Clips` lists the names, `CurrentClip`, `Time`, `NormalizedTime` and `IsPlaying` tell
where it is. `TryGetBonePosition("RightHand", out var position)` gives a bone's world position (to hang a weapon on it).

Limits: at most 128 bones per mesh and 4 bones per vertex; culling uses a generous box around the model (arms swing out of
its rest shape); clicking an animated object in the editor picks its rest shape.

## Navigation (navmesh)

A **navigation mesh** tells agents where they can walk and finds the shortest way between two points, around walls and
over steps and ramps. It is baked from the scene's colliders (anything solid, the terrain included), sized for your agents.

1. Put a **`NavMeshSurface`** on any object (an empty "Navigation" object is fine) and set the agent size: `AgentRadius`,
   `AgentHeight`, `StepHeight` (highest step they climb), `MaxSlope` (degrees) and `CellSize` (smaller = more exact, slower
   to bake). It bakes when the scene starts. Tick `ShowMesh` to see the polygons as blue lines.
2. Put a **`NavMeshAgent`** on what should walk (`Speed`, `TurnSpeed`, `StoppingDistance`, `FootOffset` = distance from the
   object's origin to its feet) and send it somewhere:

```csharp
public class Wanderer : Script
{
    public override void OnUpdate(float dt)
    {
        var agent = Self.GetScript<NavMeshAgent>();
        if (!agent.HasPath && Game.NavMesh?.RandomPoint() is { } spot) agent.SetDestination(spot);
    }
}
```

`SetDestination` returns false when there is no mesh or the point is too far from it; an unreachable destination sends the
agent to the closest reachable point. `Stop()`, `Warp(position)`, `HasPath`, `RemainingDistance`, `Velocity`, `Path` and
the `Arrived` event are there too. Agents and moving rigid bodies are left out of the bake (they do not block the mesh); a
`Rigidbody` on an agent would fight it, so do not add one.

The same queries are available without an agent, on `Game.NavMesh` (a `NavMesh`, null until baked):

| Call | Returns |
|---|---|
| `Game.FindPath(from, to)` | a `NavPath`: `Status` (Complete, Partial, Failed), `Corners`, `Length` |
| `mesh.TryGetNearestPoint(p, out point, maxDistance)` | the mesh point closest to `p` |
| `mesh.IsOnMesh(p, tolerance)` | whether `p` is walkable |
| `mesh.RandomPoint()` | a random walkable point (null if the mesh is empty) |

`NavMeshSurface.Bake()` rebakes after the level changes (a wall that falls); `NavMesh.Build(scene, settings)` bakes by hand.

How it works: the world is sampled on a grid (floors, and the bands that walls and ceilings take up); a cell is walkable if
the slope, step height and headroom allow it and it is at least `AgentRadius` from any edge; walkable cells are merged into
rectangles and linked to their neighbours; A* runs over the rectangles and the funnel algorithm pulls the path tight.
Cells are sampled at their centre, so geometry thinner than `CellSize` (a fence) can slip through: keep `CellSize` below it.

## Game saves (`SolciteEngine.Player.Data`)

Scripts save and load the player's progress with a few functions they can call directly (they are members of
`Script`; any other class calls them on `SaveData`, e.g. `SaveData.DataSave(data, "slot1")`). `_Usings.cs` of new
projects already has `global using SolciteEngine.Player.Data;`; in an older project add `using SolciteEngine.Player.Data;`
at the top of a script to use `SaveData`, `SaveDataException` or `[SaveIgnore]`.

| Call | What it does |
|---|---|
| `DataSave(data, name)` | Saves `data` under `name`. **A save with that name is replaced** (saving over a slot is the normal case). |
| `DataUpdate(name, data)` | Replaces the existing save `name`. Throws a `SaveDataException` if there is none (catches typos in slot names). |
| `DataDelete(name)` | Deletes the save; returns `false` if there was none (not an error). |
| `DataLoad<T>(name)` | Reads the save back as a `T`. Throws a `SaveDataException` if there is none. |
| `DataLoad(name, defaultValue)` | Same, but returns `defaultValue` when there is no save (first launch). |
| `DataExists(name)`, `DataList()` | Is there a save with that name / every save name, most recent first. `SaveData.DataSavedAt(name)` gives its date. |

```csharp
public class Progress
{
    public int Level = 1;
    public Vector3 Position;
    public List<string> Items = new();           // give collections a starting value
    public Dictionary<string, int> Coins = new();
    [SaveIgnore] public float Timer;              // not saved
}

public class SaveSystem : Script
{
    public override void OnStart()
    {
        var p = DataLoad("slot1", new Progress());   // a new Progress on the first launch
        Self.Position = p.Position;
    }

    public override void OnKeyDown(Keys key, Vector3 mouseWorld, Vector3 cameraPosition)
    {
        if (key == Keys.F5) DataSave(new Progress { Level = 2, Position = Self.Position }, "slot1");
        if (key == Keys.F9 && DataExists("slot1")) Self.Position = DataLoad<Progress>("slot1").Position;
        if (key == Keys.Delete) DataDelete("slot1");
    }
}
```

**What can be saved**: your own classes and structs (their public fields and public get/set properties), numbers,
`string`, `bool`, `char`, enums, `DateTime`, `TimeSpan`, `Guid`, nullable values, `Vector2/3/4`, `Vector2i/3i/4i`,
`Quaternion`, `Color4`, arrays, `List<T>` and `Dictionary<K, V>` (string, number or enum keys). Engine objects
(`GameObject`, `Script`, `Sound`...) are refused with a clear message: save their `Position`, `Name` or whatever you
need and rebuild them when you load. A field added to your class after a save was written simply keeps its default
value when that older save is loaded; fields that no longer exist are ignored.

In the compiled (Native AOT) game, give collection fields a starting value (`= new()`) and avoid a collection inside
another collection (`Dictionary<string, List<int>>`): the game cannot build those from nothing and `DataLoad` says so.
Lists of your own classes/structs and arrays work everywhere.

**Where**: one readable JSON file per save, `<name>.save.json`, in `%LocalAppData%/SolciteEngine/Saves/<game>/`
(Windows) or `~/.local/share/SolciteEngine/Saves/<game>/` (Linux). `<game>` is the project's name: the editor and
the compiled game share their saves, and saves made while playing in the editor are real files that stay after you
stop. Any name works (`"Partie 1"`, `"été"`, `"a/b"`: unusual characters are escaped in the file name). Set
`SaveData.Folder` to use another folder. Files are written to a temporary file first, so a crash never leaves a
half-written save. A failure (disk full, damaged file, save of another type) is a `SaveDataException` whose message
names the save and the reason; like any exception in a script it disables the script and is logged, so wrap the call
in `try`/`catch (SaveDataException e)` to handle it yourself.

## Custom shaders (the SolciteEngine shader language)

A `.shader` file in `Shaders/Custom` describes how a surface looks, and optionally how its vertices move; the engine
builds a full lit shader from it, so lighting, shadows, fog, rain, puddles and caustics keep working. Pick it in the
Inspector (Shader), or `obj.SetShader("Name")`. Files reload by themselves when saved; errors show in the Inspector
with their line numbers. Shaders > New shader starts from a commented template.

```glsl
param color Tint = (1.0, 0.4, 0.1)
param float Speed = 2.0 range 0 10              // a slider in the Inspector
param bool Animate = true                       // a checkbox
param vec2 Scroll = (0.1, 0.0)
param texture Mask = "Assets/Textures/mask.png" // white when empty or missing

vertex                                          // optional: move the vertices (world space)
{
    position += normal * sin(time * Speed + position.y * 4.0) * 0.03;
}

surface
{
    float n = fbm(position * 3.0, 4);
    albedo = base * Tint * (0.8 + 0.4 * n);
    emission = Tint * texture(Mask, uv + Scroll * time).r * (Animate ? 0.5 + 0.5 * sin(time * Speed) : 1.0);
    normal = bump(normal, position, n, 0.3);
    alpha = n + 0.2;                            // below 0.5 the pixel is cut away
}
```

| | |
|---|---|
| **params** | `float` (with `range min max` for a slider), `color`, `vec2`, `vec3`, `bool`, `texture "path"`; per-object values in the Inspector, from code `obj.SetShaderParam("Speed", 3f)`, `obj.SetShaderTexture("Mask", path)` |
| **surface reads** | `uv`, `position` (world), `localPosition` (model), `objectPosition`, `view`, `time`, `base` (colour and texture), `vertexColor`, `screenUV`, `sunDirection`, `sunColor`, `wetness` |
| **surface sets** | `albedo`, `emission`, `shininess`, `specular`, `normal` (bumps), `alpha` (cut-out below 0.5) |
| **vertex** | changes `position`, `normal`, `uv`; reads `localPosition`, `objectPosition`, `time`, `vertexColor` (shadows and reflections keep the unmoved shape) |
| **library** | `noise(p)`, `fbm(p, octaves)`, `voronoi(p)` (distance, cell id, edge), `hash(p)`, `hash2(p)`, `remap`, `saturate`, `rotate(p, angle)`, `hsv(c)`, `rgbToHsv(c)`, `fresnel(normal, view, power)`, `stripes`, `checker`, `circle`, `triplanar(tex, position, normal, scale)`, `bump(normal, position, height, strength)` (surface only) |

Examples in `Shaders/Custom`: **Pulse** (glow), **Dissolve** (noise + cut-out + burning edge), **Sway** (wind in grass,
plants and flags, a vertex block), **Hologram** (fresnel rim, screen-space scanlines, a texture param). Compile ships the
`.shader` files and their textures with the game.

### Screen shaders (the whole picture: PS1, CRT...)

A `.shader` file with a `screen` block changes the whole picture instead of one object. Add it to a scene's **Volume**
(Hierarchy > Volume > *Add screen shader*, or drag its tile from Project > Shaders into the view); each scene has its own
list, run in order after the built-in effects, with the `param` settings in the Inspector. **New screen shader** in
Project > Shaders starts one from a template.

```glsl
// Shaders/Custom/Posterize.shader
param float Levels = 6.0 range 2 32
// stage hdr             // optional: run before tone mapping, on linear light (the default runs after it)
// vertexSnap 160        // optional: vertices snap to a 160-row screen grid while it is on (the PS1 wobble)

screen
{
    color = floor(color * Levels + 0.5) / Levels;
}
```

The block reads and changes `color` (this pixel), reads `uv` (0..1), `resolution` (pixels), `time`, `depth` (metres from
the camera to what is seen there), `worldPosition` (where that is in the world: `worldPosition.y` is its height) and
`cameraPosition`, and can call `sampleScene(uv)`, `sampleDepth(uv)`, `sampleWorld(uv)`, `isSky(uv)`, `dither(pixel)`
(4x4 Bayer, -0.5..0.5) and the library above. For example `if (!isSky(uv) && worldPosition.y < 20.0) color *= 0.5;`
darkens everything below 20 m. Bundled: **PS1** (240p big pixels, 15-bit colour with dithering, vertex wobble, optional short fog) and
**CRT** (curved glass, scanlines, RGB mask, colour bleed). From a script:

```csharp
Game.Volume.AddScreenShader("PS1");
Game.Volume.GetScreenShader("CRT")?.Set("Curvature", 0.2f);
```

Screen shaders also read `sunDirection` (towards the sun) and `sunColor` (its light, zero when it is off).

### Sky shaders (your own sky and sun)

A `.shader` file with a `sky` block draws the sky. Pick it in Hierarchy > **Environment** > Sky > *Shader* (or drag its
tile into the view); **New sky shader** in Project > Shaders starts one. `color` starts as the engine's sky in that
direction (the physical atmosphere with its clouds, or the gradient): keep it, change it or replace it. It reads
`direction`, `sunDirection`, `sunColor`, `sunSize` (radians), `time` and `cameraPosition`, and can call
`sunDisc(direction, sunDirection, size)`, `skyColor(direction)` and the library. Colours are linear light (the sun is far
brighter than 1). Storm and fog still cover it. Bundled: **ToonSky** (day / sunset / night gradient that follows the sun,
a hard toon sun with a glow ring, a moon and stars).

```glsl
sky
{
    vec3 mine = mix(vec3(0.9, 0.5, 0.3), vec3(0.1, 0.2, 0.6), saturate(direction.y));
    mine += sunColor * sunDisc(direction, sunDirection, 0.05) * 10.0;   // a big sun
    color = mine;
}
```

In **Environment**, the **Sun** can be switched off (light and disc), keep its light but hide the disc, or be removed and
added again; the **Physical sky** can be switched off, which draws the Top / Horizon / Bottom gradient instead (with the
sun's disc) and leaves the ambient light to you.

## Packages (`SolcitePackage_<name>.zip`)

A package bundles scripts, shaders and assets so they can be shared between projects. It is a zip file named
`SolcitePackage_<name>.zip` (or `.solcitepackage`). **Drop it onto the editor window** and its files go to the project's usual
folders; the scripts are recompiled and the shaders reloaded straight away.

```
SolcitePackage_Fx.zip
  package.json          optional: { "version": "1.0", "description": "..." }
  Scripts/              *.cs                       -> assets/Scripts
  Shaders/              *.shader                   -> assets/Shaders/Custom
  Models/ Textures/ Sounds/ Prefabs/ Skybox/       -> the same folders in assets/ (sub-folders are kept)
```

- Every install is listed in `packages/<name>.json` at the project root. Installing the same package again **updates** its own files.
- A file that already exists in the project (or comes from another package) is **never overwritten**; the editor says which were kept.
- Only known file types are installed (no `.dll` or `.exe`), and nothing can be written outside the project's `assets/` folder.
- A package's scripts are C# code that runs in your game: only import packages you trust.

### Bundled package: Particles

`packages-src/SolcitePackage_Particles.zip` (sources in `packages-src/Particles/`, rebuilt with `packages-src/build.sh`) adds
the **ParticleEmitter** script and the **Particle** (glowing dot) and **ParticleSmoke** (ragged puff) shaders. Attach
`ParticleEmitter` to any object and pick a preset (Fire, Smoke, Sparks, Explosion, Magic), or tune the rate, lifetime, speed,
cone `Spread`, `Gravity`, `Drag`, sizes, colours and opacity in the Inspector. From code: `emitter.Burst(30)` throws particles
now, and `ParticleEmitter.Explode(scene, position)` plays a one-shot explosion that cleans itself up. Particles are pooled
quads that face the camera, blended through the object opacity.

## Prefabs

A prefab is a reusable object saved to `Prefabs/<Name>.prefab` (JSON): the object and its children, with their mesh,
material, texture, custom shader, tag, collision and scripts (with their settings).

- **Make one**: select an object, type a name in the Inspector's **Prefab** section and press **Save as prefab**.
  Models and textures from outside the project are copied into `Assets/` so the game finds them (a texture generated
  in code is left out, with a warning).
- **Place copies**: **Assets > Prefabs**, click (in front of the camera) or drag into the viewport.
- **Edit all copies**: change one copy, then **Apply** (saves it into the prefab and rebuilds every other copy, which
  keep their own name, place and rotation). **Revert** throws away a copy's changes, **Unlink** detaches it.
- **From code**: `Game.SpawnPrefab("Enemy", position)` in a script, or `Prefab.Spawn(scene, "Enemy", position)`.

`Prefabs/Player.prefab` is an example: the walking capsule with `PlayerController`. The build copies `Prefabs/` next
to the executable, and copies keep their link (`GameObject.PrefabName`) through Compile.

## Performance

- **Frustum culling**: objects outside the camera's view are not drawn; water and puddle reflections cull against
  their own mirrored view, and the shadow pass skips casters outside the sun's shadow box.
- **Occlusion culling (Hi-Z)**: after the opaque objects are drawn, the depth buffer is turned into a pyramid of the
  farthest depth per block (GL 4.1, fragment passes), and the bounding box of every object with at least
  `renderer.Occlusion.MinTriangles` (64) triangles is tested against it in one batched pass. An object whose box is
  entirely behind the occluders is skipped. Answers come back through an asynchronous readback, so the CPU never waits,
  but they are one to two frames old. Safeguards: the screen margin grows with camera motion, an object is skipped only
  after two consecutive hidden tests (visible again at once), a camera cut resets everything, and objects near the camera
  are never hidden. `renderer.Occlusion.ObjectsTested` and the margin show in the debug panel.
- Opaque objects are drawn front to back, so hidden pixels are rejected before shading.
- `renderer.FrustumCulling` / `renderer.OcclusionCulling` switch them off; the debug panel's Performance section shows
  how many objects were drawn, off screen, hidden and skipped for shadows.

**Model import**: textures are decoded on all CPU cores while the meshes are built, collision is prepared in the
background, and meshes sharing a material are merged (fewer draw calls). The log shows each model's load time.
glTF/GLB textures come along automatically: embedded images (`*0`, or by their file name), external files (also with
spaces, written `%20`) and the base colour slot. A model dropped onto the editor from outside the project is copied,
with its textures and side files, into `Assets/Models/<name>/`.

## Terrain

```csharp
var terrain = new Terrain(width: 80f, depth: 80f, resolution: 160);   // a flat heightfield object
scene.Add(terrain);
terrain.Sculpt(TerrainBrush.Raise, worldPoint, radius: 6f, strength: 4f, deltaTime);   // Raise, Lower, Smooth, Flatten, Noise
terrain.Paint(worldPoint, 6f, Color4.Orange, strength: 3f, deltaTime);                  // vertex colours
terrain.Apply();                                                                        // update mesh + normals
terrain.FinishEdit();                                                                   // rebuild collision (end of a stroke)
float y = terrain.GetHeight(x, z);   bool hit = terrain.Raycast(ray, out var point);
```

In the editor choose the **Terrain** tool and hold the left mouse button over the ground: pick Raise, Lower (or Shift
to invert), Smooth, Flatten (levels to where you clicked), Noise or Paint, with a radius, strength and colour palette.
The terrain is a normal object with mesh collision; the generated game stores its heights and colours as base64. Do not
rotate or scale it. It is coloured per vertex (no texture layers yet).

## Grass

```csharp
scene.Grass = new GrassLayer { Height = 0.45f, WindStrength = 0.35f };
scene.Grass.Scatter(new Vector2(-20, -20), new Vector2(20, 20), density: 40f,
    (x, z) => terrain.GetHeight(x, z));          // return null where no grass should grow
```

Thousands of blades drawn with GPU instancing (one draw call per 16 m chunk on screen).
Every blade has its own height, width, facing, lean and shade, and the field has noise patches (lush, tall and dark
in places, shorter and drier in others) and a few wildflowers. Blades turn partly towards the camera so they never
vanish edge-on, wind gusts roll across the field as visible waves of lighter grass, bend away from objects tagged
`Player` walking through them, get the sun's shadows, glow when the sun is behind them, darken when wet, and thin out
gradually towards `MaxDistance`. Settings: `Height`, `Width`, `BaseColor`, `TipColor`, `WindStrength`, `WindSpeed`,
`WindDirection`, `MaxDistance`, `PlayerBendRadius`, `Flowers` (share of blades that are flowers, 0.015). Brushes from code: `Paint(center, radius, density, ground, random)`,
`Erase(center, radius, fraction, random)`, `Reground(...)`.

**In the editor**: Terrain tab > Grass > **Paint grass** (or the Grass brush of the Terrain tool): left-drag on any ground,
terrain or not, to grow grass up to the chosen density; Shift removes it. It never grows under water and follows the
terrain when you sculpt. Compile saves every blade with the map.

## Object API

```csharp
var tree   = new GameObject(LoadModel("Assets/Models/tree.obj"), 0, 0, 0);   // cached by path
var crate  = new GameObject(Primitives.Cube(), 2, 0.5f, -3) { Name = "Crate", Color = Color4.Orange };
var ground = new GameObject(Primitives.Plane(50, 50), 0, 0, 0);
scene.Add(tree, crate, ground);

crate.SetTexture("Assets/Textures/crate.png");
crate.OnUpdate = (self, dt) => self.RotateY(40f * dt);       // behaviour without subclassing
crate.AddChild(new GameObject(Primitives.Sphere(0.2f), 0, 1.1f, 0));

crate.LookAt(tree);
float d = crate.DistanceTo(tree);
bool hit = crate.Intersects(tree);                            // AABB test
var clone = crate.Clone();                                    // shares the model
crate.Destroy();                                              // leaves the scene, releases the model

GameObject? picked = scene.Raycast(origin, direction);        // closest hit, triangle accurate
scene.Find("Crate"); scene.FindByTag("enemy");
```

Properties: `Name Id Tag Enabled Visible Parent Children`, `Position X Y Z`, `Rotation` (quaternion),
`EulerAngles` (degrees), `Scale` / `UniformScale`, `Color Opacity Shininess Unlit Material`,
`CastShadow ReceiveShadow Wireframe CullFace`, `Bounds` (world AABB), `BoundingSphere`, `OnUpdate`,
`OnKeyDown OnKeyHeld OnKeyUp` (see below).
Methods: `SetPosition Translate Rotate RotateX/Y/Z SetScale LookAt AddChild RemoveChild Clone DistanceTo
Intersects SetTexture SetMaterial SetColor Destroy Update Draw`.

### Materials (PBR)

`obj.Material` is a metallic-roughness (PBR) material: lights use a Cook-Torrance GGX specular lobe, and the sky's
light (image-based lighting) is reflected on top.

| Property | Meaning |
|---|---|
| `Metallic` | 0 = plastic, wood, stone; 1 = bare metal (tinted reflections, no diffuse). `-1` (default) = not set: the model's value, or 0 |
| `Roughness` | 0 = mirror, 1 = matt. `-1` (default) = not set: the model's value, or derived from `Shininess`, so older scenes look the same |
| `Emissive`, `EmissiveIntensity` | light the surface gives off itself; above 1 it glows through the bloom |
| `SpecularStrength` | reflectance of non-metals (0.5 = the usual 4%) |
| `MetallicRoughnessMap` | glTF layout: green = roughness, blue = metallic (multiplied with the two values above) |
| `OcclusionMap` | red = ambient occlusion; dims the sky light in crevices (for glTF this is usually the same image as the metallic-roughness map) |
| `EmissiveMap` | colour of the glow |

glTF/GLB models bring their own factors and maps; the inspector's Material section edits the object-level values, which
override the model's. `obj.Material.Metallic = 1f; obj.Material.Roughness = 0.25f;` makes a polished metal.
Separate roughness-only or metalness-only images (FBX/OBJ) are not read yet.

### Reflection probes

A `ReflectionProbe` photographs the scene from a point (six renders into a cubemap, blurred into one level per roughness) so
shiny surfaces reflect the real surroundings instead of only the sky. Add one with the Hierarchy's "+" menu (Reflection
probe) or in code:

```csharp
scene.ReflectionProbes.Add(new ReflectionProbe(new Vector3(0, 1.6f, 0)) { Radius = 12f, Realtime = false });
```

| Property | Meaning |
|---|---|
| `Position`, `Radius` | where the picture is taken, and how far it serves (an object uses the closest probe whose range reaches it; it fades out towards the edge) |
| `BoxProjection`, `BoxSize` | treat the picture as taken inside a box (default twice the radius): reflections then stick to the walls of a room or yard. Off for open land |
| `Resolution` | pixels per side (64 .. 512, default 128) |
| `Realtime`, `Interval` | false: taken once when the scene starts (call `Recapture()`, or press Capture in the editor, after changing the scene); true: retaken every `Interval` seconds, at most one probe per frame |
| `Intensity` | brightness of the reflection |
| `DiffuseInfluence` | 0 = reflections only; 1 = the picture also lights the objects near it (a coloured wall tints them), replacing the sky's ambient light |

The picture contains the opaque objects and the sky (not water, grass or transparent objects) and no post-processing. The
water and the puddles keep their own mirrors. Metallic, low-roughness materials show it best.

### Key callbacks

Any object can react to the keyboard. The callbacks are properties that can be null (the default); when set they are
called **automatically** for every key, on every enabled object that has one, with no selection needed.

```csharp
// (key, mouse position in the world, camera position, this object's position, the object, delta time)
player.OnKeyHeld = (key, mouse, camera, position, self, dt) =>      // every frame while a key is down
{
    var forward = position - camera; forward.Y = 0; forward.Normalize();
    if (key == Keys.Up) self.Translate(forward * 4f * dt);          // walk away from the camera
};
player.OnKeyDown = (key, mouse, camera, position, self, dt) =>      // once, when a key goes down
{
    if (key == Keys.F) self.SetPosition(mouse.X, position.Y, mouse.Z);   // teleport to the mouse cursor
};
player.OnKeyUp = null;                                              // when a key is released
```

- `mouse` is the world point under the cursor: where the cursor ray hits the scene, else where it crosses the ground
  plane (`y = 0`), else 100 units along the ray. While the mouse is captured (F1) it is the screen centre.
- `self` is passed so one lambda can be shared by several objects; `Clone()` copies the callbacks.
- They are skipped while a UI text box has focus. WASD/QE also fly the camera: set `window.FreeCamera = false`
  if your objects use those keys.

Conventions: right-handed, Y up, an object's forward is local **-Z**. Colours are given in sRGB and converted to
linear for lighting; the post pass applies tone mapping + gamma (turning it off shows raw linear output, which
looks dark).

Ownership: a `GameObject(Mesh)` owns that mesh (wrapped in its own model); don't pass the same `Mesh` to two
objects — build a `Model.FromMesh(mesh)` and share the model, or use `Clone()`.

## How to…

**Add a primitive** — add a static method to `Utils/Primitives.cs` that builds `Vertex[]` + `uint[]` and returns
`new Mesh(vertices, indices, generateTangents: true)` (use `PrimitiveType.Lines` for line meshes, with
`Unlit = true` on the object).

**Load a model** — drop the file (obj, fbx, gltf, …) and its textures into `Assets/Models/`, then
`new GameObject(LoadModel("Assets/Models/thing.obj"))`. `Model.TryLoad(path)` returns null with a warning instead
of throwing. Diffuse/specular/normal (or OBJ "bump") maps and the diffuse colour are picked up from the material.

**Add a light**

```csharp
scene.AddLight(new PointLight(new Vector3(0, 2, 0), Color4.Red, intensity: 4f, range: 10f)); // max 8
scene.Spot = new SpotLight(position, direction) { InnerAngle = 15, OuterAngle = 25 };
scene.Sun  = new Sun { TimeOfDay = 16f };                                                    // see "The sun" below
```

**Spot light shadows** — `new SpotLight(...) { CastShadow = true }` (or "Cast shadow" in the inspector): objects with
`CastShadow` then block that light. Each shadow-casting spot costs one extra depth pass, rendered into a tile of a shared
atlas (1024 x 1024 per spot, up to 4 spots). Point lights do not cast shadows. Custom shaders get 4 texture slots
(units 12 and 13 hold the reflection probe and the atlas).

**Add a debug panel** — add a `DrawMyPanel()` method to `UI/DebugUI.cs` using `Gui` widgets (`g.Slider("Label", value, min, max, v => ...)`, `g.Button(...)`), and call it
from `Draw`. It has access to `_window.Scene`, `_window.Camera` and `_window.Renderer`.

**Skybox** — put `right/left/top/bottom/front/back` images (png/jpg/bmp/tga) in `Assets/Skybox/`. Without them the
physically based sky (below) is used.

## The sun

`scene.Sun` is a `Sun`, not a generic light: it has a place in the sky and drives the scene's shadows.

```csharp
scene.Sun = new Sun { TimeOfDay = 16f, TimeSpeed = 0.5f, Latitude = -30f, Declination = 23f, NorthRotation = -40f };
scene.Sun.Elevation; scene.Sun.Azimuth;            // degrees above the horizon / compass bearing (read-only)
scene.Sun.Direction = new Vector3(-1, -2, -1);     // or aim it by hand (switches AutoPosition off)
```

- **Position**: `TimeOfDay` (hours), `TimeSpeed` (in-game hours per real second), `Latitude`, `Declination`
  (season), `NorthRotation` (turns the compass). Axes: +X east, -Z north. `AutoPosition` false = use `Direction`.
- **Light**: `Color`, `Intensity`, `Enabled`; `AtmosphericLighting` tints and dims it by the air it crosses (orange and
  weak at sunset, off at night, only with a `PhysicalSky`). `LightColor` is what the renderer actually uses.
- **Disc** (in the physical sky): `AngularRadius`, `DiscBrightness`.
- **Shadows**: `CastShadow`, `ShadowSize`, `ShadowCenter`, `ShadowBias`.

## Physically based sky

`PhysicalSky` is a single-scattering atmosphere (Rayleigh + Mie, ray-marched in `Shaders/sky.frag`) lit by `scene.Sun`.
Give it to a `Skybox` instead of a cubemap:

```csharp
scene.Skybox = new Skybox(new PhysicalSky { MieCoefficient = 0.03f });
```

- It describes the air only: `Brightness`, `MieCoefficient` + `MieAnisotropy` (haze), `RayleighCoefficient` (air
  colour), `PlanetRadius`/`AtmosphereHeight`, `GroundAlbedo`, `Stars`, `AmbientScale`, `NightAmbient`, plus image-based lighting: `ImageBasedLighting`, `IblDiffuse`, `IblSpecular` (the sky lights objects from every direction and shiny surfaces reflect it; 9 spherical harmonics rebuilt when the sun or sky changes).
- With the sun's `AtmosphericLighting` on, it also sets the scene's ambient colour/intensity from the sky, so shadows,
  sun rays and bloom follow the time of day.
- Limits: single scattering only (no multiple scattering or ozone), so twilight is darker than reality, and
  the ground below the horizon is a flat approximation. The Lights panel has live controls.

### Volumetric clouds

```csharp
scene.Skybox = new Skybox(new PhysicalSky { Clouds = new CloudLayer { Coverage = 0.55f, WindSpeed = 15f } });
```

`CloudLayer` ray-marches a layer of 3D noise that follows the earth's curvature (it bends down to the horizon instead
of being a flat ceiling). The shape is a 128³ Perlin-Worley noise eroded by a 64³ Worley detail noise, with a 256²
weather map for coverage and cloud type, all generated at startup (a few seconds, once per `Seed`). Lighting: Beer-Lambert
absorption, multiple-scattering octaves (thick clouds stay bright inside), a dual-lobe phase function (silver lining
towards the sun), the "powder" darkening of edges seen away from the sun, self-shadowing, sky light on the tops and light
bounced from the ground on the bases, and haze with distance. The sun's colour and the time of day tint them.
The same cloud field (`Shaders/cloud_field.glsl`) casts the shadows on the ground, the volumetric fog's shade and the
sun's shafts.

- Shape: `Coverage`, `Density`, `Altitude` and `Thickness` (metres), `ShapeSize`, `DetailTiling`, `DetailStrength`, `Seed`.
- Cloud type: `CloudType`, 0 = flat stratus sheet, 0.5 = stratocumulus, 1 = towering cumulus (0.75 default).
- Randomness: a seeded weather map makes some areas clear, others overcast, mixes flat sheets with tall towers
  (`Variation`, 0 = uniform, 0.6 default; `WeatherSize`, metres per weather pattern). The shapes also slowly boil and
  change over time (`Evolution`, 0 = frozen). Change `Seed` for a different sky.
- Motion: `WindDirection`, `WindSpeed`. Light: `SunIntensity`, `AmbientIntensity`, `Anisotropy`, `Tint`, `Haze`.
- Quality: `Steps` (32, looking straight up), `MaxSteps` (96, for long grazing rays near the horizon), `LightSteps` (6),
  `MaxDistance` (100 km). `HalfResolution` (on) marches the main view's clouds at half resolution with a new jitter every
  frame and blends the frames together, reprojected as the camera turns (`TemporalBlend`, weight of the new frame,
  0.12): about four times cheaper and free of grain. Water mirrors and reflection probes march their own, smaller images.
  `Enabled = false` hides them.
- Limits: the layer cannot be seen from above (the camera stays below the cloud tops), and very fast camera turns can
  leave a frame or two of softer clouds while the accumulation catches up.

## Water

```csharp
// A lake: a heightmap ground with a basin, and water at level -0.3 over it (see Program.cs).
var ground = new GameObject(Primitives.Heightmap(50, 50, 160, (x, z) => /* height at x, z */ 0f), 0, 0, 0);
var lake = new Water(x: 9f, level: -0.3f, z: -6f, width: 14f, depth: 14f) { WaveHeight = 0.07f };
scene.Add(lake);
```

**In the editor**: Assets > World > **Water (lake)** — click it for a 16 x 16 m lake in front of the camera, or drag it
into the viewport to place it. On a terrain it digs its own basin; elsewhere it sits just above the ground. The new
water is selected: move it with **W** (the up arrow changes its level), resize it with **R** (or type Width / Depth in
the Inspector), **Dig basin** lowers the terrain under it to match a new size, **Del** removes it. Click a water surface
in the viewport (or in the Hierarchy) to select it again.

**Sea to the horizon**: tick **Reach horizon** (`ReachHorizon = true`): the water then follows the camera out to the end
of the view, and below the horizon the sky is drawn as distant sea (its deep colour turning into a mirror of the sky),
so there is no grey band or edge between the sea and the sky. Only its level is used.

**Size and detail**: `Width` and `Depth` can be changed at any time. The surface is drawn as a quadtree of tiles: the
nearest are `TileSize` metres, and they double in size at every doubling of `LodDistance`; every tile has the same
`Detail` x `Detail` grid, so a sea of several kilometres takes a few dozen draw calls. Before a tile hands over to the
larger one, its in-between vertices glide onto the larger grid (geomorphing), so the change never pops; small strips
hanging under the tile edges hide any remaining seam. Waves too small for a tile's grid are averaged away (mipmaps)
instead of turning jagged, and the lighting is per pixel, so distant tiles do not look faceted.

**Waves (FFT ocean)**: the surface is real ocean noise (Tessendorf, "Simulating Ocean Water"): a 128 x 128 patch summing
16384 waves drawn at random from an ocean spectrum (Phillips) around `WindDirection` (`DirectionSpread` sets how
tightly), each moving at the speed real water waves of its length move. Every frame the spectrum is turned into heights,
slopes and choppy sideways displacement with inverse FFTs on a background thread. The patch is drawn twice, as is and 2.7x larger turned by 34 degrees, so it never visibly
repeats; a third, smaller copy adds the fine chop real water always has, so it glitters and breaks up reflections even
with the ripple layers off. `WaveLength` is the longest waves, `WaveHeight` a typical crest, `Choppiness` sharpens them, and foam forms
where the surface folds over (whitecaps). The small ripples on top are periodic Perlin noise with domain warping, in
layers turned at odd angles, with slow rougher and calmer patches. `EdgeFade` (metres, wider with distance) makes the
outer border of a rectangle of water fade out instead of ending in a hard straight line.

`Water` is a rectangle at a given level (it is not a `GameObject`; the scene keeps a separate `Waters` list). It draws:

- **Reflections** of the scene and the sky (clouds included): the scene is rendered mirrored in the water plane into a
  target at 3/4 of the screen resolution (`ReflectionScale`), with everything below the surface clipped away.
- **Refraction** of what lies under the surface, bent by the ripples, with colour that absorbs with depth
  (`Absorption`: red disappears first) and turns from `ShallowColor` to `DeepColor`; the depth comes from the depth buffer.
- **Waves**: FFT ocean waves moving the mesh (`WaveHeight`, `WaveLength`, `Choppiness`, `WindDirection`,
  `DirectionSpread`, `Speed`) plus scrolling ripple layers for fine detail, the finest only close to the camera (`RippleStrength`, `RippleScale`).
- A Fresnel mix between the two (`FresnelF0`), a sun glint (`SpecularStrength`, `Shininess`) with pin-point
  `Sparkle`s on the ripples, sunlight through the wave tops (`CrestLight`), foam on crests and along
  shores or around submerged objects (`FoamAmount`, `ShoreFoamWidth`) and a soft shoreline (`EdgeSoftness`).
- **Splashes and wakes**: anything that moves (an object driven by a script or `OnUpdate`) splashes when it drops in
  and leaves rings behind it as it moves through the water (`Interaction` sets the strength, 0 = none);
  `water.Splash(position, strength)` or `Game.Splash(position)` makes rings from code.
- **Caustics**: the light the waves focus onto everything under the water (lake bed, rocks, legs): a moving web of
  bright lines, strongest just under the surface (`Caustics`, 0 = none). Lapping foam bands roll in towards the shore.
- `GetHeightAt(x, z)` gives the wave height for floating objects (vertical motion only, so it is approximate);
  `Game.WaterAt(position)` finds the water under a point.

**Floating**: attach the `Buoyancy` script (Scripts/Buoyancy.cs): the object bobs on the real waves, tilts with their
slope, drifts with the wind and settles; `Density` sets how it floats (0.2 high like a cork, 0.5 half under, above 1 it
sinks), `Drag`, `Tilt` and `Drift` tune it. Out of the water it falls until it lands.

Every setting is a property, so it can also be set by name: `ParameterAccess.TrySet(lake, "WaveHeight", 0.1f)`. The
Water panel in the debug UI has live sliders. `Primitives.Heightmap(width, depth, subdivisions, height, color?)` builds
terrain from a height function (with optional vertex colours, used for the sandy lake bed).

Limits: no underwater view (the surface is hidden while the camera is below it), transparent objects are drawn after the
water so they do not show through it or in its reflection, the reflection is rendered at reduced resolution, and
objects do not make ripples or float by themselves.

## Post-processing effects

Effects are added in code (see the end of `Program.cs`) and tuned in code or by name (below). They run in the order added: **HDR**
effects first, then exposure + tone mapping + gamma, then **LDR** effects.

```csharp
var post = window.Renderer.Post;
post.Add(new DepthOfFieldEffect { FocusTarget = crate, FocusRange = 12f, MaxBlur = 6f });
post.Add(new BloomEffect { Threshold = 0.9f, Intensity = 0.5f });
post.Add(new SunRaysEffect());                 // follows scene.Sun
post.Add(new ChromaticAberrationEffect());
post.Add(new ColorGradingEffect { Saturation = 1.2f });
post.Add(new VignetteEffect());
post.Add(new FilmGrainEffect());

post.Get<BloomEffect>()!.Enabled = false;      // toggle or tweak at any time
post.Remove(someEffect);
```

| Effect | Stage | Needs |
|---|---|---|
| `BloomEffect` | HDR | threshold, soft knee, intensity, radius, iterations |
| `DepthOfFieldEffect` | HDR | scene depth; `FocusDistance` or `FocusTarget`, `FocusRange`, `MaxBlur` |
| `TaaEffect` | HDR | `Blend Clip JitterScale` (temporal anti-aliasing: sub-pixel camera jitter + reprojected history; no velocity buffer, so moving objects can ghost slightly; on by default, FXAA is off) |
| `MotionBlurEffect` | HDR | `Intensity MaxBlur Samples` (smears the image along the camera's motion, scaled to a 60 fps frame; moving objects are not tracked; off in the editor) |
| `LensFlareEffect` | HDR | `Intensity Ghosts Dispersal Chroma Halo HaloRadius Streak Glow` (ghosts, halo, streak and glow when the sun is in view; tinted by the sun, hidden by objects in front of it, gone in a storm or at night) |
| `SsgiEffect` | HDR | `Radius Intensity Thickness ColorBleed Rays Steps MaxBrightness FadeStart FadeEnd BlurSharpness` (screen-space global illumination: light bounced between visible surfaces, gathered by rays marched in the depth buffer, blurred depth-aware; runs after SSR and before SSAO and TAA; only sees what is on screen) |
| `SsaoEffect` | HDR | `Radius Intensity Power Bias FadeStart FadeEnd Blur BlurSharpness` (ambient occlusion from the depth buffer, depth-aware blur; runs before fog) |
| `SsrEffect` | HDR | `MaxDistance Thickness Intensity Steps FadeStart FadeEnd` (screen-space reflections: glossy / metallic surfaces reflect what is on screen, from their Metallic and Roughness; a miss keeps the sky / probe reflection; must stay first in the chain) |
| `ContactShadowsEffect` | HDR | `Length Thickness Intensity Steps FadeStart FadeEnd` (short screen-space ray towards the sun: small sharp shadows under rocks, stems, props; fades with distance and at sunset; runs after SSAO) |
| `SunRaysEffect` | HDR | volumetric shafts in the air (the sun's shadow map + the clouds), seen in every direction; plus the glare around the sun while it is on screen |
| `ChromaticAberrationEffect` | HDR | `Strength` |
| `ColorCorrectionEffect` | LDR | `Exposure Temperature Tint HueShift Saturation Vibrance Contrast Brightness Lift Gamma Gain` (all neutral by default) |
| `ColorGradingEffect` | LDR | simple version: `Brightness Contrast Saturation Tint` |
| `VignetteEffect` | LDR | `Intensity Radius Softness Roundness` |
| `FxaaEffect` | LDR | `Subpixel EdgeThreshold EdgeThresholdMin` (anti-aliasing for what MSAA misses; runs before sharpen) |
| `FilmGrainEffect` | LDR | `Strength` |

### Parameters by name

Every setting of every effect (and of the tone mapping, as `"ToneMapping"`) can be read and written by name, so
scripts, key bindings or config files do not need to know the effect classes. Names are case-insensitive; numbers,
`(r, g, b)` tuples, arrays and enum names are converted for you.

```csharp
post.Set("Bloom", "Intensity", 0.8f);                    // returns false and logs a warning if it does not fit
post.Set("ColorCorrection", "Lift", (0.02f, 0f, 0.05f)); // Vector3 from a tuple
post.Set("ToneMapping", "ToneMap", "Reinhard");          // enum by name
post.Set("Vignette", "Enabled", false);
float? v = post.Get("Bloom", "Threshold") as float?;
foreach (var line in post.Describe()) Console.WriteLine(line);   // "Bloom.Intensity: Single = 0.8", ...

bloom.SetParameter("Radius", 1.5f); bloom.Parameters;    // the same, directly on an effect instance
ParameterAccess.TrySet(anyObject, "Name", value);        // works on any object's public settings
```

Supported types: `float`, `int`, `bool`, enums, `Vector2/3/4` and `Color4`. Settings of other types (such as
`DepthOfFieldEffect.FocusTarget`) are set in code. If two effects of one kind exist, the first one is used.

**Write your own**: derive from `SinglePassEffect` (one fullscreen shader), or from `PostEffect` for multi-pass
effects. Put the fragment shader in `Shaders/fx_myeffect.frag` (it receives `vUV`, `uInput`, `uDepth`,
`uTexel`, `uAspect`), return its name from `ShaderName`, and set uniforms in `SetUniforms`. Effect shaders are
included in F5 hot reload. Override `Stage` to `PostStage.Ldr` to run after tone mapping, and `ShouldRun` to skip
the effect on frames where it has nothing to do.

## Notes

- Debug builds request a GL debug context and log driver messages; where that is unavailable (macOS) `glGetError`
  is polled once per frame instead.
- MSAA (4x) renders into an offscreen HDR target and is resolved before tone mapping; it falls back to no AA if
  the driver cannot create it.
- The skybox is drawn after opaque and before transparent objects so blended surfaces show the sky behind them.


## Animation projects (Sequenceur and Render)

Pick **Animation** in the launcher's *New project* tab (or `--new-project <folder> <name> --animation`). The project holds
a single script, `assets/Scripts/Sequenceur.cs`, and the editor adds an invisible **Sequenceur** object that carries it.
`infos.json` stores `"Type": "Animation"`; projects without a type are games.

```csharp
public class Sequenceur : Sequencer
{
    public override void Animate(float t)          // once per frame, t = seconds into the film
    {
        Shoot(new Vector3(MathF.Sin(t) * 9f, 3f, MathF.Cos(t) * 9f), new Vector3(0f, 1.2f, 0f), fov: 55f);
        Game.Find("Ball")!.Position = new Vector3(0f, 1f + MathF.Abs(MathF.Sin(t * 3f)), 0f);
    }
}
```

`Sequencer` (the base class) provides `Time`, `Progress` (0..1), `FrameCount`, `IsRendering`, `Smooth(t, from, to)`,
`Path(t, (time, Vector3)...)` and `Shoot(position, target, fov)`. Its public fields are the render settings, edited in the
Sequenceur object's Inspector:

| Field | Default | Meaning |
|---|---|---|
| `Duration` | 8 | length of the film in seconds |
| `Fps` | 30 | frames per second |
| `Width`, `Height` | 1920, 1080 | size of the video |
| `Samples` | 8 | times each frame is drawn and averaged (temporal anti-aliasing, GI and cloud noise converge) |
| `SuperSampling` | 1 | 2 draws at twice the size and shrinks it with a Lanczos filter (4x slower) |
| `Crf` | 14 | h264 quality (0 lossless, 18 visually lossless, 28 small) |
| `Output` | render.mp4 | file name, written to the project's `renders/` folder |
| `Loop` | true | while previewing with Play: restart at the end |

**Play** previews in real time (the clock follows the frame rate). **Render** stops Play, then for every film frame steps
the world by exactly `1/Fps` second (so the result never depends on how slow the drawing is), draws it `Samples` times at
`Width*SuperSampling` x `Height*SuperSampling` with adaptive quality off, quality 0 and denser SSGI / SSR rays, reads the
pixels back and pipes them to `ffmpeg` (`libx264`, `yuv420p`, `+faststart`). A progress panel shows the last frame, the
elapsed and remaining time; **Esc** or *Cancel* stops it. The scene is restored afterwards, as after Stop.

ffmpeg is looked up in `SOLCITE_FFMPEG`, next to the editor (`ffmpeg` or `ffmpeg/ffmpeg`), then on the PATH. Without it the
frames are written as PNG files in `renders/<name>_frames/`, with the command that turns them into a video.
Headless: `dotnet run --project SolciteEngine -c Editor -- --editor --project Project-Film --render` renders and exits.
Limits: motion blur sees no motion between the samples of one frame, and a script that uses the real clock or random numbers
without a seed gives a different film each time.
