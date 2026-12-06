using System.Drawing.Drawing2D;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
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
    private readonly Button _btnShield;
    private readonly Button _btnVpnQuick;
    private readonly Button _btnIncognito;
    private readonly Button _btnHistory;
    private readonly Button _btnSettings;

    private readonly FlowLayoutPanel _quickTabsBar;
    private readonly Panel _findBar;
    private readonly TextBox _findBox;
    private readonly Panel _webContainer;
    private readonly System.Windows.Forms.Timer _autoSleepTimer;

    private readonly List<BrowserTab> _tabs = new();
    private BrowserTab? _activeTab;
    private List<QuickTabItem> _quickTabs = new();
    private List<HistoryEntry> _history = new();
    private BrowserSettings _settings = new();
    private bool _isIncognito;
    private double _zoomFactor = 1.0;
    private int _blockedAdsCount;
    private CoreWebView2Environment? _sharedEnv;
    private string _activeEnvProxy = "";

    private static readonly string AppDataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FastBrowser");

    private readonly string _quickTabsFile = Path.Combine(AppDataDir, "quick_tabs.json");
    private readonly string _historyFile = Path.Combine(AppDataDir, "history.json");
    private readonly string _settingsFile = Path.Combine(AppDataDir, "settings.json");

    // Мягкая сиренево-пастельная палитра в стиле Chrome
    private readonly Color _bgTop = Color.FromArgb(36, 30, 48);
    private readonly Color _bgToolbar = Color.FromArgb(54, 46, 72);
    private readonly Color _bgTabInactive = Color.FromArgb(44, 37, 59);
    private readonly Color _bgTabHover = Color.FromArgb(64, 55, 85);
    private readonly Color _bgOmnibox = Color.FromArgb(40, 34, 54);
    private readonly Color _bgOmniboxFocus = Color.FromArgb(30, 25, 42);
    private readonly Color _fgPrimary = Color.FromArgb(245, 240, 255);
    private readonly Color _fgMuted = Color.FromArgb(189, 178, 214);
    private readonly Color _accentSoft = Color.FromArgb(206, 180, 255);
    private readonly Color _greenSoft = Color.FromArgb(134, 239, 172);
    private readonly Color _incognitoAccent = Color.FromArgb(240, 162, 255);

    private const string HomeUrl = "https://www.google.com";

    private static readonly string[] AdBlockDomains =
    {
        "doubleclick.net", "googlesyndication.com", "googleadservices.com",
        "google-analytics.com", "googletagmanager.com", "adservice.google.",
        "yandex.ru/ads", "an.yandex.ru", "mc.yandex.ru", "ads.vk.com",
        "top-fwz1.mail.ru", "adfox.ru", "criteo.com", "taboola.com",
        "outbrain.com", "pubmatic.com", "rubiconproject.com", "openx.net",
        "adnxs.com", "popads.net", "propellerads.com", "mgid.com",
        "teads.tv", "zedo.com", "amazon-adsystem.com", "scorecardresearch.com"
    };

    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 0x2;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    private sealed class BrowserSettings
    {
        public bool AdBlockEnabled { get; set; } = true;
        public bool VpnEnabled { get; set; } = false;
        public string ProxyAddress { get; set; } = "";
        public bool AutoSleepEnabled { get; set; } = true;
        public int AutoSleepMinutes { get; set; } = 5;
    }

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

    public MainForm()
    {
        Directory.CreateDirectory(AppDataDir);

        Text = "FastBrowser";
        FormBorderStyle = FormBorderStyle.None;
        Width = 1380;
        Height = 860;
        MinimumSize = new Size(860, 540);
        BackColor = _bgTop;
        ForeColor = _fgPrimary;
        KeyPreview = true;
        DoubleBuffered = true;

        LoadSettings();
        LoadQuickTabs();
        LoadHistory();

        // 1. Верхняя полоса вкладок и кнопок окна
        _topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 42,
            BackColor = _bgTop
        };
        _topBar.MouseDown += DragWindow_MouseDown;

        _windowControls = new Panel
        {
            Dock = DockStyle.Right,
            Width = 114,
            BackColor = _bgTop
        };

        _btnMin = CreateCaptionButton("—", 0, false);
        _btnMax = CreateCaptionButton("□", 38, false);
        _btnClose = CreateCaptionButton("✕", 76, true);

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
            Width = 30,
            Height = 30,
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

        // 2. Тулбар навигации и мягкий омнибокс
        _navBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = _bgToolbar
        };

        _btnBack = CreateToolbarButton("←", 10);
        _btnForward = CreateToolbarButton("→", 44);
        _btnReload = CreateToolbarButton("↻", 78);
        _btnHome = CreateToolbarButton("⌂", 112);

        _btnBack.Click += (_, _) => NavigateHistoryStep(back: true);
        _btnForward.Click += (_, _) => NavigateHistoryStep(back: false);
        _btnReload.Click += (_, _) => ReloadCurrentTab();
        _btnHome.Click += (_, _) => NavigateCurrentOrNew(HomeUrl);

        _btnSettings = CreateToolbarButton("⚙", Width - 42);
        _btnSettings.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnSettings.Click += (_, _) => ShowSettingsDialog();

        _btnHistory = CreateToolbarButton("🕒", Width - 76);
        _btnHistory.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnHistory.Click += (_, _) => ShowHistoryDialog();

        _btnIncognito = CreateToolbarButton("🕵", Width - 110);
        _btnIncognito.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnIncognito.Click += (_, _) => ToggleIncognitoMode();

        _btnVpnQuick = new Button
        {
            Text = "VPN",
            Left = Width - 166,
            Top = 9,
            Width = 48,
            Height = 28,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(66, 56, 88),
            ForeColor = _fgMuted,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        _btnVpnQuick.FlatAppearance.BorderSize = 0;
        _btnVpnQuick.Click += (_, _) => QuickToggleVpn();

        _btnShield = new Button
        {
            Text = "🛡",
            Left = Width - 202,
            Top = 8,
            Width = 30,
            Height = 30,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgToolbar,
            ForeColor = _greenSoft,
            Font = new Font("Segoe UI", 10F),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        _btnShield.FlatAppearance.BorderSize = 0;
        _btnShield.Click += (_, _) => QuickToggleAdBlock();

        _addressContainer = new Panel
        {
            Left = 152,
            Top = 6,
            Height = 34,
            Width = Math.Max(200, Width - 364),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = _bgOmnibox
        };
        _addressContainer.Paint += AddressContainer_Paint;
        _addressContainer.Resize += (_, _) => _addressContainer.Invalidate();

        _securityIcon = new Label
        {
            Text = "🔒",
            Left = 12,
            Top = 8,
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
            Width = 28,
            Height = 28,
            Top = 3,
            Left = _addressContainer.Width - 32,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgOmnibox,
            ForeColor = _fgMuted,
            Font = new Font("Segoe UI", 11F),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        _btnBookmark.FlatAppearance.BorderSize = 0;
        _btnBookmark.FlatAppearance.MouseOverBackColor = _bgTabHover;
        _btnBookmark.Click += (_, _) => ToggleCurrentQuickTab();

        _addressBar = new TextBox
        {
            Left = 38,
            Top = 8,
            Height = 18,
            Width = Math.Max(80, _addressContainer.Width - 74),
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
            _addressContainer, _btnShield, _btnVpnQuick,
            _btnIncognito, _btnHistory, _btnSettings
        });

        // 3. Панель быстрых вкладок
        _quickTabsBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 30,
            BackColor = _bgToolbar,
            Padding = new Padding(10, 3, 10, 3),
            WrapContents = false,
            AutoScroll = false
        };
        _quickTabsBar.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(68, 58, 90), 1f);
            e.Graphics.DrawLine(pen, 0, _quickTabsBar.Height - 1, _quickTabsBar.Width, _quickTabsBar.Height - 1);
        };
        RebuildQuickTabsBar();

        // 4. Панель поиска по странице (Ctrl+F)
        _findBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 34,
            BackColor = Color.FromArgb(60, 51, 80),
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

        _autoSleepTimer = new System.Windows.Forms.Timer { Interval = 30_000 };
        _autoSleepTimer.Tick += (_, _) => CheckAutoSleepTabs();
        _autoSleepTimer.Start();

        UpdateTopBadges();

        KeyDown += MainForm_KeyDown;
        Resize += (_, _) => LayoutTabs();
        Load += (_, _) => CreateTab(HomeUrl);
    }

    private void UpdateTopBadges()
    {
        _btnShield.ForeColor = _settings.AdBlockEnabled ? _greenSoft : _fgMuted;
        if (_settings.VpnEnabled && !string.IsNullOrWhiteSpace(_settings.ProxyAddress))
        {
            _btnVpnQuick.BackColor = Color.FromArgb(46, 125, 86);
            _btnVpnQuick.ForeColor = Color.White;
            _btnVpnQuick.Text = "VPN ON";
        }
        else
        {
            _btnVpnQuick.BackColor = Color.FromArgb(66, 56, 88);
            _btnVpnQuick.ForeColor = _fgMuted;
            _btnVpnQuick.Text = "VPN";
        }
    }

    private void QuickToggleAdBlock()
    {
        _settings.AdBlockEnabled = !_settings.AdBlockEnabled;
        SaveSettings();
        UpdateTopBadges();
    }

    private void QuickToggleVpn()
    {
        if (!_settings.VpnEnabled && string.IsNullOrWhiteSpace(_settings.ProxyAddress))
        {
            ShowSettingsDialog();
            return;
        }

        _settings.VpnEnabled = !_settings.VpnEnabled;
        SaveSettings();
        UpdateTopBadges();
        _sharedEnv = null;
        MessageBox.Show(
            _settings.VpnEnabled
                ? $"VPN / Прокси включён ({_settings.ProxyAddress}). Новые вкладки пойдут через него."
                : "VPN / Прокси выключен. Новые вкладки работают напрямую.",
            "FastBrowser VPN",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void CheckAutoSleepTabs()
    {
        if (!_settings.AutoSleepEnabled) return;
        var threshold = TimeSpan.FromMinutes(Math.Max(1, _settings.AutoSleepMinutes));
        foreach (var tab in _tabs)
        {
            if (tab == _activeTab || tab.IsSleeping) continue;
            if (DateTime.Now - tab.LastActiveAt >= threshold)
            {
                tab.Url = tab.WebView.Source?.ToString() ?? tab.Url;
                tab.IsSleeping = true;
                tab.WebView.CoreWebView2?.Navigate("about:blank");
                UpdateTabTitleText(tab);
            }
        }
    }

    private void ShowSettingsDialog()
    {
        using var dlg = new Form
        {
            Text = "Настройки FastBrowser",
            Width = 480,
            Height = 420,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = _bgTop,
            ForeColor = _fgPrimary,
            Font = new Font("Segoe UI", 9.5F)
        };

        var chkAdBlock = new CheckBox
        {
            Text = $"Встроенный блокировщик рекламы и трекеров (заблокировано: {_blockedAdsCount})",
            Left = 20,
            Top = 20,
            Width = 430,
            Checked = _settings.AdBlockEnabled,
            ForeColor = _fgPrimary
        };

        var chkAutoSleep = new CheckBox
        {
            Text = "Авто-сон неактивных вкладок через 5 минут (экономия ОЗУ)",
            Left = 20,
            Top = 55,
            Width = 430,
            Checked = _settings.AutoSleepEnabled,
            ForeColor = _fgPrimary
        };

        var grpVpn = new GroupBox
        {
            Text = "Встроенный VPN / Прокси для вкладок",
            Left = 20,
            Top = 95,
            Width = 425,
            Height = 205,
            ForeColor = _accentSoft
        };

        var chkVpn = new CheckBox
        {
            Text = "Включить VPN / Прокси (применяется к новым вкладкам)",
            Left = 15,
            Top = 28,
            Width = 395,
            Checked = _settings.VpnEnabled,
            ForeColor = _fgPrimary
        };

        var lblProxy = new Label
        {
            Text = "Адрес прокси (http://ip:port или socks5://ip:port):",
            Left = 15,
            Top = 62,
            Width = 395,
            ForeColor = _fgMuted
        };

        var txtProxy = new TextBox
        {
            Left = 15,
            Top = 86,
            Width = 395,
            Text = _settings.ProxyAddress,
            BackColor = _bgOmnibox,
            ForeColor = _fgPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = "Например: socks5://127.0.0.1:1080 или http://ip:port"
        };

        var btnFetchFreeProxy = new Button
        {
            Text = "⚡ Подобрать бесплатный рабочий прокси",
            Left = 15,
            Top = 122,
            Width = 395,
            Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgToolbar,
            ForeColor = _accentSoft,
            Cursor = Cursors.Hand
        };
        btnFetchFreeProxy.FlatAppearance.BorderSize = 0;

        var lblHint = new Label
        {
            Text = "Подсказка: можно вставить локальный порт своего VPN/Xray (127.0.0.1:10808) или нажать кнопку выше.",
            Left = 15,
            Top = 160,
            Width = 395,
            Height = 36,
            ForeColor = _fgMuted,
            Font = new Font("Segoe UI", 8F)
        };

        btnFetchFreeProxy.Click += async (_, _) =>
        {
            btnFetchFreeProxy.Enabled = false;
            btnFetchFreeProxy.Text = "Ищем живой бесплатный прокси...";
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
                var list = await http.GetStringAsync(
                    "https://api.proxyscrape.com/v2/?request=displayproxies&protocol=http&timeout=3000&country=all&ssl=yes&anonymity=elite");
                var first = list.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .FirstOrDefault(s => s.Contains(':'));

                if (!string.IsNullOrWhiteSpace(first))
                {
                    txtProxy.Text = "http://" + first;
                    chkVpn.Checked = true;
                    btnFetchFreeProxy.Text = "✓ Прокси найден! Нажми Сохранить";
                }
                else
                {
                    btnFetchFreeProxy.Text = "Не нашлось, попробуй ещё раз или введи свой";
                }
            }
            catch
            {
                btnFetchFreeProxy.Text = "Ошибка сети при поиске прокси";
            }
            finally
            {
                btnFetchFreeProxy.Enabled = true;
            }
        };

        grpVpn.Controls.AddRange(new Control[] { chkVpn, lblProxy, txtProxy, btnFetchFreeProxy, lblHint });

        var btnSave = new Button
        {
            Text = "Сохранить",
            Left = 245,
            Top = 320,
            Width = 95,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
            BackColor = _accentSoft,
            ForeColor = Color.FromArgb(25, 20, 36),
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnSave.FlatAppearance.BorderSize = 0;

        var btnCancel = new Button
        {
            Text = "Отмена",
            Left = 350,
            Top = 320,
            Width = 95,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgToolbar,
            ForeColor = _fgPrimary,
            Cursor = Cursors.Hand
        };
        btnCancel.FlatAppearance.BorderSize = 0;

        btnSave.Click += (_, _) =>
        {
            _settings.AdBlockEnabled = chkAdBlock.Checked;
            _settings.AutoSleepEnabled = chkAutoSleep.Checked;
            _settings.VpnEnabled = chkVpn.Checked;
            _settings.ProxyAddress = txtProxy.Text.Trim();
            SaveSettings();
            UpdateTopBadges();
            _sharedEnv = null;
            dlg.DialogResult = DialogResult.OK;
            dlg.Close();
        };

        btnCancel.Click += (_, _) => dlg.Close();

        dlg.Controls.AddRange(new Control[] { chkAdBlock, chkAutoSleep, grpVpn, btnSave, btnCancel });
        dlg.ShowDialog(this);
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
            Width = 38,
            Height = 42,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgTop,
            ForeColor = _fgMuted,
            Font = new Font("Segoe UI", 9.5F),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        btn.Flat
mkdir -p .github/workflows

cat << 'EOF' > installer.iss
[Setup]
AppName=FastBrowser
AppVersion=1.2.0
AppPublisher=Yosav
DefaultDirName={autopf}\FastBrowser
DefaultGroupName=FastBrowser
OutputDir=installer_out
OutputBaseFilename=FastBrowserSetup
Compression=lzma2
SolidCompression=yes
SetupIconFile=icon.ico
PrivilegesRequired=lowest

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительные значки:"

[Files]
Source: "publish\FastBrowser.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\FastBrowser"; Filename: "{app}\FastBrowser.exe"
Name: "{autodesktop}\FastBrowser"; Filename: "{app}\FastBrowser.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\FastBrowser.exe"; Description: "Запустить FastBrowser"; Flags: nowait postinstall skipifsilent
