using System.Drawing.Drawing2D;
using System.Text.Json;
using Microsoft.Web.WebView2.WinForms;

namespace FastBrowser;

public class MainForm : Form
{
    private readonly Panel _tabStrip;
    private readonly Button _btnAddTab;
    private readonly Panel _navBar;
    private readonly Button _btnBack;
    private readonly Button _btnForward;
    private readonly Button _btnReload;
    private readonly Button _btnHome;
    private readonly Panel _addressContainer;
    private readonly Label _securityIcon;
    private readonly TextBox _addressBar;
    private readonly Button _btnBookmark;
    private readonly FlowLayoutPanel _bookmarksBar;
    private readonly Panel _webContainer;
    private readonly Panel _statusBar;
    private readonly Label _statusLabel;

    private readonly List<BrowserTab> _tabs = new();
    private BrowserTab? _activeTab;
    private List<BookmarkItem> _bookmarks = new();

    private readonly string _bookmarksFile = Path.Combine(
        AppContext.BaseDirectory, "bookmarks.json");

    // Палитра Chrome Dark
    private readonly Color _chromeStrip = Color.FromArgb(26, 27, 30);
    private readonly Color _chromeToolbar = Color.FromArgb(50, 52, 56);
    private readonly Color _chromeTabInactive = Color.FromArgb(26, 27, 30);
    private readonly Color _chromeTabHover = Color.FromArgb(39, 41, 46);
    private readonly Color _chromeOmnibox = Color.FromArgb(32, 33, 36);
    private readonly Color _chromeOmniboxFocus = Color.FromArgb(22, 23, 26);
    private readonly Color _chromeText = Color.FromArgb(232, 234, 237);
    private readonly Color _chromeMuted = Color.FromArgb(154, 160, 166);
    private readonly Color _chromeAccent = Color.FromArgb(138, 180, 248);

    private const string HomeUrl = "https://www.google.com";

    private sealed class BookmarkItem
    {
        public string Title { get; set; } = "";
        public string Url { get; set; } = "";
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
    }

    public MainForm()
    {
        Text = "FastBrowser";
        Width = 1360;
        Height = 860;
        MinimumSize = new Size(760, 500);
        BackColor = _chromeStrip;
        ForeColor = _chromeText;
        KeyPreview = true;
        DoubleBuffered = true;

        // 1. Полоса вкладок
        _tabStrip = new Panel
        {
            Dock = DockStyle.Top,
            Height = 40,
            BackColor = _chromeStrip
        };
        _tabStrip.Paint += (_, e) =>
        {
            using var pen = new Pen(_chromeToolbar, 1f);
            e.Graphics.DrawLine(pen, 0, _tabStrip.Height - 1, _tabStrip.Width, _tabStrip.Height - 1);
        };

        _btnAddTab = new Button
        {
            Text = "+",
            Width = 30,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            BackColor = _chromeStrip,
            ForeColor = _chromeText,
            Font = new Font("Segoe UI", 12.5F, FontStyle.Regular),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        _btnAddTab.FlatAppearance.BorderSize = 0;
        _btnAddTab.FlatAppearance.MouseOverBackColor = _chromeTabHover;
        _btnAddTab.Click += (_, _) => CreateTab(HomeUrl);
        _tabStrip.Controls.Add(_btnAddTab);

        // 2. Тулбар с навигацией и омнибоксом
        _navBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = _chromeToolbar
        };

        _btnBack = CreateToolbarButton("←", 8);
        _btnForward = CreateToolbarButton("→", 42);
        _btnReload = CreateToolbarButton("↻", 76);
        _btnHome = CreateToolbarButton("⌂", 110);

        _btnBack.Click += (_, _) => _activeTab?.WebView.CoreWebView2?.GoBack();
        _btnForward.Click += (_, _) => _activeTab?.WebView.CoreWebView2?.GoForward();
        _btnReload.Click += (_, _) => _activeTab?.WebView.CoreWebView2?.Reload();
        _btnHome.Click += (_, _) => NavigateCurrentOrNew(HomeUrl);

        _addressContainer = new Panel
        {
            Left = 150,
            Top = 6,
            Height = 32,
            Width = Width - 166,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = _chromeOmnibox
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
            ForeColor = _chromeMuted,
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
            BackColor = _chromeOmnibox,
            ForeColor = _chromeMuted,
            Font = new Font("Segoe UI", 10.5F),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        _btnBookmark.FlatAppearance.BorderSize = 0;
        _btnBookmark.FlatAppearance.MouseOverBackColor = _chromeTabHover;
        _btnBookmark.Click += (_, _) => ToggleCurrentBookmark();

        _addressBar = new TextBox
        {
            Left = 36,
            Top = 7,
            Height = 18,
            Width = _addressContainer.Width - 70,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BorderStyle = BorderStyle.None,
            BackColor = _chromeOmnibox,
            ForeColor = _chromeText,
            Font = new Font("Segoe UI", 10.5F),
            PlaceholderText = "Поиск в Google или введите адрес сайта"
        };
        _addressBar.KeyDown += AddressBar_KeyDown;
        _addressBar.Click += (_, _) => _addressBar.SelectAll();
        _addressBar.GotFocus += (_, _) =>
        {
            _addressContainer.BackColor = _chromeOmniboxFocus;
            _addressBar.BackColor = _chromeOmniboxFocus;
            _btnBookmark.BackColor = _chromeOmniboxFocus;
            _addressContainer.Invalidate();
        };
        _addressBar.LostFocus += (_, _) =>
        {
            _addressContainer.BackColor = _chromeOmnibox;
            _addressBar.BackColor = _chromeOmnibox;
            _btnBookmark.BackColor = _chromeOmnibox;
            _addressContainer.Invalidate();
        };

        _addressContainer.Controls.AddRange(new Control[]
        {
            _securityIcon, _addressBar, _btnBookmark
        });

        _navBar.Controls.AddRange(new Control[]
        {
            _btnBack, _btnForward, _btnReload, _btnHome, _addressContainer
        });

        // 3. Панель закладок
        _bookmarksBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 28,
            BackColor = _chromeToolbar,
            Padding = new Padding(8, 2, 8, 2),
            WrapContents = false,
            AutoScroll = false
        };
        _bookmarksBar.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(40, 41, 44), 1f);
            e.Graphics.DrawLine(pen, 0, _bookmarksBar.Height - 1, _bookmarksBar.Width, _bookmarksBar.Height - 1);
        };
        LoadBookmarks();
        RebuildBookmarksBar();

        // 4. Строка состояния
        _statusBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 20,
            BackColor = _chromeStrip,
            Padding = new Padding(8, 2, 8, 2)
        };
        _statusLabel = new Label
        {
            Text = "Готов",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = _chromeMuted,
            Font = new Font("Segoe UI", 8F),
            AutoEllipsis = true
        };
        _statusBar.Controls.Add(_statusLabel);

        // 5. Контейнер страниц
        _webContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = _chromeToolbar
        };

        Controls.Add(_webContainer);
        Controls.Add(_statusBar);
        Controls.Add(_bookmarksBar);
        Controls.Add(_navBar);
        Controls.Add(_tabStrip);

        KeyDown += MainForm_KeyDown;
        Resize += (_, _) => LayoutTabs();
        Load += (_, _) => CreateTab(HomeUrl);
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
            BackColor = _chromeToolbar,
            ForeColor = _chromeText,
            Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(72, 74, 79);
        btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(88, 90, 96);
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
        using var pen = new Pen(focused ? _chromeAccent : Color.FromArgb(72, 74, 79), focused ? 1.5f : 1f);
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

    // Плавная форма вкладки без квадратных углов
    private static GraphicsPath CreateChromeTabPath(int width, int height)
    {
        var path = new GraphicsPath();
        float w = width;
        float h = height;
        float r = 11f;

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
            BackColor = _chromeStrip,
            Cursor = Cursors.Hand,
            Padding = new Padding(14, 0, 10, 0)
        };

        var closeLabel = new Label
        {
            Text = "✕",
            Dock = DockStyle.Right,
            Width = 20,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = _chromeMuted,
            Font = new Font("Segoe UI", 8F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            BackColor = Color.Transparent
        };

        var titleLabel = new Label
        {
            Text = "Новая вкладка",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = _chromeText,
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
        closeLabel.MouseLeave += (_, _) => { closeLabel.ForeColor = _chromeMuted; };

        tabPanel.MouseEnter += (_, _) => SetHover(true);
        tabPanel.MouseLeave += (_, _) => SetHover(false);
        titleLabel.MouseEnter += (_, _) => SetHover(true);
        titleLabel.MouseLeave += (_, _) => SetHover(false);

        tabPanel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(_chromeStrip);

            bool isActive = _activeTab == tab;
            Color fillColor = isActive
                ? _chromeToolbar
                : (tab.IsHovered ? _chromeTabHover : _chromeTabInactive);

            using var path = CreateChromeTabPath(tabPanel.Width, tabPanel.Height);
            if (isActive || tab.IsHovered)
            {
                using var brush = new SolidBrush(fillColor);
                g.FillPath(brush, path);
            }

            if (isActive)
            {
                using var topAccent = new Pen(_chromeAccent, 1.5f);
                g.DrawArc(topAccent, 1f, 1f, 20f, 20f, 180f, 90f);
                g.DrawLine(topAccent, 11f, 1f, tabPanel.Width - 11f, 1f);
                g.DrawArc(topAccent, tabPanel.Width - 21f, 1f, 20f, 20f, 270f, 90f);
            }
        };

        _tabs.Add(tab);
        _tabStrip.Controls.Add(tabPanel);
        _webContainer.Controls.Add(webView);

        SwitchToTab(tab);
        LayoutTabs();

        try
        {
            await webView.EnsureCoreWebView2Async();

            webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            webView.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled = true;

            webView.CoreWebView2.NavigationStarting += (_, e) =>
            {
                tab.IsLoading = true;
                tab.Url = e.Uri;
                if (_activeTab == tab)
                {
                    _addressBar.Text = e.Uri;
                    UpdateSecurityIcon(e.Uri);
                    _statusLabel.Text = $"Загрузка {e.Uri}...";
                }
            };

            webView.CoreWebView2.NavigationCompleted += (_, _) =>
            {
                tab.IsLoading = false;
                if (_activeTab == tab)
                {
                    _statusLabel.Text = "Готово";
                    UpdateBookmarkStar();
                }
            };

            webView.CoreWebView2.DocumentTitleChanged += (_, _) =>
            {
                var docTitle = webView.CoreWebView2.DocumentTitle;
                tab.Title = string.IsNullOrWhiteSpace(docTitle) ? "Вкладка" : docTitle;
                tab.TitleLabel.Text = tab.IsLoading ? $"↻ {tab.Title}" : tab.Title;
            };

            webView.CoreWebView2.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                CreateTab(e.Uri);
            };

            webView.CoreWebView2.Navigate(initialUrl);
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

    private void SwitchToTab(BrowserTab target)
    {
        _activeTab = target;

        foreach (var t in _tabs)
        {
            bool isCurrent = t == target;
            t.WebView.Visible = isCurrent;
            t.TitleLabel.ForeColor = isCurrent ? _chromeText : _chromeMuted;
            t.TabPanel.Invalidate();
        }

        string currentUrl = target.WebView.Source?.ToString() ?? target.Url;
        _addressBar.Text = currentUrl;
        UpdateSecurityIcon(currentUrl);
        UpdateBookmarkStar();
        _statusLabel.Text = target.IsLoading ? $"Загрузка {currentUrl}..." : "Готово";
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
        int availableWidth = _tabStrip.ClientSize.Width - 52;
        int count = Math.Max(1, _tabs.Count);
        int tabWidth = Math.Clamp(availableWidth / count, 110, 235);

        int x = 8;
        foreach (var tab in _tabs)
        {
            tab.TabPanel.Left = x;
            tab.TabPanel.Top = 6;
            tab.TabPanel.Width = tabWidth;
            tab.TabPanel.Invalidate();
            x += tabWidth + 4;
        }

        _btnAddTab.Left = x + 6;
        _btnAddTab.Top = 8;
    }

    private void UpdateSecurityIcon(string url)
    {
        if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            _securityIcon.Text = "🔒";
            _securityIcon.ForeColor = _chromeAccent;
        }
        else
        {
            _securityIcon.Text = "ⓘ";
            _securityIcon.ForeColor = _chromeMuted;
        }
    }

    private void LoadBookmarks()
    {
        try
        {
            if (File.Exists(_bookmarksFile))
            {
                var json = File.ReadAllText(_bookmarksFile);
                var loaded = JsonSerializer.Deserialize<List<BookmarkItem>>(json);
                if (loaded is { Count: > 0 })
                {
                    _bookmarks = loaded;
                    return;
                }
            }
        }
        catch { }

        _bookmarks = new List<BookmarkItem>
        {
            new() { Title = "Google", Url = "https://www.google.com" },
            new() { Title = "YouTube", Url = "https://www.youtube.com" },
            new() { Title = "GitHub", Url = "https://github.com" }
        };
    }

    private void SaveBookmarks()
    {
        try
        {
            var json = JsonSerializer.Serialize(_bookmarks, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_bookmarksFile, json);
        }
        catch { }
    }

    private void RebuildBookmarksBar()
    {
        _bookmarksBar.Controls.Clear();
        foreach (var bm in _bookmarks)
        {
            var itemBtn = new Button
            {
                Text = bm.Title,
                AutoSize = true,
                Height = 22,
                FlatStyle = FlatStyle.Flat,
                BackColor = _chromeToolbar,
                ForeColor = _chromeText,
                Font = new Font("Segoe UI", 8.5F),
                Margin = new Padding(2, 1, 4, 1),
                Padding = new Padding(6, 0, 6, 0),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            itemBtn.FlatAppearance.BorderSize = 0;
            itemBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(72, 74, 79);
            string targetUrl = bm.Url;
            itemBtn.Click += (_, _) => NavigateCurrentOrNew(targetUrl);
            _bookmarksBar.Controls.Add(itemBtn);
        }
    }

    private void ToggleCurrentBookmark()
    {
        if (_activeTab == null) return;
        string currentUrl = _activeTab.WebView.Source?.ToString() ?? _activeTab.Url;
        if (string.IsNullOrWhiteSpace(currentUrl)) return;

        var existing = _bookmarks.FirstOrDefault(b => b.Url.Equals(currentUrl, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            _bookmarks.Remove(existing);
        }
        else
        {
            string title = string.IsNullOrWhiteSpace(_activeTab.Title) ? currentUrl : _activeTab.Title;
            if (title.Length > 24) title = title[..24] + "…";
            _bookmarks.Add(new BookmarkItem { Title = title, Url = currentUrl });
        }

        SaveBookmarks();
        RebuildBookmarksBar();
        UpdateBookmarkStar();
    }

    private void UpdateBookmarkStar()
    {
        if (_activeTab == null) return;
        string currentUrl = _activeTab.WebView.Source?.ToString() ?? _activeTab.Url;
        bool saved = _bookmarks.Any(b => b.Url.Equals(currentUrl, StringComparison.OrdinalIgnoreCase));
        _btnBookmark.Text = saved ? "★" : "☆";
        _btnBookmark.ForeColor = saved ? _chromeAccent : _chromeMuted;
    }

    private void NavigateCurrentOrNew(string url)
    {
        if (_activeTab?.WebView.CoreWebView2 != null)
            _activeTab.WebView.CoreWebView2.Navigate(url);
        else
            CreateTab(url);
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
        else if (e.KeyCode == Keys.F5 || (e.Control && e.KeyCode == Keys.R))
        {
            e.SuppressKeyPress = true;
            _activeTab?.WebView.CoreWebView2?.Reload();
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
}
