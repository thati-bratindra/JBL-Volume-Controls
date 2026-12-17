using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace JblVolumeControls
{
    /// <summary>
    /// Writes src\app.ico, the exe's icon, from the same drawing as the blue tray icon.
    /// Built and run by make-icon.ps1; not part of the app.
    /// </summary>
    static class MakeIcon
    {
        static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };

        static int Main(string[] args)
        {
            var images = new List<byte[]>();
            foreach (int size in Sizes)
            {
                using (Bitmap picture = TrayIcons.Picture(TrayIcons.WorkingColor, size))
                    images.Add(size >= 256 ? Png(picture) : Dib(picture));
            }

            using (var writer = new BinaryWriter(File.Create(args[0])))
            {
                writer.Write((short)0);                 // reserved
                writer.Write((short)1);                 // type: icon
                writer.Write((short)Sizes.Length);

                int offset = 6 + 16 * Sizes.Length;
                for (int i = 0; i < Sizes.Length; i++)
                {
                    writer.Write((byte)(Sizes[i] >= 256 ? 0 : Sizes[i]));   // width (0 means 256)
                    writer.Write((byte)(Sizes[i] >= 256 ? 0 : Sizes[i]));   // height
                    writer.Write((byte)0);              // no palette
                    writer.Write((byte)0);              // reserved
                    writer.Write((short)1);             // planes
                    writer.Write((short)32);            // bits per pixel
                    writer.Write(images[i].Length);
                    writer.Write(offset);
                    offset += images[i].Length;
                }
                foreach (byte[] image in images) writer.Write(image);
            }
            Console.WriteLine("Wrote " + args[0]);
            return 0;
        }

        static byte[] Png(Bitmap picture)
        {
            using (var stream = new MemoryStream())
            {
                picture.Save(stream, ImageFormat.Png);
                return stream.ToArray();
            }
        }

        /// <summary>Classic icon image: 32-bit colours bottom-up, then a 1-bit transparency mask.</summary>
        static byte[] Dib(Bitmap picture)
        {
            int size = picture.Width;
            int maskStride = (size + 31) / 32 * 4;
            byte[] pixels = new byte[size * size * 4];

            BitmapData data = picture.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try { Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); }   // stride is size * 4 for 32-bit pixels
            finally { picture.UnlockBits(data); }

            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(40);                       // BITMAPINFOHEADER size
                writer.Write(size);
                writer.Write(size * 2);                 // colours plus mask
                writer.Write((short)1);
                writer.Write((short)32);
                writer.Write(0);                        // no compression
                writer.Write(pixels.Length + maskStride * size);
                writer.Write(0); writer.Write(0); writer.Write(0); writer.Write(0);

                for (int y = size - 1; y >= 0; y--)
                    writer.Write(pixels, y * size * 4, size * 4);

                for (int y = size - 1; y >= 0; y--)
                {
                    byte[] row = new byte[maskStride];
                    for (int x = 0; x < size; x++)
                        if (pixels[(y * size + x) * 4 + 3] == 0) row[x / 8] |= (byte)(0x80 >> (x % 8));
                    writer.Write(row);
                }
                writer.Flush();
                return stream.ToArray();
            }
        }
    }
}
