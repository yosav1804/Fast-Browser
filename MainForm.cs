using System.Drawing.Drawing2D;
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
    private readonly Panel _addressContainer;
    private readonly TextBox _addressBar;
    private readonly Panel _webContainer;

    private readonly List<BrowserTab> _tabs = new();
    private BrowserTab? _activeTab;

    // Цвета в стиле тёмного Chrome
    private readonly Color _bgTabStrip = Color.FromArgb(24, 25, 28);
    private readonly Color _bgNavBar = Color.FromArgb(41, 42, 45);
    private readonly Color _bgTabInactive = Color.FromArgb(30, 31, 34);
    private readonly Color _bgTabHover = Color.FromArgb(36, 37, 41);
    private readonly Color _bgAddress = Color.FromArgb(28, 29, 32);
    private readonly Color _fgPrimary = Color.FromArgb(232, 234, 237);
    private readonly Color _fgSecondary = Color.FromArgb(154, 160, 166);
    private readonly Color _accentBlue = Color.FromArgb(138, 180, 248);

    private const string HomeUrl = "https://www.google.com";

    private sealed class BrowserTab
    {
        public required Panel TabPanel { get; init; }
        public required Label TitleLabel { get; init; }
        public required Label CloseLabel { get; init; }
        public required WebView2 WebView { get; init; }
        public string Title { get; set; } = "Новая вкладка";
        public string Url { get; set; } = HomeUrl;
    }

    public MainForm()
    {
        Text = "FastBrowser";
        Width = 1320;
        Height = 840;
        MinimumSize = new Size(720, 480);
        BackColor = _bgTabStrip;
        ForeColor = _fgPrimary;
        KeyPreview = true;
        DoubleBuffered = true;

        // 1. Верхняя полоса вкладок
        _tabStrip = new Panel
        {
            Dock = DockStyle.Top,
            Height = 38,
            BackColor = _bgTabStrip,
            Padding = new Padding(8, 6, 8, 0)
        };

        _btnAddTab = new Button
        {
            Text = "+",
            Width = 30,
            Height = 28,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgTabStrip,
            ForeColor = _fgPrimary,
            Font = new Font("Segoe UI", 12F, FontStyle.Regular),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        _btnAddTab.FlatAppearance.BorderSize = 0;
        _btnAddTab.FlatAppearance.MouseOverBackColor = _bgNavBar;
        _btnAddTab.Click += (_, _) => CreateTab(HomeUrl);
        _tabStrip.Controls.Add(_btnAddTab);

        // 2. Панель навигации и адресной строки
        _navBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = _bgNavBar,
            Padding = new Padding(8, 6, 12, 6)
        };

        _btnBack = CreateIconButton("←", 8);
        _btnForward = CreateIconButton("→", 44);
        _btnReload = CreateIconButton("↻", 80);

        _btnBack.Click += (_, _) => _activeTab?.WebView.CoreWebView2?.GoBack();
        _btnForward.Click += (_, _) => _activeTab?.WebView.CoreWebView2?.GoForward();
        _btnReload.Click += (_, _) => _activeTab?.WebView.CoreWebView2?.Reload();

        // Закруглённый контейнер для адресной строки
        _addressContainer = new Panel
        {
            Left = 124,
            Top = 6,
            Height = 34,
            Width = Width - 140,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = _bgAddress,
            Padding = new Padding(14, 6, 14, 6)
        };
        _addressContainer.Paint += (_, e) => DrawRoundedBorder(e.Graphics, _addressContainer, 16);
        _addressContainer.Resize += (_, _) => _addressContainer.Invalidate();

        _addressBar = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = _bgAddress,
            ForeColor = _fgPrimary,
            Font = new Font("Segoe UI", 10.5F),
            PlaceholderText = "Введите запрос в Google или URL..."
        };
        _addressBar.KeyDown += AddressBar_KeyDown;
        _addressBar.Click += (_, _) => _addressBar.SelectAll();

        _addressContainer.Controls.Add(_addressBar);

        _navBar.Controls.AddRange(new Control[]
        {
            _btnBack, _btnForward, _btnReload, _addressContainer
        });

        // 3. Контейнер для WebView2
        _webContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = _bgTabStrip
        };

        Controls.Add(_webContainer);
        Controls.Add(_navBar);
        Controls.Add(_tabStrip);

        KeyDown += MainForm_KeyDown;
        Resize += (_, _) => LayoutTabs();
        Load += (_, _) => CreateTab(HomeUrl);
    }

    private Button CreateIconButton(string symbol, int left)
    {
        var btn = new Button
        {
            Text = symbol,
            Left = left,
            Top = 6,
            Width = 32,
            Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgNavBar,
            ForeColor = _fgPrimary,
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(55, 57, 61);
        btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(68, 70, 75);
        return btn;
    }

    private static void DrawRoundedBorder(Graphics g, Control control, int radius)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, control.Width - 1, control.Height - 1);
        using var path = new GraphicsPath();
        int d = radius * 2;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();

        control.Region = new Region(path);
        using var pen = new Pen(Color.FromArgb(62, 65, 70), 1f);
        g.DrawPath(pen, path);
    }

    private async void CreateTab(string initialUrl)
    {
        var tabPanel = new Panel
        {
            Height = 32,
            BackColor = _bgTabInactive,
            Cursor = Cursors.Hand,
            Padding = new Padding(10, 0, 6, 0)
        };

        var closeLabel = new Label
        {
            Text = "✕",
            Dock = DockStyle.Right,
            Width = 22,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = _fgSecondary,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };

        var titleLabel = new Label
        {
            Text = "Новая вкладка",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = _fgPrimary,
            Font = new Font("Segoe UI", 9F),
            AutoEllipsis = true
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

        // События вкладки
        tabPanel.Click += (_, _) => SwitchToTab(tab);
        titleLabel.Click += (_, _) => SwitchToTab(tab);
        closeLabel.Click += (_, _) => CloseTab(tab);

        closeLabel.MouseEnter += (_, _) => closeLabel.ForeColor = Color.White;
        closeLabel.MouseLeave += (_, _) => closeLabel.ForeColor = _fgSecondary;

        tabPanel.MouseEnter += (_, _) =>
        {
            if (_activeTab != tab) tabPanel.BackColor = _bgTabHover;
        };
        tabPanel.MouseLeave += (_, _) =>
        {
            if (_activeTab != tab) tabPanel.BackColor = _bgTabInactive;
        };
        titleLabel.MouseEnter += (_, _) =>
        {
            if (_activeTab != tab) tabPanel.BackColor = _bgTabHover;
        };
        titleLabel.MouseLeave += (_, _) =>
        {
            if (_activeTab != tab) tabPanel.BackColor = _bgTabInactive;
        };

        // Верхняя полоска-акцент на активной вкладке
        tabPanel.Paint += (_, e) =>
        {
            if (_activeTab == tab)
            {
                using var brush = new SolidBrush(_accentBlue);
                e.Graphics.FillRectangle(brush, 0, 0, tabPanel.Width, 2);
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
                tab.Url = e.Uri;
                if (_activeTab == tab)
                    _addressBar.Text = e.Uri;
            };

            webView.CoreWebView2.DocumentTitleChanged += (_, _) =>
            {
                var docTitle = webView.CoreWebView2.DocumentTitle;
                tab.Title = string.IsNullOrWhiteSpace(docTitle) ? "Вкладка" : docTitle;
                tab.TitleLabel.Text = tab.Title;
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
            t.TabPanel.BackColor = isCurrent ? _bgNavBar : _bgTabInactive;
            t.TitleLabel.ForeColor = isCurrent ? _fgPrimary : _fgSecondary;
            t.TabPanel.Invalidate();
        }

        _addressBar.Text = target.WebView.Source?.ToString() ?? target.Url;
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
        int tabWidth = Math.Clamp(availableWidth / count, 95, 220);

        int x = 8;
        foreach (var tab in _tabs)
        {
            tab.TabPanel.Left = x;
            tab.TabPanel.Top = 6;
            tab.TabPanel.Width = tabWidth;
            x += tabWidth + 4;
        }

        _btnAddTab.Left = x + 2;
        _btnAddTab.Top = 7;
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
