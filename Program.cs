using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace LiteBrowser;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

public static class UiShape
{
    public static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0.5f)
        {
            path.AddRectangle(bounds);
            return path;
        }

        float d = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRounded(Graphics g, Color color, RectangleF bounds, float radius)
    {
        using var path = CreateRoundedRect(bounds, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void DrawRounded(Graphics g, Color color, float width, RectangleF bounds, float radius)
    {
        using var path = CreateRoundedRect(bounds, radius);
        using var pen = new Pen(color, width);
        g.DrawPath(pen, path);
    }
}

public static class VectorIcons
{
    public static void Draw(Graphics g, string name, Rectangle bounds, Color color)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Default;

        float cx = bounds.X + (bounds.Width / 2);
        float cy = bounds.Y + (bounds.Height / 2);

        using var pen = new Pen(color, 1.55f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        switch (name)
        {
            case "back":
                g.DrawLines(pen, new[]
                {
                    new PointF(cx + 2.2f, cy - 4.8f),
                    new PointF(cx - 2.6f, cy),
                    new PointF(cx + 2.2f, cy + 4.8f)
                });
                break;

            case "forward":
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - 2.2f, cy - 4.8f),
                    new PointF(cx + 2.6f, cy),
                    new PointF(cx - 2.2f, cy + 4.8f)
                });
                break;

            case "reload":
                var arcRect = new RectangleF(cx - 5.2f, cy - 5.2f, 10.4f, 10.4f);
                g.DrawArc(pen, arcRect, -45f, 285f);
                g.DrawLines(pen, new[]
                {
                    new PointF(cx + 1.4f, cy - 5.4f),
                    new PointF(cx + 4.4f, cy - 4.6f),
                    new PointF(cx + 3.4f, cy - 1.6f)
                });
                break;

            case "home":
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - 5.6f, cy - 0.5f),
                    new PointF(cx, cy - 5.4f),
                    new PointF(cx + 5.6f, cy - 0.5f)
                });
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - 4.0f, cy - 1.5f),
                    new PointF(cx - 4.0f, cy + 5.0f),
                    new PointF(cx + 4.0f, cy + 5.0f),
                    new PointF(cx + 4.0f, cy - 1.5f)
                });
                break;

            case "downloads":
                g.DrawLine(pen, cx, cy - 5.2f, cx, cy + 2.2f);
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - 3.0f, cy - 0.5f),
                    new PointF(cx, cy + 2.5f),
                    new PointF(cx + 3.0f, cy - 0.5f)
                });
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - 5.0f, cy + 2.8f),
                    new PointF(cx - 5.0f, cy + 5.2f),
                    new PointF(cx + 5.0f, cy + 5.2f),
                    new PointF(cx + 5.0f, cy + 2.8f)
                });
                break;

            case "history":
                g.DrawEllipse(pen, cx - 5.6f, cy - 5.6f, 11.2f, 11.2f);
                g.DrawLines(pen, new[]
                {
                    new PointF(cx, cy - 3.0f),
                    new PointF(cx, cy + 0.3f),
                    new PointF(cx + 2.4f, cy + 1.8f)
                });
                break;

            case "settings":
                using (var ringPen = new Pen(color, 1.6f))
                {
                    g.DrawEllipse(ringPen, cx - 3.6f, cy - 3.6f, 7.2f, 7.2f);
                }
                using (var toothPen = new Pen(color, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(toothPen, cx, cy - 5.6f, cx, cy - 4.3f);
                    g.DrawLine(toothPen, cx, cy + 4.3f, cx, cy + 5.6f);
                    g.DrawLine(toothPen, cx - 5.6f, cy, cx - 4.3f, cy);
                    g.DrawLine(toothPen, cx + 4.3f, cy, cx + 5.6f, cy);
                    g.DrawLine(toothPen, cx - 3.9f, cy - 3.9f, cx - 3.0f, cy - 3.0f);
                    g.DrawLine(toothPen, cx + 3.0f, cy - 3.0f, cx + 3.9f, cy - 3.9f);
                    g.DrawLine(toothPen, cx - 3.9f, cy + 3.9f, cx - 3.0f, cy + 3.0f);
                    g.DrawLine(toothPen, cx + 3.0f, cy + 3.0f, cx + 3.9f, cy + 3.9f);
                }
                break;

            case "mic":
                using (var capsule = UiShape.CreateRoundedRect(new RectangleF(cx - 2.3f, cy - 5.6f, 4.6f, 7.2f), 2.3f))
                    g.DrawPath(pen, capsule);
                g.DrawArc(pen, cx - 4.4f, cy - 2.6f, 8.8f, 6.8f, 0f, 180f);
                g.DrawLine(pen, cx, cy + 4.2f, cx, cy + 6.0f);
                g.DrawLine(pen, cx - 2.5f, cy + 6.0f, cx + 2.5f, cy + 6.0f);
                break;

            case "cam":
                using (var body = UiShape.CreateRoundedRect(new RectangleF(cx - 5.8f, cy - 3.6f, 8.0f, 7.2f), 1.8f))
                    g.DrawPath(pen, body);
                g.DrawPolygon(pen, new[]
                {
                    new PointF(cx + 2.4f, cy - 1.4f),
                    new PointF(cx + 5.8f, cy - 3.2f),
                    new PointF(cx + 5.8f, cy + 3.2f),
                    new PointF(cx + 2.4f, cy + 1.4f)
                });
                break;

            case "geo":
                g.DrawArc(pen, cx - 4.4f, cy - 5.6f, 8.8f, 8.8f, 150f, 240f);
                g.DrawLine(pen, cx - 3.8f, cy + 0.8f, cx, cy + 5.8f);
                g.DrawLine(pen, cx + 3.8f, cy + 0.8f, cx, cy + 5.8f);
                g.DrawEllipse(pen, cx - 1.5f, cy - 2.7f, 3.0f, 3.0f);
                break;

            case "shield":
                g.DrawLines(pen, new[]
                {
                    new PointF(cx, cy - 5.8f),
                    new PointF(cx + 4.8f, cy - 3.8f),
                    new PointF(cx + 4.4f, cy + 1.2f),
                    new PointF(cx, cy + 5.8f),
                    new PointF(cx - 4.4f, cy + 1.2f),
                    new PointF(cx - 4.8f, cy - 3.8f),
                    new PointF(cx, cy - 5.8f)
                });
                break;

            case "plus":
                g.DrawLine(pen, cx - 4.5f, cy, cx + 4.5f, cy);
                g.DrawLine(pen, cx, cy - 4.5f, cx, cy + 4.5f);
                break;

            case "min":
                g.DrawLine(pen, cx - 4.5f, cy, cx + 4.5f, cy);
                break;

            case "max":
                using (var box = UiShape.CreateRoundedRect(new RectangleF(cx - 4.2f, cy - 4.2f, 8.4f, 8.4f), 1.6f))
                    g.DrawPath(pen, box);
                break;

            case "restore":
                using (var front = UiShape.CreateRoundedRect(new RectangleF(cx - 4.5f, cy - 2.5f, 7.0f, 7.0f), 1.4f))
                    g.DrawPath(pen, front);
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - 2.2f, cy - 4.5f),
                    new PointF(cx + 4.5f, cy - 4.5f),
                    new PointF(cx + 4.5f, cy + 2.2f)
                });
                break;

            case "close":
                g.DrawLine(pen, cx - 4.0f, cy - 4.0f, cx + 4.0f, cy + 4.0f);
                g.DrawLine(pen, cx + 4.0f, cy - 4.0f, cx - 4.0f, cy + 4.0f);
                break;

            case "menu":
                // Три горизонтальные линии (гамбургер-меню)
                g.DrawLine(pen, cx - 5.0f, cy - 3.5f, cx + 5.0f, cy - 3.5f);
                g.DrawLine(pen, cx - 5.0f, cy, cx + 5.0f, cy);
                g.DrawLine(pen, cx - 5.0f, cy + 3.5f, cx + 5.0f, cy + 3.5f);
                break;

            case "pin":
                // Булавка для закрепления
                g.DrawLine(pen, cx, cy - 5.5f, cx, cy + 2.0f);
                g.DrawEllipse(pen, cx - 2.5f, cy - 5.5f, 5.0f, 5.0f);
                g.DrawLines(pen, new[]
                {
                    new PointF(cx - 3.5f, cy + 2.0f),
                    new PointF(cx + 3.5f, cy + 2.0f),
                    new PointF(cx, cy + 5.5f)
                });
                break;
        }
    }
}

public sealed class RoundedButton : Control
{
    private bool _hovered;
    private bool _pressed;

    public int CornerRadius { get; set; } = 9;
    public string IconName { get; set; } = "";
    public int BadgeCount { get; set; }
    public Color NormalBackColor { get; set; } = Color.FromArgb(27, 28, 32);
    public Color HoverBackColor { get; set; } = Color.FromArgb(38, 40, 46);
    public Color PressedBackColor { get; set; } = Color.FromArgb(48, 50, 58);
    public Color BorderColor { get; set; } = Color.Transparent;
    public Color ParentBgColor { get; set; } = Color.FromArgb(27, 28, 32);
    public Padding TextPadding { get; set; } = new(6, 0, 6, 0);

    public RoundedButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        ForeColor = Color.FromArgb(236, 237, 240);
        Font = new Font("Segoe UI", 10f);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var sz = TextRenderer.MeasureText(Text, Font);
        return new Size(sz.Width + TextPadding.Horizontal + 6, Math.Max(Height, sz.Height + TextPadding.Vertical));
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(ParentBgColor);

        Color fill = !Enabled
            ? Color.FromArgb(35, 37, 43)
            : (_pressed ? PressedBackColor : (_hovered ? HoverBackColor : NormalBackColor));

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        UiShape.FillRounded(g, fill, rect, CornerRadius);

        if (BorderColor.A > 0)
            UiShape.DrawRounded(g, BorderColor, 1f, rect, CornerRadius);

        Color contentColor = Enabled ? ForeColor : Color.FromArgb(130, 134, 145);

        if (!string.IsNullOrEmpty(IconName) && string.IsNullOrEmpty(Text))
        {
            VectorIcons.Draw(g, IconName, new Rectangle(0, 0, Width, Height), contentColor);
            if (BadgeCount > 0)
            {
                var badgeRect = new RectangleF(Width - 14f, 2f, 12f, 12f);
                UiShape.FillRounded(g, Color.FromArgb(99, 112, 245), badgeRect, 6f);
                TextRenderer.DrawText(
                    g,
                    BadgeCount > 9 ? "9+" : BadgeCount.ToString(),
                    new Font("Segoe UI", 6.5f, FontStyle.Bold),
                    Rectangle.Round(badgeRect),
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding
                );
            }
            return;
        }

        if (!string.IsNullOrEmpty(IconName))
        {
            VectorIcons.Draw(g, IconName, new Rectangle(10, 0, 16, Height), contentColor);
            var textRect = new Rectangle(28, 0, Width - 34, Height);
            TextRenderer.DrawText(
                g,
                Text,
                Font,
                textRect,
                contentColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis
            );
            return;
        }

        bool isCompact = Width <= 45;
        var stdRect = isCompact
            ? new Rectangle(0, 0, Width, Height)
            : new Rectangle(TextPadding.Left, TextPadding.Top, Width - TextPadding.Horizontal, Height - TextPadding.Vertical);
        var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                    (isCompact ? TextFormatFlags.NoPadding : TextFormatFlags.EndEllipsis);

        TextRenderer.DrawText(g, Text, Font, stdRect, contentColor, flags);
    }
}

public sealed class RoundedPanel : Panel
{
    public int CornerRadius { get; set; } = 12;
    public Color FillColor { get; set; } = Color.FromArgb(27, 28, 32);
    public Color BorderColor { get; set; } = Color.FromArgb(48, 50, 58);
    public Color OuterBgColor { get; set; } = Color.FromArgb(18, 19, 22);

    public RoundedPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(OuterBgColor);

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        UiShape.FillRounded(g, FillColor, rect, CornerRadius);
        if (BorderColor.A > 0)
            UiShape.DrawRounded(g, BorderColor, 1f, rect, CornerRadius);
    }
}

public sealed class VectorIconBox : Control
{
    public string IconName { get; set; } = "shield";
    public Color CircleColor { get; set; } = Color.FromArgb(38, 42, 62);
    public Color ParentBgColor { get; set; } = Color.FromArgb(26, 27, 32);

    public VectorIconBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(ParentBgColor);

        using var brush = new SolidBrush(CircleColor);
        g.FillEllipse(brush, 1, 1, Width - 3, Height - 3);
        VectorIcons.Draw(g, IconName, new Rectangle(0, 0, Width, Height), ForeColor);
    }
}

public class LinkEntry
{
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
}

public class BrowserLinksConfig
{
    public List<LinkEntry> Bookmarks { get; set; } = new();
    public List<LinkEntry> SpeedDial { get; set; } = new();
}

public class BrowserSettings
{
    public string SearchEngine { get; set; } = "duckduckgo";
    public int SuspendTimeoutSeconds { get; set; } = 20;
    public int RendererProcessLimit { get; set; } = 2;
    public int RamThresholdMb { get; set; } = 650;
    public bool ShowBookmarksBar { get; set; } = true;
    public bool AdBlockEnabled { get; set; } = true;
    public bool RestoreSession { get; set; } = true;
    public bool EcoMode { get; set; } = true;
    public bool LowGpuMode { get; set; } = false;

    public string ProxyMode { get; set; } = "direct";
    public string ProxyPreset { get; set; } = "happ";
    public string ProxyAddress { get; set; } = "http://127.0.0.1:10809";
    // FIX: Настраиваемый резервный адрес прокси вместо жёстко зашитого в коде
    public string FallbackProxyAddress { get; set; } = "http://127.0.0.1:10809";
    public string ProxyRoutingMode { get; set; } = "all";
    public string ProxyDomains { get; set; } = "youtube.com\ndiscord.com";
    
    // NEW: Кастомизация интерфейса
    public string AccentColor { get; set; } = "blue";
    public int FontSize { get; set; } = 14;
    public bool DarkMode { get; set; } = true;
    public bool PrivateMode { get; set; } = false;
    
    // NEW: Расшифровка видео
    public string AssemblyAIKey { get; set; } = "";
    
    // NEW: Закреплённые кнопки меню
    public List<string> PinnedMenuItems { get; set; } = new() { "settings", "downloads" };
}

public class ProxyPayload
{
    public string ProxyMode { get; set; } = "direct";
    public string ProxyPreset { get; set; } = "happ";
    public string ProxyAddress { get; set; } = "http://127.0.0.1:10809";
    public string FallbackProxyAddress { get; set; } = "http://127.0.0.1:10809";
    public string ProxyRoutingMode { get; set; } = "all";
    public string ProxyDomains { get; set; } = "";
    public bool Restart { get; set; }
}

public class HistoryEntry
{
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public string Time { get; set; } = "";
}

public class SessionTabState
{
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public bool KeepAlive { get; set; }
}

public class SessionState
{
    public int ActiveIndex { get; set; }
    public List<SessionTabState> Tabs { get; set; } = new();
}

public class DownloadEntry
{
    public string FileName { get; set; } = "";
    public string FilePath { get; set; } = "";
    public long BytesReceived { get; set; }
    public long TotalBytes { get; set; }
    public CoreWebView2DownloadState State { get; set; } = CoreWebView2DownloadState.InProgress;
    public string InterruptReason { get; set; } = "";
    public CoreWebView2DownloadOperation? Operation { get; set; }
}

public class TabItem
{
    public string Title { get; set; } = "Новая вкладка";
    public string Url { get; set; } = "about:newtab";
    public Image? Favicon { get; set; }
    public WebView2 WebView { get; set; } = null!;
    public TabHeaderControl Header { get; set; } = null!;
    public DateTime LastActive { get; set; } = DateTime.Now;
    public bool IsSuspended { get; set; }
    public bool IsLazyPending { get; set; }
    public bool KeepAlive { get; set; }
    public bool IsMuted { get; set; }
}

public class MainForm : Form
{
    public const string CurrentVersion = "1.14.4";
    private const string GitHubLatestReleaseApi = "https://api.github.com/repos/pupsikozz03-dot/LiteBrowser/releases/latest";

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRoundRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect, int nWidthEllipse, int nHeightEllipse);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_MEMORY_COUNTERS_EX2
    {
        public uint cb;
        public uint PageFaultCount;
        public UIntPtr PeakWorkingSetSize;
        public UIntPtr WorkingSetSize;
        public UIntPtr QuotaPeakPagedPoolUsage;
        public UIntPtr QuotaPagedPoolUsage;
        public UIntPtr QuotaPeakNonPagedPoolUsage;
        public UIntPtr QuotaNonPagedPoolUsage;
        public UIntPtr PagefileUsage;
        public UIntPtr PeakPagefileUsage;
        public UIntPtr PrivateUsage;
        public UIntPtr PrivateWorkingSetSize;
        public ulong SharedCommitUsage;
    }

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool GetProcessMemoryInfo(IntPtr hProcess, out PROCESS_MEMORY_COUNTERS_EX2 ppsmemCounters, uint cb);

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_POWER_THROTTLING_STATE
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessInformation(IntPtr hProcess, int ProcessInformationClass, ref PROCESS_POWER_THROTTLING_STATE ProcessInformation, uint ProcessInformationSize);

    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 0x2;
    private const int WM_NCHITTEST = 0x84;
    private const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;

    private readonly Panel _tabStrip;
    private readonly Panel _winControlsPanel;
    private readonly RoundedButton _maxBtn;
    private readonly RoundedButton _addTabBtn;
    private readonly Panel _bookmarkBar;
    private readonly RoundedPanel _urlBorder;
    private readonly TextBox _urlBox;
    private readonly RoundedButton _updateBtn;
    private readonly RoundedButton _historyBtn;
    private readonly RoundedButton _settingsBtn;
    private readonly RoundedButton _downloadsBtn;
    private RoundedButton? _privateBtn; // NEW: Приватный режим
    private readonly Label _ramLabel;
    private readonly Panel _contentPanel;
    private readonly Panel _splitDivider;

    private readonly RoundedPanel _downloadsFlyout;
    private readonly FlowLayoutPanel _downloadsListPanel;
    private readonly List<DownloadEntry> _downloads = new();
    // FIX: Синхронизация доступа к списку загрузок из асинхронных событий WebView2
    private readonly object _downloadsLock = new();

    private readonly RoundedPanel _permissionFlyout;
    private readonly VectorIconBox _permIconBox;
    private readonly Label _permHostLabel;
    private readonly Label _permDescLabel;
    private readonly RoundedButton _permAllowBtn;
    private readonly RoundedButton _permDenyBtn;
    private Action<bool>? _pendingPermissionCallback;
    private readonly Dictionary<IntPtr, Size> _styledPopupSizes = new();
    private readonly HashSet<int> _ecoAppliedPids = new();

    // NEW: Поиск по вкладкам
    private readonly RoundedPanel _tabSearchFlyout;
    private readonly TextBox _tabSearchBox;
    private readonly FlowLayoutPanel _tabSearchResults;
    private bool _isPrivateMode;

    // NEW: Меню
    private readonly RoundedPanel _menuFlyout;

    // FIX: Синхронизация загрузки расширений, чтобы избежать гонок при инициализации нескольких вкладок
    private readonly SemaphoreSlim _extensionLoadLock = new(1, 1);
    private readonly HashSet<string> _loadedExtensionDirs = new(StringComparer.OrdinalIgnoreCase);

    private readonly List<TabItem> _tabs = new();
    private readonly Stack<string> _closedTabs = new();
    private readonly HashSet<string> _blockedHosts = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, bool> _savedPermissions = new(StringComparer.OrdinalIgnoreCase);
    private int _blockedRequestsCount;

    private BrowserLinksConfig _config = new();
    private BrowserSettings _settings = new();
    private readonly string _dataDir;
    private readonly string _configPath;
    private readonly string _settingsPath;
    private readonly string _historyPath;
    private readonly string _sessionPath;
    private readonly string _blocklistPath;
    private readonly string _permissionsPath;
    private readonly string _logPath;

    private string _lastHistoryUrl = "";
    private DateTime _lastHistoryTime = DateTime.MinValue;

    private TabItem? _activeTab;
    private TabItem? _splitTab;
    private CoreWebView2Environment? _sharedEnv;
    private readonly System.Windows.Forms.Timer _gcTimer;

    private string? _latestVersionTag;
    private string? _latestNotes;
    private string? _latestAssetUrl;
    private string? _latestAssetName;
    private string? _latestAssetSha256;
    private string? _latestReleasePageUrl;
    private bool _isUpdating;

    public static readonly Color BgWindow = Color.FromArgb(18, 19, 22);
    public static readonly Color BgToolbar = Color.FromArgb(27, 28, 32);
    public static readonly Color BgTabActive = Color.FromArgb(44, 46, 52);
    public static readonly Color BgTabHover = Color.FromArgb(34, 36, 41);
    public static readonly Color BgInput = Color.FromArgb(20, 21, 25);
    public static readonly Color BorderSubtle = Color.FromArgb(48, 50, 58);
    public static readonly Color TextPrimary = Color.FromArgb(236, 237, 240);
    public static readonly Color TextMuted = Color.FromArgb(158, 162, 174);
    public static Color AccentColor = Color.FromArgb(99, 112, 245); // Made mutable for customization

    private static string ResolveDataDirectory()
    {
        string exeDir = AppContext.BaseDirectory;
        if (Directory.Exists(Path.Combine(exeDir, "UserData")) || File.Exists(Path.Combine(exeDir, "portable.txt")))
            return exeDir;

        string localAppData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiteBrowser");
        Directory.CreateDirectory(localAppData);
        return localAppData;
    }

    private void ApplyAccentColor(string colorName)
    {
        Color accent = colorName.ToLowerInvariant() switch
        {
            "purple" => Color.FromArgb(138, 91, 236),
            "green" => Color.FromArgb(110, 215, 145),
            "orange" => Color.FromArgb(245, 158, 11),
            "red" => Color.FromArgb(239, 68, 68),
            _ => Color.FromArgb(99, 112, 245)
        };
        AccentColor = accent;
        // Применяем цвет ко всем элементам
        if (_updateBtn != null)
        {
            _updateBtn.NormalBackColor = accent;
            _updateBtn.BorderColor = accent;
        }
        if (_tabSearchBox != null)
        {
            _tabSearchBox.BackColor = accent;
        }
        // Обновляем кнопки в интерфейсе
        foreach (Control c in Controls)
        {
            if (c is RoundedButton btn)
            {
                btn.NormalBackColor = accent;
                btn.BorderColor = accent;
                btn.Invalidate();
            }
        }
        Invalidate();
    }

    private void ApplyFontSize(int size)
    {
        // Применяем размер шрифта к основным элементам
        Font uiFont = new Font("Segoe UI", size);
        _urlBox.Font = uiFont;
        foreach (Control c in Controls)
        {
            if (c is Label label)
                label.Font = uiFont;
        }
        Invalidate();
    }

    // FIX: Централизованное логирование ошибок с ограничением размера лог-файла вместо пустых catch-блоков
    private void LogError(string context, Exception ex)
    {
        try
        {
            if (string.IsNullOrEmpty(_logPath)) return;
            if (File.Exists(_logPath) && new FileInfo(_logPath).Length > 512 * 1024)
            {
                string rotated = _logPath + ".old";
                if (File.Exists(rotated)) File.Delete(rotated);
                File.Move(_logPath, rotated);
            }
            string entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{context}] {ex.GetType().Name}: {ex.Message}\r\n";
            File.AppendAllText(_logPath, entry, Encoding.UTF8);
        }
        catch
        {
            // Ошибки самого логгера подавляются, чтобы избежать бесконечной рекурсии
        }
    }

    // FIX: Валидация путей перед передачей в Process.Start
    private bool SafeStartProcess(string targetPath, string arguments = "", bool requireFile = false, bool requireDirectory = false)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(targetPath))
                return false;

            string fullPath = Path.GetFullPath(targetPath);
            if (requireFile && !File.Exists(fullPath))
                return false;
            if (requireDirectory && !Directory.Exists(fullPath))
                return false;

            var psi = new ProcessStartInfo(fullPath)
            {
                UseShellExecute = true,
                Arguments = arguments
            };
            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            LogError($"SafeStartProcess:{targetPath}", ex);
            return false;
        }
    }

    // FIX: Безопасное открытие папок и выделение файлов в Проводнике Windows
    private void OpenInExplorer(string path, bool selectFile = false)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string fullPath = Path.GetFullPath(path);
            if (selectFile)
            {
                if (!File.Exists(fullPath)) return;
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{fullPath}\"") { UseShellExecute = true });
            }
            else
            {
                if (!Directory.Exists(fullPath)) return;
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{fullPath}\"") { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            LogError($"OpenInExplorer:{path}", ex);
        }
    }

    public MainForm()
    {
        Text = "LiteBrowser";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch (Exception ex) { LogError("MainForm.LoadIcon", ex); }

        Width = 1360;
        Height = 840;
        MinimumSize = new Size(760, 480);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BgWindow;
        ForeColor = TextPrimary;
        Padding = new Padding(1);

        int cornerPref = 2;
        DwmSetWindowAttribute(Handle, 33, ref cornerPref, sizeof(int));

        _dataDir = ResolveDataDirectory();
        _configPath = Path.Combine(_dataDir, "links.json");
        _settingsPath = Path.Combine(_dataDir, "settings.json");
        _historyPath = Path.Combine(_dataDir, "history.jsonl");
        _sessionPath = Path.Combine(_dataDir, "session.json");
        _blocklistPath = Path.Combine(_dataDir, "blocklist.txt");
        _permissionsPath = Path.Combine(_dataDir, "permissions.json");
        _logPath = Path.Combine(_dataDir, "litebrowser.log");

        InitBlocklist();
        LoadSettings();
        LoadLinksConfig();
        LoadPermissions();

        _tabStrip = new Panel
        {
            Dock = DockStyle.Top,
            Height = 38,
            BackColor = BgWindow
        };
        _tabStrip.Resize += (_, _) => LayoutTabs();
        _tabStrip.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                if (e.Clicks == 2) ToggleMaximize();
                else
                {
                    ReleaseCapture();
                    SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
                }
            }
        };

        _winControlsPanel = new Panel
        {
            Dock = DockStyle.Right,
            Width = 136,
            BackColor = BgWindow,
            Padding = new Padding(0, 4, 6, 4)
        };

        var minBtn = CreateWindowControlButton("min", false, () => WindowState = FormWindowState.Minimized);
        _maxBtn = CreateWindowControlButton("max", false, ToggleMaximize);
        var closeBtn = CreateWindowControlButton("close", true, Close);

        closeBtn.Location = new Point(88, 5);
        _maxBtn.Location = new Point(45, 5);
        minBtn.Location = new Point(2, 5);

        _winControlsPanel.Controls.Add(minBtn);
        _winControlsPanel.Controls.Add(_maxBtn);
        _winControlsPanel.Controls.Add(closeBtn);
        _tabStrip.Controls.Add(_winControlsPanel);

        _addTabBtn = new RoundedButton
        {
            IconName = "plus",
            Width = 28,
            Height = 28,
            CornerRadius = 9,
            ParentBgColor = BgWindow,
            NormalBackColor = BgWindow,
            HoverBackColor = BgTabHover,
            PressedBackColor = BgTabActive,
            ForeColor = TextMuted
        };
        _addTabBtn.Click += async (_, _) => await AddTabAsync("about:newtab");
        _tabStrip.Controls.Add(_addTabBtn);

        var navBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 42,
            BackColor = BgToolbar,
            Padding = new Padding(8, 6, 10, 6)
        };

        var backBtn = CreateNavButton("back", () =>
        {
            if (_activeTab?.WebView.CoreWebView2 != null && _activeTab.WebView.CoreWebView2.CanGoBack)
                _activeTab.WebView.CoreWebView2.GoBack();
        });
        var fwdBtn = CreateNavButton("forward", () =>
        {
            if (_activeTab?.WebView.CoreWebView2 != null && _activeTab.WebView.CoreWebView2.CanGoForward)
                _activeTab.WebView.CoreWebView2.GoForward();
        });
        var reloadBtn = CreateNavButton("reload", () =>
        {
            if (_activeTab == null) return;
            if (_activeTab.Url.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
                NavigateTo(_activeTab, _activeTab.Url);
            else
                _activeTab.WebView.Reload();
        });
        var homeBtn = CreateNavButton("home", () =>
        {
            if (_activeTab != null) NavigateTo(_activeTab, "about:newtab");
        });

        _updateBtn = new RoundedButton
        {
            IconName = "downloads",
            Text = "Обновить Lite",
            Dock = DockStyle.Right,
            Width = 136,
            Visible = false,
            CornerRadius = 14,
            ParentBgColor = BgToolbar,
            NormalBackColor = Color.FromArgb(42, 128, 82),
            HoverBackColor = Color.FromArgb(52, 152, 98),
            PressedBackColor = Color.FromArgb(35, 108, 69),
            BorderColor = Color.FromArgb(72, 175, 118),
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 8.5f)
        };
        _updateBtn.Click += async (_, _) => await PromptAndInstallUpdateAsync();

        _settingsBtn = new RoundedButton
        {
            IconName = "settings",
            Dock = DockStyle.Right,
            Width = 32,
            CornerRadius = 9,
            ParentBgColor = BgToolbar,
            NormalBackColor = BgToolbar,
            HoverBackColor = BgTabHover,
            PressedBackColor = BgTabActive,
            ForeColor = TextMuted
        };
        _settingsBtn.MouseEnter += (_, _) => _settingsBtn.ForeColor = TextPrimary;
        _settingsBtn.MouseLeave += (_, _) => _settingsBtn.ForeColor = TextMuted;
        _settingsBtn.Click += async (_, _) => await OpenInternalPageAsync("about:settings");

        var privateBtn = new RoundedButton
        {
            IconName = "shield",
            Dock = DockStyle.Right,
            Width = 32,
            CornerRadius = 9,
            ParentBgColor = BgToolbar,
            NormalBackColor = BgToolbar,
            HoverBackColor = BgTabHover,
            PressedBackColor = BgTabActive,
            ForeColor = TextMuted
        };
        privateBtn.MouseEnter += (_, _) => privateBtn.ForeColor = TextPrimary;
        privateBtn.MouseLeave += (_, _) => privateBtn.ForeColor = TextMuted;
        privateBtn.Click += (_, _) => ShowPrivateModeWindow();
        _privateBtn = privateBtn;

        _historyBtn = new RoundedButton
        {
            IconName = "history",
            Dock = DockStyle.Right,
            Width = 32,
            CornerRadius = 9,
            ParentBgColor = BgToolbar,
            NormalBackColor = BgToolbar,
            HoverBackColor = BgTabHover,
            PressedBackColor = BgTabActive,
            ForeColor = TextMuted
        };
        _historyBtn.MouseEnter += (_, _) => _historyBtn.ForeColor = TextPrimary;
        _historyBtn.MouseLeave += (_, _) => _historyBtn.ForeColor = TextMuted;
        _historyBtn.Click += async (_, _) => await OpenInternalPageAsync("about:history");

        _downloadsBtn = new RoundedButton
        {
            IconName = "downloads",
            Dock = DockStyle.Right,
            Width = 32,
            CornerRadius = 9,
            ParentBgColor = BgToolbar,
            NormalBackColor = BgToolbar,
            HoverBackColor = BgTabHover,
            PressedBackColor = BgTabActive,
            ForeColor = TextMuted
        };
        _downloadsBtn.MouseEnter += (_, _) => _downloadsBtn.ForeColor = TextPrimary;
        _downloadsBtn.MouseLeave += (_, _) => UpdateDownloadsButtonIndicator();
        _downloadsBtn.Click += (_, _) => ToggleDownloadsFlyout();

        _ramLabel = new Label
        {
            Dock = DockStyle.Right,
            Width = 94,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Color.FromArgb(110, 215, 145),
            Font = new Font("Segoe UI Semibold", 8.5f),
            Text = "RAM: ..."
        };

        _urlBorder = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 14,
            FillColor = BgInput,
            BorderColor = BorderSubtle,
            OuterBgColor = BgToolbar,
            Padding = new Padding(13, 5, 13, 4)
        };

        _urlBox = new TextBox
        {
            Dock = DockStyle.Fill,
            BackColor = BgInput,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.None,
            Font = new Font("Segoe UI", 10f)
        };
        _urlBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && _activeTab != null)
            {
                e.SuppressKeyPress = true;
                NavigateTo(_activeTab, _urlBox.Text);
            }
        };
        _urlBox.GotFocus += (_, _) =>
        {
            _urlBox.SelectAll();
            _urlBorder.BorderColor = AccentColor;
            _urlBorder.Invalidate();
        };
        _urlBox.LostFocus += (_, _) =>
        {
            _urlBorder.BorderColor = BorderSubtle;
            _urlBorder.Invalidate();
        };
        _urlBorder.Controls.Add(_urlBox);

        navBar.Controls.Add(_urlBorder);
        navBar.Controls.Add(CreateSpacer(8));
        navBar.Controls.Add(homeBtn);
        navBar.Controls.Add(CreateSpacer(2));
        navBar.Controls.Add(reloadBtn);
        navBar.Controls.Add(CreateSpacer(2));
        navBar.Controls.Add(fwdBtn);
        navBar.Controls.Add(CreateSpacer(2));
        navBar.Controls.Add(backBtn);
        navBar.Controls.Add(CreateSpacerRight(8));
        navBar.Controls.Add(_updateBtn);
        navBar.Controls.Add(CreateSpacerRight(6));
        navBar.Controls.Add(_ramLabel);

        // NEW: Кнопка меню (стрелочка) вместо вертикальной панели
        var menuToggleBtn = new RoundedButton
        {
            IconName = "menu",
            Dock = DockStyle.Right,
            Width = 32,
            Height = 32,
            CornerRadius = 9,
            ParentBgColor = BgToolbar,
            NormalBackColor = BgToolbar,
            HoverBackColor = BgTabHover,
            PressedBackColor = BgTabActive,
            ForeColor = TextMuted
        };
        menuToggleBtn.Click += (_, _) => ToggleMenuFlyout();
        navBar.Controls.Add(menuToggleBtn);

        // NEW: Выпадающее меню
        _menuFlyout = new RoundedPanel
        {
            Width = 180,
            Height = 160,
            CornerRadius = 14,
            FillColor = Color.FromArgb(26, 27, 32),
            BorderColor = Color.FromArgb(62, 65, 76),
            OuterBgColor = BgWindow,
            Visible = false,
            Padding = new Padding(8)
        };
        var menuLayout = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.FromArgb(26, 27, 32),
            Padding = new Padding(4)
        };
        var menuSettingsBtn = new RoundedButton { IconName = "settings", Text = "Настройки", Width = 164, Height = 32, CornerRadius = 8, ParentBgColor = Color.FromArgb(26, 27, 32), NormalBackColor = Color.FromArgb(26, 27, 32), HoverBackColor = BgTabHover, ForeColor = TextPrimary, Font = new Font("Segoe UI", 9f) };
        menuSettingsBtn.Click += async (_, _) => { _menuFlyout.Visible = false; await OpenInternalPageAsync("about:settings"); };
        var menuHistoryBtn = new RoundedButton { IconName = "history", Text = "История", Width = 164, Height = 32, CornerRadius = 8, ParentBgColor = Color.FromArgb(26, 27, 32), NormalBackColor = Color.FromArgb(26, 27, 32), HoverBackColor = BgTabHover, ForeColor = TextPrimary, Font = new Font("Segoe UI", 9f) };
        menuHistoryBtn.Click += async (_, _) => { _menuFlyout.Visible = false; await OpenInternalPageAsync("about:history"); };
        var menuDownloadsBtn = new RoundedButton { IconName = "downloads", Text = "Загрузки", Width = 164, Height = 32, CornerRadius = 8, ParentBgColor = Color.FromArgb(26, 27, 32), NormalBackColor = Color.FromArgb(26, 27, 32), HoverBackColor = BgTabHover, ForeColor = TextPrimary, Font = new Font("Segoe UI", 9f) };
        menuDownloadsBtn.Click += (_, _) => { _menuFlyout.Visible = false; ToggleDownloadsFlyout(); };
        var menuPrivateBtn = new RoundedButton { IconName = "shield", Text = "Приватный режим", Width = 164, Height = 32, CornerRadius = 8, ParentBgColor = Color.FromArgb(26, 27, 32), NormalBackColor = Color.FromArgb(26, 27, 32), HoverBackColor = BgTabHover, ForeColor = TextPrimary, Font = new Font("Segoe UI", 9f) };
        menuPrivateBtn.Click += (_, _) => { _menuFlyout.Visible = false; ShowPrivateModeWindow(); };
        
        // NEW: Кнопки закрепления для каждого пункта меню
        var settingsPinBtn = new RoundedButton { IconName = "pin", Width = 24, Height = 24, CornerRadius = 6, ParentBgColor = Color.FromArgb(26, 27, 32), NormalBackColor = Color.FromArgb(26, 27, 32), HoverBackColor = BgTabHover, ForeColor = TextMuted };
        var historyPinBtn = new RoundedButton { IconName = "pin", Width = 24, Height = 24, CornerRadius = 6, ParentBgColor = Color.FromArgb(26, 27, 32), NormalBackColor = Color.FromArgb(26, 27, 32), HoverBackColor = BgTabHover, ForeColor = TextMuted };
        var downloadsPinBtn = new RoundedButton { IconName = "pin", Width = 24, Height = 24, CornerRadius = 6, ParentBgColor = Color.FromArgb(26, 27, 32), NormalBackColor = Color.FromArgb(26, 27, 32), HoverBackColor = BgTabHover, ForeColor = TextMuted };
        var privatePinBtn = new RoundedButton { IconName = "pin", Width = 24, Height = 24, CornerRadius = 6, ParentBgColor = Color.FromArgb(26, 27, 32), NormalBackColor = Color.FromArgb(26, 27, 32), HoverBackColor = BgTabHover, ForeColor = TextMuted };
        
        // По умолчанию закреплены Настройки и Загрузки
        settingsPinBtn.ForeColor = AccentColor;
        downloadsPinBtn.ForeColor = AccentColor;
        
        // Обработчики для кнопок закрепления
        settingsPinBtn.Click += (_, _) => TogglePin("settings");
        historyPinBtn.Click += (_, _) => TogglePin("history");
        downloadsPinBtn.Click += (_, _) => TogglePin("downloads");
        privatePinBtn.Click += (_, _) => TogglePin("private");
        
        // Создаём панели для каждой кнопки с пином
        var settingsPanel = new Panel { Width = 188, Height = 36, BackColor = Color.FromArgb(26, 27, 32) };
        settingsPanel.Controls.Add(menuSettingsBtn);
        settingsPanel.Controls.Add(settingsPinBtn);
        settingsPinBtn.Dock = DockStyle.Right;
        menuSettingsBtn.Dock = DockStyle.Fill;
        
        var historyPanel = new Panel { Width = 188, Height = 36, BackColor = Color.FromArgb(26, 27, 32) };
        historyPanel.Controls.Add(menuHistoryBtn);
        historyPanel.Controls.Add(historyPinBtn);
        historyPinBtn.Dock = DockStyle.Right;
        menuHistoryBtn.Dock = DockStyle.Fill;
        
        var downloadsPanel = new Panel { Width = 188, Height = 36, BackColor = Color.FromArgb(26, 27, 32) };
        downloadsPanel.Controls.Add(menuDownloadsBtn);
        downloadsPanel.Controls.Add(downloadsPinBtn);
        downloadsPinBtn.Dock = DockStyle.Right;
        menuDownloadsBtn.Dock = DockStyle.Fill;
        
        var privatePanel = new Panel { Width = 188, Height = 36, BackColor = Color.FromArgb(26, 27, 32) };
        privatePanel.Controls.Add(menuPrivateBtn);
        privatePanel.Controls.Add(privatePinBtn);
        privatePinBtn.Dock = DockStyle.Right;
        menuPrivateBtn.Dock = DockStyle.Fill;
        
        menuLayout.Controls.Add(settingsPanel);
        menuLayout.Controls.Add(historyPanel);
        menuLayout.Controls.Add(downloadsPanel);
        menuLayout.Controls.Add(privatePanel);
        _menuFlyout.Controls.Add(menuLayout);
        
        // Обновить цвета кнопок закрепления при инициализации
        UpdateMenuPinColors();

        _bookmarkBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 32,
            BackColor = BgToolbar,
            Padding = new Padding(8, 3, 8, 4),
            Visible = _settings.ShowBookmarksBar
        };
        _bookmarkBar.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderSubtle, 1);
            e.Graphics.DrawLine(pen, 0, _bookmarkBar.Height - 1, _bookmarkBar.Width, _bookmarkBar.Height - 1);
        };
        RebuildBookmarksBar();

        _contentPanel = new Panel { Dock = DockStyle.Fill, BackColor = BgWindow };
        _contentPanel.Controls.Add(_menuFlyout);
        _contentPanel.Click += (_, _) => { if (_menuFlyout.Visible) _menuFlyout.Visible = false; };
        _contentPanel.Resize += (_, _) =>
        {
            LayoutWebViews();
            PositionDownloadsFlyout();
            PositionMenuFlyout();
        };

        _splitDivider = new Panel
        {
            Width = 3,
            BackColor = AccentColor,
            Visible = false
        };
        _contentPanel.Controls.Add(_splitDivider);

        _permissionFlyout = new RoundedPanel
        {
            Width = 370,
            Height = 104,
            Location = new Point(14, 10),
            CornerRadius = 15,
            FillColor = Color.FromArgb(26, 27, 32),
            BorderColor = AccentColor,
            OuterBgColor = BgWindow,
            Visible = false
        };

        _permIconBox = new VectorIconBox
        {
            Location = new Point(14, 16),
            Width = 32,
            Height = 32,
            ForeColor = AccentColor
        };

        _permHostLabel = new Label
        {
            Location = new Point(56, 13),
            Width = 266,
            Height = 19,
            ForeColor = TextPrimary,
            BackColor = Color.FromArgb(26, 27, 32),
            Font = new Font("Segoe UI Semibold", 9.5f),
            AutoEllipsis = true
        };

        _permDescLabel = new Label
        {
            Location = new Point(56, 33),
            Width = 296,
            Height = 18,
            ForeColor = TextMuted,
            BackColor = Color.FromArgb(26, 27, 32),
            Font = new Font("Segoe UI", 8.5f),
            AutoEllipsis = true
        };

        var permCloseBtn = new RoundedButton
        {
            IconName = "close",
            Location = new Point(332, 10),
            Width = 26,
            Height = 26,
            CornerRadius = 8,
            ParentBgColor = Color.FromArgb(26, 27, 32),
            NormalBackColor = Color.FromArgb(26, 27, 32),
            HoverBackColor = BgTabActive,
            ForeColor = TextMuted
        };
        permCloseBtn.Click += (_, _) => ResolvePermissionPrompt(false, saveChoice: false);

        _permAllowBtn = new RoundedButton
        {
            Text = "Разрешить",
            Location = new Point(156, 62),
            Width = 98,
            Height = 28,
            CornerRadius = 14,
            ParentBgColor = Color.FromArgb(26, 27, 32),
            NormalBackColor = AccentColor,
            HoverBackColor = Color.FromArgb(114, 126, 252),
            PressedBackColor = Color.FromArgb(80, 92, 225),
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 8.5f)
        };
        _permAllowBtn.Click += (_, _) => ResolvePermissionPrompt(true, saveChoice: true);

        _permDenyBtn = new RoundedButton
        {
            Text = "Блокировать",
            Location = new Point(260, 62),
            Width = 96,
            Height = 28,
            CornerRadius = 14,
            ParentBgColor = Color.FromArgb(26, 27, 32),
            NormalBackColor = BgTabActive,
            HoverBackColor = Color.FromArgb(58, 61, 72),
            PressedBackColor = Color.FromArgb(40, 42, 50),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 8.5f)
        };
        _permDenyBtn.Click += (_, _) => ResolvePermissionPrompt(false, saveChoice: true);

        _permissionFlyout.Controls.Add(_permIconBox);
        _permissionFlyout.Controls.Add(_permHostLabel);
        _permissionFlyout.Controls.Add(_permDescLabel);
        _permissionFlyout.Controls.Add(permCloseBtn);
        _permissionFlyout.Controls.Add(_permAllowBtn);
        _permissionFlyout.Controls.Add(_permDenyBtn);
        _contentPanel.Controls.Add(_permissionFlyout);

        _downloadsFlyout = new RoundedPanel
        {
            Width = 368,
            Height = 352,
            CornerRadius = 14,
            FillColor = Color.FromArgb(26, 27, 32),
            BorderColor = Color.FromArgb(62, 65, 76),
            OuterBgColor = BgWindow,
            Visible = false,
            Padding = new Padding(8)
        };

        var dlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = Color.FromArgb(26, 27, 32),
            Padding = new Padding(6, 2, 2, 4)
        };
        var dlTitle = new Label
        {
            Text = "Загрузки",
            Dock = DockStyle.Left,
            Width = 110,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI Semibold", 9.5f),
            ForeColor = TextPrimary,
            BackColor = Color.FromArgb(26, 27, 32)
        };
        var dlCloseBtn = new RoundedButton
        {
            IconName = "close",
            Dock = DockStyle.Right,
            Width = 28,
            CornerRadius = 8,
            ParentBgColor = Color.FromArgb(26, 27, 32),
            NormalBackColor = Color.FromArgb(26, 27, 32),
            HoverBackColor = BgTabActive,
            ForeColor = TextMuted
        };
        dlCloseBtn.Click += (_, _) => _downloadsFlyout.Visible = false;

        var dlClearBtn = new RoundedButton
        {
            Text = "Очистить",
            Dock = DockStyle.Right,
            Width = 74,
            CornerRadius = 8,
            ParentBgColor = Color.FromArgb(26, 27, 32),
            NormalBackColor = Color.FromArgb(26, 27, 32),
            HoverBackColor = BgTabActive,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.5f)
        };
        dlClearBtn.Click += (_, _) =>
        {
            lock (_downloadsLock)
            {
                _downloads.RemoveAll(d => d.State != CoreWebView2DownloadState.InProgress);
            }
            RebuildDownloadsList();
        };

        var dlFolderBtn = new RoundedButton
        {
            Text = "Папка",
            Dock = DockStyle.Right,
            Width = 58,
            CornerRadius = 8,
            ParentBgColor = Color.FromArgb(26, 27, 32),
            NormalBackColor = Color.FromArgb(26, 27, 32),
            HoverBackColor = BgTabActive,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.5f)
        };
        // FIX: Валидация пути папки загрузок перед запуском Проводника (строка 1092)
        dlFolderBtn.Click += (_, _) =>
        {
            string dlDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            OpenInExplorer(dlDir, selectFile: false);
        };

        dlHeader.Controls.Add(dlTitle);
        dlHeader.Controls.Add(dlFolderBtn);
        dlHeader.Controls.Add(CreateSpacerRight(2));
        dlHeader.Controls.Add(dlClearBtn);
        dlHeader.Controls.Add(CreateSpacerRight(2));
        dlHeader.Controls.Add(dlCloseBtn);

        _downloadsListPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.FromArgb(26, 27, 32),
            Padding = new Padding(4, 4, 4, 4)
        };

        _downloadsFlyout.Controls.Add(_downloadsListPanel);
        _downloadsFlyout.Controls.Add(dlHeader);
        _contentPanel.Controls.Add(_downloadsFlyout);
        RebuildDownloadsList();

        // NEW: Поиск по вкладкам
        _tabSearchFlyout = new RoundedPanel
        {
            Width = 380,
            Height = 420,
            CornerRadius = 14,
            FillColor = Color.FromArgb(26, 27, 32),
            BorderColor = Color.FromArgb(62, 65, 76),
            OuterBgColor = BgWindow,
            Visible = false,
            Padding = new Padding(8)
        };
        var searchHeader = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.FromArgb(26, 27, 32), Padding = new Padding(8, 8, 8, 4) };
        var searchTitle = new Label { Text = "Поиск по вкладкам", Dock = DockStyle.Left, Width = 150, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI Semibold", 9.5f), ForeColor = TextPrimary, BackColor = Color.FromArgb(26, 27, 32) };
        var searchCloseBtn = new RoundedButton { IconName = "close", Dock = DockStyle.Right, Width = 28, CornerRadius = 8, ParentBgColor = Color.FromArgb(26, 27, 32), NormalBackColor = Color.FromArgb(26, 27, 32), HoverBackColor = BgTabActive, ForeColor = TextMuted };
        searchCloseBtn.Click += (_, _) => _tabSearchFlyout.Visible = false;
        _tabSearchBox = new TextBox { Dock = DockStyle.Fill, BackColor = BgInput, ForeColor = TextPrimary, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 10f), PlaceholderText = "Введите название или URL..." };
        _tabSearchBox.TextChanged += (_, _) => FilterTabSearch();
        searchHeader.Controls.Add(searchTitle);
        searchHeader.Controls.Add(_tabSearchBox);
        searchHeader.Controls.Add(searchCloseBtn);
        _tabSearchResults = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Color.FromArgb(26, 27, 32), Padding = new Padding(4) };
        _tabSearchFlyout.Controls.Add(_tabSearchResults);
        _tabSearchFlyout.Controls.Add(searchHeader);
        _contentPanel.Controls.Add(_tabSearchFlyout);

        Controls.Add(_contentPanel);
        Controls.Add(_bookmarkBar);
        Controls.Add(navBar);
        Controls.Add(_tabStrip);

        _gcTimer = new System.Windows.Forms.Timer { Interval = 2000 };
        _gcTimer.Tick += async (_, _) => await OnMaintenanceTickAsync();
        _gcTimer.Start();

        Load += async (_, _) => await InitEngineAsync();
        FormClosing += (_, _) => SaveSession();
    }

    private string _currentPermKey = "";

    private void ShowPermissionPrompt(string host, CoreWebView2PermissionKind kind, Action<bool> onDecision)
    {
        _pendingPermissionCallback?.Invoke(false);
        _pendingPermissionCallback = onDecision;
        _currentPermKey = $"{host}|{kind}";

        var (icon, text) = kind switch
        {
            CoreWebView2PermissionKind.Microphone => ("mic", "Запрашивает доступ к микрофону"),
            CoreWebView2PermissionKind.Camera => ("cam", "Запрашивает доступ к камере"),
            CoreWebView2PermissionKind.Geolocation => ("geo", "Запрашивает ваше местоположение"),
            CoreWebView2PermissionKind.Notifications => ("shield", "Хочет отправлять уведомления"),
            CoreWebView2PermissionKind.ClipboardRead => ("shield", "Запрашивает чтение буфера обмена"),
            _ => ("shield", "Запрашивает разрешение в браузере")
        };

        _permIconBox.IconName = icon;
        _permIconBox.Invalidate();
        _permHostLabel.Text = host;
        _permDescLabel.Text = text;
        _permissionFlyout.Visible = true;
        _permissionFlyout.BringToFront();
    }

    // NEW: Показать поиск по вкладкам
    private void ShowTabSearch()
    {
        _tabSearchBox.Text = "";
        FilterTabSearch();
        _tabSearchFlyout.Location = new Point((Width - _tabSearchFlyout.Width) / 2, 100);
        _tabSearchFlyout.Visible = true;
        _tabSearchFlyout.BringToFront();
        _tabSearchBox.Focus();
    }

    // NEW: Фильтрация вкладок по поиску
    private void FilterTabSearch()
    {
        string query = _tabSearchBox.Text.ToLowerInvariant();
        _tabSearchResults.SuspendLayout();
        _tabSearchResults.Controls.Clear();

        if (string.IsNullOrWhiteSpace(query))
        {
            _tabSearchResults.Controls.Add(new Label { Text = "Введите для поиска...", ForeColor = TextMuted, Padding = new Padding(8), Font = new Font("Segoe UI", 9f) });
        }
        else
        {
            foreach (var tab in _tabs)
            {
                if (tab.Title.ToLowerInvariant().Contains(query) || tab.Url.ToLowerInvariant().Contains(query))
                {
                    var item = new RoundedPanel
                    {
                        Width = 352,
                        Height = 48,
                        CornerRadius = 10,
                        FillColor = BgToolbar,
                        BorderColor = Color.FromArgb(46, 48, 56),
                        OuterBgColor = Color.FromArgb(26, 27, 32),
                        Margin = new Padding(0, 0, 0, 6),
                        Padding = new Padding(12, 8, 12, 8)
                    };
                    var title = new Label { Text = tab.Title, Dock = DockStyle.Fill, ForeColor = TextPrimary, Font = new Font("Segoe UI", 9f), BackColor = BgToolbar };
                    var goBtn = new RoundedButton { Text = "Перейти", Width = 70, Height = 26, CornerRadius = 8, ParentBgColor = BgToolbar, NormalBackColor = AccentColor, ForeColor = Color.White, Font = new Font("Segoe UI", 8f) };
                    goBtn.Click += (_, _) => { SwitchTab(tab); _tabSearchFlyout.Visible = false; };
                    item.Controls.Add(title);
                    item.Controls.Add(goBtn);
                    _tabSearchResults.Controls.Add(item);
                }
            }
        }
        _tabSearchResults.ResumeLayout();
    }

    // NEW: Удалена функция расшифровки видео (отключена по запросу)

    // NEW: Приватный режим как отдельное окно
    private void ShowPrivateModeWindow()
    {
        var form = new Form
        {
            Text = "Приватный режим — LiteBrowser",
            Width = 450,
            Height = 300,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = BgWindow,
            ForeColor = TextPrimary,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20) };
        var title = new Label { Text = "🔒 Приватный режим", Font = new Font("Segoe UI Semibold", 14), Dock = DockStyle.Top, Height = 40 };
        var desc = new Label { Text = "При включённом приватном режиме:\n• История посещений не сохраняется\n• Кэш не сохраняется\n• Куки не сохраняются после закрытия\n• Вкладки не восстанавливаются после перезапуска", Dock = DockStyle.Top, Height = 100, ForeColor = TextMuted };
        var toggle = new CheckBox { Text = "Включить приватный режим", Dock = DockStyle.Top, Height = 30, Checked = _isPrivateMode };
        toggle.CheckedChanged += (_, _) =>
        {
            _isPrivateMode = toggle.Checked;
            _settings.PrivateMode = _isPrivateMode;
            SaveSettings();
            if (_isPrivateMode)
            {
                Text = "LiteBrowser 🔒";
                if (_privateBtn != null) _privateBtn.ForeColor = AccentColor;
            }
            else
            {
                Text = "LiteBrowser";
                if (_privateBtn != null) _privateBtn.ForeColor = TextMuted;
            }
        };
        var okBtn = new Button { Text = "Закрыть", Dock = DockStyle.Bottom, Height = 35, DialogResult = DialogResult.OK };
        okBtn.Click += (_, _) => form.Close();

        panel.Controls.Add(title);
        panel.Controls.Add(desc);
        panel.Controls.Add(toggle);
        panel.Controls.Add(okBtn);
        form.Controls.Add(panel);
        form.ShowDialog(this);
    }

    private void ResolvePermissionPrompt(bool allow, bool saveChoice)
    {
        _permissionFlyout.Visible = false;
        if (saveChoice && !string.IsNullOrEmpty(_currentPermKey))
        {
            _savedPermissions[_currentPermKey] = allow;
            SavePermissions();
        }
        var cb = _pendingPermissionCallback;
        _pendingPermissionCallback = null;
        _currentPermKey = "";
        cb?.Invoke(allow);
    }

    private void StyleWebViewPopupWindows()
    {
        if (_sharedEnv == null) return;
        try
        {
            var pids = new HashSet<uint>();
            foreach (var p in _sharedEnv.GetProcessInfos())
                pids.Add((uint)p.ProcessId);

            if (pids.Count == 0) return;

            EnumWindows((hwnd, _) =>
            {
                if (!IsWindowVisible(hwnd))
                    return true;

                GetWindowThreadProcessId(hwnd, out uint pid);
                if (!pids.Contains(pid))
                    return true;

                var cls = new StringBuilder(64);
                GetClassName(hwnd, cls, cls.Capacity);
                if (cls.ToString() == "Chrome_WidgetWin_1")
                {
                    const int GWL_EXSTYLE = -20;
                    const int WS_EX_LAYERED = 0x00080000;
                    int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);

                    if ((exStyle & WS_EX_LAYERED) != 0)
                        return true;

                    if (GetWindowRect(hwnd, out RECT rc))
                    {
                        int w = rc.Right - rc.Left;
                        int h = rc.Bottom - rc.Top;
                        var sz = new Size(w, h);
                        if (w > 120 && h > 80 && (!_styledPopupSizes.TryGetValue(hwnd, out var prev) || prev != sz))
                        {
                            IntPtr rgn = CreateRoundRectRgn(0, 0, w + 1, h + 1, 24, 24);
                            if (rgn != IntPtr.Zero)
                            {
                                SetWindowRgn(hwnd, rgn, true);
                                _styledPopupSizes[hwnd] = sz;
                            }
                        }
                    }
                }
                return true;
            }, IntPtr.Zero);
        }
        catch (Exception ex)
        {
            LogError("StyleWebViewPopupWindows", ex);
        }
    }

    // FIX: Валидация JSON при загрузке разрешений с fallback на пустой словарь
    private void LoadPermissions()
    {
        try
        {
            if (File.Exists(_permissionsPath))
            {
                string json = File.ReadAllText(_permissionsPath);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    var loaded = JsonSerializer.Deserialize<Dictionary<string, bool>>(json);
                    if (loaded != null)
                    {
                        _savedPermissions = new Dictionary<string, bool>(loaded, StringComparer.OrdinalIgnoreCase);
                        return;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            LogError("LoadPermissions", ex);
        }
        _savedPermissions = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
    }

    private void SavePermissions()
    {
        try
        {
            File.WriteAllText(_permissionsPath, JsonSerializer.Serialize(_savedPermissions, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            LogError("SavePermissions", ex);
        }
    }

    // FIX: Валидация и нормализация адреса прокси (защита от инъекции флагов командной строки и некорректных форматов)
    private static string? ValidateAndNormalizeProxyAddress(string? rawAddr)
    {
        if (string.IsNullOrWhiteSpace(rawAddr))
            return null;

        string cleaned = rawAddr.Trim();
        if (cleaned.IndexOfAny(new[] { '"', '\'', '\r', '\n', '\0', ' ', ';', '\\' }) >= 0)
            return null;

        if (!cleaned.Contains("://", StringComparison.Ordinal))
            cleaned = "http://" + cleaned;

        if (!Uri.TryCreate(cleaned, UriKind.Absolute, out var uri))
            return null;

        string scheme = uri.Scheme.ToLowerInvariant();
        if (scheme is not ("http" or "https" or "socks" or "socks5"))
            return null;

        if (string.IsNullOrWhiteSpace(uri.Host) || uri.Port <= 0 || uri.Port > 65535)
            return null;

        return $"{scheme}://{uri.Host}:{uri.Port}";
    }

    private static string FormatPacDirectiveFromNormalizedUri(string normalizedUri)
    {
        if (normalizedUri.StartsWith("socks5://", StringComparison.OrdinalIgnoreCase))
            return "SOCKS5 " + normalizedUri["socks5://".Length..];
        if (normalizedUri.StartsWith("socks://", StringComparison.OrdinalIgnoreCase))
            return "SOCKS " + normalizedUri["socks://".Length..];
        if (normalizedUri.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return "HTTPS " + normalizedUri["https://".Length..];
        if (normalizedUri.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            return "PROXY " + normalizedUri["http://".Length..];
        return "PROXY " + normalizedUri;
    }

    // FIX: Использование настраиваемого FallbackProxyAddress вместо жёстко зашитого адреса (строка 1283)
    private string DetectClientProxyDirective()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
            object? proxyEnableObj = key?.GetValue("ProxyEnable");
            bool proxyEnabled = proxyEnableObj is int en && en == 1;
            string? server = key?.GetValue("ProxyServer")?.ToString();

            if (proxyEnabled && !string.IsNullOrWhiteSpace(server))
            {
                string? httpPart = null;
                string? socksPart = null;

                if (server.Contains('='))
                {
                    foreach (var part in server.Split(';', StringSplitOptions.RemoveEmptyEntries))
                    {
                        var kv = part.Split('=', 2);
                        if (kv.Length != 2) continue;
                        string? validHostPort = ValidateAndNormalizeProxyAddress(kv[1].Trim());
                        if (validHostPort == null) continue;

                        if (kv[0].Equals("http", StringComparison.OrdinalIgnoreCase))
                            httpPart = FormatPacDirectiveFromNormalizedUri(validHostPort);
                        else if (kv[0].Equals("socks", StringComparison.OrdinalIgnoreCase))
                            socksPart = "SOCKS5 " + validHostPort.Split("://", 2)[1];
                    }
                }
                else
                {
                    string? validSingle = ValidateAndNormalizeProxyAddress(server.Trim());
                    if (validSingle != null)
                        httpPart = FormatPacDirectiveFromNormalizedUri(validSingle);
                }

                if (!string.IsNullOrEmpty(httpPart) && !string.IsNullOrEmpty(socksPart))
                    return $"{httpPart}; {socksPart}";
                if (!string.IsNullOrEmpty(httpPart))
                    return httpPart;
                if (!string.IsNullOrEmpty(socksPart))
                    return socksPart;
            }
        }
        catch (Exception ex)
        {
            LogError("DetectClientProxyDirective", ex);
        }

        string? fallbackNormalized = ValidateAndNormalizeProxyAddress(_settings.FallbackProxyAddress);
        return fallbackNormalized != null ? FormatPacDirectiveFromNormalizedUri(fallbackNormalized) : "";
    }

    private string BuildProxyArgument()
    {
        if (!_settings.ProxyMode.Equals("proxy", StringComparison.OrdinalIgnoreCase))
            return "--no-proxy-server ";

        string pacProxyDirective;
        string preset = (_settings.ProxyPreset ?? "happ").ToLowerInvariant();

        if (preset == "happ" || preset == "incy")
        {
            pacProxyDirective = DetectClientProxyDirective();
            if (string.IsNullOrEmpty(pacProxyDirective))
                return "--no-proxy-server ";
        }
        else
        {
            // FIX: Строгая валидация пользовательского адреса прокси перед формированием PAC-скрипта
            string? normalizedCustom = ValidateAndNormalizeProxyAddress(_settings.ProxyAddress);
            if (normalizedCustom == null)
            {
                LogError("BuildProxyArgument", new FormatException($"Некорректный адрес прокси: {_settings.ProxyAddress}"));
                return "--no-proxy-server ";
            }
            pacProxyDirective = FormatPacDirectiveFromNormalizedUri(normalizedCustom);
        }

        var domains = (_settings.ProxyDomains ?? "")
            .Split(new[] { '\r', '\n', ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(d => d.Trim().ToLowerInvariant())
            .Select(d =>
            {
                if (d.StartsWith("http://")) d = d[7..];
                if (d.StartsWith("https://")) d = d[8..];
                int slash = d.IndexOf('/');
                if (slash > 0) d = d[..slash];
                return d.TrimStart('.');
            })
            .Where(d => !string.IsNullOrEmpty(d) && Regex.IsMatch(d, @"^[a-z0-9.-]+$"))
            .Distinct()
            .ToArray();

        string domainsJson = JsonSerializer.Serialize(domains);
        string routeMode = _settings.ProxyRoutingMode ?? "all";

        string pacBody = routeMode switch
        {
            "exclude" => $$"""
                function FindProxyForURL(url, host) {
                    host = host.toLowerCase();
                    if (host === "localhost" || host === "127.0.0.1") return "DIRECT";
                    var list = {{domainsJson}};
                    for (var i = 0; i < list.length; i++) {
                        if (host === list[i] || shExpMatch(host, "*." + list[i])) return "DIRECT";
                    }
                    return "{{pacProxyDirective}}";
                }
                """,
            "include" => $$"""
                function FindProxyForURL(url, host) {
                    host = host.toLowerCase();
                    if (host === "localhost" || host === "127.0.0.1") return "DIRECT";
                    var list = {{domainsJson}};
                    for (var i = 0; i < list.length; i++) {
                        if (host === list[i] || shExpMatch(host, "*." + list[i])) return "{{pacProxyDirective}}";
                    }
                    return "DIRECT";
                }
                """,
            _ => $$"""
                function FindProxyForURL(url, host) {
                    host = host.toLowerCase();
                    if (host === "localhost" || host === "127.0.0.1") return "DIRECT";
                    return "{{pacProxyDirective}}";
                }
                """
        };

        string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(pacBody));
        return $"--proxy-pac-url=\"data:application/x-ns-proxy-autoconfig;base64,{b64}\" ";
    }

    private void InitBlocklist()
    {
        string[] defaultAds =
        {
            "doubleclick.net", "googlesyndication.com", "googleadservices.com", "google-analytics.com",
            "googletagmanager.com", "adservice.google.com", "pagead2.googlesyndication.com",
            "mc.yandex.ru", "an.yandex.ru", "ads.adfox.ru", "adfox.ru", "yandexadexchange.net",
            "criteo.com", "criteo.net", "taboola.com", "outbrain.com", "hotjar.com", "mixpanel.com",
            "scorecardresearch.com", "pubmatic.com", "rubiconproject.com", "openx.net", "adnxs.com",
            "amazon-adsystem.com", "zedo.com", "serving-sys.com", "adsafeprotected.com", "moatads.com",
            "adroll.com", "quantserve.com", "mgid.com", "marketgid.com", "lentainform.com", "smi2.ru"
        };

        foreach (var d in defaultAds)
            _blockedHosts.Add(d);

        try
        {
            if (File.Exists(_blocklistPath))
            {
                foreach (var raw in File.ReadAllLines(_blocklistPath))
                {
                    var line = raw.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith('#')) continue;
                    if (line.StartsWith("||")) line = line[2..].TrimEnd('^');
                    _blockedHosts.Add(line);
                }
            }
            else
            {
                File.WriteAllText(_blocklistPath, "# Добавьте сюда свои домены для блокировки (по одному на строку)\r\n");
            }
        }
        catch (Exception ex)
        {
            LogError("InitBlocklist", ex);
        }
    }

    private bool IsHostBlocked(string host)
    {
        if (string.IsNullOrEmpty(host)) return false;
        if (_blockedHosts.Contains(host)) return true;

        int dot = host.IndexOf('.');
        while (dot > 0)
        {
            string parent = host[(dot + 1)..];
            if (_blockedHosts.Contains(parent)) return true;
            dot = host.IndexOf('.', dot + 1);
        }
        return false;
    }

    private async Task OpenInternalPageAsync(string url)
    {
        var existing = _tabs.FirstOrDefault(t => t.Url.Equals(url, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            SwitchTab(existing);
            await RenderInternalPageAsync(existing, url);
            return;
        }
        await AddTabAsync(url);
    }

    private async Task RenderInternalPageAsync(TabItem tab, string url)
    {
        if (tab.WebView.CoreWebView2 == null) return;
        if (url.Equals("about:settings", StringComparison.OrdinalIgnoreCase))
            tab.WebView.NavigateToString(await GetSettingsHtmlAsync(tab.WebView.CoreWebView2));
        else if (url.Equals("about:history", StringComparison.OrdinalIgnoreCase))
            tab.WebView.NavigateToString(GetHistoryHtml());
        else
            tab.WebView.NavigateToString(GetNewTabHtml());
    }

    private async Task CheckForUpdatesAsync(bool manual = false)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("LiteBrowser-Updater/1.0");

            string json = await http.GetStringAsync(GitHubLatestReleaseApi);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            string tag = root.GetProperty("tag_name").GetString() ?? "";
            string cleanRemote = tag.TrimStart('v', 'V');
            string cleanLocal = CurrentVersion.TrimStart('v', 'V');

            if (Version.TryParse(cleanRemote, out var remoteVer) &&
                Version.TryParse(cleanLocal, out var localVer) &&
                remoteVer > localVer)
            {
                _latestVersionTag = tag;
                _latestNotes = root.TryGetProperty("body", out var bodyProp) ? bodyProp.GetString() : "";
                _latestReleasePageUrl = root.TryGetProperty("html_url", out var htmlProp) ? htmlProp.GetString() : "https://github.com/pupsikozz03-dot/LiteBrowser/releases";
                _latestAssetSha256 = null;

                if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var asset in assetsProp.EnumerateArray())
                    {
                        string name = asset.GetProperty("name").GetString() ?? "";
                        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            _latestAssetName = name;
                            _latestAssetUrl = asset.GetProperty("browser_download_url").GetString();

                            // FIX: Извлекаем SHA-256 дайджест ассета из GitHub API для верификации целостности
                            if (asset.TryGetProperty("digest", out var digestProp))
                            {
                                string? digest = digestProp.GetString();
                                if (!string.IsNullOrEmpty(digest) && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                                    _latestAssetSha256 = digest["sha256:".Length..].Trim();
                            }

                            if (name.Contains("Setup", StringComparison.OrdinalIgnoreCase))
                                break;
                        }
                    }
                }

                _updateBtn.Text = $"Обновить Lite ({tag})";
                _updateBtn.Width = 172;
                _updateBtn.Visible = true;

                if (manual)
                    await PromptAndInstallUpdateAsync();
            }
            else if (manual)
            {
                MessageBox.Show(this, $"У вас установлена актуальная версия LiteBrowser v{CurrentVersion}.", "Обновления", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            LogError("CheckForUpdatesAsync", ex);
            if (manual)
                MessageBox.Show(this, $"Не удалось проверить обновления:\n{ex.Message}", "Ошибка сети", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // FIX: Проверка SHA-256 хеша и PE-заголовка установщика + очистка временного файла при сбое
    private async Task PromptAndInstallUpdateAsync()
    {
        if (_isUpdating) return;

        if (string.IsNullOrEmpty(_latestAssetUrl))
        {
            if (!string.IsNullOrEmpty(_latestReleasePageUrl))
                await AddTabAsync(_latestReleasePageUrl);
            return;
        }

        string notesPreview = "Доступна новая версия браузера.";
        if (!string.IsNullOrWhiteSpace(_latestNotes))
        {
            string raw = _latestNotes.Replace("\r\n", "\n");
            int sepIdx = raw.IndexOf("\n---", StringComparison.Ordinal);
            if (sepIdx >= 0) raw = raw[..sepIdx];

            var cleanLines = raw.Split('\n')
                .Select(l => l.Trim())
                .Where(l => !l.StartsWith("## "))
                .Select(l =>
                {
                    if (l.StartsWith("### ")) l = l[4..];
                    else if (l.StartsWith("- ")) l = "• " + l[2..];
                    else if (l.StartsWith("* ")) l = "• " + l[2..];
                    return l.Replace("**", "").Replace("`", "");
                });

            string cleaned = string.Join("\n", cleanLines).Trim();
            if (!string.IsNullOrWhiteSpace(cleaned))
                notesPreview = cleaned;
        }

        var res = MessageBox.Show(
            this,
            $"Доступна новая версия LiteBrowser {_latestVersionTag} (установлена v{CurrentVersion}).\n\n{notesPreview}\n\nСкачать и установить автоматически?",
            "Обновление LiteBrowser",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Information
        );

        if (res != DialogResult.Yes) return;

        _isUpdating = true;
        _updateBtn.Enabled = false;
        _updateBtn.Text = "Загрузка...";

        string safeFileName = Path.GetFileName(string.IsNullOrEmpty(_latestAssetName) ? $"LiteBrowser-Setup-{_latestVersionTag}.exe" : _latestAssetName);
        string tempFile = Path.Combine(Path.GetTempPath(), safeFileName);

        try
        {
            if (File.Exists(tempFile))
                File.Delete(tempFile);

            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("LiteBrowser-Updater/1.0");

            using var response = await http.GetAsync(_latestAssetUrl, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            long total = response.Content.Headers.ContentLength ?? -1;
            await using var contentStream = await response.Content.ReadAsStreamAsync();
            await using (var fileStream = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
            {
                var buffer = new byte[8192];
                long readTotal = 0;
                int read;
                while ((read = await contentStream.ReadAsync(buffer)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, read));
                    readTotal += read;
                    if (total > 0)
                    {
                        int pct = (int)(readTotal * 100 / total);
                        _updateBtn.Text = $"Скачивание {pct}%";
                    }
                }
                await fileStream.FlushAsync();
            }

            // Проверка целостности скачанного исполняемого файла (размер + заголовок MZ)
            var fi = new FileInfo(tempFile);
            if (!fi.Exists || fi.Length < 65536)
                throw new InvalidDataException("Скачанный файл обновления повреждён или имеет недопустимый размер.");

            using (var checkFs = new FileStream(tempFile, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                int b0 = checkFs.ReadByte();
                int b1 = checkFs.ReadByte();
                if (b0 != 0x4D || b1 != 0x5A) // 'M', 'Z'
                    throw new InvalidDataException("Скачанный файл не является корректным исполняемым файлом Windows.");

                if (!string.IsNullOrEmpty(_latestAssetSha256))
                {
                    checkFs.Position = 0;
                    byte[] hashBytes = await SHA256.HashDataAsync(checkFs);
                    string actualSha256 = Convert.ToHexString(hashBytes);
                    if (!actualSha256.Equals(_latestAssetSha256, StringComparison.OrdinalIgnoreCase))
                        throw new CryptographicException($"Контрольная сумма SHA-256 не совпадает (ожидалось {_latestAssetSha256}, получено {actualSha256}).");
                }
            }

            string installArgs = safeFileName.Contains("Setup", StringComparison.OrdinalIgnoreCase) ? "/SILENT" : "";
            if (!SafeStartProcess(tempFile, installArgs, requireFile: true))
                throw new InvalidOperationException("Не удалось запустить установщик обновления.");

            Application.Exit();
        }
        catch (Exception ex)
        {
            LogError("PromptAndInstallUpdateAsync", ex);
            // FIX: Удаление временного файла при любой ошибке загрузки, проверки хеша или запуска
            try
            {
                if (File.Exists(tempFile))
                    File.Delete(tempFile);
            }
            catch (Exception delEx)
            {
                LogError("PromptAndInstallUpdateAsync.CleanupTemp", delEx);
            }

            MessageBox.Show(this, $"Не удалось установить обновление:\n{ex.Message}", "Ошибка обновления", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _updateBtn.Text = $"Обновить Lite ({_latestVersionTag})";
            _updateBtn.Enabled = true;
            _isUpdating = false;
        }
    }

    private void ToggleDownloadsFlyout()
    {
        if (!_downloadsFlyout.Visible)
        {
            RebuildDownloadsList();
            PositionDownloadsFlyout();
            _downloadsFlyout.Visible = true;
            _downloadsFlyout.BringToFront();
        }
        else
        {
            _downloadsFlyout.Visible = false;
        }
    }

    private void PositionDownloadsFlyout()
    {
        _downloadsFlyout.Location = new Point(Math.Max(8, _contentPanel.ClientSize.Width - _downloadsFlyout.Width - 10), 6);
        _downloadsFlyout.BringToFront();
        if (_permissionFlyout.Visible) _permissionFlyout.BringToFront();
    }

    // NEW: Позиционирование меню
    private void PositionMenuFlyout()
    {
        // Позиционируем меню под кнопкой меню (справа сверху)
        _menuFlyout.Location = new Point(Math.Max(8, _contentPanel.ClientSize.Width - _menuFlyout.Width - 10), 10);
        _menuFlyout.BringToFront();
    }

    // NEW: Переключение меню
    private void ToggleMenuFlyout()
    {
        _menuFlyout.Visible = !_menuFlyout.Visible;
        if (_menuFlyout.Visible)
        {
            PositionMenuFlyout();
            _menuFlyout.BringToFront();
        }
    }

    // NEW: Закрепление/открепление кнопок меню
    private void TogglePin(string itemName)
    {
        if (_settings.PinnedMenuItems.Contains(itemName))
        {
            _settings.PinnedMenuItems.Remove(itemName);
        }
        else
        {
            _settings.PinnedMenuItems.Add(itemName);
        }
        SaveSettings();
        // Обновить цвет кнопок закрепления
        UpdateMenuPinColors();
    }

    // NEW: Обновление цветов кнопок закрепления
    private void UpdateMenuPinColors()
    {
        foreach (Control panel in _menuFlyout.Controls[0].Controls)
        {
            if (panel is Panel p && p.Controls.Count >= 2)
            {
                var pinBtn = p.Controls[1] as RoundedButton;
                var mainBtn = p.Controls[0] as RoundedButton;
                if (pinBtn != null && mainBtn != null)
                {
                    string itemName = GetMenuItemName(mainBtn.Text);
                    pinBtn.ForeColor = _settings.PinnedMenuItems.Contains(itemName) ? AccentColor : TextMuted;
                }
            }
        }
    }

    // NEW: Получение имени пункта меню
    private string GetMenuItemName(string text)
    {
        return text switch
        {
            "Настройки" => "settings",
            "История" => "history",
            "Загрузки" => "downloads",
            "Приватный режим" => "private",
            _ => ""
        };
    }

    private void UpdateDownloadsButtonIndicator()
    {
        int activeCount;
        lock (_downloadsLock)
        {
            activeCount = _downloads.Count(d => d.State == CoreWebView2DownloadState.InProgress);
        }
        _downloadsBtn.Text = "";
        _downloadsBtn.IconName = "downloads";
        _downloadsBtn.BadgeCount = activeCount;
        _downloadsBtn.ForeColor = activeCount > 0 ? AccentColor : TextMuted;
        _downloadsBtn.Invalidate();
    }

    private void RebuildDownloadsList()
    {
        List<DownloadEntry> snapshot;
        lock (_downloadsLock)
        {
            snapshot = _downloads.ToList();
        }

        _downloadsListPanel.SuspendLayout();
        _downloadsListPanel.Controls.Clear();

        if (snapshot.Count == 0)
        {
            var emptyLbl = new Label
            {
                Text = "Пока нет загрузок",
                Width = 330,
                Height = 250,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9.5f),
                BackColor = Color.FromArgb(26, 27, 32)
            };
            _downloadsListPanel.Controls.Add(emptyLbl);
            _downloadsListPanel.ResumeLayout();
            return;
        }

        foreach (var item in snapshot.AsEnumerable().Reverse())
        {
            var card = new RoundedPanel
            {
                Width = 328,
                Height = 66,
                CornerRadius = 11,
                FillColor = BgToolbar,
                BorderColor = Color.FromArgb(46, 48, 56),
                OuterBgColor = Color.FromArgb(26, 27, 32),
                Margin = new Padding(0, 0, 0, 6),
                Padding = new Padding(10, 6, 10, 6)
            };

            var nameLbl = new Label
            {
                Text = item.FileName,
                Location = new Point(11, 7),
                Width = 306,
                Height = 19,
                ForeColor = TextPrimary,
                BackColor = BgToolbar,
                Font = new Font("Segoe UI Semibold", 9f),
                AutoEllipsis = true
            };

            string statusText = item.State switch
            {
                CoreWebView2DownloadState.InProgress => item.TotalBytes > 0
                    ? $"{FormatBytes(item.BytesReceived)} / {FormatBytes(item.TotalBytes)} ({(int)(item.BytesReceived * 100 / item.TotalBytes)}%)"
                    : $"{FormatBytes(item.BytesReceived)} — Загрузка...",
                CoreWebView2DownloadState.Completed => $"{FormatBytes(item.BytesReceived)} • Завершено",
                _ => string.IsNullOrEmpty(item.InterruptReason) ? "Прервано" : $"Прервано ({item.InterruptReason})"
            };

            var statusLbl = new Label
            {
                Text = statusText,
                Location = new Point(11, 28),
                Width = 172,
                Height = 16,
                BackColor = BgToolbar,
                ForeColor = item.State == CoreWebView2DownloadState.Completed
                    ? Color.FromArgb(110, 215, 145)
                    : (item.State == CoreWebView2DownloadState.InProgress ? AccentColor : Color.FromArgb(240, 110, 110)),
                Font = new Font("Segoe UI", 8f)
            };

            card.Controls.Add(nameLbl);
            card.Controls.Add(statusLbl);

            if (item.State == CoreWebView2DownloadState.InProgress)
            {
                var cancelBtn = CreateMiniActionButton("Отмена", 252, 24, 65, () =>
                {
                    try { item.Operation?.Cancel(); }
                    catch (Exception ex) { LogError("DownloadCancel", ex); }
                });
                card.Controls.Add(cancelBtn);

                int pct = item.TotalBytes > 0 ? (int)Math.Clamp(item.BytesReceived * 100 / item.TotalBytes, 2, 100) : 30;
                var barBg = new RoundedPanel { Location = new Point(11, 52), Width = 306, Height = 4, CornerRadius = 2, FillColor = BgInput, BorderColor = Color.Transparent, OuterBgColor = BgToolbar };
                var barFill = new RoundedPanel { Location = new Point(0, 0), Width = 306 * pct / 100, Height = 4, CornerRadius = 2, FillColor = AccentColor, BorderColor = Color.Transparent, OuterBgColor = BgInput };
                barBg.Controls.Add(barFill);
                card.Controls.Add(barBg);
            }
            else if (item.State == CoreWebView2DownloadState.Completed)
            {
                var openBtn = CreateMiniActionButton("Открыть", 184, 24, 64, () =>
                {
                    SafeStartProcess(item.FilePath, requireFile: true);
                });
                var folderBtn = CreateMiniActionButton("В папке", 252, 24, 65, () =>
                {
                    OpenInExplorer(item.FilePath, selectFile: true);
                });
                card.Controls.Add(openBtn);
                card.Controls.Add(folderBtn);
            }

            _downloadsListPanel.Controls.Add(card);
        }

        _downloadsListPanel.ResumeLayout();
    }

    private static RoundedButton CreateMiniActionButton(string text, int x, int y, int width, Action onClick)
    {
        var btn = new RoundedButton
        {
            Text = text,
            Location = new Point(x, y),
            Width = width,
            Height = 23,
            CornerRadius = 7,
            ParentBgColor = BgToolbar,
            NormalBackColor = BgTabActive,
            HoverBackColor = AccentColor,
            PressedBackColor = Color.FromArgb(80, 92, 225),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 8f)
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} Б";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} КБ";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):F1} МБ";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} ГБ";
    }

    private void RecordHistory(string title, string url)
    {
        if (string.IsNullOrWhiteSpace(url) || url.StartsWith("about:", StringComparison.OrdinalIgnoreCase) || url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            return;

        if (url == _lastHistoryUrl && (DateTime.Now - _lastHistoryTime).TotalSeconds < 5)
            return;

        _lastHistoryUrl = url;
        _lastHistoryTime = DateTime.Now;

        try
        {
            var entry = new HistoryEntry
            {
                Title = string.IsNullOrWhiteSpace(title) ? url : title,
                Url = url,
                Time = DateTime.Now.ToString("dd.MM.yyyy HH:mm")
            };
            File.AppendAllText(_historyPath, JsonSerializer.Serialize(entry) + "\n", Encoding.UTF8);
        }
        catch (Exception ex)
        {
            LogError("RecordHistory", ex);
        }
    }

    private void SaveSession()
    {
        try
        {
            if (!_settings.RestoreSession)
            {
                if (File.Exists(_sessionPath)) File.Delete(_sessionPath);
                return;
            }

            var state = new SessionState
            {
                ActiveIndex = _activeTab != null ? Math.Max(0, _tabs.IndexOf(_activeTab)) : 0,
                Tabs = _tabs.Select(t => new SessionTabState
                {
                    Title = t.Title,
                    Url = t.Url,
                    KeepAlive = t.KeepAlive
                }).ToList()
            };
            File.WriteAllText(_sessionPath, JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        }
        catch (Exception ex)
        {
            LogError("SaveSession", ex);
        }
    }

    // FIX: Восстановление значений по умолчанию и валидация диапазонов при ошибке или повреждении settings.json
    private void LoadSettings()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                string raw = File.ReadAllText(_settingsPath);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    var loaded = JsonSerializer.Deserialize<BrowserSettings>(raw);
                    if (loaded != null)
                    {
                        loaded.SearchEngine = string.IsNullOrWhiteSpace(loaded.SearchEngine) ? "duckduckgo" : loaded.SearchEngine;
                        loaded.SuspendTimeoutSeconds = loaded.SuspendTimeoutSeconds < 0 ? 20 : loaded.SuspendTimeoutSeconds;
                        loaded.RendererProcessLimit = Math.Clamp(loaded.RendererProcessLimit, 1, 4);
                        loaded.RamThresholdMb = loaded.RamThresholdMb < 0 ? 650 : loaded.RamThresholdMb;
                        loaded.ProxyMode = loaded.ProxyMode is "direct" or "proxy" ? loaded.ProxyMode : "direct";
                        loaded.ProxyPreset = loaded.ProxyPreset is "happ" or "incy" or "custom" ? loaded.ProxyPreset : "happ";
                        loaded.ProxyRoutingMode = loaded.ProxyRoutingMode is "all" or "exclude" or "include" ? loaded.ProxyRoutingMode : "all";
                        loaded.ProxyAddress ??= "http://127.0.0.1:10809";
                        loaded.FallbackProxyAddress ??= "http://127.0.0.1:10809";
                        loaded.ProxyDomains ??= "";
                        _settings = loaded;
                        return;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            LogError("LoadSettings", ex);
        }

        _settings = new BrowserSettings();
        SaveSettings();
    }

    private void SaveSettings()
    {
        try
        {
            var json = JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_settingsPath, json);
        }
        catch (Exception ex)
        {
            LogError("SaveSettings", ex);
        }
    }

    // FIX: Валидация JSON и очистка повреждённых элементов при загрузке links.json
    private void LoadLinksConfig()
    {
        try
        {
            if (File.Exists(_configPath))
            {
                string raw = File.ReadAllText(_configPath);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    var loaded = JsonSerializer.Deserialize<BrowserLinksConfig>(raw);
                    if (loaded != null)
                    {
                        loaded.Bookmarks = (loaded.Bookmarks ?? new List<LinkEntry>())
                            .Where(b => b != null && !string.IsNullOrWhiteSpace(b.Url))
                            .ToList();
                        loaded.SpeedDial = (loaded.SpeedDial ?? new List<LinkEntry>())
                            .Where(s => s != null && !string.IsNullOrWhiteSpace(s.Url))
                            .ToList();
                        _config = loaded;
                        return;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            LogError("LoadLinksConfig", ex);
        }

        _config = new BrowserLinksConfig
        {
            Bookmarks = new List<LinkEntry>
            {
                new() { Title = "FunPay", Url = "https://funpay.com/" },
                new() { Title = "Discord", Url = "https://discord.com/app" },
                new() { Title = "GitHub", Url = "https://github.com/" },
                new() { Title = "ChatGPT", Url = "https://chatgpt.com/" }
            },
            SpeedDial = new List<LinkEntry>
            {
                new() { Title = "FunPay", Url = "https://funpay.com/" },
                new() { Title = "Discord", Url = "https://discord.com/app" },
                new() { Title = "GitHub", Url = "https://github.com/" },
                new() { Title = "YouTube", Url = "https://www.youtube.com/" },
                new() { Title = "ChatGPT", Url = "https://chatgpt.com/" },
                new() { Title = "Lolzteam", Url = "https://lolz.live/" }
            }
        };
        SaveLinksConfig();
    }

    private void SaveLinksConfig()
    {
        try
        {
            var json = JsonSerializer.Serialize(_config, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_configPath, json);
        }
        catch (Exception ex)
        {
            LogError("SaveLinksConfig", ex);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (WindowState == FormWindowState.Normal)
        {
            using var pen = new Pen(Color.FromArgb(52, 55, 65), 1);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
        {
            base.WndProc(ref m);
            Point pt = PointToClient(new Point(m.LParam.ToInt32()));
            const int grip = 6;

            if (pt.X <= grip && pt.Y <= grip) m.Result = (IntPtr)HTTOPLEFT;
            else if (pt.X >= ClientSize.Width - grip && pt.Y <= grip) m.Result = (IntPtr)HTTOPRIGHT;
            else if (pt.X <= grip && pt.Y >= ClientSize.Height - grip) m.Result = (IntPtr)HTBOTTOMLEFT;
            else if (pt.X >= ClientSize.Width - grip && pt.Y >= ClientSize.Height - grip) m.Result = (IntPtr)HTBOTTOMRIGHT;
            else if (pt.X <= grip) m.Result = (IntPtr)HTLEFT;
            else if (pt.X >= ClientSize.Width - grip) m.Result = (IntPtr)HTRIGHT;
            else if (pt.Y <= grip) m.Result = (IntPtr)HTTOP;
            else if (pt.Y >= ClientSize.Height - grip) m.Result = (IntPtr)HTBOTTOM;
            return;
        }
        base.WndProc(ref m);
    }

    private void ToggleMaximize()
    {
        if (WindowState == FormWindowState.Maximized)
        {
            WindowState = FormWindowState.Normal;
            _maxBtn.IconName = "max";
            _maxBtn.Invalidate();
            Padding = new Padding(1);
        }
        else
        {
            MaximizedBounds = Screen.FromHandle(Handle).WorkingArea;
            WindowState = FormWindowState.Maximized;
            _maxBtn.IconName = "restore";
            _maxBtn.Invalidate();
            Padding = new Padding(0); // FIX: Убран отступ в полноэкранном режиме
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Shift | Keys.T))
        {
            if (_closedTabs.Count > 0)
                _ = AddTabAsync(_closedTabs.Pop());
            return true;
        }
        if (keyData == (Keys.Control | Keys.T))
        {
            _ = AddTabAsync("about:newtab");
            return true;
        }
        if (keyData == (Keys.Control | Keys.W))
        {
            if (_activeTab != null) CloseTab(_activeTab);
            return true;
        }
        if (keyData == (Keys.Control | Keys.J))
        {
            ToggleDownloadsFlyout();
            return true;
        }
        if (keyData == (Keys.Control | Keys.H))
        {
            _ = OpenInternalPageAsync("about:history");
            return true;
        }
        if (keyData == (Keys.Control | Keys.Oemcomma))
        {
            _ = OpenInternalPageAsync("about:settings");
            return true;
        }
        if (keyData == (Keys.Control | Keys.R) || keyData == Keys.F5)
        {
            _activeTab?.WebView.Reload();
            return true;
        }
        if (keyData == Keys.F12)
        {
            _activeTab?.WebView.CoreWebView2?.OpenDevToolsWindow();
            return true;
        }
        if (keyData == (Keys.Control | Keys.L))
        {
            _urlBox.Focus();
            return true;
        }
        if (keyData == (Keys.Control | Keys.Tab) && _tabs.Count > 1 && _activeTab != null)
        {
            int next = (_tabs.IndexOf(_activeTab) + 1) % _tabs.Count;
            SwitchTab(_tabs[next]);
            return true;
        }
        if (keyData == (Keys.Control | Keys.Shift | Keys.A))
        {
            ShowTabSearch();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // FIX: Валидация всех аргументов запуска Chromium перед созданием CoreWebView2Environment (строки 2002-2010)
    private string BuildValidatedBrowserArguments()
    {
        int procLimit = Math.Clamp(_settings.RendererProcessLimit, 1, 4);
        string proxyArg = BuildProxyArgument();
        string gpuArg = _settings.LowGpuMode
            ? "--disable-gpu --disable-gpu-compositing "
            : "--num-raster-threads=1 --enable-low-end-device-mode --disable-smooth-scrolling ";

        string rawArgs =
            $"{proxyArg}" +
            $"--renderer-process-limit={procLimit} " +
            gpuArg +
            "--js-flags=\"--max-old-space-size=1024\" " +
            "--disable-component-update " +
            "--disable-domain-reliability " +
            "--no-pings";

        return rawArgs.Replace("\r", "").Replace("\n", "").Replace("\0", "").Trim();
    }

    private async Task InitEngineAsync()
    {
        var userData = Path.Combine(_dataDir, "UserData");
        var options = new CoreWebView2EnvironmentOptions
        {
            AreBrowserExtensionsEnabled = true,
            AdditionalBrowserArguments = BuildValidatedBrowserArguments()
        };

        _sharedEnv = await CoreWebView2Environment.CreateAsync(null, userData, options);

        // FIX: Гарантированный последовательный async/await порядок при восстановлении сессии
        bool restored = false;
        if (_settings.RestoreSession && File.Exists(_sessionPath))
        {
            try
            {
                string rawSession = await File.ReadAllTextAsync(_sessionPath);
                var session = JsonSerializer.Deserialize<SessionState>(rawSession);
                if (session != null && session.Tabs != null && session.Tabs.Count > 0)
                {
                    var validTabs = session.Tabs.Where(t => t != null && !string.IsNullOrWhiteSpace(t.Url)).ToList();
                    if (validTabs.Count > 0)
                    {
                        int activeIdx = Math.Clamp(session.ActiveIndex, 0, validTabs.Count - 1);
                        for (int i = 0; i < validTabs.Count; i++)
                        {
                            var st = validTabs[i];
                            bool isLazy = i != activeIdx;
                            await AddTabAsync(st.Url, st.KeepAlive, lazyLoad: isLazy, initialTitle: st.Title);
                        }
                        if (_tabs.Count > activeIdx)
                        {
                            await SwitchTabAsync(_tabs[activeIdx]);
                            restored = true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogError("InitEngineAsync.RestoreSession", ex);
            }
        }

        if (!restored)
            await AddTabAsync("about:newtab");

        UpdateRamCounter();
        _ = CheckForUpdatesAsync();
    }

    private async Task AddTabAsync(string url, bool keepAlive = false, bool lazyLoad = false, string? initialTitle = null)
    {
        if (_sharedEnv == null) return;

        var wv = new WebView2 { DefaultBackgroundColor = BgWindow };
        var tab = new TabItem
        {
            WebView = wv,
            KeepAlive = keepAlive,
            Url = url,
            IsLazyPending = lazyLoad,
            IsSuspended = lazyLoad,
            Title = string.IsNullOrWhiteSpace(initialTitle) ? "Новая вкладка" : initialTitle
        };
        var header = new TabHeaderControl(tab);

        header.TabSelected += (_, _) => SwitchTab(tab);
        header.TabCloseRequested += (_, _) => CloseTab(tab);
        header.TabContextRequested += (_, pt) => ShowTabContextMenu(tab, header.PointToScreen(pt));
        header.TabReorderRequested += (_, direction) => ReorderTab(tab, direction);

        tab.Header = header;
        _tabs.Add(tab);
        _tabStrip.Controls.Add(header);
        _contentPanel.Controls.Add(wv);

        LayoutTabs();

        if (lazyLoad)
        {
            wv.Visible = false;
            return;
        }

        await SwitchTabAsync(tab);
        await InitializeWebViewForTabAsync(tab, url);
    }

    private async Task InitializeWebViewForTabAsync(TabItem tab, string url)
    {
        if (_sharedEnv == null) return;
        var wv = tab.WebView;
        var header = tab.Header;

        await wv.EnsureCoreWebView2Async(_sharedEnv);

        wv.CoreWebView2.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Dark;
        wv.CoreWebView2.Settings.IsStatusBarEnabled = false;
        wv.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
        wv.CoreWebView2.Settings.IsReputationCheckingRequired = false;

        if (_settings.EcoMode)
        {
            await wv.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(@"
                (() => {
                    const style = document.createElement('style');
                    style.textContent = '*, *::before, *::after { animation-iteration-count: 1 !important; scroll-behavior: auto !important; }';
                    (document.head || document.documentElement).appendChild(style);

                    let lastInput = performance.now();
                    const wake = () => { lastInput = performance.now(); };
                    ['mousemove', 'mousedown', 'keydown', 'wheel', 'touchstart'].forEach(ev =>
                        window.addEventListener(ev, wake, { passive: true, capture: true })
                    );

                    const origRaf = window.requestAnimationFrame.bind(window);
                    let lastFrame = 0;
                    window.requestAnimationFrame = function(cb) {
                        const now = performance.now();
                        const hasVideo = document.querySelector('video') !== null;
                        if (!hasVideo && (now - lastInput > 2500)) {
                            const wait = Math.max(0, 125 - (now - lastFrame));
                            return setTimeout(() => {
                                lastFrame = performance.now();
                                origRaf(cb);
                            }, wait);
                        }
                        lastFrame = now;
                        return origRaf(cb);
                    };
                })();
            ");
        }

        wv.CoreWebView2.PermissionRequested += (_, e) =>
        {
            string host = e.Uri;
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var u))
                host = u.Host;

            string key = $"{host}|{e.PermissionKind}";
            if (_savedPermissions.TryGetValue(key, out bool allowed))
            {
                e.State = allowed ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
                e.Handled = true;
                return;
            }

            e.Handled = true;
            var deferral = e.GetDeferral();
            ShowPermissionPrompt(host, e.PermissionKind, allow =>
            {
                try
                {
                    e.State = allow ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
                }
                catch (Exception ex)
                {
                    LogError("PermissionRequested.SetState", ex);
                }
                finally
                {
                    deferral.Complete();
                }
            });
        };

        wv.CoreWebView2.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        wv.CoreWebView2.WebResourceRequested += (_, e) =>
        {
            if (!_settings.AdBlockEnabled) return;
            try
            {
                if (Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var reqUri) && IsHostBlocked(reqUri.Host))
                {
                    e.Response = _sharedEnv.CreateWebResourceResponse(Stream.Null, 403, "Blocked", "");
                    _blockedRequestsCount++;
                }
            }
            catch (Exception ex)
            {
                LogError("WebResourceRequested.AdBlock", ex);
            }
        };

        // FIX: Потокобезопасное обновление UI загрузок через BeginInvoke и lock
        wv.CoreWebView2.DownloadStarting += (_, e) =>
        {
            e.Handled = true;
            var op = e.DownloadOperation;
            var entry = new DownloadEntry
            {
                FilePath = e.ResultFilePath,
                FileName = Path.GetFileName(e.ResultFilePath),
                BytesReceived = (long)op.BytesReceived,
                TotalBytes = (long)(op.TotalBytesToReceive ?? 0),
                State = op.State,
                Operation = op
            };
            lock (_downloadsLock)
            {
                _downloads.Add(entry);
            }

            void SyncDownloadState()
            {
                if (IsDisposed) return;
                entry.State = op.State;
                entry.BytesReceived = (long)op.BytesReceived;
                entry.TotalBytes = (long)(op.TotalBytesToReceive ?? 0);
                if (op.State == CoreWebView2DownloadState.Interrupted)
                    entry.InterruptReason = op.InterruptReason.ToString();
                UpdateDownloadsButtonIndicator();
                if (_downloadsFlyout.Visible) RebuildDownloadsList();
            }

            DateTime lastUiTick = DateTime.MinValue;
            op.BytesReceivedChanged += (_, _) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(SyncDownloadState);
                    return;
                }
                entry.BytesReceived = (long)op.BytesReceived;
                entry.TotalBytes = (long)(op.TotalBytesToReceive ?? 0);
                if (op.State != CoreWebView2DownloadState.InProgress)
                {
                    SyncDownloadState();
                    return;
                }
                if (_downloadsFlyout.Visible && (DateTime.Now - lastUiTick).TotalMilliseconds >= 150)
                {
                    lastUiTick = DateTime.Now;
                    RebuildDownloadsList();
                }
            };

            op.StateChanged += (_, _) =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(SyncDownloadState);
                    return;
                }
                SyncDownloadState();
            };

            SyncDownloadState();
            PositionDownloadsFlyout();
            _downloadsFlyout.Visible = true;
            _downloadsFlyout.BringToFront();
        };

        // FIX: Синхронизация загрузки расширений через SemaphoreSlim и HashSet
        await _extensionLoadLock.WaitAsync();
        try
        {
            foreach (var extRoot in new[] { Path.Combine(AppContext.BaseDirectory, "extensions"), Path.Combine(_dataDir, "extensions") }.Distinct())
            {
                if (!Directory.Exists(extRoot)) continue;
                var existing = await wv.CoreWebView2.Profile.GetBrowserExtensionsAsync();
                foreach (var dir in Directory.GetDirectories(extRoot))
                {
                    string fullDir = Path.GetFullPath(dir);
                    if (_loadedExtensionDirs.Contains(fullDir)) continue;

                    if (File.Exists(Path.Combine(fullDir, "manifest.json")) &&
                        !existing.Any(x => x.Name.Equals(Path.GetFileName(fullDir), StringComparison.OrdinalIgnoreCase)))
                    {
                        try
                        {
                            await wv.CoreWebView2.Profile.AddBrowserExtensionAsync(fullDir);
                            _loadedExtensionDirs.Add(fullDir);
                        }
                        catch (Exception ex)
                        {
                            LogError($"AddBrowserExtension:{Path.GetFileName(fullDir)}", ex);
                        }
                    }
                    else
                    {
                        _loadedExtensionDirs.Add(fullDir);
                    }
                }
            }
        }
        finally
        {
            _extensionLoadLock.Release();
        }

        wv.CoreWebView2.WebMessageReceived += async (_, e) =>
        {
            try
            {
                string msg = e.TryGetWebMessageAsString();
                if (msg == "add_tile")
                {
                    var item = PromptLinkDialog("Новая плитка", "", "https://");
                    if (item != null)
                    {
                        _config.SpeedDial.Add(item);
                        SaveLinksConfig();
                        RefreshAllNewTabs();
                    }
                }
                else if (msg.StartsWith("edit_tile:") && int.TryParse(msg["edit_tile:".Length..], out int editIdx) && editIdx >= 0 && editIdx < _config.SpeedDial.Count)
                {
                    var current = _config.SpeedDial[editIdx];
                    var updated = PromptLinkDialog("Изменить плитку", current.Title, current.Url);
                    if (updated != null)
                    {
                        _config.SpeedDial[editIdx] = updated;
                        SaveLinksConfig();
                        RefreshAllNewTabs();
                    }
                }
                else if (msg.StartsWith("del_tile:") && int.TryParse(msg["del_tile:".Length..], out int delIdx) && delIdx >= 0 && delIdx < _config.SpeedDial.Count)
                {
                    _config.SpeedDial.RemoveAt(delIdx);
                    SaveLinksConfig();
                    RefreshAllNewTabs();
                }
                else if (msg.StartsWith("save_proxy:"))
                {
                    var payload = JsonSerializer.Deserialize<ProxyPayload>(msg["save_proxy:".Length..]);
                    if (payload != null)
                    {
                        // FIX: Валидация ProxyAddress и FallbackProxyAddress перед сохранением (строка 2283)
                        if (payload.ProxyMode == "proxy" && payload.ProxyPreset == "custom" &&
                            ValidateAndNormalizeProxyAddress(payload.ProxyAddress) == null)
                        {
                            MessageBox.Show(this, "Укажите корректный адрес прокси (например, http://127.0.0.1:10809 или socks5://127.0.0.1:10808).", "Некорректный адрес прокси", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }

                        if (!string.IsNullOrWhiteSpace(payload.FallbackProxyAddress) &&
                            ValidateAndNormalizeProxyAddress(payload.FallbackProxyAddress) == null)
                        {
                            MessageBox.Show(this, "Укажите корректный резервный адрес прокси или оставьте поле пустым.", "Некорректный резервный прокси", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }

                        _settings.ProxyMode = payload.ProxyMode;
                        _settings.ProxyPreset = payload.ProxyPreset;
                        _settings.ProxyAddress = payload.ProxyAddress.Trim();
                        _settings.FallbackProxyAddress = payload.FallbackProxyAddress.Trim();
                        _settings.ProxyRoutingMode = payload.ProxyRoutingMode;
                        _settings.ProxyDomains = payload.ProxyDomains;
                        SaveSettings();

                        if (payload.Restart)
                        {
                            SaveSession();
                            // FIX: Валидация Environment.ProcessPath перед перезапуском (строка 2292)
                            if (!string.IsNullOrEmpty(Environment.ProcessPath) &&
                                SafeStartProcess(Environment.ProcessPath, requireFile: true))
                            {
                                Application.Exit();
                            }
                        }
                    }
                }
                else if (msg.StartsWith("set_search:"))
                {
                    _settings.SearchEngine = msg["set_search:".Length..];
                    SaveSettings();
                    RefreshAllNewTabs();
                }
                else if (msg.StartsWith("set_suspend:") && int.TryParse(msg["set_suspend:".Length..], out int sec))
                {
                    _settings.SuspendTimeoutSeconds = Math.Max(0, sec);
                    SaveSettings();
                }
                else if (msg.StartsWith("set_ramlimit:") && int.TryParse(msg["set_ramlimit:".Length..], out int ramMb))
                {
                    _settings.RamThresholdMb = Math.Max(0, ramMb);
                    SaveSettings();
                }
                else if (msg.StartsWith("set_proclimit:") && int.TryParse(msg["set_proclimit:".Length..], out int lim))
                {
                    _settings.RendererProcessLimit = Math.Clamp(lim, 1, 4);
                    SaveSettings();
                }
                else if (msg.StartsWith("set_adblock:"))
                {
                    _settings.AdBlockEnabled = msg["set_adblock:".Length..] == "1";
                    SaveSettings();
                }
                else if (msg.StartsWith("set_ecomode:"))
                {
                    _settings.EcoMode = msg["set_ecomode:".Length..] == "1";
                    SaveSettings();
                }
                else if (msg.StartsWith("set_lowgpu:"))
                {
                    _settings.LowGpuMode = msg["set_lowgpu:".Length..] == "1";
                    SaveSettings();
                }
                else if (msg.StartsWith("set_session:"))
                {
                    _settings.RestoreSession = msg["set_session:".Length..] == "1";
                    SaveSettings();
                }
                else if (msg.StartsWith("set_bookmarks:"))
                {
                    _settings.ShowBookmarksBar = msg["set_bookmarks:".Length..] == "1";
                    _bookmarkBar.Visible = _settings.ShowBookmarksBar;
                    SaveSettings();
                }
                else if (msg.StartsWith("set_accent:"))
                {
                    _settings.AccentColor = msg["set_accent:".Length..];
                    ApplyAccentColor(_settings.AccentColor);
                    SaveSettings();
                }
                else if (msg.StartsWith("set_fontsize:") && int.TryParse(msg["set_fontsize:".Length..], out int fs))
                {
                    _settings.FontSize = fs;
                    ApplyFontSize(fs);
                    SaveSettings();
                }
                else if (msg.StartsWith("set_assemblykey:"))
                {
                    _settings.AssemblyAIKey = Uri.UnescapeDataString(msg["set_assemblykey:".Length..]);
                    SaveSettings();
                    MessageBox.Show(this, "API ключ AssemblyAI сохранён.", "Настройки", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else if (msg == "reset_permissions")
                {
                    _savedPermissions.Clear();
                    SavePermissions();
                    MessageBox.Show(this, "Все сохранённые разрешения сайтов сброшены.", "Разрешения", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else if (msg == "check_updates")
                {
                    await CheckForUpdatesAsync(manual: true);
                }
                else if (msg == "freeze_now")
                {
                    await ForceSuspendBackgroundTabsAsync();
                    MessageBox.Show(this, "Фоновые вкладки заморожены.", "Оптимизация ОЗУ", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else if (msg == "clear_cache")
                {
                    if (wv.CoreWebView2 != null)
                    {
                        await wv.CoreWebView2.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.DiskCache);
                        MessageBox.Show(this, "Кэш браузера успешно очищен (авторизации сохранены).", "Очистка данных", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
                else if (msg == "clear_history")
                {
                    if (File.Exists(_historyPath)) File.Delete(_historyPath);
                    if (tab.Url == "about:history")
                        wv.NavigateToString(GetHistoryHtml());
                }
                else if (msg == "install_ext")
                {
                    using var dlg = new FolderBrowserDialog { Description = "Выберите папку с распакованным расширением (где лежит manifest.json)" };
                    if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                    {
                        if (!File.Exists(Path.Combine(dlg.SelectedPath, "manifest.json")))
                        {
                            MessageBox.Show(this, "В выбранной папке не найден файл manifest.json.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        string dest = Path.Combine(_dataDir, "extensions", Path.GetFileName(dlg.SelectedPath));
                        await _extensionLoadLock.WaitAsync();
                        try
                        {
                            CopyDirectory(dlg.SelectedPath, dest);
                            await wv.CoreWebView2.Profile.AddBrowserExtensionAsync(dest);
                            _loadedExtensionDirs.Add(Path.GetFullPath(dest));
                        }
                        finally
                        {
                            _extensionLoadLock.Release();
                        }
                        if (tab.Url == "about:settings")
                            await RenderInternalPageAsync(tab, "about:settings");
                    }
                }
                else if (msg.StartsWith("remove_ext:"))
                {
                    string extId = msg["remove_ext:".Length..];
                    await _extensionLoadLock.WaitAsync();
                    try
                    {
                        var exts = await wv.CoreWebView2.Profile.GetBrowserExtensionsAsync();
                        var targetExt = exts.FirstOrDefault(x => x.Id == extId);
                        if (targetExt != null)
                        {
                            string extName = targetExt.Name;
                            await targetExt.RemoveAsync();
                            string localExtDir = Path.GetFullPath(Path.Combine(_dataDir, "extensions", extName));
                            _loadedExtensionDirs.Remove(localExtDir);
                            if (Directory.Exists(localExtDir))
                            {
                                try { Directory.Delete(localExtDir, true); }
                                catch (Exception delEx) { LogError($"RemoveExtensionDir:{extName}", delEx); }
                            }
                            if (tab.Url == "about:settings")
                                await RenderInternalPageAsync(tab, "about:settings");
                        }
                    }
                    finally
                    {
                        _extensionLoadLock.Release();
                    }
                }
                else if (msg == "open_ext_folder")
                {
                    // FIX: Валидация пути директории расширений перед запуском Проводника (строка 2410)
                    string extDir = Path.Combine(_dataDir, "extensions");
                    Directory.CreateDirectory(extDir);
                    OpenInExplorer(extDir, selectFile: false);
                }
                else if (msg == "open_data_folder")
                {
                    // FIX: Валидация директории профиля перед запуском Проводника (строка 2414)
                    OpenInExplorer(_dataDir, selectFile: false);
                }
            }
            catch (Exception ex)
            {
                LogError("WebMessageReceived", ex);
            }
        };

        wv.CoreWebView2.DocumentTitleChanged += (_, _) =>
        {
            if (tab.Url == "about:settings") tab.Title = "Настройки";
            else if (tab.Url == "about:history") tab.Title = "История";
            else
            {
                string rawTitle = string.IsNullOrWhiteSpace(wv.CoreWebView2.DocumentTitle) ? "Вкладка" : wv.CoreWebView2.DocumentTitle;
                // FIX: Декодируем URL-encoded заголовки (кириллица отображалась как %D0%91...)
                try
                {
                    tab.Title = Uri.UnescapeDataString(rawTitle);
                }
                catch
                {
                    tab.Title = rawTitle;
                }
            }
            header.Invalidate();
        };

        wv.CoreWebView2.SourceChanged += (_, _) => SyncTabUrlFromEngine(tab);
        wv.CoreWebView2.NavigationCompleted += (_, _) =>
        {
            SyncTabUrlFromEngine(tab);
            RecordHistory(tab.Title, tab.Url);
        };

        // FIX: Устранение утечки favicon — старый Image освобождается всегда, даже при ошибке загрузки нового (строки 2435-2450)
        wv.CoreWebView2.FaviconChanged += async (_, _) =>
        {
            if (tab.Url.StartsWith("about:", StringComparison.OrdinalIgnoreCase)) return;

            var old = tab.Favicon;
            tab.Favicon = null;
            old?.Dispose();

            try
            {
                using var stream = await wv.CoreWebView2.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
                if (stream != null && stream.Length > 0)
                {
                    tab.Favicon = Image.FromStream(stream);
                }
            }
            catch (Exception ex)
            {
                LogError("FaviconChanged", ex);
            }
            finally
            {
                if (!header.IsDisposed)
                    header.Invalidate();
            }
        };

        wv.CoreWebView2.NewWindowRequested += async (_, e) =>
        {
            e.Handled = true;
            await AddTabAsync(e.Uri);
        };

        NavigateTo(tab, url);
    }

    // FIX: Валидация путей в CopyDirectory — проверка существования источника и защита от копирования в подпапку (строки 2461-2468)
    private static void CopyDirectory(string sourceDir, string destDir)
    {
        if (string.IsNullOrWhiteSpace(sourceDir) || string.IsNullOrWhiteSpace(destDir))
            throw new ArgumentException("Путь источника или назначения не может быть пустым.");

        string fullSource = Path.GetFullPath(sourceDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string fullDest = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (!Directory.Exists(fullSource))
            throw new DirectoryNotFoundException($"Исходная директория не найдена: {fullSource}");

        if (fullDest.Equals(fullSource, StringComparison.OrdinalIgnoreCase) ||
            fullDest.StartsWith(fullSource + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Нельзя копировать директорию саму в себя или в собственную подпапку.");
        }

        Directory.CreateDirectory(fullDest);
        foreach (var file in Directory.GetFiles(fullSource))
            File.Copy(file, Path.Combine(fullDest, Path.GetFileName(file)), true);
        foreach (var dir in Directory.GetDirectories(fullSource))
            CopyDirectory(dir, Path.Combine(fullDest, Path.GetFileName(dir)));
    }

    private void SyncTabUrlFromEngine(TabItem tab)
    {
        if (tab.WebView.CoreWebView2 == null) return;
        string current = tab.WebView.CoreWebView2.Source ?? "";

        bool isInternal = string.IsNullOrEmpty(current) ||
                          current.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase) ||
                          current.Equals("about:blank", StringComparison.OrdinalIgnoreCase);

        if (isInternal)
        {
            if (tab.Url == "about:settings") tab.Title = "Настройки";
            else if (tab.Url == "about:history") tab.Title = "История";
            else
            {
                tab.Url = "about:newtab";
                tab.Title = "Новая вкладка";
            }
            tab.Favicon?.Dispose();
            tab.Favicon = null;
            tab.Header.Invalidate();
            if (_activeTab == tab)
                _urlBox.Text = tab.Url == "about:newtab" ? "" : tab.Url;
        }
        else
        {
            tab.Url = current;
            if (_activeTab == tab)
                _urlBox.Text = current;
        }
    }

    private void RefreshAllNewTabs()
    {
        foreach (var t in _tabs)
        {
            if (t.Url == "about:newtab" && t.WebView.CoreWebView2 != null)
                t.WebView.NavigateToString(GetNewTabHtml());
        }
    }

    private void SwitchTab(TabItem target)
    {
        _ = SwitchTabAsync(target);
    }

    // FIX: Асинхронное переключение вкладки с ожиданием ленивой инициализации без гонок состояний
    private async Task SwitchTabAsync(TabItem target)
    {
        if (_splitTab == target) _splitTab = null;

        _activeTab = target;
        target.LastActive = DateTime.Now;

        _urlBox.Text = target.Url == "about:newtab" ? "" : target.Url;

        foreach (var t in _tabs)
        {
            t.Header.IsActive = (t == _activeTab || t == _splitTab);
            t.Header.Invalidate();
        }

        LayoutWebViews();
        if (_downloadsFlyout.Visible) _downloadsFlyout.BringToFront();
        if (_permissionFlyout.Visible) _permissionFlyout.BringToFront();

        if (target.IsLazyPending)
        {
            target.IsLazyPending = false;
            target.IsSuspended = false;
            await InitializeWebViewForTabAsync(target, target.Url);
        }
        else if (target.WebView.CoreWebView2 != null)
        {
            if (target.IsSuspended)
            {
                target.WebView.CoreWebView2.Resume();
                target.IsSuspended = false;
            }
            target.WebView.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
        }
    }

    private void LayoutWebViews()
    {
        int w = _contentPanel.ClientSize.Width;
        int h = _contentPanel.ClientSize.Height;

        foreach (var t in _tabs)
        {
            bool showPrimary = t == _activeTab;
            bool showSplit = _splitTab != null && t == _splitTab && _splitTab != _activeTab;

            if (showPrimary && _splitTab != null && _splitTab != _activeTab)
            {
                int half = (w - 3) / 2;
                t.WebView.SetBounds(0, 0, half, h);
                t.WebView.Visible = true;
            }
            else if (showSplit)
            {
                int half = (w - 3) / 2;
                _splitDivider.SetBounds(half, 0, 3, h);
                _splitDivider.Visible = true;
                t.WebView.SetBounds(half + 3, 0, w - half - 3, h);
                t.WebView.Visible = true;
            }
            else if (showPrimary)
            {
                _splitDivider.Visible = false;
                t.WebView.SetBounds(0, 0, w, h);
                t.WebView.Visible = true;
            }
            else
            {
                t.WebView.Visible = false;
            }
        }
        if (_downloadsFlyout.Visible) _downloadsFlyout.BringToFront();
        if (_permissionFlyout.Visible) _permissionFlyout.BringToFront();
    }

    private void LayoutTabs()
    {
        int availWidth = _tabStrip.ClientSize.Width - _winControlsPanel.Width - _addTabBtn.Width - 24;
        int count = Math.Max(1, _tabs.Count);
        int tabWidth = Math.Clamp(availWidth / count, 85, 210);

        int x = 8;
        foreach (var t in _tabs)
        {
            t.Header.SetBounds(x, 5, tabWidth - 4, 29);
            x += tabWidth;
        }
        _addTabBtn.Location = new Point(x + 2, 5);
    }

    private void CloseTab(TabItem tab)
    {
        // FIX: Не сохраняем внутренние/служебные страницы (about:*, data:*, javascript:*) в историю закрытых вкладок (строка 2603)
        if (!string.IsNullOrWhiteSpace(tab.Url) &&
            (tab.Url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
             tab.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
        {
            _closedTabs.Push(tab.Url);
            if (_closedTabs.Count > 15)
            {
                var kept = _closedTabs.Take(15).Reverse().ToArray();
                _closedTabs.Clear();
                foreach (var u in kept) _closedTabs.Push(u);
            }
        }

        if (_splitTab == tab) _splitTab = null;

        if (_tabs.Count <= 1)
        {
            NavigateTo(tab, "about:newtab");
            return;
        }

        int idx = _tabs.IndexOf(tab);
        _tabs.Remove(tab);
        _tabStrip.Controls.Remove(tab.Header);
        _contentPanel.Controls.Remove(tab.WebView);

        // FIX: Надёжное освобождение ресурсов WebView2 при закрытии вкладки (строки 2627-2628)
        try
        {
            tab.WebView.Visible = false;
            tab.WebView.CoreWebView2?.Stop();
        }
        catch (Exception ex)
        {
            LogError("CloseTab.StopWebView", ex);
        }

        try
        {
            tab.Favicon?.Dispose();
            tab.Favicon = null;
            tab.WebView.Dispose();
            tab.Header.Dispose();
        }
        catch (Exception ex)
        {
            LogError("CloseTab.DisposeResources", ex);
        }

        LayoutTabs();

        if (_activeTab == tab)
            SwitchTab(_tabs[Math.Max(0, idx - 1)]);
        else
            LayoutWebViews();
    }

    // NEW: Изменение порядка вкладок
    private void ReorderTab(TabItem tab, int direction)
    {
        int idx = _tabs.IndexOf(tab);
        if (idx < 0) return;

        int newIdx = idx + direction;
        if (newIdx < 0 || newIdx >= _tabs.Count) return;

        _tabs.RemoveAt(idx);
        _tabs.Insert(newIdx, tab);

        // Перемещаем в UI
        _tabStrip.Controls.RemoveAt(idx);
        _tabStrip.Controls.Add(tab.Header);
        _tabStrip.Controls.SetChildIndex(tab.Header, newIdx);

        LayoutTabs();
    }

    private void ShowTabContextMenu(TabItem tab, Point screenLocation)
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            ShowImageMargin = true,
            BackColor = Color.FromArgb(32, 33, 38),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f)
        };

        var pinItem = new ToolStripMenuItem(tab.KeepAlive ? "📌  Открепить вкладку" : "📌  Закрепить вкладку");
        pinItem.Click += (_, _) =>
        {
            tab.KeepAlive = !tab.KeepAlive;
            tab.Header.Invalidate();
        };
        menu.Items.Add(pinItem);

        bool isSplit = _splitTab == tab;
        var splitItem = new ToolStripMenuItem(isSplit ? "◫  Закрыть разделённый экран" : "◫  Открыть в режиме разделённого экрана");
        splitItem.Enabled = tab != _activeTab || isSplit;
        splitItem.Click += (_, _) =>
        {
            _splitTab = isSplit ? null : tab;
            if (_splitTab != null)
            {
                if (_splitTab.IsLazyPending)
                {
                    _splitTab.IsLazyPending = false;
                    _splitTab.IsSuspended = false;
                    _ = InitializeWebViewForTabAsync(_splitTab, _splitTab.Url);
                }
                else if (_splitTab.WebView.CoreWebView2 != null && _splitTab.IsSuspended)
                {
                    _splitTab.WebView.CoreWebView2.Resume();
                    _splitTab.IsSuspended = false;
                }
            }
            SwitchTab(_activeTab!);
        };
        menu.Items.Add(splitItem);

        var bookmarkItem = new ToolStripMenuItem("☆  Добавить вкладку в закладки");
        bookmarkItem.Enabled = !tab.Url.StartsWith("about:", StringComparison.OrdinalIgnoreCase);
        bookmarkItem.Click += (_, _) =>
        {
            if (!_config.Bookmarks.Any(b => b.Url == tab.Url))
            {
                string shortTitle = tab.Title.Length > 18 ? tab.Title[..18] : tab.Title;
                _config.Bookmarks.Add(new LinkEntry { Title = shortTitle, Url = tab.Url });
                SaveLinksConfig();
                RebuildBookmarksBar();
            }
        };
        menu.Items.Add(bookmarkItem);

        menu.Items.Add(new ToolStripSeparator());

        // FIX: Обёртка Clipboard.SetText в try-catch на случай блокировки буфера обмена (строка 2701)
        var copyItem = new ToolStripMenuItem("🔗  Копировать ссылку");
        copyItem.Click += (_, _) =>
        {
            if (!string.IsNullOrEmpty(tab.Url))
            {
                try
                {
                    Clipboard.SetText(tab.Url);
                }
                catch (Exception ex)
                {
                    LogError("Clipboard.SetText", ex);
                }
            }
        };
        menu.Items.Add(copyItem);

        menu.Items.Add(new ToolStripSeparator());

        var reloadItem = new ToolStripMenuItem("↻  Перезагрузить") { ShortcutKeyDisplayString = "Ctrl+R" };
        reloadItem.Click += (_, _) => tab.WebView.Reload();
        menu.Items.Add(reloadItem);

        var dupItem = new ToolStripMenuItem("❐  Дублировать");
        dupItem.Click += async (_, _) => await AddTabAsync(tab.Url, tab.KeepAlive);
        menu.Items.Add(dupItem);

        var muteItem = new ToolStripMenuItem(tab.IsMuted ? "🔊  Включить звук на сайте" : "🔇  Отключить звук на сайте");
        muteItem.Click += (_, _) =>
        {
            if (tab.WebView.CoreWebView2 != null)
            {
                tab.IsMuted = !tab.IsMuted;
                tab.WebView.CoreWebView2.IsMuted = tab.IsMuted;
                tab.Header.Invalidate();
            }
        };
        menu.Items.Add(muteItem);

        menu.Items.Add(new ToolStripSeparator());

        var closeItem = new ToolStripMenuItem("✕  Закрыть") { ShortcutKeyDisplayString = "Ctrl+W" };
        closeItem.Click += (_, _) => CloseTab(tab);
        menu.Items.Add(closeItem);

        var closeOthers = new ToolStripMenuItem("Закрыть другие вкладки");
        closeOthers.Enabled = _tabs.Count > 1;
        closeOthers.Click += (_, _) =>
        {
            foreach (var other in _tabs.Where(t => t != tab).ToList())
                CloseTab(other);
        };
        menu.Items.Add(closeOthers);

        int idx = _tabs.IndexOf(tab);
        var closeRight = new ToolStripMenuItem("Закрыть вкладки справа");
        closeRight.Enabled = idx < _tabs.Count - 1;
        closeRight.Click += (_, _) =>
        {
            foreach (var right in _tabs.Skip(idx + 1).ToList())
                CloseTab(right);
        };
        menu.Items.Add(closeRight);

        menu.Show(screenLocation);
    }

    private void RebuildBookmarksBar()
    {
        _bookmarkBar.Controls.Clear();
        int x = 8;

        for (int i = 0; i < _config.Bookmarks.Count; i++)
        {
            int index = i;
            var bm = _config.Bookmarks[index];

            var btn = new RoundedButton
            {
                Text = bm.Title,
                Height = 23,
                Location = new Point(x, 3),
                CornerRadius = 8,
                ParentBgColor = BgToolbar,
                NormalBackColor = BgToolbar,
                HoverBackColor = BgTabHover,
                PressedBackColor = BgTabActive,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.5f),
                TextPadding = new Padding(8, 0, 8, 0)
            };
            btn.Width = btn.GetPreferredSize(Size.Empty).Width;

            btn.MouseUp += (_, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (_activeTab != null) NavigateTo(_activeTab, bm.Url);
                }
                else if (e.Button == MouseButtons.Middle)
                {
                    _ = AddTabAsync(bm.Url);
                }
                else if (e.Button == MouseButtons.Right)
                {
                    var menu = new ContextMenuStrip
                    {
                        Renderer = new DarkMenuRenderer(),
                        ShowImageMargin = false,
                        BackColor = Color.FromArgb(32, 33, 38),
                        ForeColor = TextPrimary,
                        Font = new Font("Segoe UI", 9f)
                    };

                    var editItem = new ToolStripMenuItem("Изменить название / ссылку");
                    editItem.Click += (_, _) =>
                    {
                        var edited = PromptLinkDialog("Изменить закладку", bm.Title, bm.Url);
                        if (edited != null)
                        {
                            _config.Bookmarks[index] = edited;
                            SaveLinksConfig();
                            RebuildBookmarksBar();
                        }
                    };
                    menu.Items.Add(editItem);

                    var delItem = new ToolStripMenuItem("Удалить");
                    delItem.Click += (_, _) =>
                    {
                        _config.Bookmarks.RemoveAt(index);
                        SaveLinksConfig();
                        RebuildBookmarksBar();
                    };
                    menu.Items.Add(delItem);

                    menu.Show(btn, e.Location);
                }
            };

            _bookmarkBar.Controls.Add(btn);
            x += btn.Width + 4;
        }

        var addBmBtn = new RoundedButton
        {
            IconName = "plus",
            Width = 24,
            Height = 23,
            Location = new Point(x + 2, 3),
            CornerRadius = 8,
            ParentBgColor = BgToolbar,
            NormalBackColor = BgToolbar,
            HoverBackColor = BgTabHover,
            PressedBackColor = BgTabActive,
            ForeColor = TextMuted
        };
        addBmBtn.Click += (_, _) =>
        {
            string defaultUrl = (_activeTab != null && !_activeTab.Url.StartsWith("about:", StringComparison.OrdinalIgnoreCase)) ? _activeTab.Url : "https://";
            string defaultTitle = (_activeTab != null && !_activeTab.Url.StartsWith("about:", StringComparison.OrdinalIgnoreCase)) ? _activeTab.Title : "";
            var created = PromptLinkDialog("Добавить закладку", defaultTitle, defaultUrl);
            if (created != null)
            {
                _config.Bookmarks.Add(created);
                SaveLinksConfig();
                RebuildBookmarksBar();
            }
        };
        _bookmarkBar.Controls.Add(addBmBtn);
    }

    private LinkEntry? PromptLinkDialog(string header, string titleVal, string urlVal)
    {
        using var dlg = new Form
        {
            Text = header,
            Width = 384,
            Height = 212,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = BgToolbar,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f)
        };

        int dark = 1;
        DwmSetWindowAttribute(dlg.Handle, 20, ref dark, sizeof(int));

        var lblTitle = new Label { Text = "Название:", Left = 16, Top = 12, Width = 336, ForeColor = TextMuted };
        var titleWrap = new RoundedPanel { Left = 16, Top = 34, Width = 336, Height = 28, CornerRadius = 9, FillColor = BgInput, BorderColor = BorderSubtle, OuterBgColor = BgToolbar, Padding = new Padding(9, 4, 9, 4) };
        var txtTitle = new TextBox { Dock = DockStyle.Fill, Text = titleVal, BackColor = BgInput, ForeColor = TextPrimary, BorderStyle = BorderStyle.None };
        titleWrap.Controls.Add(txtTitle);

        var lblUrl = new Label { Text = "Ссылка (URL):", Left = 16, Top = 70, Width = 336, ForeColor = TextMuted };
        var urlWrap = new RoundedPanel { Left = 16, Top = 92, Width = 336, Height = 28, CornerRadius = 9, FillColor = BgInput, BorderColor = BorderSubtle, OuterBgColor = BgToolbar, Padding = new Padding(9, 4, 9, 4) };
        var txtUrl = new TextBox { Dock = DockStyle.Fill, Text = urlVal, BackColor = BgInput, ForeColor = TextPrimary, BorderStyle = BorderStyle.None };
        urlWrap.Controls.Add(txtUrl);

        var okBtn = new RoundedButton
        {
            Text = "Сохранить",
            Left = 176,
            Top = 134,
            Width = 86,
            Height = 30,
            CornerRadius = 10,
            ParentBgColor = BgToolbar,
            NormalBackColor = AccentColor,
            HoverBackColor = Color.FromArgb(114, 126, 252),
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 9f)
        };
        okBtn.Click += (_, _) => { dlg.DialogResult = DialogResult.OK; dlg.Close(); };

        var cancelBtn = new RoundedButton
        {
            Text = "Отмена",
            Left = 268,
            Top = 134,
            Width = 84,
            Height = 30,
            CornerRadius = 10,
            ParentBgColor = BgToolbar,
            NormalBackColor = BgTabActive,
            HoverBackColor = Color.FromArgb(56, 59, 68),
            ForeColor = TextPrimary
        };
        cancelBtn.Click += (_, _) => { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); };

        dlg.Controls.AddRange(new Control[] { lblTitle, titleWrap, lblUrl, urlWrap, okBtn, cancelBtn });

        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            string url = txtUrl.Text.Trim();
            if (string.IsNullOrEmpty(url) || url == "https://") return null;
            if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                url = "https://" + url;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed))
                return null;

            string title = string.IsNullOrWhiteSpace(txtTitle.Text) ? parsed.Host : txtTitle.Text.Trim();
            return new LinkEntry { Title = title, Url = url };
        }
        return null;
    }

    private async Task ForceSuspendBackgroundTabsAsync()
    {
        foreach (var tab in _tabs)
        {
            if (tab == _activeTab || tab == _splitTab || tab.WebView.CoreWebView2 == null)
                continue;

            tab.WebView.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
            if (!tab.KeepAlive && !tab.IsSuspended)
            {
                tab.WebView.Visible = false;
                if (await tab.WebView.CoreWebView2.TrySuspendAsync())
                {
                    tab.IsSuspended = true;
                    tab.Header.Invalidate();
                }
            }
        }
        UpdateRamCounter();
    }

    // FIX: Периодическая очистка _ecoAppliedPids от завершившихся процессов рендерера
    private void ApplyEcoQoSToRenderers()
    {
        if (_sharedEnv == null) return;
        try
        {
            var activePids = new HashSet<int>();
            foreach (var info in _sharedEnv.GetProcessInfos())
            {
                activePids.Add(info.ProcessId);

                if (!_settings.EcoMode || info.Kind == CoreWebView2ProcessKind.Gpu || _ecoAppliedPids.Contains(info.ProcessId))
                    continue;

                using var p = Process.GetProcessById(info.ProcessId);
                var state = new PROCESS_POWER_THROTTLING_STATE
                {
                    Version = 1,
                    ControlMask = 0x1,
                    StateMask = 0x1
                };
                SetProcessInformation(p.Handle, 4, ref state, (uint)Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());
                _ecoAppliedPids.Add(info.ProcessId);
            }

            _ecoAppliedPids.RemoveWhere(pid => !activePids.Contains(pid));
        }
        catch (Exception ex)
        {
            LogError("ApplyEcoQoSToRenderers", ex);
        }
    }

    private async Task OnMaintenanceTickAsync()
    {
        StyleWebViewPopupWindows();
        ApplyEcoQoSToRenderers();

        bool dlChanged = false;
        lock (_downloadsLock)
        {
            foreach (var d in _downloads)
            {
                if (d.State == CoreWebView2DownloadState.InProgress && d.Operation != null &&
                    d.Operation.State != CoreWebView2DownloadState.InProgress)
                {
                    d.State = d.Operation.State;
                    d.BytesReceived = (long)d.Operation.BytesReceived;
                    if (d.State == CoreWebView2DownloadState.Interrupted)
                        d.InterruptReason = d.Operation.InterruptReason.ToString();
                    dlChanged = true;
                }
            }
        }
        if (dlChanged)
        {
            UpdateDownloadsButtonIndicator();
            if (_downloadsFlyout.Visible) RebuildDownloadsList();
        }

        int timeout = _settings.SuspendTimeoutSeconds;
        foreach (var tab in _tabs)
        {
            if (tab == _activeTab || tab == _splitTab || tab.WebView.CoreWebView2 == null)
                continue;

            tab.WebView.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;

            bool isRealtimeApp = tab.Url.Contains("discord.com", StringComparison.OrdinalIgnoreCase) ||
                                 tab.Url.Contains("web.telegram.org", StringComparison.OrdinalIgnoreCase);

            if (timeout > 0 && !tab.KeepAlive && !isRealtimeApp && !tab.IsSuspended && (DateTime.Now - tab.LastActive).TotalSeconds > timeout)
            {
                tab.WebView.Visible = false;
                if (await tab.WebView.CoreWebView2.TrySuspendAsync())
                {
                    tab.IsSuspended = true;
                    tab.Header.Invalidate();
                }
            }
        }

        long currentMb = UpdateRamCounter();

        if (_settings.RamThresholdMb > 0 && currentMb > _settings.RamThresholdMb)
        {
            var victim = _tabs
                .Where(t => t != _activeTab && t != _splitTab && !t.KeepAlive && !t.IsSuspended &&
                            !t.Url.Contains("discord.com", StringComparison.OrdinalIgnoreCase) &&
                            !t.Url.Contains("web.telegram.org", StringComparison.OrdinalIgnoreCase) &&
                            t.WebView.CoreWebView2 != null)
                .OrderBy(t => t.LastActive)
                .FirstOrDefault();

            if (victim != null)
            {
                victim.WebView.Visible = false;
                if (await victim.WebView.CoreWebView2!.TrySuspendAsync())
                {
                    victim.IsSuspended = true;
                    victim.Header.Invalidate();
                    UpdateRamCounter();
                }
            }
        }
    }

    private static long GetTaskManagerMemoryBytes(Process proc)
    {
        var counters = new PROCESS_MEMORY_COUNTERS_EX2 { cb = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX2>() };
        if (GetProcessMemoryInfo(proc.Handle, out counters, counters.cb))
            return (long)counters.PrivateWorkingSetSize;
        return proc.WorkingSet64;
    }

    private long UpdateRamCounter()
    {
        try
        {
            long totalBytes = GetTaskManagerMemoryBytes(Process.GetCurrentProcess());

            if (_sharedEnv != null)
            {
                foreach (var info in _sharedEnv.GetProcessInfos())
                {
                    try
                    {
                        using var p = Process.GetProcessById(info.ProcessId);
                        totalBytes += GetTaskManagerMemoryBytes(p);
                    }
                    catch (ArgumentException)
                    {
                        // Процесс успел завершиться между опросами — штатная ситуация
                    }
                    catch (Exception ex)
                    {
                        LogError($"UpdateRamCounter.Pid:{info.ProcessId}", ex);
                    }
                }
            }

            long mb = totalBytes / (1024 * 1024);
            _ramLabel.Text = $"RAM: {mb} МБ";
            _ramLabel.ForeColor = mb < 550
                ? Color.FromArgb(110, 215, 145)
                : (mb < 850 ? Color.FromArgb(240, 195, 90) : Color.FromArgb(240, 110, 110));
            return mb;
        }
        catch (Exception ex)
        {
            LogError("UpdateRamCounter", ex);
            return 0;
        }
    }

    private string GetSearchUrlPrefix() => _settings.SearchEngine switch
    {
        "google" => "https://www.google.com/search?q=",
        "yandex" => "https://ya.ru/search/?text=",
        "bing" => "https://www.bing.com/search?q=",
        _ => "https://duckduckgo.com/?q="
    };

    private async void NavigateTo(TabItem tab, string input)
    {
        input = input.Trim();
        if (input.Equals("about:settings", StringComparison.OrdinalIgnoreCase))
        {
            tab.Url = "about:settings";
            tab.Title = "Настройки";
            tab.Favicon?.Dispose();
            tab.Favicon = null;
            tab.Header.Invalidate();
            if (_activeTab == tab) _urlBox.Text = "about:settings";
            if (tab.WebView.CoreWebView2 != null)
                tab.WebView.NavigateToString(await GetSettingsHtmlAsync(tab.WebView.CoreWebView2));
            return;
        }

        if (input.Equals("about:history", StringComparison.OrdinalIgnoreCase))
        {
            tab.Url = "about:history";
            tab.Title = "История";
            tab.Favicon?.Dispose();
            tab.Favicon = null;
            tab.Header.Invalidate();
            if (_activeTab == tab) _urlBox.Text = "about:history";
            tab.WebView.NavigateToString(GetHistoryHtml());
            return;
        }

        if (string.IsNullOrEmpty(input) || input.Equals("about:newtab", StringComparison.OrdinalIgnoreCase))
        {
            tab.Url = "about:newtab";
            tab.Title = "Новая вкладка";
            tab.Favicon?.Dispose();
            tab.Favicon = null;
            tab.Header.Invalidate();
            if (_activeTab == tab) _urlBox.Text = "";
            if (tab.WebView.CoreWebView2 != null)
                tab.WebView.NavigateToString(GetNewTabHtml());
            return;
        }

        if (!input.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !input.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            input = input.Contains('.') && !input.Contains(' ')
                ? "https://" + input
                : GetSearchUrlPrefix() + Uri.EscapeDataString(input);
        }

        tab.Url = input;
        if (_activeTab == tab)
            _urlBox.Text = input;

        // FIX: Явная проверка CoreWebView2 != null и корректности URI перед навигацией (строка 3151)
        if (tab.WebView.CoreWebView2 != null)
        {
            tab.WebView.CoreWebView2.Navigate(input);
        }
        else if (Uri.TryCreate(input, UriKind.Absolute, out var targetUri))
        {
            tab.WebView.Source = targetUri;
        }
        else
        {
            LogError("NavigateTo", new UriFormatException($"Не удалось разобрать URL для навигации: {input}"));
        }
    }

    private string GetNewTabHtml()
    {
        string searchPrefix = GetSearchUrlPrefix();
        var tilesHtml = new StringBuilder();
        for (int i = 0; i < _config.SpeedDial.Count; i++)
        {
            var item = _config.SpeedDial[i];
            string safeTitle = WebUtility.HtmlEncode(item.Title);
            string safeUrl = WebUtility.HtmlEncode(item.Url);
            tilesHtml.Append($"""
            <div class="tile-wrap">
              <a class="tile" href="{safeUrl}">{safeTitle}</a>
              <div class="tile-actions">
                <button type="button" title="Изменить" onclick="event.stopPropagation(); window.chrome.webview.postMessage('edit_tile:{i}')">✎</button>
                <button type="button" title="Удалить" onclick="event.stopPropagation(); window.chrome.webview.postMessage('del_tile:{i}')">×</button>
              </div>
            </div>
            """);
        }

        return $$"""
        <!DOCTYPE html>
        <html lang="ru">
        <head>
        <meta charset="utf-8">
        <title>Новая вкладка</title>
        <style>
          * { box-sizing: border-box; font-family: 'Segoe UI', system-ui, sans-serif; }
          body {
            margin: 0; height: 100vh; display: flex; flex-direction: column;
            align-items: center; justify-content: center;
            background: #121316; color: #eceef2; user-select: none;
          }
          h1 { font-weight: 600; font-size: 26px; margin-bottom: 22px; letter-spacing: 0.5px; color: #9ea4b3; }
          form { width: 100%; max-width: 520px; margin-bottom: 34px; }
          input {
            width: 100%; padding: 14px 22px; border-radius: 999px;
            border: 1px solid #2e313a; background: #1b1c21; color: #fff;
            font-size: 15px; outline: none; transition: 0.15s;
          }
          input:focus { border-color: #6370f5; box-shadow: 0 0 0 3px rgba(99,112,245,0.18); }
          .grid { display: grid; grid-template-columns: repeat(3, 140px); gap: 12px; }
          .tile-wrap { position: relative; }
          .tile {
            display: flex; align-items: center; justify-content: center;
            height: 48px; padding: 0 14px; border-radius: 16px; background: #1b1c21;
            border: 1px solid #282a32; color: #d5d8e2; text-decoration: none;
            font-size: 14px; font-weight: 500; transition: 0.15s;
            overflow: hidden; text-overflow: ellipsis; white-space: nowrap;
          }
          .tile-wrap:hover .tile { background: #262830; border-color: #6370f5; color: #fff; transform: translateY(-1px); }
          .tile-actions {
            position: absolute; top: 4px; right: 6px; display: none; gap: 3px;
          }
          .tile-wrap:hover .tile-actions { display: flex; }
          .tile-actions button {
            width: 18px; height: 18px; border: none; border-radius: 50%;
            background: #323540; color: #cfd3df; font-size: 11px; line-height: 1;
            cursor: pointer; padding: 0; display: flex; align-items: center; justify-content: center;
          }
          .tile-actions button:hover { background: #6370f5; color: #fff; }
          .add-tile {
            height: 48px; border-radius: 16px; background: #16171b;
            border: 1px dashed #343846; color: #8c92a4; font-size: 20px;
            cursor: pointer; transition: 0.15s; display: flex; align-items: center; justify-content: center;
          }
          .add-tile:hover { border-color: #6370f5; color: #fff; background: #1f2128; }
          .ver { position: fixed; bottom: 12px; right: 16px; font-size: 12px; color: #4e5363; }
        </style>
        </head>
        <body>
          <h1>LiteBrowser</h1>
          <form onsubmit="event.preventDefault(); const q = document.getElementById('q').value.trim(); if(q) location.href = q.includes('.') && !q.includes(' ') ? (q.startsWith('http') ? q : 'https://' + q) : '{{searchPrefix}}' + encodeURIComponent(q);">
            <input id="q" type="text" placeholder="Поиск или ввод адреса..." autofocus>
          </form>
          <div class="grid">
            {{tilesHtml}}
            <button type="button" class="add-tile" title="Добавить сайт" onclick="window.chrome.webview.postMessage('add_tile')">+</button>
          </div>
          <div class="ver">v{{CurrentVersion}}</div>
        </body>
        </html>
        """;
    }

    private string GetHistoryHtml()
    {
        var itemsHtml = new StringBuilder();
        if (File.Exists(_historyPath))
        {
            try
            {
                var lines = File.ReadLines(_historyPath).Reverse().Take(250);
                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    HistoryEntry? item = null;
                    try { item = JsonSerializer.Deserialize<HistoryEntry>(line); }
                    catch (Exception lineEx) { LogError("GetHistoryHtml.ParseLine", lineEx); }

                    if (item == null || string.IsNullOrWhiteSpace(item.Url)) continue;
                    string safeTitle = WebUtility.HtmlEncode(item.Title);
                    string safeUrl = WebUtility.HtmlEncode(item.Url);
                    string safeTime = WebUtility.HtmlEncode(item.Time);
                    itemsHtml.Append($"""
                    <a class="item" href="{safeUrl}" data-search="{safeTitle.ToLowerInvariant()} {safeUrl.ToLowerInvariant()}">
                      <div class="meta">
                        <div class="t">{safeTitle}</div>
                        <div class="u">{safeUrl}</div>
                      </div>
                      <div class="time">{safeTime}</div>
                    </a>
                    """);
                }
            }
            catch (Exception ex)
            {
                LogError("GetHistoryHtml", ex);
            }
        }

        if (itemsHtml.Length == 0)
            itemsHtml.Append("<div class='empty'>История посещений пуста</div>");

        return $$"""
        <!DOCTYPE html>
        <html lang="ru">
        <head>
        <meta charset="utf-8">
        <title>История — LiteBrowser</title>
        <style>
          * { box-sizing: border-box; font-family: 'Segoe UI', system-ui, sans-serif; }
          body { margin: 0; padding: 36px 20px; background: #121316; color: #eceef2; display: flex; justify-content: center; }
          .wrap { width: 100%; max-width: 720px; }
          .top { display: flex; justify-content: space-between; align-items: center; margin-bottom: 18px; gap: 12px; }
          h1 { font-size: 22px; font-weight: 600; margin: 0; }
          input {
            flex: 1; max-width: 340px; padding: 9px 16px; border-radius: 999px;
            border: 1px solid #323540; background: #1b1c20; color: #fff; font-size: 13px; outline: none;
          }
          input:focus { border-color: #6370f5; }
          button {
            background: #272932; color: #eceef2; border: 1px solid #383b47;
            border-radius: 999px; padding: 8px 16px; font-size: 13px; cursor: pointer;
          }
          button:hover { border-color: #e05252; color: #ff8080; }
          .list { background: #1b1c20; border: 1px solid #2b2d35; border-radius: 16px; overflow: hidden; }
          .item {
            display: flex; justify-content: space-between; align-items: center; gap: 16px;
            padding: 12px 18px; border-top: 1px solid #25272f; text-decoration: none; color: inherit;
          }
          .item:first-child { border-top: none; }
          .item:hover { background: #24262e; }
          .meta { min-width: 0; flex: 1; }
          .t { font-size: 14px; font-weight: 500; color: #eceef2; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
          .u { font-size: 12px; color: #7e8496; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; margin-top: 2px; }
          .time { font-size: 12px; color: #6e7485; white-space: nowrap; }
          .empty { padding: 48px; text-align: center; color: #8c92a4; font-size: 14px; }
        </style>
        </head>
        <body>
          <div class="wrap">
            <div class="top">
              <h1>История</h1>
              <input type="text" placeholder="Поиск по истории..." oninput="const q=this.value.toLowerCase(); document.querySelectorAll('.item').forEach(el => el.style.display = el.dataset.search.includes(q) ? 'flex' : 'none');">
              <button onclick="window.chrome.webview.postMessage('clear_history')">Очистить историю</button>
            </div>
            <div class="list">{{itemsHtml}}</div>
          </div>
        </body>
        </html>
        """;
    }

    private async Task<string> GetSettingsHtmlAsync(CoreWebView2 core)
    {
        string selDdg = _settings.SearchEngine == "duckduckgo" ? "selected" : "";
        string selGoogle = _settings.SearchEngine == "google" ? "selected" : "";
        string selYandex = _settings.SearchEngine == "yandex" ? "selected" : "";
        string selBing = _settings.SearchEngine == "bing" ? "selected" : "";

        string sus10 = _settings.SuspendTimeoutSeconds == 10 ? "selected" : "";
        string sus20 = _settings.SuspendTimeoutSeconds == 20 ? "selected" : "";
        string sus60 = _settings.SuspendTimeoutSeconds == 60 ? "selected" : "";
        string sus0 = _settings.SuspendTimeoutSeconds == 0 ? "selected" : "";

        string ram500 = _settings.RamThresholdMb == 500 ? "selected" : "";
        string ram650 = _settings.RamThresholdMb == 650 ? "selected" : "";
        string ram850 = _settings.RamThresholdMb == 850 ? "selected" : "";
        string ram0 = _settings.RamThresholdMb == 0 ? "selected" : "";

        string lim1 = _settings.RendererProcessLimit == 1 ? "selected" : "";
        string lim2 = _settings.RendererProcessLimit == 2 ? "selected" : "";
        string lim4 = _settings.RendererProcessLimit == 4 ? "selected" : "";

        string pmDirect = _settings.ProxyMode == "direct" ? "selected" : "";
        string pmProxy = _settings.ProxyMode == "proxy" ? "selected" : "";

        string ppHapp = _settings.ProxyPreset == "happ" ? "selected" : "";
        string ppIncy = _settings.ProxyPreset == "incy" ? "selected" : "";
        string ppCustom = _settings.ProxyPreset == "custom" ? "selected" : "";

        string prAll = _settings.ProxyRoutingMode == "all" ? "selected" : "";
        string prExclude = _settings.ProxyRoutingMode == "exclude" ? "selected" : "";
        string prInclude = _settings.ProxyRoutingMode == "include" ? "selected" : "";

        string proxyPanelDisplay = _settings.ProxyMode == "proxy" ? "block" : "none";
        string customAddrDisplay = _settings.ProxyPreset == "custom" ? "inline-block" : "none";
        string fallbackAddrDisplay = _settings.ProxyPreset != "custom" ? "flex" : "none";
        string domainsBoxDisplay = _settings.ProxyRoutingMode == "all" ? "none" : "block";
        string domainsLabel = _settings.ProxyRoutingMode == "include"
            ? "Сайты, которые пойдут ЧЕРЕЗ ВПН (остальные — напрямую):"
            : "Сайты-исключения, которые пойдут НАПРЯМУЮ (остальные — через ВПН):";

        string safeProxyAddr = WebUtility.HtmlEncode(_settings.ProxyAddress ?? "http://127.0.0.1:10809");
        string safeFallbackAddr = WebUtility.HtmlEncode(_settings.FallbackProxyAddress ?? "http://127.0.0.1:10809");
        string safeProxyDomains = WebUtility.HtmlEncode(_settings.ProxyDomains ?? "");

        string adChecked = _settings.AdBlockEnabled ? "checked" : "";
        string ecoChecked = _settings.EcoMode ? "checked" : "";
        string gpuChecked = _settings.LowGpuMode ? "checked" : "";
        string sesChecked = _settings.RestoreSession ? "checked" : "";
        string bmChecked = _settings.ShowBookmarksBar ? "checked" : "";
        string safeDataDir = WebUtility.HtmlEncode(_dataDir);
        string safeAssemblyKey = WebUtility.HtmlEncode(_settings.AssemblyAIKey ?? "");

        var extListHtml = new StringBuilder();
        try
        {
            var exts = await core.Profile.GetBrowserExtensionsAsync();
            if (exts.Count == 0)
            {
                extListHtml.Append("<div class='desc' style='padding:6px 0;'>Установленных расширений пока нет</div>");
            }
            else
            {
                foreach (var ext in exts)
                {
                    string safeName = WebUtility.HtmlEncode(ext.Name);
                    string safeId = WebUtility.HtmlEncode(ext.Id);
                    extListHtml.Append($"""
                    <div class="row">
                      <div>
                        <div class="title">{safeName}</div>
                        <div class="desc">ID: {safeId}</div>
                      </div>
                      <button class="btn" onclick="window.chrome.webview.postMessage('remove_ext:{safeId}')">Удалить</button>
                    </div>
                    """);
                }
            }
        }
        catch (Exception ex)
        {
            LogError("GetSettingsHtmlAsync.Extensions", ex);
        }

        return $$"""
        <!DOCTYPE html>
        <html lang="ru">
        <head>
        <meta charset="utf-8">
        <title>Настройки — LiteBrowser</title>
        <style>
          * { box-sizing: border-box; font-family: 'Segoe UI', system-ui, sans-serif; }
          body { margin: 0; padding: 0; background: #121316; color: #eceef2; display: flex; height: 100vh; overflow: hidden; }
          
          .sidebar {
            width: 240px;
            background: #1b1c20;
            border-right: 1px solid #2b2d35;
            display: flex;
            flex-direction: column;
            padding: 20px 0;
            flex-shrink: 0;
          }
          
          .sidebar-title {
            padding: 0 20px 20px;
            font-size: 18px;
            font-weight: 600;
            color: #eceef2;
            border-bottom: 1px solid #2b2d35;
            margin-bottom: 8px;
          }
          
          .nav-item {
            padding: 12px 20px;
            cursor: pointer;
            color: #8c92a4;
            font-size: 14px;
            transition: 0.15s;
            border-left: 3px solid transparent;
          }
          
          .nav-item:hover { color: #eceef2; background: #25272f; }
          .nav-item.active { color: #6370f5; background: #25272f; border-left-color: #6370f5; font-weight: 500; }
          
          .content {
            flex: 1;
            padding: 32px 40px;
            overflow-y: auto;
            max-width: 800px;
          }
          
          .section { display: none; }
          .section.active { display: block; }
          
          h1 { font-size: 24px; font-weight: 600; margin: 0 0 24px 0; }
          .card { background: #1b1c20; border: 1px solid #2b2d35; border-radius: 16px; padding: 20px 24px; margin-bottom: 20px; }
          .card h2 { font-size: 13px; font-weight: 600; color: #9aa0b0; text-transform: uppercase; letter-spacing: 0.5px; margin: 0 0 16px 0; }
          .row { display: flex; align-items: center; justify-content: space-between; padding: 12px 0; border-top: 1px solid #25272f; gap: 20px; }
          .row:first-of-type { border-top: none; padding-top: 0; }
          .row:last-of-type { padding-bottom: 0; }
          .col { display: flex; flex-direction: column; padding: 12px 0; border-top: 1px solid #25272f; gap: 8px; }
          .title { font-size: 14px; font-weight: 500; color: #eceef2; }
          .desc { font-size: 12px; color: #8c92a4; margin-top: 2px; line-height: 1.4; }
          select, button.btn {
            background: #272932; color: #eceef2; border: 1px solid #383b47;
            border-radius: 999px; padding: 8px 16px; font-size: 13px; cursor: pointer; outline: none; white-space: nowrap; flex-shrink: 0;
          }
          select:hover, button.btn:hover { border-color: #6370f5; }
          input.txt {
            background: #141519; color: #eceef2; border: 1px solid #343742;
            border-radius: 999px; padding: 8px 14px; font-size: 13px; outline: none; width: 220px;
          }
          input.txt:focus, textarea:focus { border-color: #6370f5; }
          textarea {
            width: 100%; min-height: 80px; resize: vertical;
            background: #141519; color: #eceef2; border: 1px solid #343742;
            border-radius: 12px; padding: 12px; font-size: 13px; outline: none;
            font-family: Consolas, 'Segoe UI', monospace;
          }
          button.primary { background: #6370f5; border-color: #6370f5; color: #fff; font-weight: 500; }
          button.primary:hover { background: #525fe0; }
          .badge { display: inline-block; padding: 4px 12px; border-radius: 999px; background: rgba(110, 215, 145, 0.14); color: #6ed791; font-size: 12px; font-weight: 600; }
          input[type="checkbox"] { width: 18px; height: 18px; accent-color: #6370f5; cursor: pointer; }
        </style>
        </head>
        <body>
          <div class="sidebar">
            <div class="sidebar-title">Настройки</div>
            <div class="nav-item active" data-section="general" onclick="showSection('general')">🏠 Общее</div>
            <div class="nav-item" data-section="search" onclick="showSection('search')">🔍 Поиск</div>
            <div class="nav-item" data-section="optimization" onclick="showSection('optimization')">⚡ Оптимизация</div>
            <div class="nav-item" data-section="vpn" onclick="showSection('vpn')">🌐 ВПН и прокси</div>
            <div class="nav-item" data-section="interface" onclick="showSection('interface')">🎨 Интерфейс</div>
            <div class="nav-item" data-section="extensions" onclick="showSection('extensions')">🧩 Расширения</div>
            <div class="nav-item" data-section="data" onclick="showSection('data')">💾 Данные</div>
          </div>

          <div class="content">
            <!-- Общее -->
            <div id="section-general" class="section active">
              <h1>Общее</h1>
              <div class="card">
                <h2>О браузере</h2>
                <div class="row">
                  <div>
                    <div class="title">Текущая версия: <span class="badge">v{{CurrentVersion}}</span></div>
                    <div class="desc">Движок: Microsoft Edge WebView2 (.NET 8)</div>
                  </div>
                  <div style="display:flex; gap:8px;">
                    <button class="btn primary" onclick="window.chrome.webview.postMessage('check_updates')">Проверить обновления</button>
                    <a href="https://github.com/pupsikozz03-dot/LiteBrowser" style="text-decoration:none;"><button type="button" class="btn">GitHub</button></a>
                  </div>
                </div>
              </div>
            </div>

            <!-- Поиск -->
            <div id="section-search" class="section">
              <h1>Поисковая система</h1>
              <div class="card">
                <div class="row">
                  <div>
                    <div class="title">Поисковик по умолчанию</div>
                    <div class="desc">Используется в адресной строке и на стартовой странице</div>
                  </div>
                  <select onchange="window.chrome.webview.postMessage('set_search:' + this.value)">
                    <option value="duckduckgo" {{selDdg}}>DuckDuckGo</option>
                    <option value="google" {{selGoogle}}>Google</option>
                    <option value="yandex" {{selYandex}}>Яндекс</option>
                    <option value="bing" {{selBing}}>Bing</option>
                  </select>
                </div>
              </div>
            </div>

            <!-- Оптимизация -->
            <div id="section-optimization" class="section">
              <h1>Оптимизация и память</h1>
              <div class="card">
                <h2>Жёсткая оптимизация</h2>
                <div class="row">
                  <div>
                    <div class="title">Блокировщик рекламы и трекеров</div>
                    <div class="desc">Режет рекламные скрипты до загрузки — экономит 15–30% ОЗУ (заблокировано: {{_blockedRequestsCount}})</div>
                  </div>
                  <input type="checkbox" {{adChecked}} onchange="window.chrome.webview.postMessage('set_adblock:' + (this.checked ? '1' : '0'))">
                </div>
                <div class="row">
                  <div>
                    <div class="title">Автозаморозка фоновых вкладок</div>
                    <div class="desc">Выгружает неактивные вкладки из ОЗУ (закреплённые вкладки не трогает)</div>
                  </div>
                  <select onchange="window.chrome.webview.postMessage('set_suspend:' + this.value)">
                    <option value="10" {{sus10}}>Через 10 сек</option>
                    <option value="20" {{sus20}}>Через 20 сек (рекомендуется)</option>
                    <option value="60" {{sus60}}>Через 60 сек</option>
                    <option value="0" {{sus0}}>Отключить</option>
                  </select>
                </div>
                <div class="row">
                  <div>
                    <div class="title">Порог автозаморозки по ОЗУ</div>
                    <div class="desc">Принудительно усыпляет самую старую вкладку при превышении лимита памяти</div>
                  </div>
                  <select onchange="window.chrome.webview.postMessage('set_ramlimit:' + this.value)">
                    <option value="500" {{ram500}}>500 МБ (жёсткий режим)</option>
                    <option value="650" {{ram650}}>650 МБ (баланс)</option>
                    <option value="850" {{ram850}}>850 МБ</option>
                    <option value="0" {{ram0}}>Без порога</option>
                  </select>
                </div>
                <div class="row">
                  <div>
                    <div class="title">Ультра-экономия CPU и GPU (Eco-режим)</div>
                    <div class="desc">Снижает FPS в простое, убирает бесконечные анимации и включает Windows EcoQoS (0.1–0.5% нагрузки)</div>
                  </div>
                  <input type="checkbox" {{ecoChecked}} onchange="window.chrome.webview.postMessage('set_ecomode:' + (this.checked ? '1' : '0'))">
                </div>
                <div class="row">
                  <div>
                    <div class="title">Полное отключение видеокарты (Software Render)</div>
                    <div class="desc">Отключает GPU полностью, но переносит нагрузку на процессор (применится после перезапуска)</div>
                  </div>
                  <input type="checkbox" {{gpuChecked}} onchange="window.chrome.webview.postMessage('set_lowgpu:' + (this.checked ? '1' : '0'))">
                </div>
                <div class="row">
                  <div>
                    <div class="title">Лимит процессов рендерера</div>
                    <div class="desc">Меньше процессов = ниже расход ОЗУ (применится после перезапуска)</div>
                  </div>
                  <select onchange="window.chrome.webview.postMessage('set_proclimit:' + this.value)">
                    <option value="1" {{lim1}}>1 процесс (макс. экономия)</option>
                    <option value="2" {{lim2}}>2 процесса (баланс)</option>
                    <option value="4" {{lim4}}>4 процесса</option>
                  </select>
                </div>
                <div class="row">
                  <div>
                    <div class="title">Ручная очистка памяти</div>
                    <div class="desc">Принудительно перевести все фоновые вкладки в спящий режим</div>
                  </div>
                  <button class="btn" onclick="window.chrome.webview.postMessage('freeze_now')">Заморозить сейчас</button>
                </div>
              </div>
            </div>

            <!-- ВПН и прокси -->
            <div id="section-vpn" class="section">
              <h1>ВПН и прокси</h1>
              <div class="card">
                <h2>Раздельное туннелирование</h2>
                <div class="row">
                  <div>
                    <div class="title">Режим подключения сайтов</div>
                    <div class="desc">Напрямую через провайдера или через локальный клиент (Happ, Incy и др.)</div>
                  </div>
                  <select id="proxyMode" onchange="onProxyUiChange()">
                    <option value="direct" {{pmDirect}}>Напрямую (через провайдера)</option>
                    <option value="proxy" {{pmProxy}}>Через прокси / ВПН</option>
                  </select>
                </div>

                <div id="proxyDetails" style="display:{{proxyPanelDisplay}};">
                  <div class="row">
                    <div>
                      <div class="title">Клиент прокси</div>
                      <div class="desc">Для Happ и Incy порт определяется автоматически из системы</div>
                    </div>
                    <div style="display:flex; gap:8px; align-items:center; flex-shrink:0;">
                      <select id="proxyPreset" onchange="onPresetChange()">
                        <option value="happ" {{ppHapp}}>Happ</option>
                        <option value="incy" {{ppIncy}}>Incy</option>
                        <option value="custom" {{ppCustom}}>Свой прокси</option>
                      </select>
                      <input id="proxyAddress" class="txt" style="display:{{customAddrDisplay}}; width:195px;" type="text" value="{{safeProxyAddr}}" placeholder="http://127.0.0.1:10809">
                    </div>
                  </div>

                  <div id="fallbackRow" class="row" style="display:{{fallbackAddrDisplay}};">
                    <div>
                      <div class="title">Резервный локальный адрес (Fallback)</div>
                      <div class="desc">Используется, если клиент не прописал системный прокси в Windows</div>
                    </div>
                    <input id="fallbackProxyAddress" class="txt" style="width:205px;" type="text" value="{{safeFallbackAddr}}" placeholder="http://127.0.0.1:10809">
                  </div>

                  <div class="row">
                    <div>
                      <div class="title">Правило для сайтов</div>
                      <div class="desc">Какие сайты пускать через ВПН, а какие оставлять напрямую</div>
                    </div>
                    <select id="proxyRouting" onchange="onProxyUiChange()">
                      <option value="all" {{prAll}}>Все сайты через ВПН</option>
                      <option value="exclude" {{prExclude}}>Все, КРОМЕ списка (Исключения)</option>
                      <option value="include" {{prInclude}}>ТОЛЬКО сайты из списка (Включения)</option>
                    </select>
                  </div>

                  <div id="domainsWrap" class="col" style="display:{{domainsBoxDisplay}};">
                    <div id="domainsTitle" class="desc" style="color:#cfd3df;">{{domainsLabel}}</div>
                    <textarea id="proxyDomains" placeholder="youtube.com&#10;discord.com&#10;chatgpt.com">{{safeProxyDomains}}</textarea>
                  </div>
                </div>

                <div class="row">
                  <div class="desc" id="proxyHint">Изменения сети применяются после перезапуска браузера (вкладки сохранятся)</div>
                  <button class="btn primary" onclick="applyProxySettings(true)">Применить и перезапустить</button>
                </div>
              </div>
            </div>

            <!-- Интерфейс -->
            <div id="section-interface" class="section">
              <h1>Интерфейс</h1>
              <div class="card">
                <h2>Вкладки и панель закладок</h2>
                <div class="row">
                  <div>
                    <div class="title">Восстанавливать вкладки при запуске</div>
                    <div class="desc">Фоновые вкладки восстанавливаются в спящем режиме (0 МБ до клика)</div>
                  </div>
                  <input type="checkbox" {{sesChecked}} onchange="window.chrome.webview.postMessage('set_session:' + (this.checked ? '1' : '0'))">
                </div>
                <div class="row">
                  <div>
                    <div class="title">Показывать панель закладок</div>
                    <div class="desc">Отображает быстрые ссылки под адресной строкой</div>
                  </div>
                  <input type="checkbox" {{bmChecked}} onchange="window.chrome.webview.postMessage('set_bookmarks:' + (this.checked ? '1' : '0'))">
                </div>
                <div class="row">
                  <div>
                    <div class="title">Разрешения сайтов</div>
                    <div class="desc">Сбросить выданные разрешения на микрофон, камеру и геолокацию</div>
                  </div>
                  <button class="btn" onclick="window.chrome.webview.postMessage('reset_permissions')">Сбросить разрешения</button>
                </div>
              </div>
              <div class="card">
                <h2>Кастомизация</h2>
                <div class="row">
                  <div>
                    <div class="title">Цвет акцента</div>
                    <div class="desc">Основной цвет кнопок и активных элементов</div>
                  </div>
                  <select onchange="window.chrome.webview.postMessage('set_accent:' + this.value)">
                    <option value="blue">Синий</option>
                    <option value="purple">Фиолетовый</option>
                    <option value="green">Зелёный</option>
                    <option value="orange">Оранжевый</option>
                    <option value="red">Красный</option>
                  </select>
                </div>
                <div class="row">
                  <div>
                    <div class="title">Размер шрифта</div>
                    <div class="desc">Базовый размер текста в интерфейсе</div>
                  </div>
                  <select onchange="window.chrome.webview.postMessage('set_fontsize:' + this.value)">
                    <option value="12">Мелкий (12px)</option>
                    <option value="14">Обычный (14px)</option>
                    <option value="16">Крупный (16px)</option>
                  </select>
                </div>
              </div>
            </div>

            <!-- Расширения -->
            <div id="section-extensions" class="section">
              <h1>Расширения</h1>
              <div class="card">
                <h2>Установленные расширения</h2>
                {{extListHtml}}
                <div class="row">
                  <div>
                    <div class="title">Добавить распакованное расширение</div>
                    <div class="desc">Укажите папку с файлом manifest.json</div>
                  </div>
                  <div style="display:flex; gap:8px;">
                    <button class="btn primary" onclick="window.chrome.webview.postMessage('install_ext')">Установить из папки</button>
                    <button class="btn" onclick="window.chrome.webview.postMessage('open_ext_folder')">Папка extensions</button>
                  </div>
                </div>
              </div>
            </div>

            <!-- Данные -->
            <div id="section-data" class="section">
              <h1>Данные профиля</h1>
              <div class="card">
                <h2>Хранилище</h2>
                <div class="row">
                  <div>
                    <div class="title">Директория профиля, истории и blocklist.txt</div>
                    <div class="desc">{{safeDataDir}}</div>
                  </div>
                  <button class="btn" onclick="window.chrome.webview.postMessage('open_data_folder')">Открыть папку</button>
                </div>
                <div class="row">
                  <div>
                    <div class="title">Очистить дисковый кэш</div>
                    <div class="desc">Освобождает место на диске без выхода из аккаунтов</div>
                  </div>
                  <button class="btn" onclick="window.chrome.webview.postMessage('clear_cache')">Очистить кэш</button>
                </div>
              </div>
            </div>
          </div>

          <script>
            function showSection(sectionId) {
              document.querySelectorAll('.section').forEach(s => s.classList.remove('active'));
              document.querySelectorAll('.nav-item').forEach(n => n.classList.remove('active'));
              document.getElementById('section-' + sectionId).classList.add('active');
              document.querySelector('.nav-item[data-section="' + sectionId + '"]').classList.add('active');
            }

            function onPresetChange() {
              const p = document.getElementById('proxyPreset').value;
              const addr = document.getElementById('proxyAddress');
              const fbRow = document.getElementById('fallbackRow');
              addr.style.display = p === 'custom' ? 'inline-block' : 'none';
              fbRow.style.display = p !== 'custom' ? 'flex' : 'none';
              applyProxySettings(false);
            }

            function onProxyUiChange() {
              const mode = document.getElementById('proxyMode').value;
              const route = document.getElementById('proxyRouting').value;
              document.getElementById('proxyDetails').style.display = mode === 'proxy' ? 'block' : 'none';
              document.getElementById('domainsWrap').style.display = (mode === 'proxy' && route !== 'all') ? 'block' : 'none';
              document.getElementById('domainsTitle').textContent = route === 'include'
                ? 'Сайты, которые пойдут ЧЕРЕЗ ВПН (остальные — напрямую):'
                : 'Сайты-исключения, которые пойдут НАПРЯМУЮ (остальные — через ВПН):';
              applyProxySettings(false);
            }

            function applyProxySettings(restart) {
              const data = {
                ProxyMode: document.getElementById('proxyMode').value,
                ProxyPreset: document.getElementById('proxyPreset').value,
                ProxyAddress: document.getElementById('proxyAddress').value,
                FallbackProxyAddress: document.getElementById('fallbackProxyAddress').value,
                ProxyRoutingMode: document.getElementById('proxyRouting').value,
                ProxyDomains: document.getElementById('proxyDomains').value,
                Restart: restart
              };
              window.chrome.webview.postMessage('save_proxy:' + JSON.stringify(data));
            }

            function saveAssemblyKey() {
              const key = document.getElementById('assemblyKey').value.trim();
              window.chrome.webview.postMessage('set_assemblykey:' + encodeURIComponent(key));
            }
          </script>
        </body>
        </html>
        """;
    }

    private RoundedButton CreateWindowControlButton(string iconName, bool isClose, Action onClick)
    {
        var btn = new RoundedButton
        {
            IconName = iconName,
            Width = 40,
            Height = 28,
            CornerRadius = 9,
            ParentBgColor = BgWindow,
            NormalBackColor = BgWindow,
            HoverBackColor = isClose ? Color.FromArgb(225, 32, 48) : BgTabHover,
            PressedBackColor = isClose ? Color.FromArgb(190, 24, 38) : BgTabActive,
            ForeColor = TextMuted,
            TabStop = false
        };
        btn.MouseEnter += (_, _) => btn.ForeColor = Color.White;
        btn.MouseLeave += (_, _) => btn.ForeColor = TextMuted;
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private RoundedButton CreateNavButton(string iconName, Action onClick)
    {
        var btn = new RoundedButton
        {
            IconName = iconName,
            Dock = DockStyle.Left,
            Width = 30,
            CornerRadius = 9,
            ParentBgColor = BgToolbar,
            NormalBackColor = BgToolbar,
            HoverBackColor = BgTabHover,
            PressedBackColor = BgTabActive,
            ForeColor = TextMuted
        };
        btn.MouseEnter += (_, _) => btn.ForeColor = TextPrimary;
        btn.MouseLeave += (_, _) => btn.ForeColor = TextMuted;
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static Control CreateSpacer(int width) => new Panel { Dock = DockStyle.Left, Width = width, BackColor = BgToolbar };
    private static Control CreateSpacerRight(int width) => new Panel { Dock = DockStyle.Right, Width = width, BackColor = BgToolbar };
}

public sealed class TabHeaderControl : Control
{
    private readonly TabItem _tab;
    private bool _hovered;
    private bool _closeHovered;
    private bool _isDragging;
    private int _dragStartX;
    private int _dragThreshold = 20; // Порог для начала drag

    public bool IsActive { get; set; }
    public event EventHandler? TabSelected;
    public event EventHandler? TabCloseRequested;
    public event EventHandler<Point>? TabContextRequested;
    public event EventHandler<int>? TabReorderRequested; // Для изменения порядка

    public TabHeaderControl(TabItem tab)
    {
        _tab = tab;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
    }

    private Rectangle CloseButtonRect => new(Width - 24, (Height - 16) / 2, 16, 16);

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; _closeHovered = false; Invalidate(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && !CloseButtonRect.Contains(e.Location))
        {
            _isDragging = true;
            _dragStartX = e.X;
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool overClose = CloseButtonRect.Contains(e.Location);
        if (overClose != _closeHovered)
        {
            _closeHovered = overClose;
            Invalidate();
        }

        if (_isDragging && e.Button == MouseButtons.Left)
        {
            int deltaX = e.X - _dragStartX;
            if (Math.Abs(deltaX) > _dragThreshold)
            {
                // Триггер reorder
                int direction = deltaX > 0 ? 1 : -1;
                TabReorderRequested?.Invoke(this, direction);
                _isDragging = false;
            }
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _isDragging = false;
        if (e.Button == MouseButtons.Middle)
        {
            TabCloseRequested?.Invoke(this, EventArgs.Empty);
        }
        else if (e.Button == MouseButtons.Left)
        {
            if (CloseButtonRect.Contains(e.Location))
                TabCloseRequested?.Invoke(this, EventArgs.Empty);
            else
                TabSelected?.Invoke(this, EventArgs.Empty);
        }
        else if (e.Button == MouseButtons.Right)
        {
            TabContextRequested?.Invoke(this, e.Location);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(MainForm.BgWindow);

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Color fill = IsActive ? MainForm.BgTabActive : (_hovered ? MainForm.BgTabHover : MainForm.BgWindow);

        UiShape.FillRounded(g, fill, rect, 11f);
        if (IsActive)
            UiShape.DrawRounded(g, Color.FromArgb(65, 68, 78), 1f, rect, 11f);

        int textLeft = 10;

        if (_tab.Favicon != null)
        {
            g.DrawImage(_tab.Favicon, new Rectangle(9, (Height - 15) / 2, 15, 15));
            textLeft = 29;
        }
        else
        {
            using var dotBrush = new SolidBrush(_tab.IsSuspended ? MainForm.TextMuted : MainForm.AccentColor);
            g.FillEllipse(dotBrush, 11, (Height - 8) / 2, 8, 8);
            textLeft = 24;
        }

        string prefix = (_tab.KeepAlive ? "📌 " : "") + (_tab.IsSuspended ? "💤 " : "") + (_tab.IsMuted ? "🔇 " : "");
        string display = prefix + _tab.Title;

        var textRect = new Rectangle(textLeft, 0, Width - textLeft - 26, Height);
        TextRenderer.DrawText(
            g,
            display,
            new Font("Segoe UI", 8.75f),
            textRect,
            IsActive ? Color.White : (_tab.IsSuspended ? Color.FromArgb(115, 120, 132) : MainForm.TextMuted),
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
        );

        if (IsActive || _hovered)
        {
            var closeRect = CloseButtonRect;
            if (_closeHovered)
            {
                using var hoverBrush = new SolidBrush(Color.FromArgb(85, 88, 100));
                g.FillEllipse(hoverBrush, closeRect);
            }
            float ccx = closeRect.X + closeRect.Width / 2f;
            float ccy = closeRect.Y + closeRect.Height / 2f;
            using var xPen = new Pen(_closeHovered ? Color.White : MainForm.TextMuted, 1.45f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawLine(xPen, ccx - 3.0f, ccy - 3.0f, ccx + 3.0f, ccy + 3.0f);
            g.DrawLine(xPen, ccx + 3.0f, ccy - 3.0f, ccx - 3.0f, ccy + 3.0f);
        }
    }
}

public class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new DarkColorTable()) { }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (e.Item.Selected && e.Item.Enabled)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new RectangleF(4f, 1f, e.Item.Width - 8f, e.Item.Height - 2f);
            UiShape.FillRounded(e.Graphics, Color.FromArgb(52, 55, 64), rect, 7f);
        }
        else
        {
            base.OnRenderMenuItemBackground(e);
        }
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? MainForm.TextPrimary : MainForm.TextMuted;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        int y = e.Item.Height / 2;
        using var pen = new Pen(Color.FromArgb(52, 54, 62));
        e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
    }
}

public class DarkColorTable : ProfessionalColorTable
{
    public override Color MenuItemSelected => Color.FromArgb(52, 55, 64);
    public override Color MenuItemBorder => Color.Transparent;
    public override Color MenuBorder => Color.FromArgb(55, 58, 68);
    public override Color ToolStripDropDownBackground => Color.FromArgb(32, 33, 38);
    public override Color ImageMarginGradientBegin => Color.FromArgb(32, 33, 38);
    public override Color ImageMarginGradientMiddle => Color.FromArgb(32, 33, 38);
    public override Color ImageMarginGradientEnd => Color.FromArgb(32, 33, 38);
}
