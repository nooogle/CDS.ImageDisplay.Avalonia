using Avalonia;

namespace PackageTest;

/// <summary>
/// Shows an image with the packed packages and checks what was drawn. Exits with 0 if it was right, and 1 if not.
/// With <c>--stay</c>, the window stays open to look at.
/// </summary>
internal static class Program
{
    private static readonly TimeSpan s_timeLimit = TimeSpan.FromSeconds(30);


    /// <summary>Whether to leave the window open after the checks.</summary>
    public static bool StayOpen { get; private set; }


    /// <summary>Whether the checks have finished. If not, the test has failed, however the app ended.</summary>
    public static bool HasFinished { get; set; }


    [STAThread]
    public static int Main(string[] args)
    {
        StayOpen = args.Contains("--stay");

        // On its own thread, so that it still works if the window never opens or the UI thread is stuck.
        using var watchdog = new Timer(_ => Fail($"No result within {s_timeLimit.TotalSeconds} seconds."));
        if (!StayOpen)
        {
            watchdog.Change(s_timeLimit, Timeout.InfiniteTimeSpan);
        }

        try
        {
            int exitCode = AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args);
            if (HasFinished) { return exitCode; }

            Console.WriteLine("FAIL: The window closed before the checks had finished.");
            return 1;
        }
        catch (Exception exception)
        {
            Console.WriteLine($"FAIL: {exception}");
            return 1;
        }
    }


    private static void Fail(string message)
    {
        Console.WriteLine($"FAIL: {message}");
        Environment.Exit(1);
    }
}
