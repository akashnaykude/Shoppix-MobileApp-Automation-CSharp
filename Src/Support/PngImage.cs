using System.IO.Compression;

namespace Shoppix.MobileApp.Automation.Support;

/// <summary>
/// Minimal decoder for the 8-bit RGB / RGBA PNG screenshots Appium returns (non-interlaced), used to read the colour of a
/// few pixels (e.g. the teal tick of a selected Android option card, which the accessibility tree does not expose).
/// </summary>
public sealed class PngImage
{
    private readonly byte[] _pixels;
    private readonly int _channels;

    public int Width { get; }

    public int Height { get; }

    private PngImage(int width, int height, int channels, byte[] pixels)
    {
        Width = width;
        Height = height;
        _channels = channels;
        _pixels = pixels;
    }

    public (byte R, byte G, byte B) Pixel(int x, int y)
    {
        var i = (y * Width + x) * _channels;
        return (_pixels[i], _pixels[i + 1], _pixels[i + 2]);
    }

    public static PngImage Decode(byte[] png)
    {
        var position = 8;
        int width = 0, height = 0, channels = 0;
        using var data = new MemoryStream();
        while (position + 8 <= png.Length)
        {
            var length = ReadInt(png, position);
            var type = System.Text.Encoding.ASCII.GetString(png, position + 4, 4);
            var start = position + 8;
            switch (type)
            {
                case "IHDR":
                    width = ReadInt(png, start);
                    height = ReadInt(png, start + 4);
                    var bitDepth = png[start + 8];
                    var colourType = png[start + 9];
                    var interlace = png[start + 12];
                    channels = colourType switch
                    {
                        2 => 3,
                        6 => 4,
                        _ => throw new NotSupportedException($"PNG colour type {colourType} is not supported"),
                    };
                    if (bitDepth != 8 || interlace != 0)
                    {
                        throw new NotSupportedException("Only 8-bit, non-interlaced PNG images are supported");
                    }

                    break;
                case "IDAT":
                    data.Write(png, start, length);
                    break;
                case "IEND":
                    position = png.Length;
                    continue;
            }

            position = start + length + 4;
        }

        data.Position = 0;
        using var zlib = new ZLibStream(data, CompressionMode.Decompress);
        using var raw = new MemoryStream();
        zlib.CopyTo(raw);
        return new PngImage(width, height, channels, Unfilter(raw.ToArray(), width, height, channels));
    }

    private static int ReadInt(byte[] bytes, int at) =>
        (bytes[at] << 24) | (bytes[at + 1] << 16) | (bytes[at + 2] << 8) | bytes[at + 3];

    private static byte[] Unfilter(byte[] raw, int width, int height, int bpp)
    {
        var stride = width * bpp;
        var pixels = new byte[stride * height];
        for (var y = 0; y < height; y++)
        {
            var filter = raw[y * (stride + 1)];
            var src = y * (stride + 1) + 1;
            var row = y * stride;
            var prior = row - stride;
            for (var x = 0; x < stride; x++)
            {
                int a = x >= bpp ? pixels[row + x - bpp] : 0;
                int b = y > 0 ? pixels[prior + x] : 0;
                int c = x >= bpp && y > 0 ? pixels[prior + x - bpp] : 0;
                int value = raw[src + x];
                value += filter switch
                {
                    0 => 0,
                    1 => a,
                    2 => b,
                    3 => (a + b) / 2,
                    4 => Paeth(a, b, c),
                    _ => throw new NotSupportedException($"PNG filter {filter} is not supported"),
                };
                pixels[row + x] = (byte)value;
            }
        }

        return pixels;
    }

    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        var pa = Math.Abs(p - a);
        var pb = Math.Abs(p - b);
        var pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
}
