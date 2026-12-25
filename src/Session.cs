using System;
using System.Linq;
using System.Collections.Generic;

// Native code owns the queue and the run switch. The remote view cannot start a task.
internal sealed class Post
{
    public string id { get; set; }
    public string name { get; set; }
    public string text { get; set; }
    public bool liked { get; set; }
}
internal sealed class Feed
{
    public string state { get; set; }
    public string account { get; set; }
    public Post[] items { get; set; }
}
internal sealed class Command
{
    public string action { get; set; }
    public int limit { get; set; }
    public bool watch { get; set; }
}
internal sealed class Session
{
    public string State = "loading", Title = "正在打开 QQ 空间", Hint = "请在右侧用手机 QQ 扫码登录。";
    public string Account = "";
    public bool Running, Watch, NeedReload;
    public int Limit = 10, Likes;
    public string Pending;
    private bool readable;
    private HashSet<string> targets;
    private readonly HashSet<string> attempted = new HashSet<string>();
    private Post[] posts = new Post[0];
    private DateTime nextLike, nextPoll, expiry;
    public bool Ready { get { return !Running && readable && (posts.Length > 0 || Watch); } }
    public bool IsWaiting { get { return Running && nextPoll != DateTime.MinValue; } }
    public void Set(string state, string title, string hint)
    {
        State = state; Title = title; Hint = hint;
    }
    public void ResetList()
    {
        readable = false;
        posts = new Post[0];
    }
    public void Stop(string title, string hint, bool block = false)
    {
        Running = false;
        targets = null;
        Pending = null;
        NeedReload = false;
        nextPoll = DateTime.MinValue;
        if (block) ResetList();
        Set(block ? "blocked" : "done",title,hint);
    }
    public void Start(DateTime now)
    {
        if (!Ready) return;
        Running = true; Likes = 0;
        targets = new HashSet<string>(posts.Select(post => post.id));
        nextLike = now.AddSeconds(1);
        nextPoll = DateTime.MinValue;
        Set("running","准备点赞","随时可停止。关闭窗口也会结束本轮。");
    }
    public void Options(Command command)
    {
        if (Running || !new int[] { 5,10,20,30 }.Contains(command.limit)) return;
        Watch = command.watch;
        Limit = command.limit;
        if (readable && State != "done") ShowIdle();
    }
    public void ShowIdle()
    {
        if (posts.Length == 0) {
            Set("idle","暂时没有待赞动态",Watch ? "点开始后，将每 5 分钟检查一次新动态。" : "可以向下滚动加载更多，或开启持续检查。");
        } else {
            Set("idle","好友动态已就绪",Watch ? "先赞当前动态，再每 5 分钟检查一次。" : "按顺序点赞已加载的好友动态。");
        }
    }
    public void BeginRefresh()
    {
        NeedReload = false;
        nextPoll = DateTime.MinValue;
        targets = null;
        ResetList();
        Set("running","正在刷新好友动态","刷新后会跳过已经点过赞的动态。");
    }
    // Returns at most one ID. Never retry an ambiguous write.
    public string Observe(Feed view, DateTime now)
    {
        if (view == null || view.state != "list" || view.items == null || String.IsNullOrEmpty(view.account)) {
            Stop("未识别到好友动态","请点「刷新页面」再试。", true);
            return null;
        }
        if (Account != view.account) {
            if (Running) { Stop("账号已切换","本轮已停止，请重新确认待赞动态。", true); return null; }
            Account = view.account;
            attempted.Clear();
            Likes = 0;
        }
        readable = true;
        posts = view.items.Where(p => p != null && !p.liked && !String.IsNullOrEmpty(p.id) &&
            !attempted.Contains(p.id) && (targets == null || targets.Contains(p.id))).ToArray();
        if (!Running) {
            if (State != "done") ShowIdle();
            return null;
        }
        if (Pending != null) {
            if (view.items.Any(p => p != null && p.id == Pending && p.liked)) {
                ++Likes; Pending = null;
                nextLike = now.AddSeconds(5);
                if (Likes >= Limit) {
                    Stop("已达到本次上限","本轮共赞了 " + Likes + " 条动态，已自动停止。");
                    return null;
                }
            } else {
                if (now >= expiry)
                    Stop("未能确认点赞结果","请在右侧查看。为避免重复操作，本轮已停止。",true);
                return null;
            }
        }
        if (targets == null && posts.Length > 0) targets = new HashSet<string>(posts.Select(p => p.id));
        if (posts.Length == 0) {
            if (!Watch) {
                Stop("本轮已完成","共赞了 " + Likes + " 条。下滑加载更多动态后可再次开始。");
            } else {
                if (nextPoll == DateTime.MinValue) nextPoll = now.AddMinutes(5);
                if (now >= nextPoll) { NeedReload = true; return null; }
                Set("running","正在等待新动态","将在 " + nextPoll.ToLocalTime().ToString("HH:mm:ss") + " 检查，达到上限后停止。");
            }
            return null;
        }
        nextPoll = DateTime.MinValue;
        Set("running","正在自动点赞","每次间隔至少 5 秒，可随时停止。");
        if (now < nextLike) return null;
        Pending = posts[0].id;
        attempted.Add(Pending);
        posts = posts.Skip(1).ToArray();
        expiry = now.AddSeconds(9);
        Set("running","正在确认点赞","等待网页显示已赞，未确认时不会重复点击。");
        return Pending;
    }
    public void Changed()
    {
        Pending = null;
        Set("running","动态已有变化","已跳过这条动态，正在重新检查。");
    }
    public object Model()
    {
        return new {
            state = State, title = Title, hint = Hint, ready = Ready, running = Running,
            count = posts.Length, liked = Likes, limit = Limit, watch = Watch,
            progress = Running ? Likes + " / " + Limit : posts.Length > 3 ? "显示前 3 条" : "",
            preview = posts.Take(3).Select(p => new {name=p.name,text=p.text}).ToArray()
        };
    }
}
