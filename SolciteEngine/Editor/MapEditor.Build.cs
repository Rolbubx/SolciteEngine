using SkiaSharp;
using SolciteEngine.Gui;
using SolciteEngine.Scripting;
using OpenTK.Mathematics;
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
    private static readonly string[] PackingNames = { "Loose files (no pack)", "Compressed pack, fast", "Compressed pack, smallest" };
    private static readonly string[] PackingHelp =
    {
        "Every model, texture and sound is a file of its own in Assets/Game. Simple, but big, and a lot of files.",
        "One Assets.pak with every asset compressed on its own. The game unpacks a file the first time it needs it (a model with its textures at once), so the start is quick and the download small. Compile stays fast.",
        "The same pack with stronger compression: a smaller download for a slower Compile. Compile skips the work when no asset changed.",
    };
    private static readonly string[] SplashNames = { "SolciteEngine splash", "My picture (png / jpg)", "None" };

    private bool _buildOpen;
    private readonly BuildPreview _splashPreview = new(), _iconPreview = new();
    private UiRect _splashBox, _iconBox;   // where the pictures are drawn: an image dropped there goes to that setting

    /// <summary>A picture shown in the Build window, reloaded when its file changes.</summary>
    private sealed class BuildPreview
    {
        private string _path = "";
        public SKImage? Image { get; private set; }

        public void Show(string? file)
        {
            if (file == _path || (file == null && _path.Length == 0)) return;
            Image?.Dispose();
            Image = null;
            _path = file ?? "";
            try { if (file != null) Image = SKImage.FromEncodedData(file); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Image = null; }
        }
    }

    /// <summary>The settings of the Build window, kept in the project's build.json.</summary>
    public BuildSettings Build { get; private set; } = new();

    private void LoadBuildSettings() => Build = BuildSettings.Load(Paths);

    private void ToggleBuildWindow() => _buildOpen = !_buildOpen;

    private void DrawBuildWindow()
    {
        if (!_buildOpen) return;
        var g = G;
        var vp = _window.Viewport;
        if (!g.Begin("Build", new UiRect(vp.X + 40f, vp.Y + 20f, 440f, 460f), WindowFlags.Title | WindowFlags.Movable | WindowFlags.AutoFit))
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

        g.SeparatorText("Assets");
        int packing = (int)Build.Packing;
        if (g.Combo("Assets", ref packing, PackingNames))
        {
            Build.Packing = (AssetPacking)packing;
            changed = true;
        }
        g.TextWrapped(PackingHelp[(int)Build.Packing], dim: true);
        if (Build.Packing != AssetPacking.Loose)
        {
            bool prefetch = Build.PackPrefetch;
            if (g.Checkbox("Unpack in the background", ref prefetch))
            {
                Build.PackPrefetch = prefetch;
                changed = true;
            }
            g.TextWrapped("While the game runs, spare threads unpack the rest of the pack so later loads find the files ready. Unpacked files are kept in a cache folder, so the next start is instant.", dim: true);
        }

        g.SeparatorText("Executable");
        string exe = Build.ExeName;
        if (g.InputText("Name", ref exe, BuildSettings.DefaultExeName))
        {
            Build.ExeName = exe;
            changed = true;
        }
        g.TextWrapped($"The game is published as {Build.ExecutableName()}.exe (no extension on Linux).", dim: true);

        string iconFile = Paths != null ? Build.ResolveIcon(Paths) ?? "" : "";
        string icon = Build.Icon;
        if (g.InputText("Icon", ref icon, "drop a .png / .jpg / .ico here"))
        {
            Build.Icon = icon;
            changed = true;
        }
        DrawBuildPicture(_iconPreview, iconFile.Length > 0 ? iconFile : null, 72f, out _iconBox);
        g.TextWrapped("The Windows exe's icon and the game window's icon. Drop a picture onto the frame above (square, 256 x 256 or more is best).", dim: true);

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
            DrawBuildPicture(_splashPreview, Paths != null ? Build.ResolveSplashImage(Paths) : null, 120f, out _splashBox);
            g.TextWrapped("Drop a png or jpg onto the frame above to use it. It is copied into the project's Splash folder and shipped by Compile.", dim: true);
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

    private void DrawBuildPicture(BuildPreview preview, string? file, float height, out UiRect box)
    {
        var g = G;
        preview.Show(file);
        box = g.Reserve(0f, height);
        var image = preview.Image;
        if (image == null)
        {
            g.ImageRect(box, null, SKColors.White, 6f);
            return;
        }
        float scale = MathF.Min(box.Width / image.Width, box.Height / image.Height);
        float w = image.Width * scale, h = image.Height * scale;
        g.ImageRect(new UiRect(box.CenterX - w * 0.5f, box.CenterY - h * 0.5f, w, h), image, SKColors.White, 4f);
    }

    private static bool Inside(UiRect r, Vector2 p) => p.X >= r.X && p.X <= r.Right && p.Y >= r.Y && p.Y <= r.Bottom;

    /// <summary>
    /// An image dropped while the Build window is open: onto the icon's frame it becomes the icon, anywhere else it becomes
    /// the splash picture. It is copied into the project (assets/Icon or assets/Splash).
    /// </summary>
    private bool TryDropBuildImage(string file)
    {
        if (!_buildOpen || Paths == null) return false;
        string extension = Path.GetExtension(file).ToLowerInvariant();
        bool toIcon = Inside(_iconBox, _window.MousePosition);
        if (!(extension is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp" || (extension == ".ico" && toIcon))) return false;

        string category = toIcon ? "Icon" : "Splash";
        try
        {
            string folder = Path.Combine(Paths.Assets, category);
            Directory.CreateDirectory(folder);
            string target = Path.Combine(folder, Path.GetFileName(file));
            if (!string.Equals(Path.GetFullPath(file), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                File.Copy(file, target, overwrite: true);
            string relative = category + "/" + Path.GetFileName(file);
            if (toIcon) Build.Icon = relative;
            else
            {
                Build.Splash = SplashMode.Image;
                Build.SplashImage = relative;
            }
            Build.Save(Paths);
            Say($"{(toIcon ? "Icon" : "Splash picture")} set to {Path.GetFileName(file)}. Compile to apply it.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Say($"Could not copy the picture: {e.Message}", error: true);
        }
        return true;
    }
}
