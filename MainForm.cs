using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Net.Http;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace FastBrowser;

public class MainForm : Form
{
    private readonly Panel _topBar;
    private readonly Panel _tabStrip;
    private readonly Button _btnAddTab;
    private readonly Panel _windowControls;
    private readonly Button _btnMin;
    private readonly Button _btnMax;
    private readonly Button _btnClose;

    private readonly Panel _navBar;
    private readonly Button _btnBack;
    private readonly Button _btnForward;
    private readonly Button _btnReload;
    private readonly Button _btnHome;

    private readonly Panel _addressContainer;
    private readonly Label _securityIcon;
    private readonly TextBox _addressBar;
    private readonly Button _btnBookmark;
    private readonly Button _btnIncognito;
    private readonly Button _btnHistory;
    private readonly Button _btnSleepTab;

    private readonly FlowLayoutPanel _quickTabsBar;
    private readonly Panel _findBar;
    private readonly TextBox _findBox;
    private readonly Panel _webContainer;
    private readonly System.Windows.Forms.Timer? _autoSleepTimer;
    private readonly Button _btnShield;
    private readonly Button _btnVpn;
    private readonly Button _btnSettings;

    private readonly List<BrowserTab> _tabs = new();
    private BrowserTab? _activeTab;
    private List<QuickTabItem> _quickTabs = new();
    private List<HistoryEntry> _history = new();
    private bool _isIncognito;
    private double _zoomFactor = 1.0;
    private BrowserSettings _settings = new();
    private int _blockedAdsCount;
    private CoreWebView2Environment? _sharedEnv;
    private string _activeEnvProxy = "";

    private static readonly string AppDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FastBrowser");
    private readonly string _quickTabsFile = Path.Combine(AppDataDir, "quick_tabs.json");
    private readonly string _historyFile = Path.Combine(AppDataDir, "history.json");
    private readonly string _settingsFile = Path.Combine(AppDataDir, "settings.json");

    // Мягкая фиолетово-сиреневая тема в стиле Chrome
    private readonly Color _bgTop = Color.FromArgb(34, 29, 46);
    private readonly Color _bgToolbar = Color.FromArgb(49, 42, 66);
    private readonly Color _bgTabInactive = Color.FromArgb(41, 35, 56);
    private readonly Color _bgTabHover = Color.FromArgb(58, 50, 78);
    private readonly Color _bgOmnibox = Color.FromArgb(37, 31, 51);
    private readonly Color _bgOmniboxFocus = Color.FromArgb(29, 24, 41);
    private readonly Color _fgPrimary = Color.FromArgb(241, 236, 252);
    private readonly Color _fgMuted = Color.FromArgb(182, 171, 207);
    private readonly Color _accentSoft = Color.FromArgb(196, 167, 255);
    private readonly Color _incognitoAccent = Color.FromArgb(232, 154, 255);

    private const string HomeUrl = "https://www.google.com";

    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 0x2;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    private sealed class QuickTabItem
    {
        public string Title { get; set; } = "";
        public string Url { get; set; } = "";
    }

    private sealed class HistoryEntry
    {
        public string Title { get; set; } = "";
        public string Url { get; set; } = "";
        public DateTime VisitedAt { get; set; } = DateTime.Now;
    }

    private sealed class BrowserTab
    {
        public required Panel TabPanel { get; init; }
        public required Label TitleLabel { get; init; }
        public required Label CloseLabel { get; init; }
        public required WebView2 WebView { get; init; }
        public string Title { get; set; } = "Новая вкладка";
        public string Url { get; set; } = HomeUrl;
        public bool IsLoading { get; set; }
        public bool IsHovered { get; set; }
        public bool IsSleeping { get; set; }
        public DateTime LastActiveAt { get; set; } = DateTime.Now;
    }

    private sealed class BrowserSettings
    {
        public bool AdBlockEnabled { get; set; } = true;
        public bool VpnEnabled { get; set; } = false;
        public string ProxyAddress { get; set; } = "";
        public bool AutoSleepEnabled { get; set; } = true;
        public int AutoSleepMinutes { get; set; } = 5;
    }

    private static readonly string[] AdBlockDomains = { "doubleclick.net", "googlesyndication.com", "googleadservices.com", "google-analytics.com", "googletagmanager.com", "an.yandex.ru", "mc.yandex.ru", "ads.vk.com", "criteo.com", "taboola.com", "outbrain.com", "popads.net", "propellerads.com", "mgid.com" };

    public MainForm()
    {
        Text = "FastBrowser";
        FormBorderStyle = FormBorderStyle.None;
        Width = 1380;
        Height = 860;
        MinimumSize = new Size(820, 520);
        BackColor = _bgTop;
        ForeColor = _fgPrimary;
        KeyPreview = true;
        DoubleBuffered = true;

        Directory.CreateDirectory(AppDataDir);
        LoadSettings();
        LoadQuickTabs();
        LoadHistory();

        // 1. Верхняя полоса вкладок и кнопок окна
        _topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 40,
            BackColor = _bgTop
        };
        _topBar.MouseDown += DragWindow_MouseDown;

        _windowControls = new Panel
        {
            Dock = DockStyle.Right,
            Width = 108,
            BackColor = _bgTop
        };

        _btnMin = CreateCaptionButton("—", 0, false);
        _btnMax = CreateCaptionButton("□", 36, false);
        _btnClose = CreateCaptionButton("✕", 72, true);

        _btnMin.Click += (_, _) => WindowState = FormWindowState.Minimized;
        _btnMax.Click += (_, _) => WindowState = WindowState == FormWindowState.Maximized
            ? FormWindowState.Normal
            : FormWindowState.Maximized;
        _btnClose.Click += (_, _) => Close();

        _windowControls.Controls.AddRange(new Control[] { _btnMin, _btnMax, _btnClose });

        _tabStrip = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = _bgTop
        };
        _tabStrip.MouseDown += DragWindow_MouseDown;
        _tabStrip.Paint += (_, e) =>
        {
            using var pen = new Pen(_bgToolbar, 1f);
            e.Graphics.DrawLine(pen, 0, _tabStrip.Height - 1, _tabStrip.Width, _tabStrip.Height - 1);
        };

        _btnAddTab = new Button
        {
            Text = "+",
            Width = 28,
            Height = 28,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgTop,
            ForeColor = _fgPrimary,
            Font = new Font("Segoe UI", 12F),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        _btnAddTab.FlatAppearance.BorderSize = 0;
        _btnAddTab.FlatAppearance.MouseOverBackColor = _bgTabHover;
        _btnAddTab.Click += (_, _) => CreateTab(HomeUrl);
        _tabStrip.Controls.Add(_btnAddTab);

        _topBar.Controls.Add(_tabStrip);
        _topBar.Controls.Add(_windowControls);

        // 2. Панель навигации и мягкий омнибокс
        _navBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = _bgToolbar
        };

        _btnBack = CreateToolbarButton("←", 8);
        _btnForward = CreateToolbarButton("→", 42);
        _btnReload = CreateToolbarButton("↻", 76);
        _btnHome = CreateToolbarButton("⌂", 110);

        _btnBack.Click += (_, _) => NavigateHistoryStep(back: true);
        _btnForward.Click += (_, _) => NavigateHistoryStep(back: false);
        _btnReload.Click += (_, _) => ReloadCurrentTab();
        _btnHome.Click += (_, _) => NavigateCurrentOrNew(HomeUrl);

        _btnSettings = CreateToolbarButton("⚙", Width - 40);
        _btnSettings.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnSettings.Click += (_, _) => ShowSettingsDialog();

        _btnVpn = new Button { Text = "VPN", Left = Width - 92, Top = 8, Width = 46, Height = 28, Anchor = AnchorStyles.Top | AnchorStyles.Right, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(66, 56, 88), ForeColor = _fgMuted, Font = new Font("Segoe UI", 8F, FontStyle.Bold), Cursor = Cursors.Hand, TabStop = false };
        _btnVpn.FlatAppearance.BorderSize = 0;
        _btnVpn.Click += (_, _) => ToggleVpnQuick();

        _btnShield = CreateToolbarButton("🛡", Width - 126);
        _btnShield.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnShield.Click += (_, _) => ToggleAdBlockQuick();

        _btnSleepTab = CreateToolbarButton("💤", Width - 160);
        _btnSleepTab.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnSleepTab.Click += (_, _) => ToggleSleepCurrentTab();

        _btnHistory = CreateToolbarButton("🕒", Width - 74);
        _btnHistory.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnHistory.Click += (_, _) => ShowHistoryDialog();

        _btnIncognito = CreateToolbarButton("🕵", Width - 108);
        _btnIncognito.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnIncognito.Click += (_, _) => ToggleIncognitoMode();

        _addressContainer = new Panel
        {
            Left = 148,
            Top = 6,
            Height = 32,
            Width = Math.Max(200, Width - 266),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = _bgOmnibox
        };
        _addressContainer.Paint += AddressContainer_Paint;
        _addressContainer.Resize += (_, _) => _addressContainer.Invalidate();

        _securityIcon = new Label
        {
            Text = "🔒",
            Left = 10,
            Top = 7,
            Width = 22,
            Height = 18,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = _accentSoft,
            Font = new Font("Segoe UI", 9F),
            BackColor = Color.Transparent
        };

        _btnBookmark = new Button
        {
            Text = "☆",
            Width = 26,
            Height = 26,
            Top = 3,
            Left = _addressContainer.Width - 30,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgOmnibox,
            ForeColor = _fgMuted,
            Font = new Font("Segoe UI", 10.5F),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        _btnBookmark.FlatAppearance.BorderSize = 0;
        _btnBookmark.FlatAppearance.MouseOverBackColor = _bgTabHover;
        _btnBookmark.Click += (_, _) => ToggleCurrentQuickTab();

        _addressBar = new TextBox
        {
            Left = 36,
            Top = 7,
            Height = 18,
            Width = Math.Max(80, _addressContainer.Width - 70),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BorderStyle = BorderStyle.None,
            BackColor = _bgOmnibox,
            ForeColor = _fgPrimary,
            Font = new Font("Segoe UI", 10.5F),
            PlaceholderText = "Поиск в Google или введите адрес сайта"
        };
        _addressBar.KeyDown += AddressBar_KeyDown;
        _addressBar.Click += (_, _) => _addressBar.SelectAll();
        _addressBar.GotFocus += (_, _) => SetOmniboxFocus(true);
        _addressBar.LostFocus += (_, _) => SetOmniboxFocus(false);

        _addressContainer.Controls.AddRange(new Control[]
        {
            _securityIcon, _addressBar, _btnBookmark
        });

        _navBar.Controls.AddRange(new Control[]
        {
            _btnBack, _btnForward, _btnReload, _btnHome,
            _addressContainer, _btnShield, _btnVpn, _btnIncognito, _btnHistory, _btnSleepTab, _btnSettings
        });

        // 3. Панель быстрых вкладок
        _quickTabsBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 28,
            BackColor = _bgToolbar,
            Padding = new Padding(8, 2, 8, 2),
            WrapContents = false,
            AutoScroll = false
        };
        _quickTabsBar.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(64, 55, 86), 1f);
            e.Graphics.DrawLine(pen, 0, _quickTabsBar.Height - 1, _quickTabsBar.Width, _quickTabsBar.Height - 1);
        };
        RebuildQuickTabsBar();

        // 4. Панель поиска по странице (Ctrl+F)
        _findBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 34,
            BackColor = Color.FromArgb(56, 48, 76),
            Visible = false,
            Padding = new Padding(10, 4, 10, 4)
        };
        _findBox = new TextBox
        {
            Left = 10,
            Top = 6,
            Width = 240,
            BackColor = _bgOmnibox,
            ForeColor = _fgPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = "Найти на странице..."
        };
        _findBox.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await FindInPage(_findBox.Text);
            }
            else if (e.KeyCode == Keys.Escape)
            {
                _findBar.Visible = false;
            }
        };
        var btnFindNext = new Button
        {
            Text = "Найти",
            Left = 258,
            Top = 5,
            Width = 72,
            Height = 24,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgOmnibox,
            ForeColor = _fgPrimary,
            Cursor = Cursors.Hand
        };
        btnFindNext.Click += async (_, _) => await FindInPage(_findBox.Text);

        var btnFindClose = new Button
        {
            Text = "✕",
            Left = 336,
            Top = 5,
            Width = 28,
            Height = 24,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgOmnibox,
            ForeColor = _fgMuted,
            Cursor = Cursors.Hand
        };
        btnFindClose.Click += (_, _) => _findBar.Visible = false;
        _findBar.Controls.AddRange(new Control[] { _findBox, btnFindNext, btnFindClose });

        // 5. Основной контейнер страницы
        _webContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = _bgToolbar
        };

        Controls.Add(_webContainer);
        Controls.Add(_findBar);
        Controls.Add(_quickTabsBar);
        Controls.Add(_navBar);
        Controls.Add(_topBar);

        KeyDown += MainForm_KeyDown;
        Resize += (_, _) => LayoutTabs();
        Load += (_, _) => CreateTab(HomeUrl);
    }

    private void DragWindow_MouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && e.Clicks == 1)
        {
            ReleaseCapture();
            SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
        }
        else if (e.Button == MouseButtons.Left && e.Clicks == 2)
        {
            WindowState = WindowState == FormWindowState.Maximized
                ? FormWindowState.Normal
                : FormWindowState.Maximized;
        }
    }

    private Button CreateCaptionButton(string symbol, int left, bool isClose)
    {
        var btn = new Button
        {
            Text = symbol,
            Left = left,
            Top = 0,
            Width = 36,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgTop,
            ForeColor = _fgMuted,
            Font = new Font("Segoe UI", 9.5F),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = isClose
            ? Color.FromArgb(196, 72, 118)
            : _bgTabHover;
        btn.MouseEnter += (_, _) => btn.ForeColor = Color.White;
        btn.MouseLeave += (_, _) => btn.ForeColor = _fgMuted;
        return btn;
    }

    private void SetOmniboxFocus(bool focused)
    {
        var bg = focused ? _bgOmniboxFocus : _bgOmnibox;
        _addressContainer.BackColor = bg;
        _addressBar.BackColor = bg;
        _btnBookmark.BackColor = bg;
        _addressContainer.Invalidate();
    }

    private Button CreateToolbarButton(string symbol, int left)
    {
        var btn = new Button
        {
            Text = symbol,
            Left = left,
            Top = 7,
            Width = 30,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgToolbar,
            ForeColor = _fgPrimary,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(72, 62, 96);
        btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(88, 76, 116);
        return btn;
    }

    private void AddressContainer_Paint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int radius = 16;
        var rect = new Rectangle(0, 0, _addressContainer.Width - 1, _addressContainer.Height - 1);
        using var path = CreateRoundedRectangle(rect, radius);
        _addressContainer.Region = new Region(path);

        bool focused = _addressBar.Focused;
        var activeAccent = _isIncognito ? _incognitoAccent : _accentSoft;
        using var pen = new Pen(
            focused ? activeAccent : Color.FromArgb(95, 82, 126),
            focused ? 1.5f : 1f);
        g.DrawPath(pen, path);
    }

    private static GraphicsPath CreateRoundedRectangle(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        int d = radius * 2;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static GraphicsPath CreateChromeTabPath(int width, int height)
    {
        var path = new GraphicsPath();
        float w = width;
        float h = height;
        float r = 12f;

        path.AddArc(0f, 0f, r * 2f, r * 2f, 180f, 90f);
        path.AddLine(r, 0f, w - r, 0f);
        path.AddArc(w - r * 2f, 0f, r * 2f, r * 2f, 270f, 90f);
        path.AddLine(w, r, w, h - 1f);
        path.AddLine(w, h - 1f, 0f, h - 1f);
        path.CloseFigure();
        return path;
    }

    private async void CreateTab(string initialUrl)
    {
        var tabPanel = new Panel
        {
            Height = 34,
            BackColor = _bgTop,
            Cursor = Cursors.Hand,
            Padding = new Padding(12, 0, 8, 0)
        };

        var closeLabel = new Label
        {
            Text = "✕",
            Dock = DockStyle.Right,
            Width = 20,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = _fgMuted,
            Font = new Font("Segoe UI", 8F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            BackColor = Color.Transparent
        };

        var titleLabel = new Label
        {
            Text = "Новая вкладка",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = _fgPrimary,
            Font = new Font("Segoe UI", 9F),
            AutoEllipsis = true,
            BackColor = Color.Transparent
        };

        tabPanel.Controls.Add(titleLabel);
        tabPanel.Controls.Add(closeLabel);

        var webView = new WebView2
        {
            Dock = DockStyle.Fill,
            Visible = false
        };

        var tab = new BrowserTab
        {
            TabPanel = tabPanel,
            TitleLabel = titleLabel,
            CloseLabel = closeLabel,
            WebView = webView,
            Url = initialUrl
        };

        void SetHover(bool hovered)
        {
            tab.IsHovered = hovered;
            titleLabel.BackColor = Color.Transparent;
            closeLabel.BackColor = Color.Transparent;
            tabPanel.Invalidate();
        }

        tabPanel.Click += (_, _) => SwitchToTab(tab);
        titleLabel.Click += (_, _) => SwitchToTab(tab);
        closeLabel.Click += (_, _) => CloseTab(tab);

        closeLabel.MouseEnter += (_, _) => { closeLabel.ForeColor = Color.White; SetHover(true); };
        closeLabel.MouseLeave += (_, _) => { closeLabel.ForeColor = _fgMuted; };

        tabPanel.MouseEnter += (_, _) => SetHover(true);
        tabPanel.MouseLeave += (_, _) => SetHover(false);
        titleLabel.MouseEnter += (_, _) => SetHover(true);
        titleLabel.MouseLeave += (_, _) => SetHover(false);

        tabPanel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(_bgTop);

            bool isActive = _activeTab == tab;
            Color fillColor = isActive
                ? _bgToolbar
                : (tab.IsHovered ? _bgTabHover : _bgTabInactive);

            using var path = CreateChromeTabPath(tabPanel.Width, tabPanel.Height);
            using var brush = new SolidBrush(fillColor);
            g.FillPath(brush, path);

            if (!isActive)
            {
                using var borderPen = new Pen(Color.FromArgb(76, 65, 104), 1f);
                g.DrawPath(borderPen, path);
            }
            else
            {
                var accent = _isIncognito ? _incognitoAccent : _accentSoft;
                using var topAccent = new Pen(accent, 2f);
                g.DrawLine(topAccent, 12f, 1.5f, tabPanel.Width - 12f, 1.5f);
            }
        };

        _tabs.Add(tab);
        _tabStrip.Controls.Add(tabPanel);
        _webContainer.Controls.Add(webView);

        SwitchToTab(tab);
        LayoutTabs();

        await InitializeTabWebView(tab, initialUrl);
    }

    private async Task InitializeTabWebView(BrowserTab tab, string url)
    {
        try
        {
            var env = await GetWebViewEnvironmentAsync();
            await tab.WebView.EnsureCoreWebView2Async(env);
            tab.WebView.CoreWebView2.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            tab.WebView.CoreWebView2.WebResourceRequested += (_, e) => { if (!_settings.AdBlockEnabled) return; foreach (var d in AdBlockDomains) if (e.Request.Uri.Contains(d, StringComparison.OrdinalIgnoreCase)) { _blockedAdsCount++; e.Response = tab.WebView.CoreWebView2.Environment.CreateWebResourceResponse(Stream.Null, 403, "Blocked", ""); return; } };
            tab.IsSleeping = false;
            tab.WebView.ZoomFactor = _zoomFactor;

            var settings = tab.WebView.CoreWebView2.Settings;
            settings.AreDefaultContextMenusEnabled = true;
            settings.IsStatusBarEnabled = false;
            settings.AreBrowserAcceleratorKeysEnabled = true;

            tab.WebView.CoreWebView2.NavigationStarting += (_, e) =>
            {
                tab.IsLoading = true;
                tab.Url = e.Uri;
                if (_activeTab == tab)
                {
                    _addressBar.Text = e.Uri;
                    UpdateSecurityIcon(e.Uri);
                }
            };

            tab.WebView.CoreWebView2.NavigationCompleted += (_, e) =>
            {
                tab.IsLoading = false;
                if (e.IsSuccess && !_isIncognito)
                {
                    AddHistoryRecord(tab.Title, tab.Url);
                }

                if (_activeTab == tab)
                {
                    UpdateBookmarkStar();
                }
            };

            tab.WebView.CoreWebView2.DocumentTitleChanged += (_, _) =>
            {
                var docTitle = tab.WebView.CoreWebView2.DocumentTitle;
                tab.Title = string.IsNullOrWhiteSpace(docTitle) ? "Вкладка" : docTitle;
                UpdateTabTitleText(tab);
            };

            tab.WebView.CoreWebView2.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                CreateTab(e.Uri);
            };

            tab.WebView.CoreWebView2.Navigate(url);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Ошибка запуска WebView2: {ex.Message}\nУбедись, что установлен Microsoft Edge WebView2 Runtime.",
                "FastBrowser",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void UpdateTabTitleText(BrowserTab tab)
    {
        if (tab.IsSleeping)
            tab.TitleLabel.Text = $"💤 {tab.Title}";
        else if (tab.IsLoading)
            tab.TitleLabel.Text = $"↻ {tab.Title}";
        else
            tab.TitleLabel.Text = tab.Title;
    }

    private void ToggleSleepCurrentTab()
    {
        if (_activeTab == null) return;
        if (!_activeTab.IsSleeping)
        {
            _activeTab.Url = _activeTab.WebView.Source?.ToString() ?? _activeTab.Url;
            _activeTab.IsSleeping = true;
            _activeTab.WebView.CoreWebView2?.Navigate("about:blank");
            UpdateTabTitleText(_activeTab);
        }
        else
        {
            _activeTab.IsSleeping = false;
            UpdateTabTitleText(_activeTab);
            _activeTab.WebView.CoreWebView2?.Navigate(_activeTab.Url);
        }
    }

    private async void SwitchToTab(BrowserTab target)
    {
        _activeTab = target;

        foreach (var t in _tabs)
        {
            bool isCurrent = t == target;
            t.WebView.Visible = isCurrent;
            t.TitleLabel.ForeColor = isCurrent ? _fgPrimary : _fgMuted;
            t.TabPanel.Invalidate();
        }

        if (target.IsSleeping)
        {
            target.IsSleeping = false;
            UpdateTabTitleText(target);
            if (target.WebView.CoreWebView2 != null)
                target.WebView.CoreWebView2.Navigate(target.Url);
            else
                await InitializeTabWebView(target, target.Url);
        }

        string currentUrl = target.WebView.Source?.ToString() ?? target.Url;
        _addressBar.Text = currentUrl;
        UpdateSecurityIcon(currentUrl);
        UpdateBookmarkStar();
    }

    private void CloseTab(BrowserTab tab)
    {
        if (_tabs.Count <= 1)
        {
            Close();
            return;
        }

        int index = _tabs.IndexOf(tab);
        _tabs.Remove(tab);

        _tabStrip.Controls.Remove(tab.TabPanel);
        _webContainer.Controls.Remove(tab.WebView);

        tab.WebView.Dispose();
        tab.TabPanel.Dispose();

        if (_activeTab == tab)
        {
            int nextIndex = Math.Clamp(index - 1, 0, _tabs.Count - 1);
            SwitchToTab(_tabs[nextIndex]);
        }

        LayoutTabs();
    }

    private void LayoutTabs()
    {
        int availableWidth = Math.Max(140, _tabStrip.ClientSize.Width - 48);
        int count = Math.Max(1, _tabs.Count);
        int tabWidth = Math.Clamp(availableWidth / count, 110, 230);

        int x = 8;
        foreach (var tab in _tabs)
        {
            tab.TabPanel.Left = x;
            tab.TabPanel.Top = 6;
            tab.TabPanel.Width = tabWidth;
            tab.TabPanel.Invalidate();
            x += tabWidth + 4;
        }

        _btnAddTab.Left = x + 4;
        _btnAddTab.Top = 8;
    }

    private void UpdateSecurityIcon(string url)
    {
        if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            _securityIcon.Text = "🔒";
            _securityIcon.ForeColor = _isIncognito ? _incognitoAccent : _accentSoft;
        }
        else
        {
            _securityIcon.Text = "ⓘ";
            _securityIcon.ForeColor = _fgMuted;
        }
    }

    private void LoadQuickTabs()
    {
        try
        {
            if (File.Exists(_quickTabsFile))
            {
                var json = File.ReadAllText(_quickTabsFile);
                var loaded = JsonSerializer.Deserialize<List<QuickTabItem>>(json);
                if (loaded is { Count: > 0 })
                {
                    _quickTabs = loaded;
                    return;
                }
            }
        }
        catch { }

        _quickTabs = new List<QuickTabItem>
        {
            new() { Title = "⚡ Google", Url = "https://www.google.com" },
            new() { Title = "▶ YouTube", Url = "https://www.youtube.com" },
            new() { Title = "🐙 GitHub", Url = "https://github.com" },
            new() { Title = "🎮 Steam", Url = "https://store.steampowered.com" }
        };
    }

    private void SaveQuickTabs()
    {
        if (_isIncognito) return;
        try
        {
            var json = JsonSerializer.Serialize(_quickTabs, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_quickTabsFile, json);
        }
        catch { }
    }

    private void RebuildQuickTabsBar()
    {
        _quickTabsBar.Controls.Clear();
        foreach (var qt in _quickTabs)
        {
            var btn = new Button
            {
                Text = qt.Title,
                AutoSize = true,
                Height = 22,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(62, 53, 84),
                ForeColor = _fgPrimary,
                Font = new Font("Segoe UI", 8.5F),
                Margin = new Padding(2, 1, 5, 1),
                Padding = new Padding(8, 0, 8, 0),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(84, 72, 112);
            string targetUrl = qt.Url;
            btn.Click += (_, _) => CreateTab(targetUrl);
            _quickTabsBar.Controls.Add(btn);
        }
    }

    private void ToggleCurrentQuickTab()
    {
        if (_activeTab == null) return;
        string currentUrl = _activeTab.WebView.Source?.ToString() ?? _activeTab.Url;
        if (string.IsNullOrWhiteSpace(currentUrl) || currentUrl == "about:blank") return;

        var existing = _quickTabs.FirstOrDefault(b => b.Url.Equals(currentUrl, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            _quickTabs.Remove(existing);
        }
        else
        {
            string title = string.IsNullOrWhiteSpace(_activeTab.Title) ? currentUrl : _activeTab.Title;
            if (title.Length > 22) title = title[..22] + "…";
            _quickTabs.Add(new QuickTabItem { Title = title, Url = currentUrl });
        }

        SaveQuickTabs();
        RebuildQuickTabsBar();
        UpdateBookmarkStar();
    }

    private void UpdateBookmarkStar()
    {
        if (_activeTab == null) return;
        string currentUrl = _activeTab.WebView.Source?.ToString() ?? _activeTab.Url;
        bool saved = _quickTabs.Any(b => b.Url.Equals(currentUrl, StringComparison.OrdinalIgnoreCase));
        _btnBookmark.Text = saved ? "★" : "☆";
        _btnBookmark.ForeColor = saved ? (_isIncognito ? _incognitoAccent : _accentSoft) : _fgMuted;
    }

    private void LoadHistory()
    {
        try
        {
            if (File.Exists(_historyFile))
            {
                var json = File.ReadAllText(_historyFile);
                var loaded = JsonSerializer.Deserialize<List<HistoryEntry>>(json);
                if (loaded != null) _history = loaded;
            }
        }
        catch { }
    }

    private void AddHistoryRecord(string title, string url)
    {
        if (_isIncognito || string.IsNullOrWhiteSpace(url) || url == "about:blank") return;
        _history.Insert(0, new HistoryEntry
        {
            Title = string.IsNullOrWhiteSpace(title) ? url : title,
            Url = url,
            VisitedAt = DateTime.Now
        });
        if (_history.Count > 250)
            _history = _history.Take(250).ToList();

        try
        {
            File.WriteAllText(_historyFile, JsonSerializer.Serialize(_history));
        }
        catch { }
    }

    private void ShowHistoryDialog()
    {
        var items = _history.Take(40).Select(h => $"{h.Title} — {h.Url}").ToArray();
        var text = items.Length == 0
            ? "История пока пуста."
            : string.Join(Environment.NewLine, items);

        MessageBox.Show(text, "История FastBrowser", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ToggleIncognitoMode()
    {
        _isIncognito = !_isIncognito;
        Text = _isIncognito ? "FastBrowser — Инкогнито" : "FastBrowser";
        _btnIncognito.ForeColor = _isIncognito ? _incognitoAccent : _fgPrimary;
        _addressContainer.Invalidate();
        foreach (var t in _tabs) t.TabPanel.Invalidate();
    }

    private void NavigateHistoryStep(bool back)
    {
        var core = _activeTab?.WebView.CoreWebView2;
        if (core == null) return;
        if (back && core.CanGoBack) core.GoBack();
        else if (!back && core.CanGoForward) core.GoForward();
    }

    private void ReloadCurrentTab()
    {
        if (_activeTab == null) return;
        if (_activeTab.IsSleeping)
        {
            _activeTab.IsSleeping = false;
            UpdateTabTitleText(_activeTab);
            _activeTab.WebView.CoreWebView2?.Navigate(_activeTab.Url);
        }
        else
        {
            _activeTab.WebView.CoreWebView2?.Reload();
        }
    }

    private void NavigateCurrentOrNew(string url)
    {
        if (_activeTab?.WebView.CoreWebView2 != null)
            _activeTab.WebView.CoreWebView2.Navigate(url);
        else
            CreateTab(url);
    }

    private void ChangeZoom(double delta)
    {
        _zoomFactor = Math.Clamp(Math.Round(_zoomFactor + delta, 2), 0.5, 2.0);
        if (_activeTab?.WebView.CoreWebView2 != null)
            _activeTab.WebView.ZoomFactor = _zoomFactor;
    }

    private async Task FindInPage(string query)
    {
        if (string.IsNullOrWhiteSpace(query) || _activeTab?.WebView.CoreWebView2 == null) return;
        string escaped = JsonSerializer.Serialize(query);
        await _activeTab.WebView.CoreWebView2.ExecuteScriptAsync($"window.find({escaped});");
    }

    private void AddressBar_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true;
        NavigateInput(_addressBar.Text);
    }

    private void MainForm_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.T)
        {
            e.SuppressKeyPress = true;
            CreateTab(HomeUrl);
        }
        else if (e.Control && e.Shift && e.KeyCode == Keys.N)
        {
            e.SuppressKeyPress = true;
            ToggleIncognitoMode();
        }
        else if (e.Control && e.KeyCode == Keys.W && _activeTab != null)
        {
            e.SuppressKeyPress = true;
            CloseTab(_activeTab);
        }
        else if (e.Control && e.KeyCode == Keys.L)
        {
            e.SuppressKeyPress = true;
            _addressBar.Focus();
            _addressBar.SelectAll();
        }
        else if (e.Control && e.KeyCode == Keys.F)
        {
            e.SuppressKeyPress = true;
            _findBar.Visible = !_findBar.Visible;
            if (_findBar.Visible) _findBox.Focus();
        }
        else if (e.Control && (e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add))
        {
            e.SuppressKeyPress = true;
            ChangeZoom(0.1);
        }
        else if (e.Control && (e.KeyCode == Keys.OemMinus || e.KeyCode == Keys.Subtract))
        {
            e.SuppressKeyPress = true;
            ChangeZoom(-0.1);
        }
        else if (e.Control && e.KeyCode == Keys.D0)
        {
            e.SuppressKeyPress = true;
            _zoomFactor = 1.0;
            if (_activeTab?.WebView.CoreWebView2 != null) _activeTab.WebView.ZoomFactor = 1.0;
        }
        else if (e.KeyCode == Keys.F5 || (e.Control && e.KeyCode == Keys.R))
        {
            e.SuppressKeyPress = true;
            ReloadCurrentTab();
        }
    }

    private void NavigateInput(string rawInput)
    {
        var input = rawInput.Trim();
        if (string.IsNullOrWhiteSpace(input) || _activeTab?.WebView.CoreWebView2 == null)
            return;

        string targetUrl;
        if (input.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            input.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            targetUrl = input;
        }
        else if (input.Contains('.') && !input.Contains(' '))
        {
            targetUrl = "https://" + input;
        }
        else
        {
            targetUrl = "https://www.google.com/search?q=" + Uri.EscapeDataString(input);
        }

        _activeTab.WebView.CoreWebView2.Navigate(targetUrl);
    }
    
    private void LoadSettings() { try { if (File.Exists(_settingsFile)) { var d = JsonSerializer.Deserialize<BrowserSettings>(File.ReadAllText(_settingsFile)); if (d != null) _settings = d; } } catch { } UpdateBadges(); }
private void SaveSettings() { try { File.WriteAllText(_settingsFile, JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true })); } catch { } UpdateBadges(); }
private void UpdateBadges() { _btnShield.ForeColor = _settings.AdBlockEnabled ? Color.FromArgb(134, 239, 172) : _fgMuted; if (_settings.VpnEnabled && !string.IsNullOrWhiteSpace(_settings.ProxyAddress)) { _btnVpn.BackColor = Color.FromArgb(46, 125, 86); _btnVpn.ForeColor = Color.White; _btnVpn.Text = "VPN ON"; } else { _btnVpn.BackColor = Color.FromArgb(66, 56, 88); _btnVpn.ForeColor = _fgMuted; _btnVpn.Text = "VPN"; } }
private void ToggleAdBlockQuick() { _settings.AdBlockEnabled = !_settings.AdBlockEnabled; SaveSettings(); }
private void ToggleVpnQuick() { if (!_settings.VpnEnabled && string.IsNullOrWhiteSpace(_settings.ProxyAddress)) { ShowSettingsDialog(); return; } _settings.VpnEnabled = !_settings.VpnEnabled; _sharedEnv = null; SaveSettings(); }
private async Task<CoreWebView2Environment> GetWebViewEnvironmentAsync() { string proxy = (_settings.VpnEnabled && !string.IsNullOrWhiteSpace(_settings.ProxyAddress)) ? _settings.ProxyAddress.Trim() : ""; if (_sharedEnv != null && _activeEnvProxy == proxy) return _sharedEnv; var opts = new CoreWebView2EnvironmentOptions(); if (!string.IsNullOrEmpty(proxy)) opts.AdditionalBrowserArguments = $"--proxy-server=\"{proxy}\""; string prof = Path.Combine(AppDataDir, "Profile"); Directory.CreateDirectory(prof); _sharedEnv = await CoreWebView2Environment.CreateAsync(null, prof, opts); _activeEnvProxy = proxy; return _sharedEnv; }
private void ShowSettingsDialog()
    {
        using var f = new Form
        {
            Text = "Настройки FastBrowser",
            Width = 440,
            Height = 320,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = _bgTop,
            ForeColor = _fgPrimary
        };
        var cAd = new CheckBox { Text = $"Блокировщик рекламы (заблокировано: {_blockedAdsCount})", Left = 18, Top = 18, Width = 390, Checked = _settings.AdBlockEnabled, ForeColor = _fgPrimary };
        var cSleep = new CheckBox { Text = "Авто-сон неактивных вкладок (5 мин)", Left = 18, Top = 48, Width = 390, Checked = _settings.AutoSleepEnabled, ForeColor = _fgPrimary };
        var cVpn = new CheckBox { Text = "Включить VPN / Прокси (новые вкладки)", Left = 18, Top = 86, Width = 390, Checked = _settings.VpnEnabled, ForeColor = _accentSoft };
        var tProxy = new TextBox { Left = 18, Top = 114, Width = 390, Text = _settings.ProxyAddress, BackColor = _bgOmnibox, ForeColor = _fgPrimary, PlaceholderText = "http://ip:port или socks5://ip:port" };
        var bAuto = new Button { Text = "⚡ Подобрать бесплатный прокси", Left = 18, Top = 148, Width = 390, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = _bgToolbar, ForeColor = _accentSoft };
        bAuto.Click += async (_, _) =>
        {
            bAuto.Text = "Поиск...";
            try
            {
                using var hc = new HttpClient { Timeout = TimeSpan.FromSeconds(7) };
                var r = await hc.GetStringAsync("https://api.proxyscrape.com/v2/?request=displayproxies&protocol=http&timeout=3000&country=all&ssl=yes&anonymity=elite");
                var first = r.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(x => x.Contains(':'));
                if (!string.IsNullOrWhiteSpace(first))
                {
                    tProxy.Text = "http://" + first.Trim();
                    cVpn.Checked = true;
                    bAuto.Text = "✓ Найдено! Нажми Сохранить";
                }
                else
                {
                    bAuto.Text = "Не найдено, введи свой";
                }
            }
            catch
            {
                bAuto.Text = "Ошибка сети";
            }
        };
        var bOk = new Button { Text = "Сохранить", Left = 220, Top = 220, Width = 90, Height = 32, FlatStyle = FlatStyle.Flat, BackColor = _accentSoft, ForeColor = Color.Black };
        var bNo = new Button { Text = "Отмена", Left = 318, Top = 220, Width = 90, Height = 32, FlatStyle = FlatStyle.Flat, BackColor = _bgToolbar, ForeColor = _fgPrimary };
        bOk.Click += (_, _) =>
        {
            _settings.AdBlockEnabled = cAd.Checked;
            _settings.AutoSleepEnabled = cSleep.Checked;
            _settings.VpnEnabled = cVpn.Checked;
            _settings.ProxyAddress = tProxy.Text.Trim();
            _sharedEnv = null;
            SaveSettings();
            f.Close();
        };
        bNo.Click += (_, _) => f.Close();
        f.Controls.AddRange(new Control[] { cAd, cSleep, cVpn, tProxy, bAuto, bOk, bNo });
        f.ShowDialog(this);
        }
}

