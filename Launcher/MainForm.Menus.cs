using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using static ErrorReportLauncher.UiTheme;

namespace ErrorReportLauncher
{
    public sealed partial class MainForm
    {
        private const string ProjectRepositoryUrl = "https://github.com/Matthew101130/ErrorReportMain";
        private readonly ToolStripMenuItem _editMenu = new ToolStripMenuItem("编辑(&E)") { Enabled = false };
        private readonly ToolStripMenuItem _generateMenu = new ToolStripMenuItem("生成(&G)") { Enabled = false };
        private Action? _updatePopupMenuActions;

        private void ConfigureWorkflowMenus(ProjectMode mode)
        {
            bool cppFlow = mode == ProjectMode.CppFlow;
            bool CanEdit() => !cppFlow || !_flowPage.IsCompiling;
            int SelectedIndex() => cppFlow ? _flowPage.SelectedPopupIndex : _selectedSequenceIndex;

            void ForSelected(Action<int> action)
            {
                int index = SelectedIndex();
                if (CanEdit() && index >= 0 && index < _popups.Count)
                {
                    action(index);
                }
            }

            var add = new ToolStripMenuItem("添加弹窗…", null, (_, _) => AddPopup(editCallName: cppFlow),
                Keys.Control | Keys.Shift | Keys.A);
            var edit = new ToolStripMenuItem("编辑弹窗…", null, (_, _) => ForSelected(index => EditPopup(index, cppFlow)));
            var copy = new ToolStripMenuItem("复制弹窗", null, (_, _) => ForSelected(CopyPopup),
                Keys.Control | Keys.Shift | Keys.D);
            var delete = new ToolStripMenuItem("删除弹窗…", null, (_, _) => ForSelected(DeletePopup));
            _editMenu.DropDownItems.AddRange(new ToolStripItem[] { add, edit, copy, delete });

            void UpdatePopupActions()
            {
                int index = SelectedIndex();
                add.Enabled = CanEdit();
                edit.Enabled = copy.Enabled = delete.Enabled = add.Enabled && index >= 0 && index < _popups.Count;
            }

            _updatePopupMenuActions = UpdatePopupActions;
            _flowPage.CompilingChanged += (_, _) => UpdatePopupActions();
            UpdatePopupActions();

            const Keys generateShortcut = Keys.Control | Keys.Shift | Keys.B;
            if (cppFlow)
            {
                _flowPage.PopupSelectionChanged += (_, _) => UpdatePopupActions();
                _flowPage.AddCodeMenuItems(_editMenu);
                _flowPage.AddBuildMenuItems(_generateMenu.DropDownItems, generateShortcut);
            }
            else
            {
                _generateMenu.DropDownItems.Add(MenuItemForButton(_generateButton, generateShortcut));
            }
            _editMenu.Enabled = _generateMenu.Enabled = true;
        }

        private ToolStripMenuItem CreateHelpMenu()
        {
            var help = new ToolStripMenuItem("帮助(&H)");
            var about = new ToolStripMenuItem("关于 ErrorReportMain…", null, (_, _) =>
            {
                using Form dialog = CreateAboutDialog();
                dialog.ShowDialog(this);
            });
            var repository = new ToolStripMenuItem("打开 GitHub 仓库", null, (_, _) => OpenProjectRepository(this))
            {
                ToolTipText = ProjectRepositoryUrl,
            };
            help.DropDown.ShowItemToolTips = true;
            help.DropDownItems.AddRange(new ToolStripItem[] { about, repository });
            return help;
        }

        private Form CreateAboutDialog()
        {
            float scale = DpiHelper.GetScale(Handle);
            int Pixels(int value) => (int)Math.Round(value * scale);
            var dialog = new Form
            {
                Text = "关于 ErrorReportMain", Icon = Icon, Font = Font,
                StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false,
                FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
                AutoScaleMode = AutoScaleMode.None, AutoScroll = true, BackColor = Canvas, ForeColor = Ink,
                ClientSize = new Size(Pixels(480), Pixels(270)),
            };
            var layout = NewPanel(1);
            layout.Dock = DockStyle.Top;
            layout.AutoSize = true;
            layout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            layout.Padding = new Padding(Pixels(16));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var card = NewSection();
            card.AutoSize = true;
            card.Margin = new Padding(0);
            card.Padding = new Padding(Pixels(12));
            for (int index = 0; index < 4; index++)
            {
                card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            var heading = NewLabel("ErrorReportMain 官方启动器");
            heading.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            heading.Margin = new Padding(0, 0, 0, Pixels(8));
            card.Controls.Add(heading, 0, 0);
            var description = NewLabel("制作 Windows 弹窗并生成可独立运行的 EXE，支持顺序播放和 C++ 流程。");
            description.MaximumSize = new Size(Pixels(410), 0);
            description.Margin = new Padding(0, 0, 0, Pixels(10));
            card.Controls.Add(description, 0, 1);
            var details = NewPanel(2);
            details.AutoSize = true;
            details.Margin = new Padding(0, 0, 0, Pixels(10));
            details.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            AddDetail("构建版本", LauncherVersion());
            AddDetail("维护者", "Matthew101130、AzureF-0131");
            AddDetail("许可证", "MIT");
            AddDetail("运行环境", "Windows x64 · .NET Framework 4.8");
            card.Controls.Add(details, 0, 2);
            var link = new LinkLabel
            {
                Text = ProjectRepositoryUrl, AccessibleName = "打开 GitHub 仓库", AutoSize = true,
                LinkColor = UseSystemColors ? SystemColors.HotTrack : Accent, Margin = new Padding(0),
            };
            link.LinkClicked += (_, _) => OpenProjectRepository(dialog);
            card.Controls.Add(link, 0, 3);

            var close = new Button { Text = "关闭", DialogResult = DialogResult.Cancel };
            StyleButton(close, height: Pixels(30));
            var footer = NewButtons(close);
            footer.FlowDirection = FlowDirection.RightToLeft;
            footer.Margin = new Padding(0, Pixels(8), 0, 0);
            layout.Controls.Add(card, 0, 0);
            layout.Controls.Add(footer, 0, 1);
            dialog.Controls.Add(layout);
            int width = dialog.ClientSize.Width;
            int contentHeight = layout.GetPreferredSize(new Size(width, 0)).Height;
            int availableHeight = Screen.FromControl(this).WorkingArea.Height - Pixels(45);
            dialog.ClientSize = new Size(width, Math.Min(contentHeight, availableHeight));
            dialog.CancelButton = close;
            return dialog;

            void AddDetail(string title, string text)
            {
                int row = details.RowStyles.Count;
                details.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var caption = NewLabel(title);
                caption.Margin = new Padding(0, Pixels(2), Pixels(14), Pixels(2));
                caption.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                var value = NewLabel(text);
                value.Margin = new Padding(0, Pixels(2), 0, Pixels(2));
                value.MaximumSize = new Size(Pixels(338), 0);
                details.Controls.Add(caption, 0, row);
                details.Controls.Add(value, 1, row);
            }
        }

        private static string LauncherVersion()
        {
            Assembly assembly = typeof(MainForm).Assembly;
            string version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
                ?? assembly.GetName().Version?.ToString() ?? "未知";
            string? betaProject = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(attribute => attribute.Key == "LauncherBetaProject")?.Value;
            return string.IsNullOrEmpty(betaProject) ? version : $"{version} (beta: Project \"{betaProject}\")";
        }

        private static void OpenProjectRepository(IWin32Window owner)
        {
            try
            {
                using Process? browser = Process.Start(new ProcessStartInfo(ProjectRepositoryUrl) { UseShellExecute = true });
            }
            catch (Exception error) when (error is Win32Exception || error is InvalidOperationException)
            {
                MessageBox.Show(owner, "无法打开默认浏览器。\n\n" + ProjectRepositoryUrl, "打开 GitHub 仓库",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
