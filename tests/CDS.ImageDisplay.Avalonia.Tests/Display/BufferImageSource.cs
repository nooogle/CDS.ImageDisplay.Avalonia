using System.Runtime.InteropServices;
using CDS.ImageDisplay.Display;

namespace CDS.ImageDisplay.Tests.Display;

/// <summary>
/// An <see cref="IImageSource"/> over a pinned managed buffer, starting at an offset and with any stride.
/// </summary>
internal sealed class BufferImageSource : IImageSource, IDisposable
{
    private readonly GCHandle _handle;
    private readonly int _offset;

    public BufferImageSource(byte[] buffer, int offset, int width, int height, int stride, PixelFormat pixelFormat)
    {
        _handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        _offset = offset;
        Width = width;
        Height = height;
        Stride = stride;
        PixelFormat = pixelFormat;
    }

    public int Stride { get; }

    public int Width { get; }

    public int Height { get; }

    public IntPtr Scan0 => _handle.AddrOfPinnedObject() + _offset;

    public PixelFormat PixelFormat { get; }

    public void Dispose() => _handle.Free();
}
