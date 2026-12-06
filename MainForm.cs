using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace FastBrowser;

public class MainForm : Form
{
    private readonly Panel _topBar;
    private readonly Button _btnBack;
    private readonly Button _btnForward;
    private readonly Button _btnReload;
    private readonly Button _btnNewTab;
    private readonly Button _btnCloseTab;
    private readonly TextBox _addressBar;
    private readonly TabControl _tabControl;

    private readonly Color _bgDark = Color.FromArgb(32, 33, 36);
    private readonly Color _bgBar = Color.FromArgb(41, 42, 45);
    private readonly Color _bgInput = Color.FromArgb(24, 25, 28);
    private readonly Color _fgLight = Color.FromArgb(232, 234, 237);

    public MainForm()
    {
        Text = "FastBrowser";
        Width = 1280;
        Height = 820;
        BackColor = _bgDark;
        ForeColor = _fgLight;

        _topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 44,
            BackColor = _bgBar,
            Padding = new Padding(6)
        };

        _btnBack = CreateNavButton("←", 6);
        _btnForward = CreateNavButton("→", 44);
        _btnReload = CreateNavButton("↻", 82);
        _btnNewTab = CreateNavButton("+", 120);
        _btnCloseTab = CreateNavButton("✕", 158);

        _btnBack.Click += (_, _) => CurrentWebView?.CoreWebView2?.GoBack();
        _btnForward.Click += (_, _) => CurrentWebView?.CoreWebView2?.GoForward();
        _btnReload.Click += (_, _) => CurrentWebView?.CoreWebView2?.Reload();
        _btnNewTab.Click += (_, _) => AddNewTab("https://duckduckgo.com");
        _btnCloseTab.Click += (_, _) => CloseCurrentTab();

        _addressBar = new TextBox
        {
            Left = 202,
            Top = 8,
            Width = Width - 224,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = _bgInput,
            ForeColor = _fgLight,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 10.5F)
        };
        _addressBar.KeyDown += AddressBar_KeyDown;

        _topBar.Controls.AddRange(new Control[]
        {
            _btnBack, _btnForward, _btnReload, _btnNewTab, _btnCloseTab, _addressBar
        });

        _tabControl = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5F)
        };
        _tabControl.SelectedIndexChanged += (_, _) => SyncAddressBarWithCurrentTab();

        Controls.Add(_tabControl);
        Controls.Add(_topBar);

        Load += (_, _) => AddNewTab("https://duckduckgo.com");
    }

    private Button CreateNavButton(string text, int left)
    {
        return new Button
        {
            Text = text,
            Left = left,
            Top = 6,
            Width = 34,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            BackColor = _bgBar,
            ForeColor = _fgLight,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            TabStop = false
        };
    }

    private WebView2? CurrentWebView =>
        _tabControl.SelectedTab?.Controls.OfType<WebView2>().FirstOrDefault();

    private async void AddNewTab(string initialUrl)
    {
        var tabPage = new TabPage("Новая вкладка")
        {
            BackColor = _bgDark
        };

        var webView = new WebView2
        {
            Dock = DockStyle.Fill
        };

        tabPage.Controls.Add(webView);
        _tabControl.TabPages.Add(tabPage);
        _tabControl.SelectedTab = tabPage;

        try
        {
            await webView.EnsureCoreWebView2Async();

            webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            webView.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled = true;

            webView.CoreWebView2.NavigationStarting += (_, e) =>
            {
                if (_tabControl.SelectedTab == tabPage)
                    _addressBar.Text = e.Uri;
            };

            webView.CoreWebView2.DocumentTitleChanged += (_, _) =>
            {
                var title = webView.CoreWebView2.DocumentTitle;
                tabPage.Text = string.IsNullOrWhiteSpace(title)
                    ? "Вкладка"
                    : (title.Length > 22 ? title[..22] + "…" : title);
            };

            webView.CoreWebView2.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                AddNewTab(e.Uri);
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

    private void CloseCurrentTab()
    {
        if (_tabControl.TabPages.Count <= 1)
        {
            Close();
            return;
        }

        var tab = _tabControl.SelectedTab;
        if (tab == null) return;

        var webView = tab.Controls.OfType<WebView2>().FirstOrDefault();
        webView?.Dispose();
        _tabControl.TabPages.Remove(tab);
        tab.Dispose();
    }

    private void SyncAddressBarWithCurrentTab()
    {
        var uri = CurrentWebView?.Source?.ToString();
        _addressBar.Text = uri ?? string.Empty;
    }

    private void AddressBar_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true;
        NavigateInput(_addressBar.Text);
    }

    private void NavigateInput(string rawInput)
    {
        var input = rawInput.Trim();
        if (string.IsNullOrWhiteSpace(input) || CurrentWebView?.CoreWebView2 == null)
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
            targetUrl = "https://duckduckgo.com/?q=" + Uri.EscapeDataString(input);
        }

        CurrentWebView.CoreWebView2.Navigate(targetUrl);
    }
}
