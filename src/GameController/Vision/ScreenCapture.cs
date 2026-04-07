using System;
using System.Drawing;
using System.Drawing.Imaging;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using Vanara.PInvoke;

namespace GameController.Vision;

public class ScreenCapture : IDisposable
{
    private readonly string _windowTitle;
    private HWND _hwnd;

    public ScreenCapture(string windowTitle)
    {
        _windowTitle = windowTitle;
        _hwnd = FindGameWindow(windowTitle);
    }

    private HWND FindGameWindow(string title)
    {
        HWND hwnd = User32.FindWindow(null, title);
        if (hwnd.IsNull)
        {
            Console.WriteLine($"[Warning] Không tìm thấy cửa sổ game '{title}'. Sẽ chụp toàn bộ màn hình (Primary Monitor).");
        }
        else
        {
            Console.WriteLine($"[Info] Đã gắn vào cửa sổ game '{title}' (HWND: {hwnd.DangerousGetHandle()}).");
        }
        return hwnd;
    }

    public Mat CaptureFrame()
    {
        if (!_hwnd.IsNull)
        {
            if (!User32.IsWindow(_hwnd))
            {
                _hwnd = FindGameWindow(_windowTitle); 
            }
            
            if (!_hwnd.IsNull)
            {
                return CaptureWindow(_hwnd);
            }
        }

        return CapturePrimaryScreen();
    }

    private Mat CaptureWindow(HWND hwnd)
    {
        User32.GetClientRect(hwnd, out var rect);
        int width = rect.Width;
        int height = rect.Height;

        if (width <= 0 || height <= 0) return new Mat();

        // Convert client rect to screen coords so we capture the exact game rendering area, excluding borders
        Vanara.PInvoke.POINT pt = new Vanara.PInvoke.POINT(rect.left, rect.top);
        User32.ClientToScreen(hwnd, ref pt);
        
        using var bmp = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.CopyFromScreen(pt.X, pt.Y, 0, 0, new System.Drawing.Size(width, height), CopyPixelOperation.SourceCopy);
        
        return BitmapConverter.ToMat(bmp) ?? new Mat();
    }

    private Mat CapturePrimaryScreen()
    {
        var bounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
        using var bmp = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.CopyFromScreen(System.Drawing.Point.Empty, System.Drawing.Point.Empty, bounds.Size);
        return BitmapConverter.ToMat(bmp) ?? new Mat();
    }

    public void Dispose()
    {
        // Cleanup if necessary
    }
}
