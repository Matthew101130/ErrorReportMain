using System;
using System.Drawing;
using System.Windows.Forms;

namespace ErrorReportLauncher
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            UiLanguage.Initialize();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (PlayerConfig.TryReadFrom(Application.ExecutablePath, out PlayerConfig config))
            {
                PlayerRunner.Run(config);
                return;
            }

            ProjectFileAssociation.Register(Application.ExecutablePath);
            using var icon = new Icon(typeof(MainForm), "Assets.Launcher.ico");
            using var context = new ApplicationContext();
            int openWindows = 0;

            void ShowProjectWindow(LauncherProject? project, string? path)
            {
                var window = new MainForm(ShowProjectWindow) { Icon = icon };
                if (project is not null)
                {
                    window.ApplyProject(project, path!);
                }
                else if (path is not null)
                {
                    window.Load += (_, _) => window.OpenProjectFile(path);
                }

                openWindows++;
                window.FormClosed += (_, _) =>
                {
                    if (--openWindows == 0)
                    {
                        context.ExitThread();
                    }
                };
                window.Show();
            }

            string? startupFile = args.Length > 0 && args[0].EndsWith(LauncherProject.FileExtension, StringComparison.OrdinalIgnoreCase)
                ? args[0] : null;
            ShowProjectWindow(null, startupFile);
            Application.Run(context);
        }
    }
}
