using SolciteEngine.Core;
using SolciteEngine.Effects;
#if !EDITOR
using SolciteEngine.Generated;   // the compiled-in game: the Editor build ships none (it opens projects through ProjectLoader)
#endif
using SolciteEngine.UI;
using SolciteEngine.Utils;
using OpenTK.Mathematics;

// ---- Mode ---------------------------------------------------------------------------------------------------
// true : open the map editor. Drop .fbx / .gltf / .glb / .obj files onto the window, drag shapes out of the Assets
//        window, move objects with the gizmo, attach C# scripts (Scripts/*.cs, compiled live), sculpt and paint the
//        terrain, press Play to try it, and press Compile to write the game into Generated/GeneratedGame/ (several
//        files; models, textures and sounds are shipped with it).
// false: run the game. With "--generated" it builds the game the editor wrote (GameGenerator.Build, including the
//        game UI designed in the editor); otherwise it builds the demo scene at the bottom of this file.
//        "--editor --generated" opens the generated game in the editor to keep working on it.
// The editor opens the last compiled map ("--demo" for the demo scene); the game starts from the demo scene (and
// its HUD/menu) unless "--generated" is given (the Game build always runs the compiled map).
// The build configuration picks the default: "Editor" opens the editor, "Game" runs the game (Debug/Release: below).
#if EDITOR
bool IsEditor = true;
#elif GAME
bool IsEditor = false;
#else
bool IsEditor = false;
#endif

// Optional command line: "--frames N" closes the window after N frames (smoke tests), "--editor" / "--game"
// override IsEditor, "--debug" turns on the temporary DebugFlag.On (the editor keeps it in its settings instead).
// "--camera x,y,z,tx,ty,tz" fixes the view (from x,y,z towards tx,ty,tz) and "--screenshot file.png" saves the last
// frame of a "--frames" run, e.g. to compare a shader change before and after. "--scene Name" starts the compiled
// game (--generated) in that scene instead of the first one.
int maxFrames = 0;
bool noVsync = false, dry = false, noSplash = false, buildGame = false;
var offList = new List<string>();
string? playSound = null;
bool noSky = false, noShadow = false, noReflect = false, generated = false, exportDemo = false, demo = false;
#if GAME
generated = true;   // the shipped game is the one the editor compiled (the demo scene is only a fallback)
_ = exportDemo;     // "--export-demo" needs the editor, which the Game build leaves out
#endif
int mcpPort = 0;   // --mcp [port]: the editor serves its MCP tools on this port (0 = off)
string? startMenu = null, screenshot = null, startScene = null, projectFolder = null, collab = null;
bool sandbox = false, forceLauncher = false, forceSetup = false, update = false, checkUpdate = false;
float[]? cameraView = null;
var argv = Environment.GetCommandLineArgs();
for (int i = 1; i < argv.Length; i++)
{
    if (argv[i] == "--frames" && i + 1 < argv.Length && int.TryParse(argv[i + 1], out int n)) maxFrames = n;
    if (argv[i] == "--novsync") noVsync = true;
    if (argv[i] == "--nosplash") noSplash = true;
    if (argv[i] == "--build-game") buildGame = true;   // the editor: do what the Build window's Build button does, then close (exit code 1 on failure)   // start without the start-up screen
    if (argv[i] == "--dry") dry = true;   // no rain, to compare speed
    if (argv[i] == "--playsound" && i + 1 < argv.Length) playSound = argv[i + 1];   // smoke-test the sound system
    if (argv[i] == "--off" && i + 1 < argv.Length) offList.Add(argv[i + 1]);   // switch a post effect off by name, to compare speed
    if (argv[i] == "--nosky") noSky = true;
    if (argv[i] == "--noreflect") noReflect = true;
    if (argv[i] == "--noshadow") noShadow = true;
    if (argv[i] == "--generated") generated = true;
    if (argv[i] == "--demo") demo = true;   // the editor: open the demo scene instead of the last compiled map
    if (argv[i] == "--export-demo") exportDemo = true;   // write the demo scene through the exporter (a test of Compile)
    if (argv[i] == "--editor") IsEditor = true;
    if (argv[i] == "--game") IsEditor = false;
    if (argv[i] == "--debug") DebugFlag.On = true;
    if (argv[i] == "--screenshot" && i + 1 < argv.Length) screenshot = argv[i + 1];   // with --frames: save the last frame
    if (argv[i] == "--camera" && i + 1 < argv.Length) cameraView = ParseFloats(argv[i + 1]);   // "x,y,z,targetX,targetY,targetZ"
    if (argv[i] == "--scene" && i + 1 < argv.Length) startScene = argv[i + 1];   // with --generated: start in this scene
    if (argv[i] == "--project" && i + 1 < argv.Length) projectFolder = argv[i + 1];   // the editor: open this project folder
    if (argv[i] == "--menu" && i + 1 < argv.Length)   // the editor: open a toolbar menu at start (works with --screenshot)
    {
        startMenu = argv[i + 1].Trim().TrimStart('-').ToLowerInvariant();
        if (!new[] { "projects", "vcs", "collab", "join", "settings", "mcp", "build" }.Contains(startMenu)) { Log.Warn($"Unknown menu '{startMenu}'. Menus: projects, vcs, collab, join, settings, mcp, build."); startMenu = null; }
    }
    if (argv[i] == "--mcp")   // the editor: MCP server on http://127.0.0.1:<port>/mcp (default 8765)
        mcpPort = i + 1 < argv.Length && int.TryParse(argv[i + 1], out int port) ? port : 8765;
    if (argv[i] == "--collab-host")   // the editor: host a collaboration session at once: --collab-host [port [code]]
        collab = "host " + string.Join(' ', argv.Skip(i + 1).TakeWhile(a => !a.StartsWith("--")).Take(3));
    if (argv[i] == "--collab-join" && i + 3 < argv.Length)   // the editor: join one at once: --collab-join host[:port]|auto id passkey
        collab = $"join {argv[i + 1]} {argv[i + 2]} {argv[i + 3]}";
    if (argv[i] == "--launcher") forceLauncher = true;   // show the project launcher even with --frames (screenshot tests)
    if (argv[i] == "--setup") forceSetup = true;   // the editor: run the first-launch setup again (checks, shader cache)
    if (argv[i] == "--update") update = true;   // check GitHub for a newer release, install it and restart
    if (argv[i] == "--check-update") checkUpdate = true;   // only report whether a newer release exists
    if (argv[i] == "--sandbox") sandbox = true;   // the editor: open the engine's own folder, without the project launcher
}
if (checkUpdate)
{
    var found = Updater.CheckAsync().GetAwaiter().GetResult();
    Log.Info(found == null ? $"SolciteEngine {Updater.CurrentVersion} is up to date." : $"New version available: {found.Tag} (running {Updater.CurrentVersion}).");
    return 0;
}
if (update && Updater.CheckAndInstall()) return 0;   // the updater script swaps the files and relaunches once we exit

// The editor opens the map saved by the last Compile (the demo scene only when nothing was compiled yet, or with --demo).
if (IsEditor && !demo) generated = true;
#if !GAME
// The editor asks which project to open (or create) first, unless a project or smoke-test option says otherwise.
bool showLauncher = IsEditor && projectFolder == null && !sandbox && !demo && (maxFrames == 0 || forceLauncher) && !exportDemo;
SolciteEngine.Editor.ProjectPaths? chosenProject = null;
if (IsEditor && projectFolder != null)
{
    chosenProject = SolciteEngine.Editor.ProjectPaths.Open(projectFolder, out string projectError);
    if (chosenProject == null) { Log.Warn($"Cannot open the project: {projectError}"); showLauncher = true; }
}
#endif


using var window = new Window(IsEditor ? "SolciteEngine Editor" : "SolciteEngine", 1280, 720, maxFrames) { IsEditor = IsEditor, UncappedFps = noVsync, ScreenshotPath = screenshot, StartMenu = startMenu, McpPort = mcpPort, CollabCommand = collab };
#if !GAME
window.ShowLauncher = showLauncher;
window.RunSetup = IsEditor && (maxFrames == 0 || forceSetup) && !exportDemo;   // smoke tests skip it unless --setup is given
window.ForceSetup = forceSetup;
window.Project = chosenProject;
#endif
#if !EDITOR
if (generated && GameGenerator.IsGenerated) GameGenerator.ApplyBuildSettings(window);   // the Build window's settings (splash screen)
#endif
if (noSplash) window.Splash.IsActive = false;
window.BuildGameAndExit = buildGame && IsEditor;
window.Initialize = w =>
{
    GamePostProcessing.Setup(w, IsEditor);

    // "--camera": a fixed view for screenshots; camera scripts leave the camera alone, as in the editor's free view.
    if (cameraView is { Length: 6 } c)
    {
        w.Game.ViewDetached = true;
        w.Camera.Position = new Vector3(c[0], c[1], c[2]);
        w.Camera.LookAt(new Vector3(c[3], c[4], c[5]));
    }

#if !GAME
    if (exportDemo)
    {
        BuildDemoScene(w);
        if (playSound != null) w.Scene.Add(new Sound(playSound) { Name = "Test tone", Loop = true, PlayOnStart = true, Spatial = true, Position = new Vector3(2f, 1f, 0f), Volume = 0.3f });
        w.Scene.Volume.CaptureFrom(w.Renderer.Post);
        var result = new SolciteEngine.Editor.Export.GameExporter(new[] { w.Scene }, w.Project ?? SolciteEngine.Editor.ProjectPaths.Locate()!, w.GameUi).Generate();
        Log.Info($"Exported: {string.Join(", ", result.Files)}; {result.Objects} objects, {result.CopiedFiles} asset files.");
        foreach (var warning in result.Warnings) Log.Warn(warning);
        w.Close();
        return;
    }
#endif

#if !GAME
    // A project of its own: its saved game, or a fresh empty scene for a new project.
    if (IsEditor && w.Project is { IsEngineSandbox: false } project)
    {
        if (!SolciteEngine.Editor.ProjectLoader.TryBuild(w, project)) BuildNewProjectScene(w);
        return;
    }
#endif

    // "--generated": the game the editor wrote with Compile (Generated/GeneratedGame) instead of the demo scene.
#if EDITOR
    // The Editor build has no game inside: the sandbox's saved game is compiled in memory like any project's.
    if (generated && w.Project != null && SolciteEngine.Editor.ProjectLoader.TryBuild(w, w.Project))
    {
        if (startScene != null) w.Scenes.LoadNow(startScene);
        return;
    }
#else
    if (generated && GameGenerator.IsGenerated)
    {
        Log.Info("Building the game from Generated/GeneratedGame.");
        GameGenerator.Build(w);
        if (startScene != null) w.Scenes.LoadNow(startScene);
        return;
    }
#endif

    // The editor and the game both start from the demo scene.
    BuildDemoScene(w);
    if (dry) w.Scene.Rain = null;
    if (playSound != null) Sound.PlayOnce(playSound, 0.5f);
    foreach (var name in offList) foreach (var e in w.Renderer.Post.Effects) if (e.Name == name) e.Enabled = false;
    if (noReflect) { w.Renderer.ReflectionsEnabled = false; foreach (var water in w.Scene.Waters) water.ReflectionEnabled = false; }
    if (noSky) w.Renderer.SkyboxEnabled = false;
    if (noShadow) w.Renderer.ShadowsEnabled = false;
    BuildDemoUi(w);   // in the editor too, so the UI tab shows (and Compile keeps) the HUD and the menu
};
window.Run();
return Environment.ExitCode;   // 0, or 1 when --build-game failed

static float[] ParseFloats(string text) =>
    text.Split(',').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();

// ---- A new project's scene: sun, sky and a ground to build on ---------------------------------------------------------
static void BuildNewProjectScene(Window window)
{
    var scene = window.Scene;
    scene.Name = "Main";
    scene.Sun = new Sun { TimeOfDay = 14f, Latitude = 45f, Declination = 20f, Intensity = 2.2f };
    scene.Skybox = new Skybox(new PhysicalSky { Clouds = new CloudLayer() });
    var ground = new GameObject(Primitives.Plane(60f, 60f, 1), 0, 0, 0) { Name = "Ground", CastShadow = false };
    ground.SetTexture(ModelCache.Register("procedural:floor", Texture.Checkerboard(512, 16, (200, 200, 200), (120, 125, 120))));
    ground.Material.SpecularStrength = 0.1f;
    scene.Add(ground);
    window.Camera.Position = new Vector3(0f, 3f, 9f);
    window.Camera.LookAt(new Vector3(0f, 1f, 0f));
}

// ---- The demo scene (what the editor and the game start with) ----------------------------------------------------
static void BuildDemoScene(Window window)
{
    var scene = window.Scene;
    scene.Rain = new Rain { Intensity = 0.7f };   // set to null (or Intensity 0) for dry weather

    // --- lights -------------------------------------------------------------------------------
    // The sun has a place in the sky: time of day, latitude, season and compass rotation (here a late-afternoon
    // sun in front of the default camera). Set sun.Direction instead to aim it by hand.
    scene.Sun = new Sun { TimeOfDay = 16f, Latitude = -30f, Declination = 23f, NorthRotation = -40f, Intensity = 2.2f };
    scene.AddLight(new PointLight(new Vector3(-4f, 1.6f, 2f), Color4.OrangeRed, intensity: 4f, range: 10f) { Name = "Warm light" });
    scene.AddLight(new PointLight(new Vector3(4f, 1.6f, 1f), Color4.DeepSkyBlue, intensity: 4f, range: 10f) { Name = "Cool light" });
    scene.Spot = new SpotLight(new Vector3(0, 6, 4), new Vector3(0, -1, -0.6f)) { Intensity = 4f, Enabled = false };

    // --- sky: cubemap from Assets/Skybox if present, otherwise the physically based atmosphere ---
    // The physical sky is just the atmosphere: it tints and dims scene.Sun and sets the ambient light to match.
    var cubemap = Cubemap.TryFromFolder(ModelCache.ResolvePath("Assets/Skybox"));
    if (cubemap != null)
    {
        scene.Skybox = new Skybox(cubemap);
    }
    else
    {
        Log.Info("No skybox images in Assets/Skybox; using the physically based sky.");
        scene.Skybox = new Skybox(new PhysicalSky { Clouds = new CloudLayer() });
    }

    // --- textures (procedural fallback when the file is missing) -------------------------------
    var floorTexture = ModelCache.Register("procedural:floor", Texture.Checkerboard(512, 16, (200, 200, 200), (120, 125, 120)));
    Texture crateTexture;
    if (Exists("Assets/Textures/crate.png"))
    {
        crateTexture = ModelCache.GetTexture("Assets/Textures/crate.png");
    }
    else
    {
        Log.Warn("Assets/Textures/crate.png not found; using a procedural checkerboard.");
        crateTexture = ModelCache.Register("procedural:crate", Texture.Checkerboard(256, 4, (230, 160, 70), (110, 70, 30)));
    }

    // --- objects ------------------------------------------------------------------------------
    // Ground with a lake basin: flat at y = 0, dipping to about -2 m around (lakeX, lakeZ).
    const float lakeX = 9f, lakeZ = -6f, lakeRadius = 7f, waterLevel = -0.3f;
    float GroundHeight(float x, float z)
    {
        float r = MathF.Sqrt((x - lakeX) * (x - lakeX) + (z - lakeZ) * (z - lakeZ)) / lakeRadius;
        float s = Math.Clamp(r, 0f, 1f);
        return -2f * (1f - s * s * (3f - 2f * s));   // smoothstep bowl
    }
    var ground = new GameObject(Primitives.Heightmap(50, 50, 160, GroundHeight, (x, z, h) =>
    {
        // Sandy lake bed that darkens with depth; plain checkerboard everywhere else.
        float bed = Math.Clamp((-0.05f - h) * 3f, 0f, 1f);
        var sand = new Vector4(0.82f, 0.72f, 0.5f, 1f) * (1f - 0.55f * Math.Clamp(-h / 2f, 0f, 1f));
        return Vector4.Lerp(Vector4.One, new Vector4(sand.X, sand.Y, sand.Z, 1f), bed);
    }), 0, 0, 0) { Name = "Ground", CastShadow = false };
    ground.SetTexture(floorTexture);
    ground.Material.UvScale = new Vector2(1, 1);
    ground.Material.SpecularStrength = 0.1f;

    var crate = new GameObject(Primitives.Cube(), 2, 0.5f, -3) { Name = "Crate", Tag = "spinner", Color = Color4.White };
    crate.SetTexture(crateTexture);
    crate.AddScript(new Spin { DegreesPerSecond = 40f }); // a script from Scripts/Spin.cs

    var moon = new GameObject(Primitives.Sphere(0.18f, 16), 0, 1.1f, 0) { Name = "Moon", Color = Color4.LightGray };
    crate.AddChild(moon); // child follows the crate's transform

    var model = Model.TryLoad("Assets/Models/tree.obj")
                ?? Model.TryLoad("Assets/Models/pyramid.obj")
                ?? Model.FromMesh(Primitives.Cone(0.6f, 1.6f, 24));
    var landmark = new GameObject(model, -4, 0, -4) { Name = "Model" };
    landmark.UniformScale = 2f;

    var sphere = new GameObject(Primitives.Sphere(0.75f, 48), -2.5f, 0.75f, -1) { Name = "Sphere", Color = Color4.CornflowerBlue };
    sphere.Shininess = 128f;
    var cylinder = new GameObject(Primitives.Cylinder(0.5f, 1.4f, 32), 0.5f, 0.7f, -1) { Name = "Cylinder", Color = Color4.LimeGreen };
    var torus = new GameObject(Primitives.Torus(0.6f, 0.2f), 3.5f, 0.8f, 0.5f) { Name = "Torus", Color = Color4.HotPink };
    torus.RotateX(60f);
    torus.OnUpdate = (self, dt) => self.RotateZ(25f * dt);
    torus.SetShader("Pulse");   // a custom shader: Shaders/Custom/Pulse.shader
    var cone = new GameObject(Primitives.Cone(0.5f, 1.2f, 32), -1.5f, 0.6f, 2.5f) { Name = "Cone", Color = Color4.Gold };
    // The player: a capsule that walks (WASD / arrows, Shift runs, Space jumps) with Scripts/PlayerController.cs; its
    // collision sphere sits in the capsule's feet. The game camera (Scripts/GameCamera.cs) follows the "Player" tag.
    const float playerRadius = 0.35f, playerHeight = 1.8f;
    var player = new GameObject(Primitives.Capsule(playerRadius, playerHeight, 24), 1.5f, playerHeight * 0.5f, 2.5f)
        { Name = "Player", Tag = "Player", Color = Color4.MediumPurple };
    player.AddScript(new PlayerController { Radius = playerRadius, SphereOffset = playerRadius - playerHeight * 0.5f });

    var gameCamera = new GameObject(Primitives.CameraBody(), 1.5f, 3.4f, 8.5f)
        { Name = "Camera", Color = new Color4(0.2f, 0.22f, 0.26f, 1f), Collision = CollisionMode.None, CastShadow = false };
    gameCamera.LookAt(player);
    gameCamera.AddScript(new GameCamera());   // third person; change Mode in the editor's Inspector

    var glass = new GameObject(Primitives.Sphere(0.9f, 32), 0, 0.9f, 4f) { Name = "Glass", Color = Color4.Cyan, Opacity = 0.35f, CastShadow = false };

    var axes = new GameObject(Primitives.Axes(1.5f), 0, 0.02f, 0) { Name = "Axes", Unlit = true, CastShadow = false, Collision = CollisionMode.None };

    // Small unlit markers showing where the point lights are.
    foreach (var light in scene.PointLights)
    {
        var marker = new GameObject(Primitives.Sphere(0.12f, 12), light.Position)
            { Name = light.Name + " marker", Color = light.Color, Unlit = true, CastShadow = false, Collision = CollisionMode.None };
        scene.Add(marker);
    }

    scene.Add(ground, crate, landmark, sphere, cylinder, torus, cone, player, gameCamera, glass, axes);

    // --- water: reflections, refraction, waves, foam and soft shores; every setting is a property ---------
    var lake = new Water(lakeX, waterLevel, lakeZ, 2f * lakeRadius, 2f * lakeRadius) { Name = "Lake" };
    scene.Add(lake);

    // --- grass: blades scattered on the ground, not in the lake or on its wet bed ------------------------------------
    var random = new Random(7);
    scene.Grass = new GrassLayer();
    scene.Grass.Scatter(new Vector2(-24f, -24f), new Vector2(24f, 24f), 40f, (x, z) =>
    {
        float h = GroundHeight(x, z);
        if (h < -0.12f) return null;                                   // under or at the water's edge
        if (MathF.Abs(x) < 5f && z > -5f && z < 6f) return null;       // keep the showcase objects in the middle clear
        float edge = MathF.Max(MathF.Abs(x), MathF.Abs(z));            // thins out towards the edge of the ground
        return random.NextDouble() < 1.0 - Math.Clamp((edge - 18f) / 6f, 0f, 1f) ? h : null;
    });

    // A rock half in the water, to show the shoreline foam and the refraction of submerged things.
    var rock = new GameObject(Primitives.Sphere(0.9f, 24), lakeX - 2.6f, -0.35f, lakeZ + 2.6f) { Name = "Rock", Color = new Color4(0.45f, 0.45f, 0.48f, 1f) };
    rock.Shininess = 8f;
    rock.SetScale(1.1f, 0.8f, 1f);
    scene.Add(rock);

    // --- key callbacks: set on any object (null = ignore), called automatically for every key ----------------
    // Each callback gets the key, the world point under the mouse, the camera position and the object's position.
    // F teleports the player to the mouse cursor.
    player.OnKeyDown = (key, mouse, camera, position, self, dt) =>
    {
        if (key == Keys.F) self.SetPosition(mouse.X, position.Y, mouse.Z);
    };

    // Keys B and V toggle effects by name; the depth of field keeps the player sharp.
    var post = window.Renderer.Post;
    post.Get<DepthOfFieldEffect>()!.FocusTarget = player;
    ground.OnKeyDown = (key, mouse, camera, position, self, dt) =>
    {
        if (key == Keys.B) post.Set("Bloom", "Enabled", !(bool)post.Get("Bloom", "Enabled")!);
        if (key == Keys.V) post.Set("Vignette", "Enabled", !(bool)post.Get("Vignette", "Enabled")!);
    };
}

// ---- The demo UI: a HUD and a menu, built in code (the editor's UI tab builds the same things visually) -----------
static void BuildDemoUi(Window window)
{
    var ui = window.GameUi;

    var hud = ui.Add(new Frame { Name = "HUD", Offset = new Vector2(20f, 20f), Size = new Vector2(280f, 84f) });
    ui.Add(new TextLabel { Name = "Title", Text = "SolciteEngine demo", Offset = new Vector2(16f, 10f), Size = new Vector2(240f, 24f), FontSize = 16f, Bold = true }, hud);
    var fps = ui.Add(new TextLabel { Name = "Fps", Text = "FPS", Offset = new Vector2(16f, 36f), Size = new Vector2(240f, 20f), FontSize = 13f, TextColor = new Color4(0.7f, 0.75f, 0.85f, 1f) }, hud);
    ui.Add(new UiElement(UiKind.ProgressBar) { Name = "Health", Value = 0.8f, Offset = new Vector2(16f, 58f), Size = new Vector2(248f, 12f), Fill = new Color4(0.25f, 0.8f, 0.45f, 1f) }, hud);

    ui.Add(new TextButton { Name = "MenuButton", Text = "Menu", Anchor = UiAnchor.TopRight, Offset = new Vector2(-20f, 20f), Size = new Vector2(110f, 40f), Action = "toggle:PauseMenu",
        Props = { new CornerProp(20f), new GradientProp(new Color4(0.30f, 0.55f, 1f, 1f), new Color4(0.62f, 0.30f, 1f, 1f)) } });

    var menu = ui.Add(new Frame { Name = "PauseMenu", Anchor = UiAnchor.Center, Size = new Vector2(340f, 250f), Visible = false });
    ui.Add(new TextLabel { Name = "MenuTitle", Text = "Paused", Anchor = UiAnchor.Top, Offset = new Vector2(0f, 20f), Size = new Vector2(300f, 36f), FontSize = 26f, Bold = true, Align = SolciteEngine.Gui.TextAlign.Center }, menu);
    ui.Add(new TextButton { Name = "Resume", Text = "Resume", Anchor = UiAnchor.Center, Offset = new Vector2(0f, -10f), Size = new Vector2(240f, 46f), Action = "hide:PauseMenu" }, menu);
    ui.Add(new TextButton { Name = "Quit", Text = "Quit", Anchor = UiAnchor.Center, Offset = new Vector2(0f, 50f), Size = new Vector2(240f, 46f), Background = new Color4(0.85f, 0.3f, 0.3f, 1f), Action = "quit" }, menu);

    // Scripts and game code change elements by name, every frame if they like.
    window.OnFrameUpdate = dt => fps.Text = $"{1f / MathF.Max(dt, 0.0001f):0} FPS   (F2: debug panels)";
}
