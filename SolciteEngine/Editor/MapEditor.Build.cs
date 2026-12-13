using SkiaSharp;
using SolciteEngine.Gui;
using SolciteEngine.Scripting;
using SolciteEngine.Utils;

namespace SolciteEngine.Editor;

/// <summary>The Build window: how the game is compiled and what it starts with. Applied by Compile.</summary>
public sealed partial class MapEditor
{
    private static readonly string[] CompilationNames = { "ReadyToRun (trimmed single file)", "Native AOT (machine code)", "Standard (.NET required)" };
    private static readonly string[] CompilationHelp =
    {
        "A trimmed, precompiled single-file exe. Runs without .NET installed. The IL stays inside, so it can be decompiled.",
        "Real machine code: fastest start, and nothing to decompile into C#. Publishing needs the C++ build tools (Windows: Desktop development with C++; Linux: clang, zlib1g-dev).",
        "Plain .NET assemblies: small and easy to debug, but the player needs the .NET 8 runtime and the code is easy to decompile.",
    };
    private static readonly string[] SplashNames = { "SolciteEngine splash", "My picture (png / jpg)", "None" };

    private bool _buildOpen;
    private SKImage? _splashPreview;
    private string _splashPreviewPath = "";

    /// <summary>The settings of the Build window, kept in the project's build.json.</summary>
    public BuildSettings Build { get; private set; } = new();

    private void LoadBuildSettings() => Build = BuildSettings.Load(Paths);

    private void ToggleBuildWindow() => _buildOpen = !_buildOpen;

    private void DrawBuildWindow()
    {
        if (!_buildOpen) return;
        var g = G;
        var vp = _window.Viewport;
        if (!g.Begin("Build", new UiRect(vp.X + 40f, vp.Y + 40f, 440f, 460f), WindowFlags.Title | WindowFlags.Movable | WindowFlags.AutoFit))
        {
            g.End();
            return;
        }

        bool changed = false;

        g.SeparatorText("Compilation");
        int type = (int)Build.Compilation;
        if (g.Combo("Compilation type", ref type, CompilationNames))
        {
            Build.Compilation = (CompilationType)type;
            changed = true;
        }
        g.TextWrapped(CompilationHelp[(int)Build.Compilation], dim: true);

        g.SeparatorText("Splash screen");
        int splash = (int)Build.Splash;
        if (g.Combo("Splash screen", ref splash, SplashNames))
        {
            Build.Splash = (SplashMode)splash;
            changed = true;
        }
        if (Build.Splash == SplashMode.Image)
        {
            string image = Build.SplashImage;
            if (g.InputText("Picture", ref image, "drop a .png / .jpg here"))
            {
                Build.SplashImage = image;
                changed = true;
            }
            DrawSplashPreview();
            g.TextWrapped("Drop a png or jpg onto the window to use it. It is copied into the project's Splash folder and shipped by Compile.", dim: true);
        }
        else if (Build.Splash == SplashMode.None)
            g.TextWrapped("The game starts straight away. A script can also end the default splash early with Game.SplashScreen.IsActive = false.", dim: true);
        else
            g.TextWrapped("The engine's logo, a status line and a progress bar (2 seconds).", dim: true);

        g.Spacing(6f);
        g.TextWrapped("These settings are written into the game by Compile (build.json in the project folder). Then publish it with: " +
                      "dotnet publish generated-game -c Release -r win-x64", dim: true);
        g.Spacing(4f);
        if (g.Button("Close")) _buildOpen = false;
        g.End();

        if (changed) Build.Save(Paths);
    }

    private void DrawSplashPreview()
    {
        var g = G;
        string? file = Paths != null ? Build.ResolveSplashImage(Paths) : null;
        if (file != _splashPreviewPath)
        {
            _splashPreview?.Dispose();
            _splashPreview = null;
            _splashPreviewPath = file ?? "";
            try { if (file != null) _splashPreview = SKImage.FromEncodedData(file); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _splashPreview = null; }
        }

        var box = g.Reserve(0f, 120f);
        if (_splashPreview == null)
        {
            g.ImageRect(box, null, SKColors.White, 6f);
            return;
        }
        float scale = MathF.Min(box.Width / _splashPreview.Width, box.Height / _splashPreview.Height);
        float w = _splashPreview.Width * scale, h = _splashPreview.Height * scale;
        g.ImageRect(new UiRect(box.CenterX - w * 0.5f, box.CenterY - h * 0.5f, w, h), _splashPreview, SKColors.White, 4f);
    }

    /// <summary>An image dropped while the Build window is open becomes the game's splash picture (copied into the project).</summary>
    private bool TryDropSplash(string file)
    {
        if (!_buildOpen || Paths == null) return false;
        string extension = Path.GetExtension(file).ToLowerInvariant();
        if (extension is not (".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp")) return false;

        try
        {
            string folder = Path.Combine(Paths.Assets, "Splash");
            Directory.CreateDirectory(folder);
            string target = Path.Combine(folder, Path.GetFileName(file));
            if (!string.Equals(Path.GetFullPath(file), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                File.Copy(file, target, overwrite: true);
            Build.Splash = SplashMode.Image;
            Build.SplashImage = "Splash/" + Path.GetFileName(file);
            Build.Save(Paths);
            Say($"Splash picture set to {Path.GetFileName(file)}. Compile to apply it.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Say($"Could not copy the splash picture: {e.Message}", error: true);
        }
        return true;
    }
}
