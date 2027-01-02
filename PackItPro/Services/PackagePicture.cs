// PackItPro/Services/PackagePicture.cs
using PackItPro.Localization;
using SkiaSharp;
using System;
using System.IO;

namespace PackItPro.Services
{
    /// <summary>The picture of the package window, for example the logo of a company.</summary>
    public static class PackagePicture
    {
        public static readonly string[] Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp"];

        // The window shows at most 140 in height; twice that and more stays sharp on scaled screens.
        internal const int MaxWidth = 1200, MaxHeight = 600;
        private const long MaxBytes = 50 << 20, MaxPixels = 100_000_000;

        /// <summary>Draws the picture anew as a PNG of a sensible size, so what a camera writes into a photo (place, date) stays out of the package.</summary>
        /// <exception cref="InvalidDataException">Not a picture, or far too big. The message is for the user.</exception>
        public static byte[] Read(string path)
        {
            if (new FileInfo(path).Length > MaxBytes) throw new InvalidDataException(L.T("The picture is too big."));
            using var data = SKData.CreateCopy(File.ReadAllBytes(path));
            using var codec = SKCodec.Create(data) ?? throw new InvalidDataException(L.T("This is not a picture that PackItPro can read."));
            if ((long)codec.Info.Width * codec.Info.Height > MaxPixels) throw new InvalidDataException(L.T("The picture is too big."));
            using var bitmap = SKBitmap.Decode(codec) ?? throw new InvalidDataException(L.T("This is not a picture that PackItPro can read."));

            // A phone stores a photo lying and notes how to turn it. shortcut: the four mirrored ways are not handled, no camera writes them.
            int degrees = codec.EncodedOrigin switch { SKEncodedOrigin.RightTop => 90, SKEncodedOrigin.BottomRight => 180, SKEncodedOrigin.LeftBottom => 270, _ => 0 };
            var (width, height) = degrees % 180 == 0 ? (bitmap.Width, bitmap.Height) : (bitmap.Height, bitmap.Width);
            float scale = Math.Min(1f, Math.Min((float)MaxWidth / width, (float)MaxHeight / height));
            using var surface = SKSurface.Create(new SKImageInfo(Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)), SKColorType.Rgba8888, SKAlphaType.Premul));
            var canvas = surface.Canvas;
            canvas.Scale(scale);
            canvas.Translate(width / 2f, height / 2f);
            canvas.RotateDegrees(degrees);
            using var image = SKImage.FromBitmap(bitmap);
            canvas.DrawImage(image, -bitmap.Width / 2f, -bitmap.Height / 2f, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            using var result = surface.Snapshot();
            using var png = result.Encode(SKEncodedImageFormat.Png, 100);
            return png.ToArray();
        }
    }
}
