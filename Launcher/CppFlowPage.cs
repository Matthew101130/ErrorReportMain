using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using static ErrorReportLauncher.UiTheme;

namespace ErrorReportLauncher
{
    internal sealed class CppFlowPage : UserControl
    {
        private const int EditorLimit = 4000;
        private const string CompilerTestDescription = "测试会用所选编译器编译一个内置的小程序，检查生成 Windows EXE 所需的配套文件。";
        private readonly IReadOnlyList<PopupDefinition> _popups;
        private readonly DataGridView _grid = new DataGridView();
        private readonly CppCodeEditor _template = new CppCodeEditor();
        private readonly Label _codeWarning = NewLabel($"超过 {EditorLimit} 字符，已截断显示。请导出后在外部编辑。");
        private readonly TextBox _source = new TextBox { ReadOnly = true };
        private readonly Button _refresh = new Button();
        private readonly Button _restoreTemplate = new Button();
        private readonly Button _clearCode = new Button();
        private readonly Button _exportPackage;
        private readonly TextBox _compiler = new TextBox();
        private readonly Label _compilerHint = NewLabel(string.Empty);
        private readonly Label _status = new Label();
        private readonly LinkLabel _details = new LinkLabel { Text = "查看详情", AutoSize = true, Visible = false };
        private readonly Button _probe = new Button();
        private readonly Button _build = new Button();
        private readonly TableLayoutPanel _content;
        private readonly TableLayoutPanel _paths;
        private string _detailsText = string.Empty;
        private string? _detailsHeading;
        private string? _detailsExplanation;
        private string _defaultTemplate = string.Empty;
        private string _draft = string.Empty;
        private string? _package;
        private bool _loadingCode;
        private bool _compiling;

        private bool IsDefaultTemplate => _source.TextLength == 0 && _draft == _defaultTemplate;

        public CppFlowPage(IReadOnlyList<PopupDefinition> popups, Action add, Action<int> edit, Action<int> delete)
        {
            _popups = popups;
            Dock = DockStyle.Fill;
            BackColor = Canvas;
            ForeColor = Ink;

            _grid.Dock = DockStyle.Fill;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.AllowUserToResizeRows = false;
            _grid.ReadOnly = true;
            _grid.RowHeadersVisible = false;
            _grid.MultiSelect = false;
            _grid.BackgroundColor = SystemColors.Window;
            _grid.BorderStyle = BorderStyle.None;
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            _grid.GridColor = Line;
            _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            _grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                ForeColor = Ink,
                SelectionBackColor = UseSystemColors ? SystemColors.Highlight : Color.FromArgb(227, 240, 255),
                SelectionForeColor = UseSystemColors ? SystemColors.HighlightText : Ink,
                Padding = new Padding(7, 0, 7, 0),
            };
            if (!UseSystemColors)
            {
                _grid.EnableHeadersVisualStyles = false;
                _grid.ColumnHeadersDefaultCellStyle.BackColor = Canvas;
                _grid.ColumnHeadersDefaultCellStyle.ForeColor = MutedInk;
                _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Canvas;
                _grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(7, 0, 7, 0);
            }
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "调用名", Width = 110, SortMode = DataGridViewColumnSortMode.NotSortable,
            });
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "弹窗", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            });
            _grid.CellDoubleClick += (_, e) =>
            {
                if (e.ColumnIndex == 0 && e.RowIndex >= 0 && e.RowIndex < _popups.Count)
                {
                    edit(e.RowIndex);
                }
            };

            var left = NewSection();
            left.Margin = new Padding(0, 0, 6, 0);
            left.RowCount = 3;
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(SectionHeader("弹窗列表", "点「编辑」可修改调用名"), 0, 0);
            left.Controls.Add(_grid, 0, 1);
            var editPopup = NewButton("编辑", () => ApplyToSelected(edit));
            var deletePopup = NewButton("删除", () => ApplyToSelected(delete));
            editPopup.Enabled = deletePopup.Enabled = false;
            _grid.SelectionChanged += (_, _) =>
                editPopup.Enabled = deletePopup.Enabled = _grid.SelectedRows.Count > 0;
            var editButtons = NewButtons(NewButton("＋ 添加弹窗", add), editPopup, deletePopup);
            left.Controls.Add(editButtons, 0, 2);

            var right = NewSection();
            right.Margin = new Padding(6, 0, 0, 0);
            right.RowCount = 4;
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _template.Dock = DockStyle.Fill;
            _template.BorderStyle = BorderStyle.None;
            _template.AcceptsTab = true;
            _template.MaxLength = int.MaxValue;
            _template.BackColor = UseSystemColors ? SystemColors.Window : Canvas;
            _template.ForeColor = Ink;
            _template.Font = new Font("Consolas", 10F);
            _template.WordWrap = false;
            _template.DetectUrls = false;
            _template.ScrollBars = RichTextBoxScrollBars.Both;
            _template.TextChanged += (_, _) => EditCode();
            right.Controls.Add(SectionHeader("C++ 流程代码", $"flow.cpp · 编辑上限 {EditorLimit} 字符"), 0, 0);
            var codeSurface = new Panel
            {
                Dock = DockStyle.Fill, Padding = new Padding(8),
                BackColor = _template.BackColor,
            };
            codeSurface.Controls.Add(_template);
            right.Controls.Add(codeSurface, 0, 1);
            _codeWarning.ForeColor = SystemInformation.HighContrast ? SystemColors.WindowText : Color.Firebrick;
            _codeWarning.Visible = false;
            right.Controls.Add(_codeWarning, 0, 2);
            _clearCode.Text = "清空代码";
            StyleButton(_clearCode);
            _clearCode.Click += (_, _) =>
            {
                string warning = _source.TextLength > 0
                    ? "将清空代码并解除导入，原文件会保留。是否继续？"
                    : "将清空编辑框中的代码。是否继续？";
                if (ConfirmDiscard(_clearCode.Text, warning))
                {
                    ClearCode();
                }
            };
            _restoreTemplate.Text = "恢复模板";
            StyleButton(_restoreTemplate);
            _restoreTemplate.Click += (_, _) =>
            {
                string warning = _source.TextLength > 0
                    ? "将解除导入并替换编辑框中的代码，用当前弹窗列表重新生成模板。原文件会保留。是否继续？"
                    : "将丢弃编辑框中的改动，用当前弹窗列表重新生成模板。是否继续？";
                if (ConfirmDiscard(_restoreTemplate.Text, warning))
                {
                    RestoreTemplate();
                }
            };
            _exportPackage = NewButton("导出 C++ 源码包…", ExportPackage);
            right.Controls.Add(NewButtons(_exportPackage, _restoreTemplate, _clearCode), 0, 3);

            var content = _content = NewPanel(2);
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            content.Controls.Add(left, 0, 0);
            content.Controls.Add(right, 1, 0);

            var paths = _paths = NewSection(3);
            paths.AutoSize = true;
            paths.Margin = new Padding(0, 12, 0, 8);
            paths.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            paths.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            paths.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var buildHeader = SectionHeader("编译设置", "MinGW-w64");
            paths.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            paths.Controls.Add(buildHeader, 0, 0);
            paths.SetColumnSpan(buildHeader, 3);
            _refresh.Text = "刷新源码";
            StyleButton(_refresh);
            _refresh.Click += (_, _) => RefreshSource();
            AddPathRow(paths, 1, "流程源码", _source,
                NewButtons(NewButton("导入 C++ 文件…", SelectSource), _refresh));
            AddPathRow(paths, 2, "编译器目录", _compiler,
                NewButtons(NewButton("选目录…", SelectCompilerFolder), NewButton("选 g++.exe…", SelectCompilerFile)));

            _compilerHint.ForeColor = MutedInk;
            _compilerHint.Margin = new Padding(3, 5, 3, 0);
            paths.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            paths.Controls.Add(_compilerHint, 0, 3);
            paths.SetColumnSpan(_compilerHint, 3);

            _probe.Text = "测试编译环境";
            StyleButton(_probe);
            _probe.Click += async (_, _) => await RunCompilerAsync(testOnly: true);
            _build.Text = "编译生成 EXE…";
            StyleButton(_build, primary: true);
            _build.Click += async (_, _) => await RunCompilerAsync(testOnly: false);
            _compiler.TextChanged += (_, _) => UpdateActions();

            var root = NewPage();
            root.Controls.Add(content, 0, 0);
            root.Controls.Add(paths, 0, 1);

            _details.Anchor = AnchorStyles.Left;
            _details.LinkColor = Accent;
            _details.Click += (_, _) => ShowDetails();
            root.Controls.Add(NewFooter(_status, _details, NewButtons(_probe, _build)), 0, 2);
            SetStatus("可直接编辑简短流程，或导入 C++ 文件。");
            Controls.Add(root);
            UpdateActions();
            ApplyDpi(1F);
        }

        public void ApplyDpi(float scale)
        {
            _grid.Columns[0].Width = (int)Math.Round(104 * scale);
            int lineHeight = TextRenderer.MeasureText("调用名", _grid.Font).Height;
            _grid.ColumnHeadersHeight = Math.Max(lineHeight + 8, (int)Math.Round(30 * scale));
            _grid.RowTemplate.Height = Math.Max(lineHeight + 8, (int)Math.Round(34 * scale));
            foreach (DataGridViewRow row in _grid.Rows)
            {
                row.Height = _grid.RowTemplate.Height;
            }
        }

        public void RefreshPopups()
        {
            int selectedIndex = _grid.CurrentCell?.RowIndex ?? 0;
            _grid.Rows.Clear();
            foreach (PopupDefinition popup in _popups)
            {
                _grid.Rows.Add(popup.CallName, popup.GetShortDisplayText());
            }
            if (_grid.Rows.Count > 0)
            {
                _grid.CurrentCell = _grid.Rows[Math.Min(selectedIndex, _grid.Rows.Count - 1)].Cells[0];
            }
            bool followingTemplate = IsDefaultTemplate;
            _defaultTemplate = NormalizeCode(CppFlowProject.GenerateTemplate(_popups.Select(popup => popup.CallName)));
            if (followingTemplate)
            {
                DisplayCode(_defaultTemplate);
            }
            else
            {
                UpdateActions();
            }
        }

        private void EditCode()
        {
            if (_loadingCode)
            {
                return;
            }
            _draft = NormalizeCode(_template.Text);
            if (_draft.Length > EditorLimit)
            {
                DisplayCode(_draft);
            }
            else
            {
                UpdateActions();
            }
        }

        private static string NormalizeCode(string code) => code.Replace("\r\n", "\n").Replace('\r', '\n');

        private void DisplayCode(string code)
        {
            _draft = NormalizeCode(code);
            bool truncated = _draft.Length > EditorLimit;
            int visibleLength = truncated ? EditorLimit : _draft.Length;
            if (truncated && char.IsHighSurrogate(_draft[visibleLength - 1]) && char.IsLowSurrogate(_draft[visibleLength]))
            {
                visibleLength--;
            }
            _loadingCode = true;
            try
            {
                _template.Text = _draft.Substring(0, visibleLength);
                _template.ApplyParagraphStyle();
                _template.HighlightSyntax();
                _template.ReadOnly = truncated;
                _template.ClearUndo();
                _codeWarning.Visible = truncated;
                UpdateActions();
            }
            finally
            {
                _loadingCode = false;
            }
        }

        private void UpdateActions()
        {
            bool imported = _source.TextLength > 0;
            bool hasDefinitions = _package is not null || _popups.Count > 0;
            bool hasCompiler = !string.IsNullOrWhiteSpace(_compiler.Text);
            bool hasCode = !string.IsNullOrWhiteSpace(_draft);
            _refresh.Enabled = imported;
            _restoreTemplate.Enabled = !IsDefaultTemplate;
            _clearCode.Enabled = _draft.Length > 0 || imported;
            _exportPackage.Enabled = hasDefinitions;
            _probe.Enabled = !_compiling && hasCompiler;
            _build.Enabled = !_compiling && hasCompiler && hasDefinitions && hasCode;

            if (!hasCompiler)
            {
                _compilerHint.Text = "请先选择 MinGW-w64 目录或 g++.exe，再测试编译环境或生成 EXE。";
            }
            else if (!hasDefinitions)
            {
                _compilerHint.Text = "添加弹窗或导入完整源码包中的流程文件后，可导出源码包或生成 EXE。";
            }
            else if (!hasCode)
            {
                _compilerHint.Text = "填写或导入流程代码后，即可编译生成 EXE。";
            }
            else
            {
                _compilerHint.Text = "测试编译环境：试编译一个内置小程序，检查编译器、头文件、库和链接器。";
            }
        }

        private void ClearCode()
        {
            DetachSource();
            DisplayCode(string.Empty);
            SetStatus("已清空，可以从头编写流程。");
            _template.Focus();
        }

        private void ApplyToSelected(Action<int> action)
        {
            if (_grid.SelectedRows.Count > 0)
            {
                action(_grid.SelectedRows[0].Index);
            }
        }

        private void ExportPackage()
        {
            using var dialog = new FolderBrowserDialog { Description = "选择源码包的上级文件夹" };
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            try
            {
                string exported = CppFlowProject.Create(dialog.SelectedPath, _popups, _draft, _package);
                SetStatus("已导出完整源码。", exported);
            }
            catch (Exception error)
            {
                SetStatus("导出失败", error.Message, error: true);
            }
        }

        private void SelectSource()
        {
            using var dialog = new OpenFileDialog { Filter = "C++ 流程源码 (*.cpp)|*.cpp", FileName = "flow.cpp" };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                ReadSource(dialog.FileName, refreshed: false);
            }
        }

        private void RefreshSource()
        {
            if (ConfirmDiscard(_refresh.Text, "刷新会丢弃编辑框中的改动，并重新读取原文件。是否继续？"))
            {
                ReadSource(_source.Text, refreshed: true);
            }
        }

        private void RestoreTemplate()
        {
            DetachSource();
            DisplayCode(_defaultTemplate);
            SetStatus("已恢复生成的模板。");
        }

        private void DetachSource()
        {
            _source.Clear();
            _package = null;
        }

        private bool ConfirmDiscard(string title, string message) =>
            MessageBox.Show(this, message, title, MessageBoxButtons.OKCancel,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.OK;

        private void ReadSource(string path, bool refreshed)
        {
            try
            {
                using var reader = new StreamReader(path, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: true);
                string code = reader.ReadToEnd();
                string? package = CppFlowProject.FindPackage(path);
                _source.Text = path;
                _package = package;
                DisplayCode(code);
                SetStatus(refreshed ? "已重新读取原文件。" : "已导入。框内编辑仅用于本次编译或导出。", path);
            }
            catch (DecoderFallbackException)
            {
                SetStatus("无法读取源码", "请将 C++ 文件另存为 UTF-8 后重试。", error: true);
            }
            catch (Exception error)
            {
                SetStatus("无法读取源码", error.Message, error: true);
            }
        }

        private void SelectCompilerFolder()
        {
            using var dialog = new FolderBrowserDialog { Description = "选择 MinGW-w64 的根目录或 bin 目录" };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _compiler.Text = dialog.SelectedPath;
            }
        }

        private void SelectCompilerFile()
        {
            using var dialog = new OpenFileDialog { Filter = "MinGW-w64 C++ 编译器 (g++.exe)|g++.exe", FileName = "g++.exe" };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _compiler.Text = dialog.FileName;
            }
        }

        private async Task RunCompilerAsync(bool testOnly)
        {
            try
            {
                var compiler = new CppFlowCompiler(_compiler.Text);
                if (testOnly)
                {
                    SetStatus("正在编译测试程序…");
                    SetCompiling(true);
                    string target = await Task.Run(compiler.Probe);
                    string architecture = target.StartsWith("x86_64-", StringComparison.Ordinal) ? "x64" : "x86";
                    SetStatus($"测试通过 · 可生成 Windows {architecture} EXE", target,
                        explanation: "内置测试程序已成功编译。可以点击「编译生成 EXE」来编译你的流程。");
                    return;
                }

                using var dialog = new SaveFileDialog
                {
                    Title = "保存原生播放器", Filter = "可执行文件 (*.exe)|*.exe",
                    FileName = "ErrorReportFlow.exe", DefaultExt = "exe", AddExtension = true, OverwritePrompt = true,
                };
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                string output = dialog.FileName;
                bool replaceExisting = File.Exists(output);
                string code = _draft;
                string? package = _package;
                PopupDefinition[] popups = _popups.Select(popup => popup.Clone()).ToArray();
                SetStatus("正在编译…");
                SetCompiling(true);
                string details = await Task.Run(() => compiler.Build(popups, code, package, output, replaceExisting));
                SetStatus("已生成 " + Path.GetFileName(output), output + Environment.NewLine + details);
            }
            catch (Exception error)
            {
                ReportCompilerError(error, testOnly);
                if (!IsDisposed && FindForm() is Form owner && owner.Visible)
                {
                    ShowDetails();
                }
            }
            finally
            {
                SetCompiling(false);
            }
        }

        private void ReportCompilerError(Exception error, bool testOnly)
        {
            string status = testOnly ? "编译环境测试失败" : "编译失败";
            var configuration = error as CppFlowCompiler.ConfigurationException;
            string heading = configuration?.Message ?? (testOnly ? "测试程序未能生成" : "播放器未能生成");
            string guidance = configuration?.Guidance ?? (testOnly
                ? "请核对所选 MinGW-w64 是否包含 Windows 头文件、库和链接器，再重试。"
                : "请按下方诊断调整流程代码、编译设置或输出位置，再重试。");
            string? diagnostics = configuration is null ? error.Message : configuration.Diagnostics;
            if (testOnly)
            {
                guidance = CompilerTestDescription + Environment.NewLine + Environment.NewLine + guidance;
            }
            SetStatus(status, diagnostics, error: true, heading: heading, explanation: guidance);
        }

        private void SetCompiling(bool busy)
        {
            _compiling = busy;
            _content.Enabled = _paths.Enabled = !busy;
            UpdateActions();
        }

        private void SetStatus(string message, string? details = null, bool error = false,
            string? heading = null, string? explanation = null)
        {
            _status.Text = message;
            _status.ForeColor = error && !UseSystemColors ? Color.FromArgb(163, 39, 34) : MutedInk;
            _detailsText = details ?? string.Empty;
            _detailsHeading = heading;
            _detailsExplanation = explanation;
            _details.Visible = _detailsText.Length > 0 || !string.IsNullOrEmpty(explanation);
        }

        private void ShowDetails()
        {
            var owner = FindForm();
            float scale = DpiHelper.GetScale(owner?.Handle ?? Handle);
            int Pixels(int value) => (int)Math.Round(value * scale);
            bool hasDiagnostics = _detailsText.Length > 0;
            using var dialog = new Form
            {
                Text = _status.Text, StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false,
                Icon = owner?.Icon,
                MinimizeBox = false, MaximizeBox = false, Font = Font,
                AutoScaleMode = AutoScaleMode.None, BackColor = Canvas, ForeColor = Ink,
                FormBorderStyle = hasDiagnostics ? FormBorderStyle.Sizable : FormBorderStyle.FixedDialog,
                ClientSize = new Size(Pixels(560), Pixels(hasDiagnostics ? 320 : 182)),
            };
            var layout = NewPanel(1);
            layout.Font = Font;
            layout.Padding = new Padding(Pixels(18));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            using var titleFont = new Font(Font.FontFamily, 12F, FontStyle.Bold);
            var title = NewLabel(_detailsHeading ?? _status.Text);
            title.Font = titleFont;
            title.Margin = new Padding(0, 0, 0, Pixels(8));
            layout.Controls.Add(title, 0, 0);
            if (_detailsExplanation is string explanation)
            {
                var description = NewLabel(explanation);
                description.MaximumSize = new Size(dialog.ClientSize.Width - layout.Padding.Horizontal, 0);
                description.Margin = new Padding(0, 0, 0, Pixels(12));
                layout.Controls.Add(description, 0, 1);
                if (!hasDiagnostics)
                {
                    int contentHeight = title.PreferredHeight + title.Margin.Vertical
                        + description.PreferredHeight + description.Margin.Vertical;
                    dialog.ClientSize = new Size(dialog.ClientSize.Width, contentHeight + Pixels(78));
                }
                dialog.ClientSizeChanged += (_, _) =>
                    description.MaximumSize = new Size(Math.Max(1, dialog.ClientSize.Width - layout.Padding.Horizontal), 0);
            }
            if (hasDiagnostics)
            {
                dialog.MinimumSize = dialog.Size;
                var diagnostics = NewSection();
                diagnostics.Padding = new Padding(Pixels(10));
                diagnostics.Margin = new Padding(0);
                diagnostics.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                diagnostics.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                var label = NewLabel("诊断信息（可复制）");
                label.ForeColor = MutedInk;
                label.Margin = new Padding(0, 0, 0, Pixels(6));
                diagnostics.Controls.Add(label, 0, 0);
                diagnostics.Controls.Add(new TextBox
                {
                    Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical,
                    ReadOnly = true, WordWrap = true, Text = _detailsText,
                    BackColor = SystemColors.Window, ForeColor = Ink, BorderStyle = BorderStyle.None,
                    AccessibleName = label.Text, Margin = new Padding(0),
                }, 0, 1);
                layout.Controls.Add(diagnostics, 0, 2);
            }
            var close = new Button { Text = "关闭", DialogResult = DialogResult.Cancel };
            StyleButton(close, primary: true, height: Pixels(30), horizontalPadding: Pixels(12));
            var footer = NewButtons(close);
            footer.FlowDirection = FlowDirection.RightToLeft;
            footer.Margin = new Padding(0, Pixels(10), 0, 0);
            layout.Controls.Add(footer, 0, 3);
            dialog.Controls.Add(layout);
            dialog.AcceptButton = close;
            dialog.CancelButton = close;
            dialog.ActiveControl = close;
            dialog.ShowDialog(this);
        }

    }
}
