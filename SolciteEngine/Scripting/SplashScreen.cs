namespace SolciteEngine.Scripting;

/// <summary>
/// The start-up screen of a game (logo, status line, progress bar), reached from scripts as <c>Game.SplashScreen</c>.
/// The game starts underneath it, so a script can end it early (<c>Game.SplashScreen.IsActive = false</c>) or change how long
/// it stays (<c>Game.SplashScreen.Duration = 0.5f</c>). The editor shows its own start-up screen first and ignores this one.
/// Pass <c>--nosplash</c> on the command line to start without it.
/// </summary>
public sealed class SplashScreen
{
    /// <summary>True while the splash is shown. Set it to false to remove it at once (it cannot come back).</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>How many real seconds the splash stays at least, counted from the window opening (default 2).</summary>
    public float Duration { get; set; } = 2f;

    /// <summary>The status line under the logo; null shows the default ("Loading engine...", then "Loading assets...").</summary>
    public string? Status { get; set; }

    /// <summary>Same as <c>IsActive = false</c>.</summary>
    public void Skip() => IsActive = false;
}
