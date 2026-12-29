using System;
using System.IO;
using System.Threading;
using System.Windows;
using DewDock.Core;
using DewDock.UI;

namespace DewDock
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            NativeWin32.EnablePerMonitorDpiAwareness();
            try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.AboveNormal; } catch { }
            string exeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            // If launched from dist\ or bin\, root is parent; otherwise exeDir itself
            string folderName = Path.GetFileName(exeDir);
            string appRoot = (string.Equals(folderName, "dist", StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(folderName, "bin", StringComparison.OrdinalIgnoreCase))
                ? Directory.GetParent(exeDir).FullName
                : exeDir;

            if (args.Length >= 3 && args[0] == "--render-hero")
            {
                var app = new Application();
                var dock = new DockWindow(appRoot, previewOnly: true);
                dock.RenderHeroPreview(args[1], args[2]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--render-panel")
            {
                var app = new Application();
                var dock = new DockWindow(appRoot, previewOnly: true);
                if (args.Length >= 3) dock.ApplyPreviewStyle(args[2]);
                var cc = new ControlCenterWindow(dock);
                cc.RenderStandalonePreview(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--render-launchpad")
            {
                var app = new Application();
                var dock = new DockWindow(appRoot, previewOnly: true);
                if (args.Length >= 3) dock.ApplyPreviewStyle(args[2]);
                var lp = new LaunchpadWindow(dock, previewOnly: true);
                lp.RenderStandalonePreview(args[1], args.Length >= 4 ? args[3] : null);
                return;
            }
            if (args.Length >= 2 && args[0] == "--render-dock-hover")
            {
                var app = new Application();
                var dock = new DockWindow(appRoot, previewOnly: true);
                if (args.Length >= 3) dock.ApplyPreviewPin2(args[2]);
                dock.RenderHoverCheckPreview(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--render-widgets")
            {
                var app = new Application();
                var cfg = new AppConfig();
                if (args.Length >= 3) { cfg.Theme = args[2]; AppleTheme.CurrentStyle = args[2]; }
                var w = new DesktopWidgetsWindow(cfg, null, previewOnly: true);
                w.RenderStandalonePreview(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--render-statusbar")
            {
                var app = new Application();
                if (args.Length >= 3) AppleTheme.CurrentStyle = args[2];
                var sb = new MiniStatusBarWindow(null, previewOnly: true);
                sb.RenderStandalonePreview(args[1]);
                return;
            }

            bool createdNew;
            using (var mutex = new Mutex(true, "DewDock_OpenSource_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    uint wakeMsg = NativeWin32.RegisterWindowMessage("DewDock_WakeAndShow");
                    if (wakeMsg != 0) NativeWin32.PostMessage(new IntPtr(0xFFFF), wakeMsg, IntPtr.Zero, IntPtr.Zero);
                    return;
                }
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var win = new DockWindow(appRoot);
                win.Show();
                app.Run();
            }
        }
    }
}
