using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace KidsGamesBrowser
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class MainForm : Form
    {
        private const string AllowedHost = "leiser1234.github.io";
        private const string FrontpageBaseUrl = "https://leiser1234.github.io/frontpage/";
        private const string HomeUrl = "https://leiser1234.github.io/frontpage/?kids=1";

        private static readonly string[] BlockedPathPrefixes =
        {
            "/androidmp3",
            "/sugarwood5"
        };

        private readonly Panel _topBar;
        private readonly Button _homeButton;
        private readonly Button _backButton;
        private readonly Button _refreshButton;
        private readonly Button _fullscreenButton;
        private readonly Label _titleLabel;
        private readonly Label _shieldBadge;
        private readonly Panel _toastPanel;
        private readonly Label _toastLabel;
        private readonly WebView2 _webView;

        private readonly Timer _toastTimer;
        private readonly Timer _autoRefreshTimer;

        private bool _isFullscreen;
        private FormWindowState _savedWindowState;
        private FormBorderStyle _savedBorderStyle;
        private Rectangle _savedBounds;

        private string _lastFrontpageTag;
        private bool _checkingUpdate;
        private DateTime _lastFocusCheckUtc = DateTime.UtcNow;

        public MainForm()
        {
            Text = "Kids Games";
            Width = 1280;
            Height = 820;
            MinimumSize = new Size(800, 540);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(11, 16, 32);
            AllowDrop = false;
            KeyPreview = true;

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                // Ignore if icon cannot be extracted
            }

            // Top bar
            _topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = Color.FromArgb(15, 22, 42),
                Padding = new Padding(10, 7, 10, 7)
            };
            _topBar.Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(38, 52, 82), 1))
                {
                    e.Graphics.DrawLine(pen, 0, _topBar.Height - 1, _topBar.Width, _topBar.Height - 1);
                }
            };

            var leftFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                WrapContents = false,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            _homeButton = CreateToolbarButton("Home", Color.FromArgb(56, 189, 248), Color.FromArgb(11, 16, 32), true);
            _homeButton.Click += (s, e) => GoHome(forceFresh: true);

            _backButton = CreateToolbarButton("Back", Color.FromArgb(30, 41, 69), Color.FromArgb(226, 232, 240), false);
            _backButton.Enabled = false;
            _backButton.Click += (s, e) =>
            {
                if (_webView.CoreWebView2 != null && _webView.CoreWebView2.CanGoBack && !IsFrontpageUri(CurrentUri))
                {
                    _webView.CoreWebView2.GoBack();
                }
            };

            _refreshButton = CreateToolbarButton("Refresh", Color.FromArgb(30, 41, 69), Color.FromArgb(226, 232, 240), false);
            _refreshButton.Click += (s, e) => RefreshCurrentPage();

            leftFlow.Controls.Add(_homeButton);
            leftFlow.Controls.Add(_backButton);
            leftFlow.Controls.Add(_refreshButton);

            var rightFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            _shieldBadge = new Label
            {
                Text = "Kid-Safe",
                AutoSize = true,
                ForeColor = Color.FromArgb(110, 231, 183),
                BackColor = Color.FromArgb(16, 65, 58),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Padding = new Padding(9, 5, 9, 5),
                Margin = new Padding(0, 4, 8, 0)
            };

            _fullscreenButton = CreateToolbarButton("Fullscreen (F11)", Color.FromArgb(30, 41, 69), Color.FromArgb(226, 232, 240), false);
            _fullscreenButton.Click += (s, e) => ToggleFullscreen();

            rightFlow.Controls.Add(_shieldBadge);
            rightFlow.Controls.Add(_fullscreenButton);

            _titleLabel = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Kids Games",
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.FromArgb(241, 245, 249),
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                AutoEllipsis = true
            };

            _topBar.Controls.Add(_titleLabel);
            _topBar.Controls.Add(leftFlow);
            _topBar.Controls.Add(rightFlow);

            // Toast notification banner (non-blocking)
            _toastPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 32,
                BackColor = Color.FromArgb(153, 27, 27),
                Visible = false
            };
            _toastLabel = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            _toastPanel.Controls.Add(_toastLabel);

            // WebView2 host
            _webView = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Color.FromArgb(11, 16, 32),
                AllowExternalDrop = false
            };
            _webView.KeyDown += OnFormKeyDown;

            Controls.Add(_webView);
            Controls.Add(_toastPanel);
            Controls.Add(_topBar);

            _toastTimer = new Timer { Interval = 2800 };
            _toastTimer.Tick += (s, e) =>
            {
                _toastTimer.Stop();
                _toastPanel.Visible = false;
            };

            // Check every 60s for frontpage updates (only reloads when sitting on frontpage)
            _autoRefreshTimer = new Timer { Interval = 60000 };
            _autoRefreshTimer.Tick += async (s, e) => await CheckFrontpageUpdateAsync();

            Load += async (s, e) => await InitializeWebViewAsync();
            Activated += async (s, e) =>
            {
                if ((DateTime.UtcNow - _lastFocusCheckUtc).TotalSeconds >= 45)
                {
                    _lastFocusCheckUtc = DateTime.UtcNow;
                    await CheckFrontpageUpdateAsync();
                }
            };
            KeyDown += OnFormKeyDown;
        }

        private Uri CurrentUri
        {
            get
            {
                try
                {
                    return _webView.Source;
                }
                catch
                {
                    return null;
                }
            }
        }

        private static Button CreateToolbarButton(string text, Color bg, Color fg, bool bold)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                FlatStyle = FlatStyle.Flat,
                BackColor = bg,
                ForeColor = fg,
                Font = new Font("Segoe UI", 9f, bold ? FontStyle.Bold : FontStyle.Regular),
                Padding = new Padding(10, 2, 10, 2),
                Height = 32,
                Margin = new Padding(0, 0, 8, 0),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = ControlPaint.Light(bg, 0.12f);
            btn.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(bg, 0.08f);
            return btn;
        }

        private async Task InitializeWebViewAsync()
        {
            try
            {
                string userDataFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "KidsGamesBrowser",
                    "WebView2Data"
                );
                Directory.CreateDirectory(userDataFolder);

                var envOptions = new CoreWebView2EnvironmentOptions("--disable-features=msWebOOUI,msPdfOOUI");
                var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder, envOptions);
                await _webView.EnsureCoreWebView2Async(env);

                var core = _webView.CoreWebView2;
                var settings = core.Settings;

                // Lock down browser chrome and shortcuts
                settings.AreDefaultContextMenusEnabled = false;
                settings.AreDevToolsEnabled = false;
                settings.AreBrowserAcceleratorKeysEnabled = false;
                settings.IsStatusBarEnabled = false;
                settings.IsZoomControlEnabled = false;
                settings.IsPinchZoomEnabled = false;
                settings.IsGeneralAutofillEnabled = false;
                settings.IsPasswordAutosaveEnabled = false;
                settings.IsBuiltInErrorPageEnabled = false;
                settings.AreDefaultScriptDialogsEnabled = true;

                // Strict navigation & popup controls
                core.NavigationStarting += OnNavigationStarting;
                core.FrameNavigationStarting += OnFrameNavigationStarting;
                core.NewWindowRequested += OnNewWindowRequested;
                core.DownloadStarting += OnDownloadStarting;
                core.PermissionRequested += OnPermissionRequested;
                core.DocumentTitleChanged += (s, e) => UpdateHeaderState();
                core.SourceChanged += (s, e) => UpdateHeaderState();
                core.NavigationCompleted += OnNavigationCompleted;
                core.ContainsFullScreenElementChanged += (s, e) =>
                {
                    if (core.ContainsFullScreenElement != _isFullscreen)
                    {
                        ToggleFullscreen();
                    }
                };

                // Record current frontpage ETag/Last-Modified and open fresh
                _lastFrontpageTag = await FetchFrontpageTagAsync();
                GoHome(forceFresh: true);
                _autoRefreshTimer.Start();
            }
            catch (WebView2RuntimeNotFoundException)
            {
                MessageBox.Show(
                    "Microsoft Edge WebView2 Runtime is required to run Kids Games.\n\n" +
                    "Please install the Microsoft Edge WebView2 Runtime from Microsoft and relaunch.",
                    "Kids Games",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Could not start the game browser:\n\n" + ex.Message,
                    "Kids Games",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                Close();
            }
        }

        private static bool IsFrontpageUri(Uri uri)
        {
            if (uri == null || !uri.IsAbsoluteUri) return false;
            if (!string.Equals(uri.Host, AllowedHost, StringComparison.OrdinalIgnoreCase)) return false;
            string path = uri.AbsolutePath.TrimEnd('/').ToLowerInvariant();
            return path == "/frontpage" || path == "/frontpage/index.html";
        }

        private static bool IsAllowedNavigationUrl(string url, out string rewrittenUrl)
        {
            rewrittenUrl = null;
            if (string.IsNullOrWhiteSpace(url)) return false;

            if (url.Equals("about:blank", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("blob:", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri))
            {
                return false;
            }

            if (!string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!string.Equals(uri.Host, AllowedHost, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string lowerPath = uri.AbsolutePath.ToLowerInvariant();
            foreach (string blocked in BlockedPathPrefixes)
            {
                if (lowerPath == blocked || lowerPath.StartsWith(blocked + "/", StringComparison.Ordinal))
                {
                    return false;
                }
            }

            // Always enforce ?kids=1 when loading the frontpage
            if (IsFrontpageUri(uri) && uri.Query.IndexOf("kids=1", StringComparison.OrdinalIgnoreCase) < 0)
            {
                rewrittenUrl = HomeUrl;
            }

            return true;
        }

        private void OnNavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            string rewritten;
            if (!IsAllowedNavigationUrl(e.Uri, out rewritten))
            {
                e.Cancel = true;
                ShowToast("External link blocked — staying inside Kids Games", isError: true);
                return;
            }

            if (!string.IsNullOrEmpty(rewritten))
            {
                e.Cancel = true;
                BeginInvoke((Action)(() =>
                {
                    if (_webView.CoreWebView2 != null)
                    {
                        _webView.CoreWebView2.Navigate(rewritten);
                    }
                }));
            }
        }

        private void OnFrameNavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            string ignored;
            if (!IsAllowedNavigationUrl(e.Uri, out ignored))
            {
                e.Cancel = true;
            }
        }

        private void OnNewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            // Never allow opening a separate browser window
            e.Handled = true;

            string rewritten;
            if (IsAllowedNavigationUrl(e.Uri, out rewritten))
            {
                string target = string.IsNullOrEmpty(rewritten) ? e.Uri : rewritten;
                if (_webView.CoreWebView2 != null)
                {
                    _webView.CoreWebView2.Navigate(target);
                }
            }
            else
            {
                ShowToast("External link blocked — staying inside Kids Games", isError: true);
            }
        }

        private void OnDownloadStarting(object sender, CoreWebView2DownloadStartingEventArgs e)
        {
            e.Cancel = true;
            e.Handled = true;
            ShowToast("Downloads are disabled in Kid-Safe mode", isError: true);
        }

        private void OnPermissionRequested(object sender, CoreWebView2PermissionRequestedEventArgs e)
        {
            e.State = CoreWebView2PermissionState.Deny;
        }

        private void OnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            UpdateHeaderState();

            if (!e.IsSuccess &&
                e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled &&
                e.WebErrorStatus != CoreWebView2WebErrorStatus.ConnectionAborted)
            {
                ShowOfflinePage();
            }
        }

        private void ShowOfflinePage()
        {
            if (_webView.CoreWebView2 == null) return;
            string html =
                "<!doctype html><html><head><meta charset='utf-8'><title>Kids Games</title>" +
                "<style>body{margin:0;height:100vh;display:grid;place-items:center;background:#0b1020;color:#f1f5f9;" +
                "font-family:'Segoe UI',sans-serif;text-align:center;padding:24px}" +
                ".box{max-width:440px;padding:28px;border-radius:18px;background:#141c33;border:1px solid rgba(148,163,184,.25)}" +
                "h1{margin:0 0 10px;font-size:22px}p{margin:0 0 20px;color:#94a3b8;font-size:15px}" +
                "a{display:inline-block;padding:10px 20px;border-radius:10px;background:#38bdf8;color:#0b1020;" +
                "text-decoration:none;font-weight:700}</style></head>" +
                "<body><div class='box'><h1>Could not load page</h1>" +
                "<p>Check the internet connection and try again.</p>" +
                "<a href='" + HomeUrl + "'>Back to Kids Games</a></div></body></html>";
            _webView.CoreWebView2.NavigateToString(html);
        }

        private void GoHome(bool forceFresh)
        {
            if (_webView.CoreWebView2 == null) return;
            string url = forceFresh
                ? HomeUrl + "&_r=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                : HomeUrl;
            _webView.CoreWebView2.Navigate(url);
        }

        private void RefreshCurrentPage()
        {
            if (_webView.CoreWebView2 == null) return;
            if (IsFrontpageUri(CurrentUri))
            {
                GoHome(forceFresh: true);
            }
            else
            {
                _webView.CoreWebView2.Reload();
            }
        }

        private void UpdateHeaderState()
        {
            if (_webView.CoreWebView2 == null) return;

            bool onFrontpage = IsFrontpageUri(CurrentUri);
            _backButton.Enabled = _webView.CoreWebView2.CanGoBack && !onFrontpage;

            string title = _webView.CoreWebView2.DocumentTitle;
            if (string.IsNullOrWhiteSpace(title) || onFrontpage)
            {
                title = "Kids Games";
            }

            _titleLabel.Text = title;
            Text = title == "Kids Games" ? "Kids Games" : title + " — Kids Games";
        }

        private void ShowToast(string message, bool isError)
        {
            _toastPanel.BackColor = isError
                ? Color.FromArgb(153, 27, 27)
                : Color.FromArgb(15, 118, 110);
            _toastLabel.Text = message;
            _toastPanel.Visible = true;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private async Task<string> FetchFrontpageTagAsync()
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(FrontpageBaseUrl + "?_chk=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                req.Method = "HEAD";
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;
                req.UserAgent = "KidsGamesBrowser/1.0";
                req.Headers["Cache-Control"] = "no-cache";

                using (var resp = (HttpWebResponse)await req.GetResponseAsync())
                {
                    string etag = resp.Headers["ETag"] ?? "";
                    string lastMod = resp.Headers["Last-Modified"] ?? "";
                    string tag = etag + "|" + lastMod;
                    return string.IsNullOrWhiteSpace(tag.Replace("|", "")) ? null : tag;
                }
            }
            catch
            {
                return null;
            }
        }

        private async Task CheckFrontpageUpdateAsync()
        {
            if (_checkingUpdate || _webView.CoreWebView2 == null) return;
            if (!IsFrontpageUri(CurrentUri)) return;

            _checkingUpdate = true;
            try
            {
                string latestTag = await FetchFrontpageTagAsync();
                if (!string.IsNullOrEmpty(latestTag))
                {
                    if (!string.IsNullOrEmpty(_lastFrontpageTag) &&
                        !string.Equals(_lastFrontpageTag, latestTag, StringComparison.Ordinal))
                    {
                        _lastFrontpageTag = latestTag;
                        if (IsFrontpageUri(CurrentUri))
                        {
                            GoHome(forceFresh: true);
                            ShowToast("Front page updated with latest games!", isError: false);
                        }
                    }
                    else if (string.IsNullOrEmpty(_lastFrontpageTag))
                    {
                        _lastFrontpageTag = latestTag;
                    }
                }
            }
            finally
            {
                _checkingUpdate = false;
            }
        }

        private void ToggleFullscreen()
        {
            if (!_isFullscreen)
            {
                _savedWindowState = WindowState;
                _savedBorderStyle = FormBorderStyle;
                _savedBounds = Bounds;

                _topBar.Visible = false;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Normal;
                Bounds = Screen.FromControl(this).Bounds;
                _isFullscreen = true;
                ShowToast("Fullscreen — press F11 to show toolbar", isError: false);
            }
            else
            {
                FormBorderStyle = _savedBorderStyle;
                WindowState = _savedWindowState;
                if (_savedWindowState == FormWindowState.Normal)
                {
                    Bounds = _savedBounds;
                }
                _topBar.Visible = true;
                _isFullscreen = false;
            }
        }

        private void OnFormKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F11)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                ToggleFullscreen();
            }
            else if (e.Alt && e.KeyCode == Keys.Home)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                GoHome(forceFresh: true);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _toastTimer.Dispose();
                _autoRefreshTimer.Dispose();
                _webView.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
