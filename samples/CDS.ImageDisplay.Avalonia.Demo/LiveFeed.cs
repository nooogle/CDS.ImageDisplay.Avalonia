using System.Diagnostics;
using OpenCvSharp;

namespace CDS.ImageDisplay.Demo;

/// <summary>
/// Stands in for a camera: makes and filters frames on a worker thread until stopped.
/// </summary>
internal sealed class LiveFeed : IDisposable
{
    private static readonly TimeSpan s_frameInterval = TimeSpan.FromSeconds(1.0 / 30);

    private readonly Func<Mat> _createBackground;
    private readonly Action<Mat, Mat> _show;
    private readonly Action<Exception> _failed;
    private readonly CancellationTokenSource _stop = new();
    private readonly Thread _thread;

    // Used by the worker thread only, until it has finished.
    private readonly Mat _frame = new();

    private volatile ImageFilter _filter;


    /// <summary>
    /// Starts making frames.
    /// </summary>
    /// <param name="filter">The first value of <see cref="Filter"/>.</param>
    /// <param name="createBackground">Called once, on the worker thread, for the picture behind the moving shapes.</param>
    /// <param name="show">
    /// Called on the worker thread with each frame and its filtered copy, which are reused afterwards. It
    /// must not wait for the thread that disposes this.
    /// </param>
    /// <param name="failed">Called on the worker thread if an error has ended the feed.</param>
    public LiveFeed(ImageFilter filter, Func<Mat> createBackground, Action<Mat, Mat> show, Action<Exception> failed)
    {
        _filter = filter;
        _createBackground = createBackground;
        _show = show;
        _failed = failed;
        _thread = new Thread(Run) { Name = "Live feed", IsBackground = true };
        _thread.Start();
    }


    /// <summary>Whether the worker thread is still running.</summary>
    public bool IsRunning => _thread.IsAlive;


    /// <summary>The filter, from the next frame on.</summary>
    public ImageFilter Filter
    {
        get => _filter;
        set => _filter = value;
    }


    /// <summary>
    /// Stops the worker thread and waits for it to finish, so that no more frames arrive.
    /// </summary>
    /// <returns>The last frame, which is empty only if the feed failed. It belongs to this, so clone it to keep it.</returns>
    public Mat Stop()
    {
        _stop.Cancel();
        _thread.Join();
        return _frame;
    }


    /// <summary>
    /// Stops the worker thread, if it is still running, and frees the frames.
    /// </summary>
    public void Dispose()
    {
        Stop();
        _stop.Dispose();
        _frame.Dispose();
    }


    private void Run()
    {
        try
        {
            MakeFrames(_stop.Token);
        }
        catch (Exception ex)
        {
            // Unhandled, it would end the whole app.
            _failed(ex);
        }
    }


    private void MakeFrames(CancellationToken stop)
    {
        using Mat background = _createBackground();
        using var filtered = new Mat();
        var clock = Stopwatch.StartNew();

        // The first frame is always made, so there is something to show even if stopped at once.
        for (int number = 0; number == 0 || !stop.IsCancellationRequested; number++)
        {
            TimeSpan start = clock.Elapsed;
            DemoImages.DrawLiveFrame(_frame, background, number, start);
            ImageFilters.Apply(_frame, _filter, filtered, steadyScale: true);
            _show(_frame, filtered);

            TimeSpan spare = s_frameInterval - (clock.Elapsed - start);

            if (spare > TimeSpan.Zero)
            {
                stop.WaitHandle.WaitOne(spare);
            }
        }
    }
}
