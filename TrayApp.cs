using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MicroMonitor;

/// <summary>
/// Cuore dell'app: icona nell'area di notifica, pannellino nella barra,
/// thread dei sensori (che dorme quando la barra è nascosta).
/// </summary>
internal sealed class TrayApp : ApplicationContext
{
    private const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
    private const int OBJID_WINDOW = 0;

    private readonly TaskbarWidget _widget = new();
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _showPanelItem;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly SynchronizationContext _ui;

    private readonly Thread _worker;
    private readonly AutoResetEvent _wake = new(false);
    private volatile bool _stopping;

    private readonly WinEventDelegate _winEventProc;
    private IntPtr _hook;
    private IntPtr _taskbar;
    private IntPtr _trayNotify;
    private bool _taskbarShown = true;
    private string _tooltip = "";
    private bool _trimmed;

    public TrayApp()
    {
        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _winEventProc = OnWinEvent;

        _showPanelItem = new ToolStripMenuItem("Mostra pannello") { Checked = SettingsManager.ShowPanel, CheckOnClick = true };
        _showPanelItem.CheckedChanged += (_, _) =>
        {
            SettingsManager.ShowPanel = _showPanelItem.Checked;
            SettingsManager.Save();
            _widget.SetVisible(_showPanelItem.Checked);
        };

        var cpuTempItem = new ToolStripMenuItem("Temperatura CPU") { Checked = SettingsManager.ShowCpuTemperature, CheckOnClick = true };
        cpuTempItem.CheckedChanged += (_, _) =>
        {
            SettingsManager.ShowCpuTemperature = cpuTempItem.Checked;
            SettingsManager.Save();
            _wake.Set();
        };

        var gpuTempItem = new ToolStripMenuItem("Temperatura GPU") { Checked = SettingsManager.ShowGpuTemperature, CheckOnClick = true };
        gpuTempItem.CheckedChanged += (_, _) =>
        {
            SettingsManager.ShowGpuTemperature = gpuTempItem.Checked;
            SettingsManager.Save();
            _wake.Set();
        };

        _menu = new ContextMenuStrip();
        _menu.Items.Add(_showPanelItem);
        _menu.Items.Add(cpuTempItem);
        _menu.Items.Add(gpuTempItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Esci", null, (_, _) => ExitThread());

        _notifyIcon = new NotifyIcon
        {
            Icon = CreateTrayIcon(),
            Text = "MicroMonitor",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _notifyIcon.MouseMove += (_, _) =>
        {
            if (!SettingsManager.ShowPanel) _wake.Set();
        };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) _showPanelItem.Checked = !_showPanelItem.Checked;
        };

        _widget.RightClick = p =>
        {
            SetForegroundWindow(_menu.Handle);
            _menu.Show(p);
        };
        _widget.SetVisible(SettingsManager.ShowPanel);

        AttachToTaskbar();

        _worker = new Thread(WorkerLoop)
        {
            IsBackground = true,
            Name = "MicroMonitor sensori",
            Priority = ThreadPriority.BelowNormal,
        };
        _worker.Start();

        // Manutenzione leggera: chiede una lettura e controlla che Explorer non sia stato riavviato.
        _timer = new System.Windows.Forms.Timer { Interval = SettingsManager.RefreshIntervalMs };
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();
    }

    // ---------------------------------------------------------------- barra

    private void AttachToTaskbar()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
        }

        _taskbar = TaskbarWidget.FindWindow("Shell_TrayWnd", null);
        _trayNotify = _taskbar == IntPtr.Zero ? IntPtr.Zero : TaskbarWidget.FindWindowEx(_taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        if (_taskbar == IntPtr.Zero) return;

        _widget.Attach(_taskbar);
        _taskbarShown = IsTaskbarShown();

        // Solo per sapere quando la barra ricompare (aggiornare subito i valori)
        // e quando l'area di notifica cambia larghezza (riposizionarsi).
        GetWindowThreadProcessId(_taskbar, out uint pid);
        _hook = SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE,
            IntPtr.Zero, _winEventProc, pid, 0, 0 /* WINEVENT_OUTOFCONTEXT */);
    }

    private void OnWinEvent(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (idObject != OBJID_WINDOW) return;

        if (hwnd == _taskbar)
        {
            bool shown = IsTaskbarShown();
            if (shown && !_taskbarShown) _wake.Set(); // ricomparsa: valori freschi subito
            _taskbarShown = shown;
        }
        else if (hwnd == _trayNotify)
        {
            _widget.Layout();
        }
    }

    private bool IsTaskbarShown()
    {
        if (!TaskbarWidget.GetWindowRect(_taskbar, out TaskbarWidget.RECT tb)) return false;
        var screen = Screen.FromHandle(_taskbar).Bounds;
        return tb.Top < screen.Bottom - 4 && tb.Bottom > screen.Top + 4 &&
               tb.Left < screen.Right - 4 && tb.Right > screen.Left + 4;
    }

    private void OnTick()
    {
        if (!_widget.IsAlive || !TaskbarWidget.IsWindow(_taskbar))
        {
            AttachToTaskbar();
        }
        else
        {
            _widget.Layout();
        }

        _taskbarShown = IsTaskbarShown();

        // Barra nascosta o pannello spento: niente letture dei sensori
        // (col pannello spento si legge solo quando passi sopra l'icona).
        if (_taskbarShown && SettingsManager.ShowPanel) _wake.Set();
    }

    // ---------------------------------------------------------------- sensori

    private void WorkerLoop()
    {
        while (!_stopping)
        {
            _wake.WaitOne();
            if (_stopping) break;

            string line1, line2, tip;
            try
            {
                var v = HardwareMonitor.Read();
                MemoryMonitor.GetMemory(out float ramUsed, out float ramTotal);

                string cpuTemp = !SettingsManager.ShowCpuTemperature ? "" :
                    v.CpuTemp.HasValue ? $"  {v.CpuTemp.Value:F0}°C" : "  --°C";
                string gpuTemp = !SettingsManager.ShowGpuTemperature ? "" :
                    v.GpuTemp.HasValue ? $"  {v.GpuTemp.Value:F0}°C" : "  --°C";

                line1 = $"CPU {v.CpuLoad ?? 0:F0}%{cpuTemp}";
                line2 = $"GPU {v.GpuLoad ?? 0:F0}%{gpuTemp}   RAM {ramUsed:F1}/{ramTotal:F0}GB";
                tip = $"MicroMonitor\nCPU {v.CpuLoad ?? 0:F0}%{Temp(v.CpuTemp)}\nGPU {v.GpuLoad ?? 0:F0}%{Temp(v.GpuTemp)}\nRAM {ramUsed:F1}/{ramTotal:F0} GB";
            }
            catch
            {
                line1 = "MicroMonitor";
                line2 = "";
                tip = "MicroMonitor";
            }

            _ui.Post(_ => Apply(line1, line2, tip), null);
        }
    }

    private static string Temp(float? t) => t.HasValue ? $"  {t.Value:F0}°C" : "";

    private void Apply(string line1, string line2, string tip)
    {
        if (_stopping) return;
        _widget.SetText(line1, line2);

        if (tip != _tooltip)
        {
            _tooltip = tip;
            _notifyIcon.Text = tip.Length > 127 ? tip[..127] : tip;
        }

        // Dopo il primo giro LibreHardwareMonitor ha finito di inizializzarsi:
        // restituisce a Windows la memoria usata solo all'avvio.
        if (!_trimmed)
        {
            _trimmed = true;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1);
        }
    }

    // ---------------------------------------------------------------- icona

    private static Icon CreateTrayIcon()
    {
        int size = SystemInformation.SmallIconSize.Width;
        if (size < 16) size = 16;

        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            float s = size / 16f;
            using (var bg = new SolidBrush(Color.FromArgb(255, 32, 36, 44)))
            using (var path = RoundedRect(new RectangleF(0.5f * s, 0.5f * s, 15f * s, 15f * s), 3.5f * s))
            {
                g.FillPath(bg, path);
            }

            // tre barrette: CPU, GPU, RAM
            using var b1 = new SolidBrush(Color.FromArgb(255, 72, 209, 120));
            using var b2 = new SolidBrush(Color.FromArgb(255, 80, 170, 255));
            using var b3 = new SolidBrush(Color.FromArgb(255, 255, 190, 70));
            g.FillRectangle(b1, 3f * s, 7f * s, 2.5f * s, 6f * s);
            g.FillRectangle(b2, 6.75f * s, 4f * s, 2.5f * s, 9f * s);
            g.FillRectangle(b3, 10.5f * s, 9f * s, 2.5f * s, 4f * s);
        }

        IntPtr hIcon = bmp.GetHicon();
        using var temp = Icon.FromHandle(hIcon);
        var icon = (Icon)temp.Clone();
        DestroyIcon(hIcon);
        return icon;
    }

    private static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        float d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // ---------------------------------------------------------------- chiusura

    protected override void ExitThreadCore()
    {
        _stopping = true;
        _timer.Stop();
        _wake.Set();

        if (_hook != IntPtr.Zero)
        {
            UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
        }

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _widget.Dispose();
        _worker.Join(3000);
        HardwareMonitor.Shutdown();

        base.ExitThreadCore();
    }

    private delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmod, WinEventDelegate proc, uint idProcess, uint idThread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr hIcon);
    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] private static extern bool SetProcessWorkingSetSize(IntPtr process, nint min, nint max);
}
