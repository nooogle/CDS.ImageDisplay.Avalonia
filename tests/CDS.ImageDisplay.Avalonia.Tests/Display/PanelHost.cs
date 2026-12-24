using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using CDS.ImageDisplay.Display;
using Color = System.Drawing.Color;

namespace CDS.ImageDisplay.Tests.Display;

/// <summary>
/// A shown headless window holding one <see cref="BitmapDisplayPanel"/> that fills it.
/// </summary>
internal sealed class PanelHost : IDisposable
{
    private byte[]? _frame;
    private int _frameWidth;
    private int _frameHeight;

    /// <summary>Shows the window.</summary>
    /// <param name="width">Client width in device-independent units.</param>
    /// <param name="height">Client height in device-independent units.</param>
    /// <param name="scale">Physical screen pixels per device-independent unit.</param>
    public PanelHost(double width, double height, double scale)
        : this(new BitmapDisplayPanel(), width, height, scale)
    {
    }

    /// <summary>Shows the window with a panel that has already been set up.</summary>
    public PanelHost(BitmapDisplayPanel panel, double width, double height, double scale)
    {
        Panel = panel;
        Window = new Window { Width = width, Height = height, Content = Panel };
        Window.Show();
        SetScale(scale);
    }

    public BitmapDisplayPanel Panel { get; }

    public Window Window { get; }

    public void SetScale(double scale)
    {
        Window.SetRenderScaling(scale);
        Settle();
    }

    public void Resize(double width, double height)
    {
        Window.Width = width;
        Window.Height = height;
        Settle();
    }

    /// <summary>Runs all queued dispatcher jobs, including layout, and forgets the last frame read.</summary>
    public void Settle()
    {
        Dispatcher.UIThread.RunJobs();
        _frame = null;
    }

    /// <summary>
    /// Reads one physical pixel of the window. The frame is captured on the first read after
    /// <see cref="Settle"/>, so settle after each change.
    /// </summary>
    public Color FramePixel(int x, int y)
    {
        if (_frame is null)
        {
            using WriteableBitmap frame = Window.CaptureRenderedFrame()
                ?? throw new InvalidOperationException("The window rendered no frame.");
            _frameWidth = frame.PixelSize.Width;
            _frameHeight = frame.PixelSize.Height;
            _frame = new byte[_frameWidth * _frameHeight * 4];

            GCHandle handle = GCHandle.Alloc(_frame, GCHandleType.Pinned);
            try
            {
                using var buffer = new LockedFramebuffer(
                    handle.AddrOfPinnedObject(), frame.PixelSize, _frameWidth * 4, frame.Dpi, PixelFormats.Bgra8888, AlphaFormat.Unpremul, null);
                frame.CopyPixels(buffer);
            }
            finally
            {
                handle.Free();
            }
        }

        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, _frameWidth);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, _frameHeight);

        int offset = ((y * _frameWidth) + x) * 4;
        return Color.FromArgb(_frame[offset + 3], _frame[offset + 2], _frame[offset + 1], _frame[offset]);
    }

    public void Dispose()
    {
        Window.Close();
        Settle();
    }
}
