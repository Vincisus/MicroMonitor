using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MicroMonitor;

/// <summary>
/// Il pannellino vero e proprio: una finestra FIGLIA di Shell_TrayWnd.
/// Essendo incastrata dentro la barra delle applicazioni si muove insieme a lei
/// nello stesso fotogramma (scorrimento dell'auto-hide, tasto Windows, Start)
/// senza nessun inseguimento da parte nostra, e sparisce con lei nei giochi a schermo intero.
/// </summary>
internal sealed class TaskbarWidget : NativeWindow, IDisposable
{
    private const int WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_CLIPSIBLINGS = 0x04000000;
    private const int WS_EX_LAYERED = 0x00080000, WS_EX_NOACTIVATE = 0x08000000;
    private const int WM_PAINT = 0x000F, WM_ERASEBKGND = 0x0014, WM_RBUTTONUP = 0x0205, WM_MOUSEACTIVATE = 0x0021;
    private const uint SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040, SWP_HIDEWINDOW = 0x0080, SWP_NOMOVE = 0x0002, SWP_NOSIZE = 0x0001;
    private const int ColorKey = 0x010101; // RGB(1,1,1): diventa trasparente

    private static readonly Color KeyColor = Color.FromArgb(1, 1, 1);
    private readonly Font _font = new("Segoe UI Semibold", 8.5f, FontStyle.Regular);

    private string _line1 = "CPU --% --°C";
    private string _line2 = "GPU --% --°C   RAM --/--GB";
    private int _contentWidth;
    private IntPtr _taskbar;
    private bool _visible = true;
    private Rectangle _bounds;

    public Action<Point>? RightClick;

    public bool IsAlive => Handle != IntPtr.Zero && IsWindow(Handle) && IsWindow(_taskbar);

    public void SetText(string line1, string line2)
    {
        if (line1 == _line1 && line2 == _line2) return;
        _line1 = line1;
        _line2 = line2;

        int width = Math.Max(TextRenderer.MeasureText(_line1, _font).Width,
                             TextRenderer.MeasureText(_line2, _font).Width) + 14;
        if (width != _contentWidth)
        {
            _contentWidth = width;
            Layout();
        }
        else if (Handle != IntPtr.Zero)
        {
            InvalidateRect(Handle, IntPtr.Zero, false);
        }
    }

    public void SetVisible(bool visible)
    {
        _visible = visible;
        Layout();
    }

    /// <summary>Crea (o ricrea, dopo un riavvio di Explorer) la finestra dentro la barra.</summary>
    public bool Attach(IntPtr taskbar)
    {
        if (Handle != IntPtr.Zero) DestroyHandle();
        _taskbar = taskbar;
        if (taskbar == IntPtr.Zero) return false;

        if (_contentWidth == 0)
        {
            _contentWidth = Math.Max(TextRenderer.MeasureText(_line1, _font).Width,
                                     TextRenderer.MeasureText(_line2, _font).Width) + 14;
        }

        var cp = new CreateParams
        {
            Caption = "MicroMonitor",
            Parent = taskbar,
            Style = WS_CHILD | WS_CLIPSIBLINGS,
            ExStyle = WS_EX_LAYERED | WS_EX_NOACTIVATE,
            Width = 1,
            Height = 1,
        };

        try { CreateHandle(cp); }
        catch { return false; }

        SetLayeredWindowAttributes(Handle, ColorKey, 0, 0x1 /* LWA_COLORKEY */);
        _bounds = Rectangle.Empty;
        Layout();
        return true;
    }

    /// <summary>Si posiziona a sinistra dell'area di notifica. Coordinate relative alla barra.</summary>
    public void Layout()
    {
        if (Handle == IntPtr.Zero) return;

        IntPtr tray = FindWindowEx(_taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        if (!_visible || tray == IntPtr.Zero ||
            !GetWindowRect(_taskbar, out RECT tb) || !GetWindowRect(tray, out RECT tr) ||
            tr.Right <= tr.Left)
        {
            SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_HIDEWINDOW);
            _bounds = Rectangle.Empty;
            return;
        }

        int height = Math.Max(tb.Bottom - tb.Top, 38);
        var target = new Rectangle(tr.Left - tb.Left - _contentWidth - 4, 0, _contentWidth, height);

        // HWND_TOP: sopra il contenuto XAML della barra di Windows 11
        SetWindowPos(Handle, IntPtr.Zero, target.X, target.Y, target.Width, target.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);

        if (target != _bounds)
        {
            _bounds = target;
            InvalidateRect(Handle, IntPtr.Zero, false);
        }
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM_ERASEBKGND:
                m.Result = (IntPtr)1;
                return;

            case WM_MOUSEACTIVATE:
                m.Result = (IntPtr)3; // MA_NOACTIVATE
                return;

            case WM_PAINT:
                Paint();
                m.Result = IntPtr.Zero;
                return;

            case WM_RBUTTONUP:
                RightClick?.Invoke(Cursor.Position);
                return;
        }

        base.WndProc(ref m);
    }

    private void Paint()
    {
        IntPtr hdc = BeginPaint(Handle, out PAINTSTRUCT ps);
        try
        {
            GetClientRect(Handle, out RECT rc);
            var client = new Rectangle(0, 0, rc.Right, rc.Bottom);
            if (client.Width <= 0 || client.Height <= 0) return;

            using BufferedGraphics buffer = BufferedGraphicsManager.Current.Allocate(hdc, client);
            Graphics g = buffer.Graphics;
            g.Clear(KeyColor);

            int half = client.Height / 2;
            var r1 = new Rectangle(0, 2, client.Width, half - 1);
            var r2 = new Rectangle(0, half - 1, client.Width, half);
            const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;

            TextRenderer.DrawText(g, _line1, _font, r1, Color.White, KeyColor, flags);
            TextRenderer.DrawText(g, _line2, _font, r2, Color.White, KeyColor, flags);
            buffer.Render();
        }
        finally
        {
            EndPaint(Handle, ref ps);
        }
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero) DestroyHandle();
        _font.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct PAINTSTRUCT
    {
        public IntPtr hdc; public int fErase; public RECT rcPaint; public int fRestore; public int fIncUpdate;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] rgbReserved;
    }

    [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT ps);
    [DllImport("user32.dll")] private static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT ps);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool InvalidateRect(IntPtr hWnd, IntPtr rect, bool erase);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, int crKey, byte alpha, int flags);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr FindWindow(string className, string? windowName);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr FindWindowEx(IntPtr parent, IntPtr afterChild, string className, string? windowName);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
