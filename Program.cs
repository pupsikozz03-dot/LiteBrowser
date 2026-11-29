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
using System.Text;
using System.Text.Json;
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

public class DownloadEntry
{
    public string FileName { get; set; } = "";
    public string FilePath { get; set; } = "";
    public long BytesReceived { get; set; }
    public long TotalBytes { get; set; }
    public CoreWebView2DownloadState State { get; set; } = CoreWebView2DownloadState.InProgress;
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
    public bool KeepAlive { get; set; }
    public bool IsMuted { get; set; }
}

public class MainForm : Form
{
    public const string CurrentVersion = "1.4";
    private const string GitHubLatestReleaseApi = "https://api.github.com/repos/pupsikozz03-dot/LiteBrowser/releases/latest";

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

    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 0x2;
    private const int WM_NCHITTEST = 0x84;
    private const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;

    private readonly Panel _tabStrip;
    private readonly Panel _winControlsPanel;
    private readonly Button _maxBtn;
    private readonly Button _addTabBtn;
    private readonly Panel _bookmarkBar;
    private readonly TextBox _urlBox;
    private readonly Button _updateBtn;
    private readonly Button _downloadsBtn;
    private readonly Label _ramLabel;
    private readonly Panel _contentPanel;
    private readonly Panel _splitDivider;

    private readonly Panel _downloadsFlyout;
    private readonly FlowLayoutPanel _downloadsListPanel;
    private readonly List<DownloadEntry> _downloads = new();

    private readonly List<TabItem> _tabs = new();
    private BrowserLinksConfig _config = new();
    private readonly string _dataDir;
    private readonly string _configPath;

    private TabItem? _activeTab;
    private TabItem? _splitTab;
    private CoreWebView2Environment? _sharedEnv;
    private readonly System.Windows.Forms.Timer _gcTimer;

    private string? _latestVersionTag;
    private string? _latestNotes;
    private string? _latestAssetUrl;
    private string? _latestAssetName;
    private string? _latestReleasePageUrl;
    private bool _isUpdating;

    public static readonly Color BgWindow = Color.FromArgb(18, 19, 22);
    public static readonly Color BgToolbar = Color.FromArgb(27, 28, 32);
    public static readonly Color BgTabActive = Color.FromArgb(44, 46, 52);
    public static readonly Color BgTabHover = Color.FromArgb(34, 36, 41);
    public static readonly Color BgInput = Color.FromArgb(20, 21, 25);
    public static readonly Color BorderSubtle = Color.FromArgb(48, 50, 58);
    public static readonly Color TextPrimary = Color.FromArgb(236, 237, 240);
    public static readonly Color TextMuted = Color.FromArgb(150, 154, 165);
    public static readonly Color AccentColor = Color.FromArgb(99, 112, 245);

    private static string ResolveDataDirectory()
    {
        string exeDir = AppContext.BaseDirectory;
        if (Directory.Exists(Path.Combine(exeDir, "UserData")) || File.Exists(Path.Combine(exeDir, "portable.txt")))
            return exeDir;

        string localAppData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiteBrowser");
        Directory.CreateDirectory(localAppData);
        return localAppData;
    }

    public MainForm()
    {
        Text = "LiteBrowser";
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
        LoadLinksConfig();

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
            Width = 138,
            BackColor = BgWindow
        };

        var minBtn = CreateWindowControlButton("—", false, () => WindowState = FormWindowState.Minimized);
        _maxBtn = CreateWindowControlButton("□", false, ToggleMaximize);
        var closeBtn = CreateWindowControlButton("✕", true, Close);

        closeBtn.Location = new Point(92, 0);
        _maxBtn.Location = new Point(46, 0);
        minBtn.Location = new Point(0, 0);

        _winControlsPanel.Controls.Add(minBtn);
        _winControlsPanel.Controls.Add(_maxBtn);
        _winControlsPanel.Controls.Add(closeBtn);
        _tabStrip.Controls.Add(_winControlsPanel);

        _addTabBtn = new Button
        {
            Text = "+",
            Width = 28,
            Height = 28,
            FlatStyle = FlatStyle.Flat,
            BackColor = BgWindow,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 12f, FontStyle.Regular),
            Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleCenter
        };
        _addTabBtn.FlatAppearance.BorderSize = 0;
        _addTabBtn.FlatAppearance.MouseOverBackColor = BgTabHover;
        _addTabBtn.Click += async (_, _) => await AddTabAsync("about:newtab");
        _tabStrip.Controls.Add(_addTabBtn);

        var navBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 40,
            BackColor = BgToolbar,
            Padding = new Padding(8, 5, 10, 5)
        };

        var backBtn = CreateNavButton("←", () =>
        {
            if (_activeTab?.WebView.CoreWebView2 != null && _activeTab.WebView.CoreWebView2.CanGoBack)
                _activeTab.WebView.CoreWebView2.GoBack();
        });
        var fwdBtn = CreateNavButton("→", () =>
        {
            if (_activeTab?.WebView.CoreWebView2 != null && _activeTab.WebView.CoreWebView2.CanGoForward)
                _activeTab.WebView.CoreWebView2.GoForward();
        });
        var reloadBtn = CreateNavButton("↻", () => _activeTab?.WebView.Reload());
        var homeBtn = CreateNavButton("⌂", () =>
        {
            if (_activeTab != null) NavigateTo(_activeTab, "about:newtab");
        });

        _updateBtn = new Button
        {
            Text = "⬆ Обновить Lite",
            Dock = DockStyle.Right,
            Width = 128,
            Visible = false,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(46, 125, 82),
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 8.5f),
            Cursor = Cursors.Hand
        };
        _updateBtn.FlatAppearance.BorderSize = 0;
        _updateBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(56, 148, 98);
        _updateBtn.Click += async (_, _) => await PromptAndInstallUpdateAsync();

        _downloadsBtn = new Button
        {
            Text = "↓",
            Dock = DockStyle.Right,
            Width = 34,
            FlatStyle = FlatStyle.Flat,
            BackColor = BgToolbar,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _downloadsBtn.FlatAppearance.BorderSize = 0;
        _downloadsBtn.FlatAppearance.MouseOverBackColor = BgTabHover;
        _downloadsBtn.Click += (_, _) => ToggleDownloadsFlyout();

        _ramLabel = new Label
        {
            Dock = DockStyle.Right,
            Width = 96,
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Color.FromArgb(110, 215, 145),
            Font = new Font("Segoe UI Semibold", 8.5f),
            Text = "RAM: ..."
        };

        var urlBorder = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BgInput,
            Padding = new Padding(10, 4, 10, 3)
        };
        urlBorder.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderSubtle, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, urlBorder.Width - 1, urlBorder.Height - 1);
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
        _urlBox.GotFocus += (_, _) => _urlBox.SelectAll();
        urlBorder.Controls.Add(_urlBox);

        navBar.Controls.Add(urlBorder);
        navBar.Controls.Add(CreateSpacer(6));
        navBar.Controls.Add(homeBtn);
        navBar.Controls.Add(reloadBtn);
        navBar.Controls.Add(fwdBtn);
        navBar.Controls.Add(backBtn);
        navBar.Controls.Add(CreateSpacerRight(6));
        navBar.Controls.Add(_updateBtn);
        navBar.Controls.Add(CreateSpacerRight(4));
        navBar.Controls.Add(_downloadsBtn);
        navBar.Controls.Add(_ramLabel);

        _bookmarkBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 30,
            BackColor = BgToolbar,
            Padding = new Padding(8, 2, 8, 3)
        };
        _bookmarkBar.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderSubtle, 1);
            e.Graphics.DrawLine(pen, 0, _bookmarkBar.Height - 1, _bookmarkBar.Width, _bookmarkBar.Height - 1);
        };
        RebuildBookmarksBar();

        _contentPanel = new Panel { Dock = DockStyle.Fill, BackColor = BgWindow };
        _contentPanel.Resize += (_, _) =>
        {
            LayoutWebViews();
            PositionDownloadsFlyout();
        };

        _splitDivider = new Panel
        {
            Width = 3,
            BackColor = AccentColor,
            Visible = false
        };
        _contentPanel.Controls.Add(_splitDivider);

        _downloadsFlyout = new Panel
        {
            Width = 360,
            Height = 340,
            BackColor = Color.FromArgb(26, 27, 32),
            Visible = false,
            Padding = new Padding(1)
        };
        _downloadsFlyout.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(62, 65, 76), 1);
            e.Graphics.DrawRectangle(pen, 0, 0, _downloadsFlyout.Width - 1, _downloadsFlyout.Height - 1);
        };

        var dlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 38,
            BackColor = Color.FromArgb(32, 33, 39),
            Padding = new Padding(12, 0, 8, 0)
        };
        var dlTitle = new Label
        {
            Text = "Загрузки",
            Dock = DockStyle.Left,
            Width = 110,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI Semibold", 9.5f),
            ForeColor = TextPrimary
        };
        var dlCloseBtn = new Button
        {
            Text = "✕",
            Dock = DockStyle.Right,
            Width = 28,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(32, 33, 39),
            ForeColor = TextMuted,
            Cursor = Cursors.Hand
        };
        dlCloseBtn.FlatAppearance.BorderSize = 0;
        dlCloseBtn.Click += (_, _) => _downloadsFlyout.Visible = false;

        var dlClearBtn = new Button
        {
            Text = "Очистить",
            Dock = DockStyle.Right,
            Width = 72,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(32, 33, 39),
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.5f),
            Cursor = Cursors.Hand
        };
        dlClearBtn.FlatAppearance.BorderSize = 0;
        dlClearBtn.Click += (_, _) =>
        {
            _downloads.RemoveAll(d => d.State != CoreWebView2DownloadState.InProgress);
            RebuildDownloadsList();
        };

        var dlFolderBtn = new Button
        {
            Text = "Папка",
            Dock = DockStyle.Right,
            Width = 56,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(32, 33, 39),
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.5f),
            Cursor = Cursors.Hand
        };
        dlFolderBtn.FlatAppearance.BorderSize = 0;
        dlFolderBtn.Click += (_, _) =>
        {
            string dlDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (Directory.Exists(dlDir)) Process.Start("explorer.exe", dlDir);
        };

        dlHeader.Controls.Add(dlTitle);
        dlHeader.Controls.Add(dlFolderBtn);
        dlHeader.Controls.Add(dlClearBtn);
        dlHeader.Controls.Add(dlCloseBtn);

        _downloadsListPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.FromArgb(26, 27, 32),
            Padding = new Padding(8)
        };

        _downloadsFlyout.Controls.Add(_downloadsListPanel);
        _downloadsFlyout.Controls.Add(dlHeader);
        _contentPanel.Controls.Add(_downloadsFlyout);
        RebuildDownloadsList();

        Controls.Add(_contentPanel);
        Controls.Add(_bookmarkBar);
        Controls.Add(navBar);
        Controls.Add(_tabStrip);

        _gcTimer = new System.Windows.Forms.Timer { Interval = 3500 };
        _gcTimer.Tick += async (_, _) => await OnMaintenanceTickAsync();
        _gcTimer.Start();

        Load += async (_, _) => await InitEngineAsync();
    }

    private async Task CheckForUpdatesAsync()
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

                if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var asset in assetsProp.EnumerateArray())
                    {
                        string name = asset.GetProperty("name").GetString() ?? "";
                        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            _latestAssetName = name;
                            _latestAssetUrl = asset.GetProperty("browser_download_url").GetString();
                            if (name.Contains("Setup", StringComparison.OrdinalIgnoreCase))
                                break;
                        }
                    }
                }

                _updateBtn.Text = $"⬆ Обновить Lite ({tag})";
                _updateBtn.Width = 158;
                _updateBtn.Visible = true;
            }
        }
        catch { }
    }

    private async Task PromptAndInstallUpdateAsync()
    {
        if (_isUpdating) return;

        if (string.IsNullOrEmpty(_latestAssetUrl))
        {
            if (!string.IsNullOrEmpty(_latestReleasePageUrl))
                await AddTabAsync(_latestReleasePageUrl);
            return;
        }

        string notesPreview = string.IsNullOrWhiteSpace(_latestNotes)
            ? "Доступна новая версия браузера."
            : _latestNotes.Trim();

        var res = MessageBox.Show(
            this,
            $"Доступна новая версия LiteBrowser {_latestVersionTag} (установлена v{CurrentVersion}).\n\nЧто нового:\n{notesPreview}\n\nСкачать и установить автоматически?",
            "Обновление LiteBrowser",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Information
        );

        if (res != DialogResult.Yes) return;

        _isUpdating = true;
        _updateBtn.Enabled = false;
        _updateBtn.Text = "Загрузка...";

        try
        {
            string fileName = string.IsNullOrEmpty(_latestAssetName) ? $"LiteBrowser-Setup-{_latestVersionTag}.exe" : _latestAssetName;
            string tempFile = Path.Combine(Path.GetTempPath(), fileName);

            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("LiteBrowser-Updater/1.0");

            using var response = await http.GetAsync(_latestAssetUrl, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            long total = response.Content.Headers.ContentLength ?? -1;
            await using var contentStream = await response.Content.ReadAsStreamAsync();
            await using var fileStream = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);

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
            fileStream.Close();

            var psi = new ProcessStartInfo(tempFile)
            {
                UseShellExecute = true,
                Arguments = fileName.Contains("Setup", StringComparison.OrdinalIgnoreCase) ? "/SILENT" : ""
            };
            Process.Start(psi);
            Application.Exit();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Не удалось скачать обновление:\n{ex.Message}", "Ошибка обновления", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _updateBtn.Text = $"⬆ Обновить Lite ({_latestVersionTag})";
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
    }

    private void UpdateDownloadsButtonIndicator()
    {
        int activeCount = _downloads.Count(d => d.State == CoreWebView2DownloadState.InProgress);
        if (activeCount > 0)
        {
            _downloadsBtn.Text = $"↓{activeCount}";
            _downloadsBtn.ForeColor = AccentColor;
        }
        else
        {
            _downloadsBtn.Text = "↓";
            _downloadsBtn.ForeColor = TextPrimary;
        }
    }

    private void RebuildDownloadsList()
    {
        _downloadsListPanel.SuspendLayout();
        _downloadsListPanel.Controls.Clear();

        if (_downloads.Count == 0)
        {
            var emptyLbl = new Label
            {
                Text = "Пока нет загрузок",
                Width = 330,
                Height = 250,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9.5f)
            };
            _downloadsListPanel.Controls.Add(emptyLbl);
            _downloadsListPanel.ResumeLayout();
            return;
        }

        foreach (var item in _downloads.AsEnumerable().Reverse())
        {
            var card = new Panel
            {
                Width = 326,
                Height = 64,
                BackColor = BgToolbar,
                Margin = new Padding(0, 0, 0, 6),
                Padding = new Padding(10, 6, 10, 6)
            };

            var nameLbl = new Label
            {
                Text = item.FileName,
                Location = new Point(10, 6),
                Width = 306,
                Height = 19,
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI Semibold", 9f),
                AutoEllipsis = true
            };

            string statusText = item.State switch
            {
                CoreWebView2DownloadState.InProgress => item.TotalBytes > 0
                    ? $"{FormatBytes(item.BytesReceived)} / {FormatBytes(item.TotalBytes)} ({(int)(item.BytesReceived * 100 / item.TotalBytes)}%)"
                    : $"{FormatBytes(item.BytesReceived)} — Загрузка...",
                CoreWebView2DownloadState.Completed => $"{FormatBytes(item.BytesReceived)} • Завершено",
                _ => "Прервано"
            };

            var statusLbl = new Label
            {
                Text = statusText,
                Location = new Point(10, 26),
                Width = 175,
                Height = 16,
                ForeColor = item.State == CoreWebView2DownloadState.Completed
                    ? Color.FromArgb(110, 215, 145)
                    : (item.State == CoreWebView2DownloadState.InProgress ? AccentColor : Color.FromArgb(240, 110, 110)),
                Font = new Font("Segoe UI", 8f)
            };

            card.Controls.Add(nameLbl);
            card.Controls.Add(statusLbl);

            if (item.State == CoreWebView2DownloadState.InProgress)
            {
                var cancelBtn = CreateMiniActionButton("Отмена", 252, 23, 64, () =>
                {
                    try { item.Operation?.Cancel(); } catch { }
                });
                card.Controls.Add(cancelBtn);

                int pct = item.TotalBytes > 0 ? (int)Math.Clamp(item.BytesReceived * 100 / item.TotalBytes, 2, 100) : 30;
                var barBg = new Panel { Location = new Point(10, 50), Width = 306, Height = 3, BackColor = BgInput };
                var barFill = new Panel { Location = new Point(0, 0), Width = 306 * pct / 100, Height = 3, BackColor = AccentColor };
                barBg.Controls.Add(barFill);
                card.Controls.Add(barBg);
            }
            else if (item.State == CoreWebView2DownloadState.Completed)
            {
                var openBtn = CreateMiniActionButton("Открыть", 186, 23, 62, () =>
                {
                    if (File.Exists(item.FilePath))
                        Process.Start(new ProcessStartInfo(item.FilePath) { UseShellExecute = true });
                });
                var folderBtn = CreateMiniActionButton("В папке", 252, 23, 64, () =>
                {
                    if (File.Exists(item.FilePath))
                        Process.Start("explorer.exe", $"/select,\"{item.FilePath}\"");
                });
                card.Controls.Add(openBtn);
                card.Controls.Add(folderBtn);
            }

            _downloadsListPanel.Controls.Add(card);
        }

        _downloadsListPanel.ResumeLayout();
    }

    private static Button CreateMiniActionButton(string text, int x, int y, int width, Action onClick)
    {
        var btn = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Width = width,
            Height = 22,
            FlatStyle = FlatStyle.Flat,
            BackColor = BgTabActive,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 8f),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = AccentColor;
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

    private void LoadLinksConfig()
    {
        try
        {
            if (File.Exists(_configPath))
            {
                var loaded = JsonSerializer.Deserialize<BrowserLinksConfig>(File.ReadAllText(_configPath));
                if (loaded != null)
                {
                    _config = loaded;
                    return;
                }
            }
        }
        catch { }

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
        catch { }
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
            _maxBtn.Text = "□";
            Padding = new Padding(1);
        }
        else
        {
            MaximizedBounds = Screen.FromHandle(Handle).WorkingArea;
            WindowState = FormWindowState.Maximized;
            _maxBtn.Text = "❐";
            Padding = new Padding(0);
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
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
        if (keyData == (Keys.Control | Keys.R) || keyData == Keys.F5)
        {
            _activeTab?.WebView.Reload();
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
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private async Task InitEngineAsync()
    {
        var userData = Path.Combine(_dataDir, "UserData");
        var options = new CoreWebView2EnvironmentOptions
        {
            AreBrowserExtensionsEnabled = true,
            AdditionalBrowserArguments =
                "--renderer-process-limit=2 " +
                "--js-flags=\"--max-old-space-size=256\" " +
                "--disable-background-networking " +
                "--disable-component-update " +
                "--disable-domain-reliability " +
                "--no-pings"
        };

        _sharedEnv = await CoreWebView2Environment.CreateAsync(null, userData, options);

        await AddTabAsync("about:newtab");
        UpdateRamCounter();
        _ = CheckForUpdatesAsync();
    }

    private async Task AddTabAsync(string url, bool keepAlive = false)
    {
        if (_sharedEnv == null) return;

        var wv = new WebView2 { DefaultBackgroundColor = BgWindow };
        var tab = new TabItem { WebView = wv, KeepAlive = keepAlive, Url = url };
        var header = new TabHeaderControl(tab);

        header.TabSelected += (_, _) => SwitchTab(tab);
        header.TabCloseRequested += (_, _) => CloseTab(tab);
        header.TabContextRequested += (_, pt) => ShowTabContextMenu(tab, header.PointToScreen(pt));

        tab.Header = header;
        _tabs.Add(tab);
        _tabStrip.Controls.Add(header);
        _contentPanel.Controls.Add(wv);

        LayoutTabs();
        SwitchTab(tab);

        await wv.EnsureCoreWebView2Async(_sharedEnv);

        wv.CoreWebView2.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Dark;
        wv.CoreWebView2.Settings.IsStatusBarEnabled = false;
        wv.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;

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
            _downloads.Add(entry);

            op.BytesReceivedChanged += (_, _) =>
            {
                entry.BytesReceived = (long)op.BytesReceived;
                entry.TotalBytes = (long)(op.TotalBytesToReceive ?? 0);
                if (_downloadsFlyout.Visible) RebuildDownloadsList();
            };

            op.StateChanged += (_, _) =>
            {
                entry.State = op.State;
                entry.BytesReceived = (long)op.BytesReceived;
                UpdateDownloadsButtonIndicator();
                if (_downloadsFlyout.Visible) RebuildDownloadsList();
            };

            UpdateDownloadsButtonIndicator();
            RebuildDownloadsList();
            PositionDownloadsFlyout();
            _downloadsFlyout.Visible = true;
            _downloadsFlyout.BringToFront();
        };

        foreach (var extRoot in new[] { Path.Combine(AppContext.BaseDirectory, "extensions"), Path.Combine(_dataDir, "extensions") }.Distinct())
        {
            if (Directory.Exists(extRoot))
            {
                var existing = await wv.CoreWebView2.Profile.GetBrowserExtensionsAsync();
                foreach (var dir in Directory.GetDirectories(extRoot))
                {
                    if (File.Exists(Path.Combine(dir, "manifest.json")) &&
                        !existing.Any(x => x.Name.Equals(Path.GetFileName(dir), StringComparison.OrdinalIgnoreCase)))
                    {
                        try { await wv.CoreWebView2.Profile.AddBrowserExtensionAsync(dir); } catch { }
                    }
                }
            }
        }

        wv.CoreWebView2.WebMessageReceived += (_, e) =>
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
            }
            catch { }
        };

        wv.CoreWebView2.DocumentTitleChanged += (_, _) =>
        {
            tab.Title = string.IsNullOrWhiteSpace(wv.CoreWebView2.DocumentTitle) ? "Вкладка" : wv.CoreWebView2.DocumentTitle;
            header.Invalidate();
        };

        wv.CoreWebView2.SourceChanged += (_, _) => SyncTabUrlFromEngine(tab);
        wv.CoreWebView2.NavigationCompleted += (_, _) => SyncTabUrlFromEngine(tab);

        wv.CoreWebView2.FaviconChanged += async (_, _) =>
        {
            try
            {
                using var stream = await wv.CoreWebView2.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
                if (stream != null && stream.Length > 0)
                {
                    var old = tab.Favicon;
                    tab.Favicon = Image.FromStream(stream);
                    old?.Dispose();
                    header.Invalidate();
                }
            }
            catch { }
        };

        wv.CoreWebView2.NewWindowRequested += async (_, e) =>
        {
            e.Handled = true;
            await AddTabAsync(e.Uri);
        };

        NavigateTo(tab, url);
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
            tab.Url = "about:newtab";
            tab.Title = "Новая вкладка";
            tab.Favicon?.Dispose();
            tab.Favicon = null;
            tab.Header.Invalidate();
            if (_activeTab == tab)
                _urlBox.Text = "";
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
        if (_splitTab == target) _splitTab = null;

        _activeTab = target;
        target.LastActive = DateTime.Now;

        if (target.WebView.CoreWebView2 != null)
        {
            if (target.IsSuspended)
            {
                target.WebView.CoreWebView2.Resume();
                target.IsSuspended = false;
            }
            target.WebView.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
        }

        _urlBox.Text = target.Url == "about:newtab" ? "" : target.Url;

        foreach (var t in _tabs)
        {
            t.Header.IsActive = (t == _activeTab || t == _splitTab);
            t.Header.Invalidate();
        }

        LayoutWebViews();
        if (_downloadsFlyout.Visible) _downloadsFlyout.BringToFront();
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

        tab.Favicon?.Dispose();
        tab.WebView.Dispose();
        tab.Header.Dispose();

        LayoutTabs();

        if (_activeTab == tab)
            SwitchTab(_tabs[Math.Max(0, idx - 1)]);
        else
            LayoutWebViews();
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
            if (_splitTab?.WebView.CoreWebView2 != null && _splitTab.IsSuspended)
            {
                _splitTab.WebView.CoreWebView2.Resume();
                _splitTab.IsSuspended = false;
            }
            SwitchTab(_activeTab!);
        };
        menu.Items.Add(splitItem);

        var bookmarkItem = new ToolStripMenuItem("☆  Добавить вкладку в закладки");
        bookmarkItem.Enabled = tab.Url != "about:newtab";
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

        var copyItem = new ToolStripMenuItem("🔗  Копировать ссылку");
        copyItem.Click += (_, _) =>
        {
            if (!string.IsNullOrEmpty(tab.Url)) Clipboard.SetText(tab.Url);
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

            var btn = new Button
            {
                Text = bm.Title,
                AutoSize = true,
                Height = 23,
                Location = new Point(x, 2),
                FlatStyle = FlatStyle.Flat,
                BackColor = BgToolbar,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.5f),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = BgTabHover;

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
            x += btn.PreferredSize.Width + 4;
        }

        var addBmBtn = new Button
        {
            Text = "+",
            Width = 24,
            Height = 23,
            Location = new Point(x + 2, 2),
            FlatStyle = FlatStyle.Flat,
            BackColor = BgToolbar,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        addBmBtn.FlatAppearance.BorderSize = 0;
        addBmBtn.FlatAppearance.MouseOverBackColor = BgTabHover;
        addBmBtn.Click += (_, _) =>
        {
            string defaultUrl = (_activeTab != null && _activeTab.Url != "about:newtab") ? _activeTab.Url : "https://";
            string defaultTitle = (_activeTab != null && _activeTab.Url != "about:newtab") ? _activeTab.Title : "";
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
            Width = 380,
            Height = 205,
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

        var lblTitle = new Label { Text = "Название:", Left = 16, Top = 14, Width = 330, ForeColor = TextMuted };
        var txtTitle = new TextBox { Left = 16, Top = 36, Width = 330, Text = titleVal, BackColor = BgInput, ForeColor = TextPrimary, BorderStyle = BorderStyle.FixedSingle };

        var lblUrl = new Label { Text = "Ссылка (URL):", Left = 16, Top = 70, Width = 330, ForeColor = TextMuted };
        var txtUrl = new TextBox { Left = 16, Top = 92, Width = 330, Text = urlVal, BackColor = BgInput, ForeColor = TextPrimary, BorderStyle = BorderStyle.FixedSingle };

        var okBtn = new Button
        {
            Text = "Сохранить",
            Left = 176,
            Top = 132,
            Width = 82,
            Height = 28,
            DialogResult = DialogResult.OK,
            FlatStyle = FlatStyle.Flat,
            BackColor = AccentColor,
            ForeColor = Color.White
        };
        okBtn.FlatAppearance.BorderSize = 0;

        var cancelBtn = new Button
        {
            Text = "Отмена",
            Left = 264,
            Top = 132,
            Width = 82,
            Height = 28,
            DialogResult = DialogResult.Cancel,
            FlatStyle = FlatStyle.Flat,
            BackColor = BgTabActive,
            ForeColor = TextPrimary
        };
        cancelBtn.FlatAppearance.BorderSize = 0;

        dlg.Controls.AddRange(new Control[] { lblTitle, txtTitle, lblUrl, txtUrl, okBtn, cancelBtn });
        dlg.AcceptButton = okBtn;
        dlg.CancelButton = cancelBtn;

        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            string url = txtUrl.Text.Trim();
            if (string.IsNullOrEmpty(url) || url == "https://") return null;
            if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                url = "https://" + url;

            string title = string.IsNullOrWhiteSpace(txtTitle.Text) ? new Uri(url).Host : txtTitle.Text.Trim();
            return new LinkEntry { Title = title, Url = url };
        }
        return null;
    }

    private async Task OnMaintenanceTickAsync()
    {
        foreach (var tab in _tabs)
        {
            if (tab == _activeTab || tab == _splitTab || tab.WebView.CoreWebView2 == null)
                continue;

            tab.WebView.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;

            if (!tab.KeepAlive && !tab.IsSuspended && (DateTime.Now - tab.LastActive).TotalSeconds > 20)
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

    private static long GetTaskManagerMemoryBytes(Process proc)
    {
        var counters = new PROCESS_MEMORY_COUNTERS_EX2 { cb = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX2>() };
        if (GetProcessMemoryInfo(proc.Handle, out counters, counters.cb))
            return (long)counters.PrivateWorkingSetSize;
        return proc.WorkingSet64;
    }

    private void UpdateRamCounter()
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
                    catch { }
                }
            }

            long mb = totalBytes / (1024 * 1024);
            _ramLabel.Text = $"RAM: {mb} МБ";
            _ramLabel.ForeColor = mb < 550
                ? Color.FromArgb(110, 215, 145)
                : (mb < 850 ? Color.FromArgb(240, 195, 90) : Color.FromArgb(240, 110, 110));
        }
        catch { }
    }

    private void NavigateTo(TabItem tab, string input)
    {
        input = input.Trim();
        if (string.IsNullOrEmpty(input) || input.Equals("about:newtab", StringComparison.OrdinalIgnoreCase))
        {
            tab.Url = "about:newtab";
            tab.Title = "Новая вкладка";
            tab.Favicon?.Dispose();
            tab.Favicon = null;
            tab.Header.Invalidate();
            if (_activeTab == tab)
                _urlBox.Text = "";
            tab.WebView.NavigateToString(GetNewTabHtml());
            return;
        }

        if (!input.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !input.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            input = input.Contains('.') && !input.Contains(' ')
                ? "https://" + input
                : "https://duckduckgo.com/?q=" + Uri.EscapeDataString(input);
        }

        tab.Url = input;
        if (_activeTab == tab)
            _urlBox.Text = input;

        if (tab.WebView.CoreWebView2 != null)
            tab.WebView.CoreWebView2.Navigate(input);
        else
            tab.WebView.Source = new Uri(input);
    }

    private string GetNewTabHtml()
    {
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
            width: 100%; padding: 14px 20px; border-radius: 14px;
            border: 1px solid #2e313a; background: #1b1c21; color: #fff;
            font-size: 15px; outline: none; transition: 0.15s;
          }
          input:focus { border-color: #6370f5; box-shadow: 0 0 0 3px rgba(99,112,245,0.18); }
          .grid { display: grid; grid-template-columns: repeat(3, 140px); gap: 12px; }
          .tile-wrap { position: relative; }
          .tile {
            display: flex; align-items: center; justify-content: center;
            height: 48px; padding: 0 12px; border-radius: 12px; background: #1b1c21;
            border: 1px solid #282a32; color: #d5d8e2; text-decoration: none;
            font-size: 14px; font-weight: 500; transition: 0.15s;
            overflow: hidden; text-overflow: ellipsis; white-space: nowrap;
          }
          .tile-wrap:hover .tile { background: #262830; border-color: #6370f5; color: #fff; transform: translateY(-1px); }
          .tile-actions {
            position: absolute; top: 4px; right: 5px; display: none; gap: 3px;
          }
          .tile-wrap:hover .tile-actions { display: flex; }
          .tile-actions button {
            width: 18px; height: 18px; border: none; border-radius: 5px;
            background: #323540; color: #cfd3df; font-size: 11px; line-height: 1;
            cursor: pointer; padding: 0; display: flex; align-items: center; justify-content: center;
          }
          .tile-actions button:hover { background: #6370f5; color: #fff; }
          .add-tile {
            height: 48px; border-radius: 12px; background: #16171b;
            border: 1px dashed #343846; color: #8c92a4; font-size: 20px;
            cursor: pointer; transition: 0.15s; display: flex; align-items: center; justify-content: center;
          }
          .add-tile:hover { border-color: #6370f5; color: #fff; background: #1f2128; }
          .ver { position: fixed; bottom: 12px; right: 16px; font-size: 12px; color: #4e5363; }
        </style>
        </head>
        <body>
          <h1>LiteBrowser</h1>
          <form onsubmit="event.preventDefault(); const q = document.getElementById('q').value.trim(); if(q) location.href = q.includes('.') && !q.includes(' ') ? (q.startsWith('http') ? q : 'https://' + q) : 'https://duckduckgo.com/?q=' + encodeURIComponent(q);">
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

    private Button CreateWindowControlButton(string symbol, bool isClose, Action onClick)
    {
        var btn = new Button
        {
            Text = symbol,
            Width = 46,
            Height = 38,
            FlatStyle = FlatStyle.Flat,
            BackColor = BgWindow,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 9.5f),
            TextAlign = ContentAlignment.MiddleCenter,
            TabStop = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = isClose ? Color.FromArgb(232, 17, 35) : BgTabHover;
        btn.MouseEnter += (_, _) => btn.ForeColor = Color.White;
        btn.MouseLeave += (_, _) => btn.ForeColor = TextMuted;
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private Button CreateNavButton(string text, Action onClick)
    {
        var btn = new Button
        {
            Text = text,
            Dock = DockStyle.Left,
            Width = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = BgToolbar,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 10.5f),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = BgTabHover;
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static Control CreateSpacer(int width) => new Panel { Dock = DockStyle.Left, Width = width };
    private static Control CreateSpacerRight(int width) => new Panel { Dock = DockStyle.Right, Width = width };
}

public sealed class TabHeaderControl : Control
{
    private readonly TabItem _tab;
    private bool _hovered;
    private bool _closeHovered;

    public bool IsActive { get; set; }
    public event EventHandler? TabSelected;
    public event EventHandler? TabCloseRequested;
    public event EventHandler<Point>? TabContextRequested;

    public TabHeaderControl(TabItem tab)
    {
        _tab = tab;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
    }

    private Rectangle CloseButtonRect => new(Width - 24, (Height - 16) / 2, 16, 16);

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; _closeHovered = false; Invalidate(); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool overClose = CloseButtonRect.Contains(e.Location);
        if (overClose != _closeHovered)
        {
            _closeHovered = overClose;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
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

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        Color fill = IsActive ? MainForm.BgTabActive : (_hovered ? MainForm.BgTabHover : MainForm.BgWindow);

        using (var path = CreateRoundedRect(rect, 8))
        using (var brush = new SolidBrush(fill))
        {
            g.FillPath(brush, path);
            if (IsActive)
            {
                using var borderPen = new Pen(Color.FromArgb(65, 68, 78), 1);
                g.DrawPath(borderPen, path);
            }
        }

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
            TextRenderer.DrawText(
                g,
                "×",
                new Font("Segoe UI", 9.5f, FontStyle.Bold),
                closeRect,
                _closeHovered ? Color.White : MainForm.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
            );
        }
    }

    private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

public class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new DarkColorTable()) { }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? MainForm.TextPrimary : MainForm.TextMuted;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        int y = e.Item.Height / 2;
        using var pen = new Pen(Color.FromArgb(52, 54, 62));
        e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
    }
}

public class DarkColorTable : ProfessionalColorTable
{
    public override Color MenuItemSelected => Color.FromArgb(52, 55, 64);
    public override Color MenuItemBorder => Color.FromArgb(52, 55, 64);
    public override Color MenuBorder => Color.FromArgb(55, 58, 68);
    public override Color ToolStripDropDownBackground => Color.FromArgb(32, 33, 38);
    public override Color ImageMarginGradientBegin => Color.FromArgb(32, 33, 38);
    public override Color ImageMarginGradientMiddle => Color.FromArgb(32, 33, 38);
    public override Color ImageMarginGradientEnd => Color.FromArgb(32, 33, 38);
}