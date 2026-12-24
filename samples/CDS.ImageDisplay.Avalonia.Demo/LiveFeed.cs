using System.Diagnostics;
using OpenCvSharp;

namespace CDS.ImageDisplay.Demo;

/// <summary>
/// Stands in for a camera: makes frames, and finds their edges, on a worker thread until disposed.
/// </summary>
internal sealed class LiveFeed : IDisposable
{
    private static readonly TimeSpan s_frameInterval = TimeSpan.FromSeconds(1.0 / 30);

    private readonly Action<Mat, Mat> _show;
    private readonly Action<Exception> _failed;
    private readonly CancellationTokenSource _stop = new();
    private readonly Thread _thread;


    /// <summary>
    /// Starts making frames.
    /// </summary>
    /// <param name="show">
    /// Called on the worker thread with each frame and its edges, which are reused afterwards. It
    /// must not wait for the thread that disposes this.
    /// </param>
    /// <param name="failed">Called on the worker thread if an error has ended the feed.</param>
    public LiveFeed(Action<Mat, Mat> show, Action<Exception> failed)
    {
        _show = show;
        _failed = failed;
        _thread = new Thread(Run) { Name = "Live feed", IsBackground = true };
        _thread.Start();
    }


    /// <summary>Whether the worker thread is still running.</summary>
    public bool IsRunning => _thread.IsAlive;


    /// <summary>
    /// Stops the worker thread and waits for it to finish, so that no more frames arrive.
    /// </summary>
    public void Dispose()
    {
        _stop.Cancel();
        _thread.Join();
        _stop.Dispose();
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
        using Mat background = DemoImages.CreateLiveBackground();
        using var frame = new Mat();
        using var edges = new Mat();
        var clock = Stopwatch.StartNew();

        for (int number = 0; !stop.IsCancellationRequested; number++)
        {
            TimeSpan start = clock.Elapsed;
            DemoImages.DrawLiveFrame(frame, background, number, start);
            DemoImages.FindEdges(frame, edges);
            _show(frame, edges);

            TimeSpan spare = s_frameInterval - (clock.Elapsed - start);

            if (spare > TimeSpan.Zero)
            {
                stop.WaitHandle.WaitOne(spare);
            }
        }
    }
}
