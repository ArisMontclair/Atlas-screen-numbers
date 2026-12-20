
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

public class ScreenNumbersForm : Form
{
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hDC);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
    [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int nMax);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string className, string windowTitle);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int val, int size);
    delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

    public class Scr { public string label; public int x, y, w, h; }
    public List<Scr> screens = new List<Scr>();
    public int vx, vy, vw, vh;
    bool topmostMode = false;
    public int pendingTop = 0;
    public int lastDeskSeen = 0;

    public ScreenNumbersForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AllowTransparency = false;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x00080000 | 0x00000020 | 0x00000080 | 0x08000000;
            return cp;
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) { }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0014) { m.Result = (IntPtr)1; return; }
        base.WndProc(ref m);
    }

    public void DrawAndApply()
    {
        using (var bmp = new Bitmap(vw, vh, PixelFormat.Format32bppPArgb))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(0, 0, 0, 0));
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using (var font = new Font("Segoe UI", 58, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var shadow = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
                using (var white = new SolidBrush(Color.FromArgb(170, 255, 255, 255)))
                {
                    foreach (var s in screens)
                    {
                        int rx = s.x - vx, ry = s.y - vy;
                        var sz = g.MeasureString(s.label, font);
                        float tx = rx + s.w - sz.Width - 24;
                        float ty = ry + s.h - sz.Height - 18;
                        g.DrawString(s.label, font, shadow, tx + 2, ty + 2);
                        g.DrawString(s.label, font, white, tx, ty);
                    }
                }
            }
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0));
            IntPtr old = SelectObject(memDc, hBmp);
            var ptDst = new POINT { x = vx, y = vy };
            var sz2 = new SIZE { cx = vw, cy = vh };
            var ptSrc = new POINT { x = 0, y = 0 };
            var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screenDc, ref ptDst, ref sz2, memDc, ref ptSrc, 0, ref blend, 2);
            SelectObject(memDc, old);
            DeleteObject(hBmp);
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    static void Log(string s)
    {
        try { System.IO.File.AppendAllText(@"C:\Users\Admin\workspaces\logs\sn.log", DateTime.Now.ToString("HH:mm:ss") + " " + s + "\r\n"); } catch { }
    }

    public static string LastCounted = "";
    int CountAppWindows()
    {
        var names = new List<string>();
        int n = 0;
        uint mypid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        EnumWindows((h, l) =>
        {
            if (!IsWindowVisible(h) || IsIconic(h)) return true;
            var sb = new StringBuilder(128);
            GetClassName(h, sb, 128);
            string cls = sb.ToString();
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" || cls == "Windows.UI.Core.CoreWindow") return true;
            if (cls == "CASCADIA_HOSTING_WINDOW_CLASS" || cls == "ConsoleWindowClass" || cls == "PseudoConsoleWindow") return true;
            if ((GetWindowLong(h, -20) & 0x80) != 0) return true; // toolwindow
            int cloaked = 0;
            if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true; // cloaked UWP
            uint pid; GetWindowThreadProcessId(h, out pid);
            if (pid == mypid) return true;
            n++;
            names.Add(cls);
            return true;
        }, IntPtr.Zero);
        if (n > 0 && n <= 6) LastCounted = string.Join(",", names.ToArray());
        return n;
    }

    static IntPtr FindDesktopHost()
    {
        IntPtr host = IntPtr.Zero;
        EnumWindows((h, l) =>
        {
            if (FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) { host = h; return false; }
            return true;
        }, IntPtr.Zero);
        return host;
    }

    string FgClass()
    {
        var sb = new StringBuilder(128);
        IntPtr fg = GetForegroundWindow();
        GetClassName(fg, sb, 128);
        return sb.ToString();
    }

    public static void Run(string spec)
    {
        var parts = spec.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
        var f = new ScreenNumbersForm();
        int minx = int.MaxValue, miny = int.MaxValue, maxx = int.MinValue, maxy = int.MinValue;
        foreach (var p in parts)
        {
            var a = p.Split(',');
            var s = new Scr();
            s.label = a[0]; s.x = int.Parse(a[1]); s.y = int.Parse(a[2]); s.w = int.Parse(a[3]); s.h = int.Parse(a[4]);
            f.screens.Add(s);
            if (s.x < minx) minx = s.x; if (s.y < miny) miny = s.y;
            if (s.x + s.w > maxx) maxx = s.x + s.w; if (s.y + s.h > maxy) maxy = s.y + s.h;
        }
        f.vx = minx; f.vy = miny; f.vw = maxx - minx; f.vh = maxy - miny;
        f.SetBounds(minx, miny, f.vw, f.vh);
        f.Show();
        f.DrawAndApply();
        SetWindowPos(f.Handle, new IntPtr(1), f.vx, f.vy, f.vw, f.vh, 0x0010 | 0x0040);
        Log("layered start pid=" + System.Diagnostics.Process.GetCurrentProcess().Id + " fg=" + f.FgClass());
        string last = "start";
        string lastDesk = "start";
        IntPtr deskHost = FindDesktopHost();
        if (deskHost != IntPtr.Zero)
        {
            SetWindowLongPtr(f.Handle, -8, deskHost); // owner = desktop window: stays just above the desktop, under every app window
            SetWindowPos(f.Handle, new IntPtr(1), f.vx, f.vy, f.vw, f.vh, 0x0010);
            Log("owner set to desktop " + deskHost);
        }
        else
        {
            // Explorer is restarting: wait for the new desktop host, then bind to it.
            var ownTimer = new System.Windows.Forms.Timer { Interval = 150 };
            ownTimer.Tick += (s3, e3) =>
            {
                IntPtr h2 = FindDesktopHost();
                if (h2 != IntPtr.Zero)
                {
                    ownTimer.Stop();
                    SetWindowLongPtr(f.Handle, -8, h2);
                    SetWindowPos(f.Handle, new IntPtr(1), f.vx, f.vy, f.vw, f.vh, 0x0010);
                    Log("owner set late to desktop " + h2);
                }
            };
            ownTimer.Start();
        }
        // Show Desktop (Win+D) can stop raising an owned window after an Explorer restart.
        // Fallback: while the desktop is in front and no app window is visible, go topmost.
        int sdTicks = 0;
        var sdTimer = new System.Windows.Forms.Timer { Interval = 400 };
        sdTimer.Tick += (s4, e4) =>
        {
            try
            {
                string fg = f.FgClass();
                bool desk = (fg == "WorkerW" || fg == "Progman");
                bool deskState = desk && f.CountAppWindows() == 0;
                if (deskState)
                {
                    sdTicks++;
                    if (!f.topmostMode && sdTicks >= 2)
                    {
                        SetWindowPos(f.Handle, new IntPtr(-1), f.vx, f.vy, f.vw, f.vh, 0x0010 | 0x0040);
                        f.topmostMode = true;
                        Log("showdesktop -> topmost");
                    }
                }
                else
                {
                    sdTicks = 0;
                    if (f.topmostMode)
                    {
                        SetWindowPos(f.Handle, new IntPtr(1), f.vx, f.vy, f.vw, f.vh, 0x0010);
                        f.topmostMode = false;
                        Log("left desktop -> bottom");
                    }
                }
            }
            catch { }
        };
        sdTimer.Start();
        Application.Run(f);
    }
}

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        string spec = "";
        if (args.Length > 0) spec = args[0];
        else
        {
            var p = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "screens.spec");
            if (System.IO.File.Exists(p)) spec = System.IO.File.ReadAllText(p).Trim();
        }
        ScreenNumbersForm.Run(spec);
    }
}
