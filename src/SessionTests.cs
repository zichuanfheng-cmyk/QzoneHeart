using System;
using System.Linq;

internal static class SessionTests
{
    static int checks;
    static readonly DateTime Epoch = new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
    static DateTime At(double seconds) { return Epoch.AddSeconds(seconds); }
    static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException(name);
        ++checks;
    }
    static Feed List(params string[] ids)
    {
        return new Feed {
            state="list", account="12345678",
            items=ids.Select(id => new Post { id=id.TrimStart('+'), liked=id.StartsWith("+") }).ToArray()
        };
    }
    static Session Prepare(Feed list, bool watch=false, int limit=10)
    {
        var session = new Session();
        session.Options(new Command { limit=limit, watch=watch });
        Check(session.Observe(list,At(0))==null && !session.Running,"preview only");
        session.Start(At(0));
        return session;
    }
    static void PreviewAndCancel()
    {
        var s = new Session();
        s.Start(At(0));
        Check(!s.Running && !s.Ready && !s.Watch && s.Limit==10,"initial settings");
        s.Options(new Command {limit=999, watch=true});
        Check(s.Limit==10 && !s.Watch,"reject invalid options");
        Check(s.Observe(List("+a"),At(0))==null && !s.Ready,"already liked");
        var feed = List("+a","b","c");
        Check(s.Observe(feed,At(1))==null && s.Ready,"ready");
        Check(s.Observe(feed,At(70))==null && !s.Running,"no implicit click");
        s.Start(At(70));
        s.Options(new Command {limit=5, watch=true});
        Check(s.Limit==10 && !s.Watch && s.Running,"freeze options");
        Check(s.Observe(feed,At(70.999))==null,"startup grace");
        Check(s.Observe(feed,At(71))=="b" && s.Likes==0,"skip existing like");
        s.Stop("stop","manual");
        Check(!s.Running && s.Pending==null && !s.NeedReload,"cancel pending");
        Check(s.Observe(feed,At(75))==null && s.Likes==0,"no further click");
        s.Start(At(76));
        Check(s.Observe(feed,At(77))=="c","do not repeat unconfirmed click");
    }
    static void ScheduleAndScope()
    {
        var s = Prepare(List("a","a","b"));
        Check(s.Observe(List("new","a","a","b"),At(1))=="a","ignore post added after preview");
        Check(s.Observe(List("a","a","b"),At(3))==null && s.Likes==0,"one in flight");
        Check(s.Observe(List("+a","a","b"),At(4))==null && s.Likes==1,"confirmation");
        Check(s.Observe(List("a","b"),At(8.999))==null,"minimum interval");
        Check(s.Observe(List("a","b"),At(9))=="b","deduplicate id");
        Check(s.Observe(List("a","+b","new"),At(10))==null && !s.Running && s.Likes==2,"stop when snapshot exhausted");
        s = Prepare(List("a","b"));
        Check(s.Observe(List("a","b"),At(1))=="a","prepare changed post");
        s.Changed();
        Check(s.Pending==null && s.Observe(List("a","b"),At(3))=="b" && s.Likes==0,"skip changed post");
    }
    static void Cap(bool watch)
    {
        var feed=List("a","b","c","d","e","f");
        var s=Prepare(feed,watch,5);
        for (int i=0;i<5;i++) {
            int sent=i*6+1;
            Check(s.Observe(feed,At(sent))==feed.items[i].id,"click "+i);
            feed.items[i].liked=true;
            Check(s.Observe(feed,At(sent+1))==null && s.Likes==i+1,"count "+i);
        }
        Check(!s.Running && !s.NeedReload && s.State=="done","cap stops session");
        Check(s.Observe(feed,At(500))==null && !s.Running && !s.NeedReload,"cap stops future polling");
    }
    static void Watch()
    {
        var s=Prepare(List("a"),true);
        Check(s.Observe(List("a"),At(1))=="a","watch first like");
        Check(s.Observe(List("+a"),At(2))==null && s.IsWaiting,"watch waits after confirmation");
        s.Observe(List("a"),At(301.999));
        Check(!s.NeedReload,"wait full five minutes");
        Check(s.Observe(List("a"),At(302))==null && s.NeedReload,"refresh due");
        s.BeginRefresh();
        Check(!s.NeedReload && !s.IsWaiting && !s.Ready && s.Running,"refresh in flight");
        Check(s.Observe(List(),At(303))==null && s.Running,"temporary empty page during refresh");
        Check(s.Observe(List("a"),At(304))==null && s.Running,"old post loaded first");
        Check(s.Observe(List("a","b"),At(305))=="b","refresh skips attempted");
        Check(s.Observe(List("+b"),At(306))==null && s.IsWaiting && s.Likes==2,"count across refresh");
        s.Stop("stop","manual");
        Check(s.Observe(List("c"),At(1000))==null && !s.NeedReload,"stop during watch");
        s=Prepare(List(),true);
        Check(s.Running && s.Observe(List(),At(1))==null && s.IsWaiting,"empty watch");
    }
    static void Protection()
    {
        var s=Prepare(List("a","b"),true);
        Check(s.Observe(List("a","b"),At(1))=="a","first request");
        Check(s.Observe(List("a","b"),At(9.999))==null && s.Running && s.Likes==0,"unconfirmed grace");
        Check(s.Observe(List("a","b"),At(10))==null && !s.Running && !s.Ready && s.State=="blocked","timeout stops");
        s=Prepare(List("a"));
        var other=List("a"); other.account="22345678";
        Check(s.Observe(other,At(1))==null && !s.Running && s.State=="blocked","account changed");
        s=Prepare(List("a"));
        Check(s.Observe(null,At(1))==null && !s.Running && !s.Ready,"invalid response");
    }
    public static int Main()
    {
        try {
            PreviewAndCancel(); ScheduleAndScope(); Cap(false); Cap(true); Watch(); Protection();
            Console.WriteLine("PASS {0} session checks (offline)",checks);
            return 0;
        } catch (Exception error) {
            Console.Error.WriteLine("FAIL after {0} checks: {1}",checks,error);
            return 1;
        }
    }
}
