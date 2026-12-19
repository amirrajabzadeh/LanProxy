using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using LanProxy;

/// <summary>Writes assets/app.ico (every size drawn from the vector logo) and assets/icon.png.
/// Run tools\make-icon.cmd after changing src/Logo.cs.</summary>
internal static class MakeIcon
{
    private static void Main()
    {
        var sizes = new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        var images = new List<byte[]>();
        foreach (var size in sizes)
            using (var bitmap = Render(size))
                images.Add(size < 128 ? Dib(bitmap) : Png(bitmap));

        using (var writer = new BinaryWriter(File.Create(@"assets\app.ico")))
        {
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                writer.Write((byte)(sizes[i] % 256));
                writer.Write((byte)(sizes[i] % 256));
                writer.Write((short)0);
                writer.Write((short)1);
                writer.Write((short)32);
                writer.Write(images[i].Length);
                writer.Write(offset);
                offset += images[i].Length;
            }
            foreach (var image in images) writer.Write(image);
        }
        using (var bitmap = Render(256)) bitmap.Save(@"assets\icon.png", ImageFormat.Png);
    }

    private static Bitmap Render(int size)
    {
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap)) Logo.Draw(g, new RectangleF(0, 0, size, size));
        return bitmap;
    }

    private static byte[] Png(Bitmap bitmap)
    {
        using (var stream = new MemoryStream())
        {
            bitmap.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }
    }

    // The classic icon bitmap: header, BGRA rows from the bottom up, then an empty mask.
    private static byte[] Dib(Bitmap bitmap)
    {
        int size = bitmap.Width;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(40);
            writer.Write(size);
            writer.Write(size * 2);
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write(new byte[24]);
            for (int y = size - 1; y >= 0; y--)
                for (int x = 0; x < size; x++)
                    writer.Write(bitmap.GetPixel(x, y).ToArgb());
            writer.Write(new byte[(size + 31) / 32 * 4 * size]);
            writer.Flush();
            return stream.ToArray();
        }
    }
}
