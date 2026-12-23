using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TaskbarMonitor
{
    /// <summary>Transparent bitmap for the widget window, kept between updates instead of recreated.</summary>
    internal sealed class Surface : IDisposable
    {
        public readonly int Width, Height;
        public readonly Graphics Graphics;

        private readonly IntPtr dc, dib, previous;
        private readonly Bitmap bitmap;

        public Surface(int width, int height)
        {
            Width = width;
            Height = height;

            var info = new Native.BITMAPINFOHEADER();
            info.biSize = Marshal.SizeOf(info);
            info.biWidth = width;
            info.biHeight = -height; // top-down
            info.biPlanes = 1;
            info.biBitCount = 32;

            IntPtr bits;
            dc = Native.CreateCompatibleDC(IntPtr.Zero);
            dib = Native.CreateDIBSection(dc, ref info, 0, out bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero)
            {
                Native.DeleteDC(dc);
                throw new Win32Exception("Could not create the widget bitmap.");
            }
            previous = Native.SelectObject(dc, dib);
            bitmap = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, bits);
            Graphics = Graphics.FromImage(bitmap);
        }

        public void Present(IntPtr window)
        {
            Graphics.Flush();
            var size = new Native.SIZE { Width = Width, Height = Height };
            var origin = new Native.POINT();
            var blend = new Native.BLENDFUNCTION { SourceConstantAlpha = 255, AlphaFormat = 1 };
            Native.UpdateLayeredWindow(window, IntPtr.Zero, IntPtr.Zero, ref size, dc, ref origin, 0, ref blend, 2);
        }

        public void Dispose()
        {
            Graphics.Dispose();
            bitmap.Dispose();
            Native.SelectObject(dc, previous);
            Native.DeleteObject(dib);
            Native.DeleteDC(dc);
        }
    }
}
