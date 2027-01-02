using System.Buffers.Binary;
using System.Text;
using PackItPro.Services;
using SkiaSharp;

namespace PackItPro.Tests;

/// <summary>The picture of the package window comes from anywhere: a phone, a website, a project of somebody else.</summary>
public class PictureTests
{
    /// <summary>A picture with a red top left quarter on blue.</summary>
    internal static byte[] Draw(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Blue);
            using var red = new SKPaint { Color = SKColors.Red };
            canvas.DrawRect(0, 0, width / 2f, height / 2f, red);
        }
        using var data = bitmap.Encode(format, 90);
        return data.ToArray();
    }

    /// <summary>What a phone does: it notes how to turn the photo, and where it was taken.</summary>
    private static byte[] WithExif(byte[] jpeg, ushort orientation, string note)
    {
        var text = Encoding.ASCII.GetBytes(note + "\0");
        var tiff = new byte[8 + 2 + 2 * 12 + 4 + text.Length];
        "II*\0"u8.CopyTo(tiff);
        void Short(int at, int value) => BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(at), (ushort)value);
        void Long(int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(tiff.AsSpan(at), value);
        Long(4, 8);
        Short(8, 2); // entries: description, orientation
        (int At, int Tag, int Type, int Count, int Value)[] entries = [(10, 0x010E, 2, text.Length, 38), (22, 0x0112, 3, 1, orientation)];
        foreach (var e in entries) { Short(e.At, e.Tag); Short(e.At + 2, e.Type); Long(e.At + 4, e.Count); Long(e.At + 8, e.Value); }
        text.CopyTo(tiff, 38);
        int length = 2 + 6 + tiff.Length;
        return [0xFF, 0xD8, 0xFF, 0xE1, (byte)(length >> 8), (byte)length, .. "Exif\0\0"u8, .. tiff, .. jpeg[2..]];
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(6, 1, 0)]
    [InlineData(3, 1, 1)]
    [InlineData(8, 0, 1)]
    public void A_photo_stands_upright_gets_smaller_and_loses_what_the_camera_wrote(ushort orientation, int redX, int redY)
    {
        var photo = WithExif(Draw(3000, 1500, SKEncodedImageFormat.Jpeg), orientation, "SECRET PLACE");
        Assert.Contains("SECRET PLACE", Encoding.Latin1.GetString(photo));
        var path = Path.Combine(TestHome.NewDir(), "photo.jpg");
        File.WriteAllBytes(path, photo);

        var png = PackagePicture.Read(path);
        Assert.DoesNotContain("SECRET", Encoding.Latin1.GetString(png));
        using var shown = SKBitmap.Decode(png);
        Assert.Equal(orientation is 6 or 8 ? (300, 600) : (1200, 600), (shown.Width, shown.Height));
        for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
            {
                var color = shown.GetPixel(shown.Width * (1 + 2 * x) / 4, shown.Height * (1 + 2 * y) / 4);
                Assert.Equal((x, y) == (redX, redY), color.Red > 200 && color.Blue < 60);
            }
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public void A_small_picture_keeps_its_size(SKEncodedImageFormat format)
    {
        var path = Path.Combine(TestHome.NewDir(), "logo");
        File.WriteAllBytes(path, Draw(64, 32, format));
        using var shown = SKBitmap.Decode(PackagePicture.Read(path));
        Assert.Equal((64, 32), (shown.Width, shown.Height));
    }

    private static uint Crc(ReadOnlySpan<byte> data)
    {
        uint crc = ~0u;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++) crc = (crc >> 1) ^ ((crc & 1) * 0xEDB88320);
        }
        return ~crc;
    }

    [Fact]
    public void Something_else_is_refused_with_a_message()
    {
        var dir = TestHome.NewDir();
        Assert.Throws<InvalidDataException>(() => PackagePicture.Read(TestHome.File(dir, "a.png", "no picture")));
        Assert.Throws<InvalidDataException>(() => PackagePicture.Read(TestHome.File(dir, "b.png", "")));

        // A small file that says it is 60000 x 60000 would need 14 GB.
        var png = Draw(4, 4, SKEncodedImageFormat.Png);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), 60000);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), 60000);
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(29), Crc(png.AsSpan(12, 17)));
        File.WriteAllBytes(Path.Combine(dir, "c.png"), png);
        Assert.Contains("too big", Assert.Throws<InvalidDataException>(() => PackagePicture.Read(Path.Combine(dir, "c.png"))).Message);
    }
}
