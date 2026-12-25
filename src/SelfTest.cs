// Only linked when build.ps1 -SelfTest is used. The production app cannot open this fixture.
using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

internal sealed partial class MainWindow
{
    bool fixture;
    const string TestUrl="https://feed.invalid/12345678/infocenter";
    static string Target(string name) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name); }
    static void Log(string line) { File.AppendAllText(Target("result.txt"),line + "\r\n"); }
    static async Task Until(Func<bool> test, string note, int timeout = 10000)
    {
        var start = DateTime.UtcNow;
        while (!test()) {
            if ((DateTime.UtcNow-start).TotalMilliseconds > timeout) throw new TimeoutException(note);
            await Task.Delay(100);
        }
        Log("PASS " + note);
    }
    async Task Snapshot(string name)
    {
        await Task.Delay(400);
        using (var file = File.Create(Target(name + ".png"))) {
            await ControlsPage.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
        }
    }
    async Task TestWindow()
    {
        Log("Launching WebView2 " + Page.Environment.BrowserVersionString);
        try {
            await Until(() => panelReady,"local UI loaded");
            // A fresh disposable test profile, never click on the real login page.
            Page.Navigate(Portal);
            await Task.Delay(1200);
            try {
                await Until(() => run.State == "login" || run.State=="blocked", "public login navigation completed", 18000);
                if (Page.Source != null && Page.Source.StartsWith(Portal)) {
                    Log("Portal " + await Page.ExecuteScriptAsync(@"(() => {
                        let f=document.querySelector('#login_frame');let r=f&&f.getBoundingClientRect();
                        return {login:!!r,visible:!!r&&r.width>150&&r.height>150&&r.x>=0&&r.right<=innerWidth&&r.y>=0&&r.bottom<=innerHeight,
                            window:[innerWidth,innerHeight],width:r&&r.width,height:r&&r.height};
                    })()"));
                }
                Log("Login state " + run.State);
                await Snapshot("login");
            } catch(Exception error) { Log("WARN public login unavailable " + error.Message); }
            fixture=true;
            string html = @"<!doctype html><meta charset='utf-8'><style>li{height:96px}a{display:inline-block;padding:5px}</style>
              <ul id='feed_friend_list'></ul>
              <script>window.g_iLoginUin=12345678;window.clicks=0;
              for(let i=0;i<6;i++){
                let el=document.createElement('li');el.id='feed_87654321_311_0_'+i+'_0_1';el.className='f-single';
                el.innerHTML='<div class=f-nick><a link=nameCard_87654321>'+['小雨','松果','橘子汽水','小海','阿南','林间'][i]+'</a></div><div class=f-info>'+['今天的日落特别好看。','在山里走了一整天！','<b>周末去骑车</b>','第一场雪','你好','平安'][i]+'</div><a class=qz_like_btn_v3 data-clicklog=like data-unikey=test'+i+'>赞</a>';
                let b=el.querySelector('.qz_like_btn_v3');b.onclick=function(){clicks++;b.dataset.clicklog='cancellike';b.classList.add('item-on');b.textContent='取消赞';};
                if(i===5)b.dataset.clicklog='cancellike';document.querySelector('ul').append(el);
              }</script>";
            int loads=0;
            Page.AddWebResourceRequestedFilter(TestUrl,CoreWebView2WebResourceContext.Document,CoreWebView2WebResourceRequestSourceKinds.All);
            Page.WebResourceRequested += (s,a) => {
                if (a.Request.Uri != TestUrl) return;
                loads++;
                var content = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(html));
                a.Response = Page.Environment.CreateWebResourceResponse(content,200,"OK","Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store");
            };
            Page.Navigate(TestUrl);
            await Until(()=>run.State=="idle" && run.Ready,"feed preview");
            if (await Page.ExecuteScriptAsync("clicks") != "0") throw new Exception("preview clicked");
            await Snapshot("ready");
            Log("Ready " + await ControlsPage.ExecuteScriptAsync(@"[document.getElementById('count').textContent,document.querySelectorAll('ol li').length,document.body.scrollWidth,innerWidth,document.body.scrollHeight,innerHeight]"));
            await ControlsPage.ExecuteScriptAsync("document.getElementById('main').click()");
            await Until(()=>run.Running,"start through UI");
            await Until(()=>run.Likes==1,"click and confirmation in WebView");
            await Snapshot("running");
            await ControlsPage.ExecuteScriptAsync("document.getElementById('main').click()");
            await Until(()=>!run.Running,"stop through UI");
            await Task.Delay(5600);
            if (await Page.ExecuteScriptAsync("clicks") != "1") throw new Exception("expected one click");
            Log("PASS no click after stop");
            await Page.ExecuteScriptAsync("document.querySelectorAll('li').forEach(el=>el.querySelector('.qz_like_btn_v3').dataset.clicklog='cancellike')");
            await Until(()=>!run.Ready && run.State=="done","no more pending");
            await ControlsPage.ExecuteScriptAsync("document.getElementById('watch').click()");
            await Until(()=>run.Watch && run.Ready,"watch can start with empty list");
            await ControlsPage.ExecuteScriptAsync("document.getElementById('main').click()");
            await Until(()=>run.IsWaiting,"watch waiting");
            run.Observe(new Feed{state="list",account="12345678",items=new Post[0]}, DateTime.UtcNow.AddMinutes(6));
            checkAt=DateTime.MinValue;
            await Until(()=>loads >= 2,"watch refreshed the browser");
            await Until(()=>run.Running && run.Likes==1,"watch processes next batch after actual browser reload");
            await ControlsPage.ExecuteScriptAsync("document.getElementById('main').click()");
            await Until(()=>!run.Running,"watch cancelled");
            Log("PASS UI tests complete");
        } catch (Exception error) {
            Log("FAIL " + error + " view=" + run.State + " " + run.Title);
            Environment.ExitCode=1;
        } finally { Close(); }
    }
}
