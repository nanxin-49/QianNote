using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;

[assembly:AssemblyTitle("随手记")]
[assembly:AssemblyDescription("桌面悬浮便签")]
[assembly:AssemblyVersion("1.1.0.0")]
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace QianNote
{
    internal static class Program
    {
        internal static Stream Resource(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }

        internal static void Init()
        {
            AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs e) {
                if (new AssemblyName(e.Name).Name != "ICSharpCode.AvalonEdit") return null;
                using (var file = Resource("Editor.dll"))
                using (var ms = new MemoryStream())
                {
                    file.CopyTo(ms);
                    return Assembly.Load(ms.ToArray());
                }
            };
        }
        [STAThread]
        static void Main()
        {
            Init();
            try { Run(); }
            catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message, "随手记启动失败"); }
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Run()
        {
            bool first;
            string key = @"Local\QianNote." + System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
            using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset, key, out first))
            {
                if (!first) { wake.Set(); return; }
                var app = new Application();
                var notes = new Notebook(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QianNote"));
                var window = new NoteWindow(notes);
                var waiter = ThreadPool.RegisterWaitForSingleObject(wake, delegate {
                    app.Dispatcher.BeginInvoke(new Action(window.Expand));
                }, null, Timeout.Infinite, false);
                app.SessionEnding += delegate(object sender, SessionEndingCancelEventArgs e) { e.Cancel = !window.Save(); };
                try { app.Run(window); }
                finally { waiter.Unregister(null); }
            }
        }
    }
}
