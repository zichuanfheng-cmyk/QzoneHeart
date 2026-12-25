using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

[assembly: AssemblyTitle("空间点赞助手")]
[assembly: AssemblyDescription("QQ 空间好友动态点赞工具（非官方）")]
[assembly: AssemblyProduct("空间点赞助手")]
[assembly: AssemblyVersion("1.0.0.0")]

internal static class Boot
{
    public static string Root;
    public static byte[] Bytes(string name)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using (var buffer = new MemoryStream()) {
            if (s == null) throw new FileNotFoundException(name);
            s.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
    public static string Read(string name) { return Encoding.UTF8.GetString(Bytes(name)).TrimStart('\uFEFF'); }

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs e) {
            var name = new AssemblyName(e.Name).Name;
            if (name == "Microsoft.Web.WebView2.Core" || name == "Microsoft.Web.WebView2.WinForms")
                return Assembly.Load(Bytes(name + ".dll"));
            return null;
        };
        bool first;
#if SELFTEST
        Root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "testdata");
        const string mutex = @"Local\QzoneHeart.SelfTest";
#else
        Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QzoneHeart");
        const string mutex = @"Local\QzoneHeart.Desktop.v1";
#endif
        using (var instance = new Mutex(true, mutex, out first)) {
            if (!first) {
                Report("空间点赞助手已经打开，请从任务栏切回窗口。");
                return;
            }
            try {
                string folder = Path.Combine(Root, "sdk-1.0.4402.50");
                Directory.CreateDirectory(folder);
                string file = Path.Combine(folder, "WebView2Loader.dll");
                var data = Bytes("WebView2Loader.dll");
                if (!File.Exists(file)) {
                    using (var stream = File.Open(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        stream.Write(data, 0, data.Length);
                }
                using (var check = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                    if (check.Length != data.Length || !File.ReadAllBytes(file).SequenceEqual(data))
                        throw new InvalidDataException("浏览器组件校验失败，请移走 " + file + " 后重启。");
                    Launch(folder);
                }
            } catch (Exception ex) { Report("无法启动。请检查 WebView2 运行时和文件权限。\r\n" + ex.Message); }
        }
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Launch(string folder)
    {
        CoreWebView2Environment.SetLoaderDllFolderPath(folder);
        Application.Run(new MainWindow());
    }
    public static void Report(string message)
    {
#if SELFTEST
        File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"result.txt"), "FAIL " + message + "\r\n");
        Environment.ExitCode = 1;
#else
        MessageBox.Show(message,"空间点赞助手",MessageBoxButtons.OK,MessageBoxIcon.Information);
#endif
    }
}
