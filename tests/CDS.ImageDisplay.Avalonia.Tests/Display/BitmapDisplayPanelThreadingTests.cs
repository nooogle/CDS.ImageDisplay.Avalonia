using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using Color = System.Drawing.Color;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;
using Size = System.Drawing.Size;

namespace CDS.ImageDisplay.Tests.Display;

/// <summary>
/// Tests for setting and clearing the image of a <see cref="BitmapDisplayPanel"/> from worker threads.
/// </summary>
[TestClass]
[TestCategory("BitmapDisplayPanel")]
public sealed class BitmapDisplayPanelThreadingTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);


    [TestMethod]
    public Task SetImage_FromWorker_CopiesBeforeReturning() => OnPanel(host =>
    {
        OnWorker(() =>
        {
            byte[] pixels = GreyPixels(100, 50, 200);
            using var source = new BufferImageSource(pixels, 0, 100, 50, 100, PixelFormat.Gray8);
            host.Panel.SetImage(source);
            Array.Clear(pixels);
        });

        host.Settle();

        host.Panel.ImageSize.Should().Be(new Size(100, 50));
        ShouldShowGrey(host, 200);
    });


    [TestMethod]
    public Task SetImage_BitmapFromWorker_IsShown() => OnPanel(host =>
    {
        OnWorker(() =>
        {
            using WriteableBitmap bitmap = SolidBitmap(100, 50, 0xFF102030);
            host.Panel.SetImage(bitmap);
        });

        host.Settle();

        host.FramePixel(100, 100).Should().Be(Color.FromArgb(0xFF, 0x10, 0x20, 0x30));
    });


    [TestMethod]
    public Task SetImage_ManyFromWorker_ShowsOnlyTheLatest() => OnPanel(host =>
    {
        int sizeChanges = 0;
        int paintRectChanges = 0;
        host.Panel.ImageSizeChanged += (_, _) => { host.Panel.VerifyAccess(); sizeChanges++; };
        host.Panel.PaintRectChanged += (_, _) => { host.Panel.VerifyAccess(); paintRectChanges++; };

        OnWorker(() =>
        {
            for (int i = 1; i <= 50; i++)
            {
                SetGreyImage(host.Panel, 100, 50, (byte)i);
            }
        });

        host.Settle();

        ShouldShowGrey(host, 50);
        sizeChanges.Should().Be(1);
        paintRectChanges.Should().Be(1);
    });


    [TestMethod]
    public Task SetImage_FromWorkerAgainAfterSettling_IsShown() => OnPanel(host =>
    {
        foreach (byte level in new byte[] { 40, 80, 120, 160 })
        {
            OnWorker(() => SetGreyImage(host.Panel, 100, 50, level));
            host.Settle();
            ShouldShowGrey(host, level);
        }
    });


    [TestMethod]
    public Task SetImage_FromUIThreadAfterWorker_IsNotReplacedByTheOlderImage() => OnPanel(host =>
    {
        OnWorker(() => SetGreyImage(host.Panel, 100, 50, 60));
        SetGreyImage(host.Panel, 50, 50, 200);

        host.Panel.ImageSize.Should().Be(new Size(50, 50), "a UI-thread call takes effect at once");
        host.Settle();

        host.Panel.ImageSize.Should().Be(new Size(50, 50));
        ShouldShowGrey(host, 200);
    });


    [TestMethod]
    public Task SetImage_InvalidFromUIThread_KeepsTheWaitingWorkerImage() => OnPanel(host =>
    {
        OnWorker(() => SetGreyImage(host.Panel, 100, 50, 60));

        Action act = () => SetInvalidStride(host.Panel);

        act.Should().Throw<ArgumentException>();
        host.Settle();
        ShouldShowGrey(host, 60);
    });


    [TestMethod]
    public Task ClearImage_FromWorker_RemovesTheImage() => OnPanel(host =>
    {
        SetGreyImage(host.Panel, 100, 50, 200);

        OnWorker(host.Panel.ClearImage);
        host.Settle();

        host.Panel.ImageSize.Should().Be(Size.Empty);
        host.Panel.PaintRect.Should().Be(default(Rect));
        host.Panel.TryGetPixel(0, 0, out _).Should().BeFalse();
    });


    [TestMethod]
    public Task ClearImage_FromUIThreadAfterWorker_IsNotUndoneByTheOlderImage() => OnPanel(host =>
    {
        OnWorker(() => SetGreyImage(host.Panel, 100, 50, 60));
        host.Panel.ClearImage();

        host.Settle();

        host.Panel.ImageSize.Should().Be(Size.Empty);
    });


    [TestMethod]
    public Task SameSizeImage_FromWorkerAfterZoom_KeepsTheView() => OnPanel(host =>
    {
        SetGreyImage(host.Panel, 100, 50, 60);
        host.Panel.Zoom = 3;
        Rect before = host.Panel.PaintRect;

        OnWorker(() => SetGreyImage(host.Panel, 100, 50, 200));
        host.Settle();

        host.Panel.Zoom.Should().Be(3);
        host.Panel.PaintRect.Should().Be(before);
        ShouldShowGrey(host, 200);
    });


    [TestMethod]
    [DataRow(true, false, DisplayName = "Clear and set on a worker, with a repaint between")]
    [DataRow(false, false, DisplayName = "Clear and set on a worker, with no repaint between")]
    [DataRow(false, true, DisplayName = "Clear on a worker, then set on the UI thread")]
    public Task ClearImage_FromWorkerAfterZoom_NextSameSizeImageIsFitted(bool settleBetween, bool setOnUIThread) => OnPanel(host =>
    {
        SetGreyImage(host.Panel, 100, 50, 60);
        Rect fitted = host.Panel.PaintRect;
        host.Panel.Zoom = 3;

        OnWorker(host.Panel.ClearImage);
        if (settleBetween) { host.Settle(); }

        if (setOnUIThread)
        {
            SetGreyImage(host.Panel, 100, 50, 200);
        }
        else
        {
            OnWorker(() => SetGreyImage(host.Panel, 100, 50, 200));
        }

        host.Settle();

        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
        host.Panel.PaintRect.Should().Be(fitted);
        ShouldShowGrey(host, 200);

        // The clear must be forgotten once it has taken effect.
        host.Panel.Zoom = 3;
        OnWorker(() => SetGreyImage(host.Panel, 100, 50, 100));
        host.Settle();
        host.Panel.Zoom.Should().Be(3);
    });


    [TestMethod]
    public Task Palette_ChangedWhileAWorkerImageWaits_IsAppliedToIt() => OnPanel(host =>
    {
        OnWorker(() => SetGreyImage(host.Panel, 100, 50, 200));
        host.Panel.GreyscalePaletteMode = GreyscalePaletteMode.Custom;
        host.Panel.CustomGreyscalePalette = SolidPalette(Color.Red);

        host.Settle();

        host.FramePixel(100, 100).ToArgb().Should().Be(Color.Red.ToArgb());
        host.Panel.TryGetPixel(0, 0, out PixelValue value).Should().BeTrue();
        value.Red.Should().Be(200);
    });


    [TestMethod]
    public Task Palette_ChangedBetweenWorkerImages_AppliesToEachBuffer() => OnPanel(host =>
    {
        host.Panel.GreyscalePaletteMode = GreyscalePaletteMode.Custom;

        foreach (Color colour in new[] { Color.Red, Color.Lime, Color.Blue, Color.Yellow })
        {
            host.Panel.CustomGreyscalePalette = SolidPalette(colour);
            OnWorker(() => SetGreyImage(host.Panel, 100, 50, 200));
            host.Settle();
            host.FramePixel(100, 100).ToArgb().Should().Be(colour.ToArgb());
        }
    });


    [TestMethod]
    public Task SetImage_InvalidStrideFromWorker_ThrowsToTheCaller() => OnPanel(host =>
    {
        SetGreyImage(host.Panel, 100, 50, 200);

        Action act = () => OnWorker(() => SetInvalidStride(host.Panel));

        act.Should().Throw<ArgumentException>();
        host.Settle();
        host.Panel.ImageSize.Should().Be(new Size(100, 50));
        ShouldShowGrey(host, 200);
    });


    [TestMethod]
    public Task SetImage_FloodFromUIQueue_DoesNotStarveInput() => OnPanelAsync(async host =>
    {
        using var wheelSeen = new ManualResetEventSlim();
        using var flooding = new ManualResetEventSlim();
        int imagesSet = 0;
        int shownWidth = 0;
        bool inputDispatched = false;
        bool floodEnded = false;

        // The panel handles the event itself, by zooming.
        host.Panel.AddHandler(InputElement.PointerWheelChangedEvent, (_, _) => wheelSeen.Set(), handledEventsToo: true);

        // This runs for every image shown, because the worker never sets one of the size on display.
        // It lets a whole SetImage call go by, which guarantees that another callback is queued
        // before the dispatcher chooses its next job. Otherwise the outcome depends on timing.
        // It stops once the input job runs, because MouseWheel first waits for an empty queue.
        host.Panel.ImageSizeChanged += (_, _) =>
        {
            Volatile.Write(ref shownWidth, host.Panel.ImageSize.Width);
            int target = Volatile.Read(ref imagesSet) + 2;
            SpinWait.SpinUntil(
                () => inputDispatched || Volatile.Read(ref floodEnded) || Volatile.Read(ref imagesSet) >= target,
                s_timeout);
        };

        // The worker stops itself at the deadline, so a starved dispatcher fails the test instead
        // of hanging it.
        Task<bool> flood = Task.Run(() =>
        {
            try
            {
                var elapsed = Stopwatch.StartNew();

                while (!wheelSeen.IsSet && elapsed.Elapsed < s_timeout)
                {
                    int width = Volatile.Read(ref shownWidth) == 100 ? 50 : 100;
                    SetGreyImage(host.Panel, width, 50, 200);
                    Interlocked.Increment(ref imagesSet);
                    flooding.Set();
                }

                return wheelSeen.IsSet;
            }
            finally
            {
                Volatile.Write(ref floodEnded, true);
            }
        });

        bool started = flooding.Wait(s_timeout);

        // Input reaches a real window through the dispatcher at this priority.
        Dispatcher.UIThread.Post(
            () =>
            {
                inputDispatched = true;
                host.Window.MouseWheel(new Point(100, 100), new Vector(0, 1));
            },
            DispatcherPriority.Input);

        bool seenDuringFlood = await flood;
        host.Settle(); // If the input job was starved, it must still run before the window closes.

        started.Should().BeTrue();
        seenDuringFlood.Should().BeTrue("the wheel event must get through while images are arriving");
    });


    [TestMethod]
    public Task SetImage_WorkerInTheMiddleOfACopy_DoesNotBlockTheUIThread() => OnPanel(host =>
    {
        SetGreyImage(host.Panel, 100, 50, 60);
        using var source = new BlockingImageSource(100, 50, 200);
        Task worker = Task.Run(() => host.Panel.SetImage(source));

        try
        {
            source.Reached.Wait(s_timeout).Should().BeTrue();

            SetGreyImage(host.Panel, 100, 50, 120);
            host.Panel.GreyscalePaletteMode = GreyscalePaletteMode.Inverted;
            host.Panel.GreyscalePaletteMode = GreyscalePaletteMode.Standard;
            host.Settle();
            ShouldShowGrey(host, 120);
        }
        finally
        {
            source.Release.Set();
            worker.Wait(s_timeout).Should().BeTrue();
        }

        source.WasReleased.Should().BeTrue("the UI thread must not have waited for the copy");
        host.Settle();
        ShouldShowGrey(host, 200);
    });


    [TestMethod]
    public Task ImageSizeChanged_HandlerWaitsForAWorkerSettingAnImage_DoesNotDeadlock() => OnPanel(host =>
    {
        bool handled = false;

        host.Panel.ImageSizeChanged += (_, _) =>
        {
            if (!handled)
            {
                handled = true;
                OnWorker(() => SetGreyImage(host.Panel, 50, 50, 200));
            }
        };

        OnWorker(() => SetGreyImage(host.Panel, 100, 50, 60));
        host.Settle();

        handled.Should().BeTrue();
        host.Panel.ImageSize.Should().Be(new Size(50, 50));
        ShouldShowGrey(host, 200);
    });


    [TestMethod]
    public Task SetImage_WhileDetached_AppearsWhenReattached() => OnPanel(host =>
    {
        host.Window.Content = null;
        host.Settle();

        OnWorker(() => SetGreyImage(host.Panel, 100, 50, 200));
        host.Settle();
        host.Window.Content = host.Panel;
        host.Settle();

        host.Panel.PaintRect.Should().Be(new Rect(0, 50, 200, 100));
        ShouldShowGrey(host, 200);
    });


    [TestMethod]
    public Task DetachAndReattach_KeepsImageAndView() => OnPanel(host =>
    {
        SetGreyImage(host.Panel, 100, 50, 200);
        host.Panel.Zoom = 3;
        Rect before = host.Panel.PaintRect;

        host.Window.Content = null;
        host.Settle();
        host.Window.Content = host.Panel;
        host.Settle();

        host.Panel.Zoom.Should().Be(3);
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.Free);
        host.Panel.PaintRect.Should().Be(before);
        ShouldShowGrey(host, 200);
    });


    [TestMethod]
    public Task Zoom_SetFromWorker_Throws() => OnPanel(host =>
    {
        Action act = () => OnWorker(() => host.Panel.Zoom = 3);

        act.Should().Throw<InvalidOperationException>();
    });


    [TestMethod]
    public Task DisplayMode_SetFromWorker_ThrowsAndChangesNothing() => OnPanel(host =>
    {
        SetGreyImage(host.Panel, 100, 50, 60);
        host.Panel.Zoom = 3;

        Action act = () => OnWorker(() => host.Panel.DisplayMode = BitmapDisplayMode.Free);

        act.Should().Throw<InvalidOperationException>();
        SetGreyImage(host.Panel, 50, 50, 60);
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
    });


    private static Task OnPanel(Action<PanelHost> test) => OnPanelAsync(host =>
    {
        test(host);
        return Task.CompletedTask;
    });


    // A 200 × 200 window at scale 1, in which a 100 × 50 image is fitted at zoom 2.
    private static Task OnPanelAsync(Func<PanelHost, Task> test) => HeadlessTestSession.RunAsync(async () =>
    {
        using var host = new PanelHost(200, 200, 1);
        await test(host);
    });


    /// <summary>
    /// Runs an action on a new thread and joins it without running dispatcher jobs, so anything it
    /// posts is still waiting afterwards. What the action throws is rethrown here.
    /// </summary>
    private static void OnWorker(Action action)
    {
        ExceptionDispatchInfo? error = null;

        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                error = ExceptionDispatchInfo.Capture(exception);
            }
        })
        { IsBackground = true };

        thread.Start();
        thread.Join(s_timeout).Should().BeTrue("a worker must not wait for the UI thread");
        error?.Throw();
    }


    private static void ShouldShowGrey(PanelHost host, byte level) =>
        host.FramePixel(100, 100).Should().Be(Color.FromArgb(255, level, level, level));


    private static void SetGreyImage(BitmapDisplayPanel panel, int width, int height, byte level)
    {
        using var source = new BufferImageSource(
            GreyPixels(width, height, level), 0, width, height, width, PixelFormat.Gray8);
        panel.SetImage(source);
    }


    private static void SetInvalidStride(BitmapDisplayPanel panel)
    {
        using var source = new BufferImageSource(GreyPixels(100, 50, 0), 0, 100, 50, 99, PixelFormat.Gray8);
        panel.SetImage(source);
    }


    private static byte[] GreyPixels(int width, int height, byte level)
    {
        byte[] pixels = new byte[width * height];
        Array.Fill(pixels, level);
        return pixels;
    }


    private static GreyscalePalette SolidPalette(Color colour) =>
        GreyscalePalette.FromColors(Enumerable.Repeat(colour, 256).ToArray());


    private static WriteableBitmap SolidBitmap(int width, int height, uint bgra)
    {
        var bitmap = new WriteableBitmap(
            new PixelSize(width, height), new Vector(96, 96), PixelFormats.Bgra8888, AlphaFormat.Unpremul);
        using ILockedFramebuffer frame = bitmap.Lock();
        int[] row = new int[width];
        Array.Fill(row, unchecked((int)bgra));

        for (int y = 0; y < height; y++)
        {
            System.Runtime.InteropServices.Marshal.Copy(row, 0, frame.Address + (y * frame.RowBytes), width);
        }

        return bitmap;
    }


    /// <summary>
    /// A grey image that holds up whoever reads its pixel address until <see cref="Release"/> is set.
    /// </summary>
    private sealed class BlockingImageSource(int width, int height, byte level) : IImageSource, IDisposable
    {
        private readonly BufferImageSource _source = new(
            GreyPixels(width, height, level), 0, width, height, width, PixelFormat.Gray8);

        public ManualResetEventSlim Reached { get; } = new();

        public ManualResetEventSlim Release { get; } = new();

        /// <summary>False if any wait timed out.</summary>
        public bool WasReleased { get; private set; } = true;

        public int Width => _source.Width;

        public int Height => _source.Height;

        public int Stride => _source.Stride;

        public PixelFormat PixelFormat => _source.PixelFormat;

        public IntPtr Scan0
        {
            get
            {
                Reached.Set();
                WasReleased &= Release.Wait(s_timeout);
                return _source.Scan0;
            }
        }

        public void Dispose()
        {
            _source.Dispose();
            Reached.Dispose();
            Release.Dispose();
        }
    }
}
