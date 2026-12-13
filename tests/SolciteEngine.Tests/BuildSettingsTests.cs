using SolciteEngine.Editor;
using SolciteEngine.Editor.Export;
using SolciteEngine.Scripting;
using Xunit;

namespace SolciteEngine.Tests;

public class BuildSettingsTests
{
    [Fact]
    public void DefaultsKeepTheCurrentBehaviour()
    {
        var settings = new BuildSettings();
        Assert.Equal(CompilationType.ReadyToRun, settings.Compilation);
        Assert.Equal(SplashMode.Default, settings.Splash);
    }

    [Fact]
    public void SettingsSurviveSaveAndLoad()
    {
        string root = Path.Combine(Path.GetTempPath(), "solcite-build-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, ProjectPaths.ProjectFileName), "{\"Name\":\"T\"}");
            var paths = ProjectPaths.Open(root, out _)!;
            new BuildSettings { Compilation = CompilationType.NativeAot, Splash = SplashMode.Image, SplashImage = "Splash/logo.png" }.Save(paths);

            var loaded = BuildSettings.Load(paths);
            Assert.Equal(CompilationType.NativeAot, loaded.Compilation);
            Assert.Equal(SplashMode.Image, loaded.Splash);
            Assert.Equal("Splash/logo.png", loaded.SplashImage);
            Assert.Contains("\"NativeAot\"", File.ReadAllText(paths.BuildSettingsFile));   // readable names, not numbers
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void ADamagedFileFallsBackToTheDefaults()
    {
        string root = Path.Combine(Path.GetTempPath(), "solcite-build-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, ProjectPaths.ProjectFileName), "{\"Name\":\"T\"}");
            var paths = ProjectPaths.Open(root, out _)!;
            File.WriteAllText(paths.BuildSettingsFile, "{ not json");
            Assert.Equal(CompilationType.ReadyToRun, BuildSettings.Load(paths).Compilation);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void EachCompilationTypeWritesItsOwnPublishProperties()
    {
        var aot = GameExporter.PublishProperties(CompilationType.NativeAot);
        Assert.Contains("<PublishAot>true</PublishAot>", aot);
        Assert.DoesNotContain("PublishReadyToRun", aot);

        var r2r = GameExporter.PublishProperties(CompilationType.ReadyToRun);
        Assert.Contains("<PublishReadyToRun>true</PublishReadyToRun>", r2r);
        Assert.Contains("<PublishSingleFile>true</PublishSingleFile>", r2r);
        Assert.DoesNotContain("PublishAot", r2r);

        var standard = GameExporter.PublishProperties(CompilationType.Standard);
        Assert.Contains("<SelfContained>false</SelfContained>", standard);
        Assert.DoesNotContain("PublishTrimmed", standard);
    }

    [Fact]
    public void NoneSwitchesTheSplashOff()
    {
        var splash = new SplashScreen();
        Assert.True(splash.IsActive);
        splash.Mode = SplashMode.None;
        Assert.False(splash.IsActive);
    }
}
