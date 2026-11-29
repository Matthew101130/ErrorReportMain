using System;
using System.Drawing;
using System.Windows.Forms;

namespace ErrorReportLauncher
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (PlayerConfig.TryReadFrom(Application.ExecutablePath, out PlayerConfig config))
            {
                PlayerRunner.Run(config);
                return;
            }

            using var icon = new Icon(typeof(MainForm), "Assets.Launcher.ico");
            using var mainForm = new MainForm { Icon = icon };
            Application.Run(mainForm);
        }
    }
}
