using System;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal sealed partial class MainWindow : Form
{
    const string Portal = "https://qzone.qq.com/";
    readonly WebView2 panel = new WebView2(), site = new WebView2();
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    readonly Timer tick = new Timer { Interval = 850 };
    readonly string script = Boot.Read("feed.js");
    Session run = new Session();
    double dpi = 1;
    bool panelReady, busy, clearing, navigating, locked, expectedRefresh, disposed;
    int revision;
    DateTime loadedAt, checkAt;
    string lastPanel;
    CoreWebView2 Page { get { return site.CoreWebView2; } }
    CoreWebView2 ControlsPage { get { return panel.CoreWebView2; } }
    int Px(int pixels) { return (int)Math.Round(pixels * dpi); }
    public MainWindow()
    {
        Text = "空间点赞助手   ·   QQ 空间";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Color.White;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        using (var g = CreateGraphics()) dpi = g.DpiX / 96.0;
        var screen = Screen.FromControl(this).WorkingArea;
        MinimumSize = new Size(Math.Min(Px(920),screen.Width), Math.Min(Px(608),screen.Height));
        Size = new Size(Math.Min(Px(1404),screen.Width - Px(22)),Math.Min(Px(858),screen.Height - Px(22)));
        panel.AllowExternalDrop = site.AllowExternalDrop = false;
        panel.DefaultBackgroundColor = site.DefaultBackgroundColor = Color.White;
        Controls.AddRange(new Control[] {site, panel});
        Resize += delegate { Fit(); };
        Shown += Initialize;
        tick.Tick += async delegate { await Poll(); };
        FormClosing += delegate { disposed = true; revision++; tick.Stop(); };
        FormClosed += delegate { tick.Dispose(); };
        Fit();
#if SELFTEST
        ShowInTaskbar = false;
        Location = new Point(-12000,-12000);
        StartPosition = FormStartPosition.Manual;
#endif
    }
    void Fit()
    {
        if (WindowState == FormWindowState.Minimized || ClientSize.Width < 400) return;
        int split = Px(316);
        panel.SetBounds(0,0,split,ClientSize.Height);
        site.SetBounds(split,0,ClientSize.Width - split, ClientSize.Height);
        if (Page != null) {
            // The desktop Qzone page expects about 1040 CSS pixels.
            site.ZoomFactor = Math.Max(0.48,Math.Min(1.0,Math.Min(site.Width / (dpi*1040), site.Height / (dpi*658))));
        }
    }
    async void Initialize(object sender, EventArgs e)
    {
        try {
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Boot.Root,"Browser"));
            if (disposed) return;
            await Task.WhenAll(panel.EnsureCoreWebView2Async(env), site.EnsureCoreWebView2Async(env));
            if (disposed) return;
            foreach (var web in new[] {Page,ControlsPage}) {
                web.Settings.AreHostObjectsAllowed = false;
                web.Settings.AreDevToolsEnabled = false;
                web.Settings.AreDefaultContextMenusEnabled = false;
                web.Settings.AreBrowserAcceleratorKeysEnabled = false;
                web.Settings.IsStatusBarEnabled = false;
                web.Settings.IsZoomControlEnabled = false;
                web.Profile.IsPasswordAutosaveEnabled = false;
                web.Profile.IsGeneralAutofillEnabled = false;
                web.NewWindowRequested += (s,a) => { a.Handled = true; };
                web.DownloadStarting += (s,a) => { a.Cancel = true; };
                web.PermissionRequested += (s,a) => { a.State = CoreWebView2PermissionState.Deny; };
            }
            Page.Settings.IsWebMessageEnabled = false;
            Page.NavigationStarting += BeforeNavigation;
            Page.NavigationCompleted += AfterNavigation;
            Page.ProcessFailed += (s,a) => {
                if (a.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited ||
                    a.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
                    Block("浏览器已退出","请关闭并重新打开助手。");
            };
            ControlsPage.NavigationStarting += (s,a) => {
                // NavigateToString starts on a data: URL, then commits as about:blank.
                if (panelReady || !(a.Uri == "about:blank" || a.Uri.StartsWith("data:text/html",StringComparison.OrdinalIgnoreCase))) a.Cancel = true;
#if SELFTEST
                Log("UI starting " + a.Uri.Substring(0,Math.Min(30,a.Uri.Length)) + " cancel=" + a.Cancel);
#endif
            };
            ControlsPage.NavigationCompleted += (s,a) => {
#if SELFTEST
                Log("UI completed " + a.WebErrorStatus + " " + ControlsPage.Source.Substring(0, Math.Min(30,ControlsPage.Source.Length)));
#endif
                if (a.IsSuccess) { panelReady = true; Publish(); }
            };
            ControlsPage.WebMessageReceived += OnCommand;
            ControlsPage.NavigateToString(Boot.Read("panel.html"));
            Fit();
            tick.Start();
#if SELFTEST
            await TestWindow();
#else
            Page.Navigate(Portal);
#endif
        } catch (Exception ex) {
            if (disposed) return;
            Boot.Report("内置浏览器启动失败，请检查 Microsoft Edge WebView2 运行时。\r\n" + ex.Message);
            Close();
        }
    }
    bool Allowed(string url)
    {
#if SELFTEST
        if (fixture && url == TestUrl) return true;
#endif
        Uri uri;
        if (url == "about:blank") return true;
        if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || uri.Scheme != "https" ||
            !uri.IsDefaultPort || uri.UserInfo != "") return false;
        return uri.Host == "qzone.qq.com" || uri.Host == "user.qzone.qq.com" || uri.Host == "qzs.qq.com" ||
            uri.Host.EndsWith(".qzs.qq.com") || uri.Host == "ptlogin2.qq.com" ||
            uri.Host.EndsWith(".ptlogin2.qq.com") || uri.Host == "aq.qq.com" || uri.Host == "ssl.ptlogin2.qq.com";
    }
    bool IsFeedPage()
    {
#if SELFTEST
        if (fixture && Page.Source == TestUrl) return true;
#endif
        return Page.Source.StartsWith("https://user.qzone.qq.com/",StringComparison.OrdinalIgnoreCase);
    }
    void BeforeNavigation(object s, CoreWebView2NavigationStartingEventArgs e)
    {
        if (!Allowed(e.Uri)) { e.Cancel = true; return; }
        revision++;
        // WebView2 can flag a host-initiated Reload() as user initiated.
        bool keep = expectedRefresh && e.Uri == Page.Source && e.NavigationKind == CoreWebView2NavigationKind.Reload;
#if SELFTEST
        if (fixture) Log("Navigation " + e.NavigationKind + " user=" + e.IsUserInitiated + " keep=" + keep);
#endif
        expectedRefresh = false;
        if (run.Running && !keep) run.Stop("已停止","页面已切换，请重新确认好友动态。");
        navigating = true; locked = false; loadedAt = DateTime.UtcNow;
        run.ResetList();
        if (!run.Running) run.Set("loading","正在打开 QQ 空间","请在右侧用手机 QQ 扫码登录。");
        Publish();
    }
    void AfterNavigation(object s, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (disposed || clearing || e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled) return;
        navigating = false; loadedAt = DateTime.UtcNow;
        checkAt = DateTime.MinValue;
        if (!e.IsSuccess) {
            Block("QQ 空间未能打开","请检查网络，再点左下角「刷新页面」。");
            return;
        }
        Fit();
        if (!IsFeedPage()) {
            run = new Session { Limit = run.Limit, Watch = run.Watch };
            run.Set("login","等待扫码登录","用手机 QQ 扫右侧二维码并确认登录。");
        }
        Publish();
    }
    void Publish()
    {
        if (!panelReady || disposed || ControlsPage.Source != "about:blank") return;
        string data = json.Serialize(run.Model());
        if (data == lastPanel) return;
        ControlsPage.PostWebMessageAsJson(data);
        lastPanel = data;
    }
    void Block(string title, string hint)
    {
        if (disposed) return;
        revision++; locked = true;
        run.Stop(title,hint,true);
        Publish();
    }
    void OnCommand(object sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (disposed || clearing || !panelReady || args.Source != "about:blank" || ControlsPage.Source != "about:blank") return;
        try {
            Command cmd = json.Deserialize<Command>(args.WebMessageAsJson);
            if (cmd == null) return;
            if (cmd.action == "stop" && run.Running) {
                revision++;
                run.Stop("已停止",run.Pending == null ? "本轮已赞 " + run.Likes + " 条，未处理的动态已保留。" : "不会再点击。刚发出的点赞请在右侧确认。");
                checkAt = DateTime.MinValue;
            } else if (cmd.action == "about") {
                BeginInvoke((Action)About);
            } else if (!run.Running) {
                run.Options(cmd);
                if (cmd.action == "refresh") {
                    revision++;
                    var account = run.Account;
                    run = new Session {Limit=run.Limit,Watch=run.Watch};
                    Page.Navigate(Regex.IsMatch(account,@"^[1-9]\d{4,11}$") ?
                        "https://user.qzone.qq.com/" + account + "/infocenter?via=toolbar" : Portal);
                } else if (cmd.action == "clear") {
                    BeginInvoke((Action)ClearLogin);
                } else if (cmd.action == "start" && !locked && !navigating && IsFeedPage() && run.Ready) {
                    revision++;
                    run.Start(DateTime.UtcNow);
                    checkAt = DateTime.MinValue;
                }
            }
            Publish();
        } catch { Block("操作未完成","请点「刷新页面」后再试。"); }
    }
    async Task<Feed> Probe(string id)
    {
        string js = script;
#if SELFTEST
        if (fixture && Page.Source == TestUrl)
            js = js.Replace("'https://user.qzone.qq.com'","'https://feed.invalid'");
#endif
        var request = new {action=id == null ? "scan" : "like", account=run.Running ? run.Account : "", id=id};
        string raw = await Page.ExecuteScriptAsync(js + "(" + json.Serialize(request) + ")");
        return String.IsNullOrEmpty(raw) ? null : json.Deserialize<Feed>(raw);
    }
    async Task Poll()
    {
        if (busy || disposed || clearing || locked || !panelReady) return;
        var now = DateTime.UtcNow;
        if (navigating) {
            if ((now - loadedAt).TotalSeconds > 35) Block("网页加载超时","请检查网络，点「刷新页面」重试。");
            return;
        }
        if (now < checkAt || !IsFeedPage()) return;
        int stamp = revision;
        busy = true;
        try {
            var view = await Probe(null);
            if (disposed || stamp != revision || !IsFeedPage()) return;
            if (view == null) { Block("没有读到好友动态","请点左下角「刷新页面」重试。"); return; }
            if (view.state == "verify") {
                Block("需要手动检查","请查看右侧提示，处理完成后手动刷新。"); return;
            }
            if (view.state == "login") {
                run.Stop("需要重新登录","请在右侧扫码，登录后再开始。",true);
                run.Set("login","等待登录","请在右侧扫码，登录后再开始。");
                run.Account = "";
                run.Likes = 0;
                Publish(); return;
            }
            if (view.state != "list") {
                if (run.Running && view.state == "away") {
                    Block("已离开好友动态","本轮已停止，请重新打开自己的好友动态。"); return;
                }
                if (!run.Running && !String.IsNullOrEmpty(view.account) && String.IsNullOrEmpty(run.Account))
                    run.Account = view.account;
                run.ResetList();
                bool timeout = (now - loadedAt).TotalSeconds > 16;
                if (run.Running && (timeout || run.Pending != null)) {
                    Block("动态状态无法确认","已停止操作。请核对右侧页面后再刷新。"); return;
                }
                if (view.state == "unsupported" && timeout)
                    run.Set("blocked","未识别到点赞按钮","请检查好友动态是否加载完成，或点「刷新页面」。");
                else if (view.state == "away" || timeout)
                    run.Set("blocked","请打开好友动态","进入自己的「好友动态」，或点左下角刷新。");
                else run.Set("loading","正在读取好友动态","加载完毕后会列出待赞动态。");
                Publish(); return;
            }
            string id = run.Observe(view,DateTime.UtcNow);
            if (run.State == "blocked") locked = true;
            if (run.NeedReload) {
                run.BeginRefresh();
                expectedRefresh = true;
                Publish();
                Page.Reload();
                return;
            }
            if (id != null && run.Running && !locked && !navigating && stamp == revision) {
#if SELFTEST
                if (!fixture || Page.Source != TestUrl) throw new InvalidOperationException("Test requires offline page");
#endif
                var result = await Probe(id);
                if (disposed || stamp != revision) return;
                if (result != null && result.state == "changed") run.Changed();
                else if (result == null || result.state != "clicked" || result.account != run.Account) {
                    Block("未能确认点赞","请检查右侧动态和账号，再手动刷新。"); return;
                }
            }
            checkAt = DateTime.UtcNow.AddMilliseconds(run.IsWaiting ? 4700 : run.Running ? 450 : 1550);
            Publish();
        } catch {
            if (!disposed && stamp == revision) Block("读取页面失败","请点「刷新页面」重试，不会自动重复点赞。");
        } finally { busy = false; }
    }
    async void ClearLogin()
    {
        if (clearing || disposed || run.Running) return;
        clearing = true;
        try {
            if (MessageBox.Show(this,"清除助手内的登录和网页缓存？\r\n不会清除手机 QQ 或其他浏览器的数据。","清除登录",
                MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            revision++;
            run = new Session { Limit = run.Limit, Watch = run.Watch };
            run.Set("loading","正在清除登录","请稍候…");
            Publish();
            var blank = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler<CoreWebView2NavigationCompletedEventArgs> handler = (s,a) => {
                if (Page.Source == "about:blank" && a.IsSuccess) blank.TrySetResult(true);
            };
            Page.NavigationCompleted += handler;
            Page.Navigate("about:blank");
            var finish = await Task.WhenAny(blank.Task,Task.Delay(5000));
            if (disposed) return;
            Page.NavigationCompleted -= handler;
            if (finish != blank.Task) throw new TimeoutException();
            await Page.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.AllProfile);
            if (!disposed) Page.Navigate(Portal);
        } catch { Block("清除登录未完成","请重新打开助手，再点「清除登录」。"); }
        finally { clearing = false; }
    }
    void About()
    {
        if (disposed) return;
        using (var box = new Form()) {
            box.Text = "关于空间点赞助手";
            box.StartPosition = FormStartPosition.CenterParent;
            box.ClientSize = new Size(Px(490),Px(374));
            box.Icon = Icon;
            var info = new TextBox { Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,
                BackColor=Color.White,BorderStyle=BorderStyle.None,Font=new Font("Microsoft YaHei UI",10) };
            info.Text = ("空间点赞助手    1.0     /     非腾讯官方工具\n\n" +
                "用手机 QQ 扫码登录，进入自己的「好友动态」。确认左侧预览后点击「开始点赞」。按页面顺序处理已加载的动态，默认最多 10 条，不自动翻历史。持续检查时每 5 分钟刷新一次，累计到上限即停止。\n\n" +
                "遇到验证、登录失效或点赞未确认时，请查看页面再手动刷新。右侧为 QQ 空间网页，请勿在运行时切换账号。自动操作可能触发平台限制，请遵守平台规则。点「停止点赞」或关窗可停止后续操作，已提交的赞不会撤回。\n\n" +
                "登录数据由 WebView2 在本机独立保存，助手不导出 Cookie，不另存好友动态。共用电脑使用后请清除登录。数据目录为 %LOCALAPPDATA%\\QzoneHeart\\Browser。\n\n" +
                "Microsoft Edge WebView2 SDK\n" + Boot.Read("LICENSE.txt") + "\n\n" + Boot.Read("NOTICE.txt"))
                .Replace("\r\n","\n").Replace("\n","\r\n");
            info.Select(0,0);
            box.Padding = new Padding(Px(18));
            box.BackColor = Color.White;
            box.Controls.Add(info);
            box.ShowDialog(this);
        }
    }
}
