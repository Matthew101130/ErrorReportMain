using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static ErrorReportLauncher.UiTheme;

namespace ErrorReportLauncher
{
    public sealed partial class MainForm
    {
        private readonly ToolStripMenuItem _saveProjectItem = new ToolStripMenuItem("保存项目")
        {
            ShortcutKeys = Keys.Control | Keys.S, Enabled = false,
        };
        private readonly ToolStripMenuItem _saveProjectAsItem = new ToolStripMenuItem("项目另存为…")
        {
            ShortcutKeys = Keys.Control | Keys.Shift | Keys.S, Enabled = false,
        };
        private readonly ToolStripMenuItem _openProjectFolderItem = new ToolStripMenuItem("打开项目文件夹") { Enabled = false };
        private readonly ToolStripMenuItem _saveAndExitItem = new ToolStripMenuItem("保存并退出") { Enabled = false };
        private ProjectMode? _projectMode;
        private string? _projectPath;
        private LauncherProject? _openedProject;
        private bool _projectChanged;
        private bool _restoringProject;

        private void BuildMenuBar()
        {
            var menu = new MenuStrip { BackColor = Canvas, ForeColor = Ink };
            var project = new ToolStripMenuItem("项目(&P)");
            var create = new ToolStripMenuItem("新建项目", null, (_, _) => _showProjectWindow(null, null), Keys.Control | Keys.N);
            var open = new ToolStripMenuItem("打开项目…", null, (_, _) => OpenProject(), Keys.Control | Keys.O);
            var recent = new ToolStripMenuItem("最近打开的项目");
            recent.DropDown.ShowItemToolTips = true;
            project.DropDownOpening += (_, _) => PopulateRecentProjects(recent);
            _saveProjectItem.Click += (_, _) => SaveProject();
            _saveProjectAsItem.Click += (_, _) => SaveProject(saveAs: true);
            _openProjectFolderItem.Click += (_, _) => OpenProjectFolder();
            _saveAndExitItem.Click += (_, _) => SaveAndExit();
            _flowPage.CompilingChanged += (_, _) =>
            {
                open.Enabled = recent.Enabled = !_flowPage.IsCompiling;
                _saveAndExitItem.Enabled = _projectMode.HasValue && !_flowPage.IsCompiling;
            };
            project.DropDownItems.AddRange(new ToolStripItem[]
            {
                create, open, recent, new ToolStripSeparator(), _saveProjectItem, _saveProjectAsItem, _openProjectFolderItem,
                new ToolStripSeparator(), _saveAndExitItem,
            });
            menu.Items.AddRange(new ToolStripItem[] { project, _editMenu, _generateMenu, CreateHelpMenu() });
            MainMenuStrip = menu;
            Controls.Add(menu);
        }

        private void PopulateRecentProjects(ToolStripMenuItem menu)
        {
            foreach (ToolStripItem item in menu.DropDownItems.Cast<ToolStripItem>().ToArray())
            {
                item.Dispose();
            }
            string[] paths = RecentProjects.Load();
            if (paths.Length == 0)
            {
                menu.DropDownItems.Add(new ToolStripMenuItem("暂无最近打开的项目") { Enabled = false });
                return;
            }
            foreach (string path in paths)
            {
                string name = Path.GetFileNameWithoutExtension(path).Replace("&", "&&");
                menu.DropDownItems.Add(new ToolStripMenuItem(name, null, (_, _) => OpenProjectFile(path))
                {
                    ToolTipText = path,
                });
            }
        }

        private void OpenProject()
        {
            if (_flowPage.IsCompiling)
            {
                return;
            }
            using var dialog = new OpenFileDialog
            {
                Title = "打开 ErrorReportMain 项目", Filter = LauncherProject.Filter,
                DefaultExt = LauncherProject.Extension, RestoreDirectory = true,
            };
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            OpenProjectFile(dialog.FileName);
        }

        internal void OpenProjectFile(string path)
        {
            try
            {
                string fullPath = Path.GetFullPath(path);
                LauncherProject project = LauncherProject.Load(fullPath);
                if (_projectMode is ProjectMode mode && project.Mode != mode)
                {
                    _showProjectWindow(project, fullPath);
                    return;
                }
                if (_projectChanged)
                {
                    if (!ConfirmProjectChange())
                    {
                        return;
                    }
                    if (!_projectChanged && string.Equals(_projectPath, fullPath, StringComparison.OrdinalIgnoreCase))
                    {
                        project = LauncherProject.Load(fullPath);
                    }
                }
                ApplyProject(project, fullPath);
            }
            catch (Exception error)
            {
                MessageBox.Show(this, "无法打开项目。\n\n" + error.Message, "打开项目失败",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ChooseProjectMode(ProjectMode mode)
        {
            if (_projectMode.HasValue)
            {
                return;
            }
            _projectMode = mode;
            _modePicker.Visible = false;
            _sequencePage.Visible = mode == ProjectMode.Sequential;
            _flowPage.Visible = mode == ProjectMode.CppFlow;
            _saveProjectItem.Enabled = _saveProjectAsItem.Enabled = true;
            _saveAndExitItem.Enabled = !_flowPage.IsCompiling;
            ConfigureWorkflowMenus(mode);
            UpdateProjectTitle();
        }

        internal void ApplyProject(LauncherProject project, string path)
        {
            _restoringProject = true;
            try
            {
                _popups.Clear();
                _popups.AddRange(project.Popups);
                _logFolder.Text = project.LogFolder;
                _useRuntimeFolder.Checked = project.UseRuntimeFolder;
                RefreshList(0);
                _flowPage.RestoreProject(project);
                SetProjectLocation(project, path);
                _projectChanged = false;
                ChooseProjectMode(project.Mode);
                UpdateProjectTitle();
            }
            finally
            {
                _restoringProject = false;
            }
            RecentProjects.Record(path);
        }

        private bool SaveProject(bool saveAs = false)
        {
            if (_projectMode is not ProjectMode mode)
            {
                return false;
            }
            string? path = _projectPath;
            bool createFolder = saveAs || path is null || _openedProject?.UsesProjectFolder != true;
            if (createFolder)
            {
                string? initialDirectory = Path.GetDirectoryName(path);
                if (_openedProject?.UsesProjectFolder == true)
                {
                    initialDirectory = Path.GetDirectoryName(initialDirectory);
                }
                using var dialog = new SaveFileDialog
                {
                    Title = "选择项目文件夹的上级目录和项目名", Filter = LauncherProject.Filter,
                    DefaultExt = LauncherProject.Extension, AddExtension = true, OverwritePrompt = false,
                    FileName = Path.GetFileNameWithoutExtension(path) ?? "ErrorReportMain",
                    InitialDirectory = initialDirectory ?? string.Empty, RestoreDirectory = true,
                };
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return false;
                }
                path = dialog.FileName;
            }

            try
            {
                var project = new LauncherProject
                {
                    Popups = _popups.Select(popup => popup.Clone()).ToList(),
                    LogFolder = _logFolder.Text,
                    UseRuntimeFolder = _useRuntimeFolder.Checked,
                    Mode = mode,
                };
                _flowPage.CaptureProject(project, createFolder);
                if (createFolder)
                {
                    path = project.SaveNewFolder(path!);
                }
                else
                {
                    project.SaveInFolder(path!, _openedProject!, _flowPage.ProjectFlowBaseline);
                }
                _flowPage.UseSavedProject(project);
                SetProjectLocation(project, path!);
                _projectChanged = false;
                UpdateProjectTitle();
                if (createFolder)
                {
                    RecentProjects.Record(path!);
                }
                return true;
            }
            catch (Exception error)
            {
                MessageBox.Show(this, "无法保存项目。\n\n" + error.Message, "保存项目失败",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private void SetProjectLocation(LauncherProject project, string path)
        {
            _openedProject = project;
            _projectPath = path;
            _openProjectFolderItem.Enabled = true;
        }

        private void OpenProjectFolder()
        {
            if (Path.GetDirectoryName(_projectPath) is not string directory)
            {
                return;
            }
            try
            {
                if (!Directory.Exists(directory))
                {
                    throw new DirectoryNotFoundException("项目文件夹已移动、删除或无法访问。");
                }
                using Process? explorer = Process.Start(new ProcessStartInfo(directory)
                {
                    UseShellExecute = true,
                    Verb = "open",
                });
            }
            catch (Exception error) when (error is Win32Exception || error is DirectoryNotFoundException)
            {
                MessageBox.Show(this, error.Message + "\n\n" + directory, "无法打开项目文件夹",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SaveAndExit()
        {
            if (!_flowPage.IsCompiling && SaveProject())
            {
                Close();
            }
        }

        private void MarkProjectChanged()
        {
            if (_projectMode.HasValue && !_restoringProject && !_projectChanged)
            {
                _projectChanged = true;
                UpdateProjectTitle();
            }
        }

        private void UpdateProjectTitle()
        {
            if (_projectMode is not ProjectMode mode)
            {
                Text = "新建项目 — ErrorReportMain 官方启动器";
                return;
            }
            string project = _projectPath is null ? "未命名项目" : Path.GetFileName(_projectPath);
            string modeName = mode == ProjectMode.Sequential ? "顺序播放" : "C++ 流程";
            Text = $"{project}{(_projectChanged ? "*" : string.Empty)} · {modeName} — ErrorReportMain 官方启动器";
        }

        private bool ConfirmProjectChange()
        {
            if (!_projectChanged)
            {
                return true;
            }
            DialogResult result = MessageBox.Show(this, "当前项目有未保存的修改。现在保存吗？", "保存项目",
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button3);
            return result == DialogResult.No || (result == DialogResult.Yes && SaveProject());
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel)
            {
                e.Cancel = !ConfirmProjectChange();
                if (!e.Cancel)
                {
                    _flowPage.SaveCompilerPreference();
                }
            }
        }
    }
}
