using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static ErrorReportLauncher.UiTheme;

namespace ErrorReportLauncher
{
    public sealed class PopupEditorForm : Form
    {
        private readonly ComboBox _functionCombo = new ComboBox();
        private readonly TextBox _callName = new TextBox();
        private readonly Func<string, string?>? _validateCallName;
        private readonly PreviewPanel _preview = new PreviewPanel();
        private readonly TableLayoutPanel _paramsTable = new TableLayoutPanel();
        private readonly TableLayoutPanel _content = NewPanel(1);
        private readonly TableLayoutPanel _layout = NewPanel(1);
        private readonly Panel _viewport = new Panel();
        private readonly FlowLayoutPanel _footer;
        private readonly List<FunctionOption> _functions = new List<FunctionOption>();
        private readonly List<Control> _generatedControls = new List<Control>();

        private readonly TextBox _errorProgram = new TextBox();
        private readonly TextBox _missingDll = new TextBox();
        private readonly TextBox _errorName = new TextBox();
        private readonly TextBox _errorCode = new TextBox();
        private readonly TextBox _address = new TextBox();
        private readonly TextBox _operate = new TextBox();
        private readonly TextBox _memoryAddress = new TextBox();
        private readonly TextBox _cannotBe = new TextBox();

        private readonly TextBox _customTitle = new TextBox();
        private readonly TextBox _customText = new TextBox();
        private readonly ComboBox _customIcon = new ComboBox();
        private readonly TextBox _customButtonSpec = new TextBox();
        private readonly ComboBox _messageBoxButtonsCombo = new ComboBox();
        private readonly CheckBox _messageBoxHelp = new CheckBox();
        private readonly CheckBox _hideClose = new CheckBox();
        private readonly FlowLayoutPanel _buttonsPanel = new FlowLayoutPanel();
        private CheckBox[] _buttonChecks = Array.Empty<CheckBox>();

        private readonly TextBox _logFolder = new TextBox();
        private readonly CheckBox _useRuntimeFolder = new CheckBox();
        private readonly Button _browseButton = new Button();
        private Bitmap _browseIcon = CreateFolderIcon(16);
        private readonly Button _generateButton = new Button();
        private readonly Label _statusLabel = new Label();
        private readonly Button _okButton = new Button();
        private readonly Button _cancelButton = new Button();

        private bool _suspendPreview;
        private bool _fitContent;
        private float _scale = 1F;

        public PopupDefinition? Result { get; private set; }

        public PopupEditorForm(PopupDefinition? definition, bool isEdit)
            : this(definition, isEdit, null)
        {
        }

        internal PopupEditorForm(PopupDefinition? definition, bool isEdit,
            Func<string, string?>? validateCallName, string defaultCallName = "")
        {
            _validateCallName = validateCallName;
            Text = isEdit ? "编辑弹窗" : "添加弹窗";
            Font = new Font("Microsoft YaHei UI", 9F);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(700, 400);
            BackColor = Canvas;
            ForeColor = Ink;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;

            _footer = NewButtons(_okButton, _cancelButton);
            CreateControls();
            BuildLayout();

            AcceptButton = _okButton;
            CancelButton = _cancelButton;
            LoadDefinition(definition ?? CreateDefaultDefinition());
            if (definition is null)
            {
                _callName.Text = defaultCallName;
            }
        }

        private void CreateControls()
        {
            _functions.Add(new FunctionOption(ReportFunction.DllMissing, "DllMissingError — 缺少 DLL"));
            _functions.Add(new FunctionOption(ReportFunction.ExeError, "ExeError — 应用程序异常"));
            _functions.Add(new FunctionOption(ReportFunction.MemoryError, "MemoryError — 内存错误"));
            _functions.Add(new FunctionOption(ReportFunction.Custom, "CustomError — 自定义窗口"));
            _functions.Add(new FunctionOption(ReportFunction.CustomMessageBox, "CustomMessageBox — 标准消息框"));
            foreach (FunctionOption option in _functions)
            {
                _functionCombo.Items.Add(option);
            }
            _functionCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _functionCombo.SelectedIndexChanged += (_, _) =>
            {
                BuildParameterRows();
            };

            _preview.Dock = DockStyle.Top;
            _preview.Height = 182;
            _preview.BackColor = Canvas;
            _preview.Margin = new Padding(0);

            _paramsTable.AutoSize = true;
            _paramsTable.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _paramsTable.ColumnCount = 2;
            _paramsTable.Dock = DockStyle.Top;
            _paramsTable.GrowStyle = TableLayoutPanelGrowStyle.AddRows;
            _paramsTable.Margin = new Padding(0);
            _paramsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96F));
            _paramsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            _errorProgram.Text = "Demo.exe";
            _missingDll.Text = "MSVCP140.dll";
            _errorName.Text = "0xC0000005";
            _errorCode.Text = "Access violation";
            _address.Text = "0x00007FF612340000";
            _operate.Text = "0x00401000";
            _memoryAddress.Text = "0x00000000";
            _cannotBe.Text = "read";

            _customTitle.Text = "自定义错误";
            _customText.Text = "这里是可以自定义的正文。\r\n可以换行。";
            _customText.Multiline = true;
            _customText.Height = 64;
            _customText.ScrollBars = ScrollBars.Vertical;
            _customText.AcceptsReturn = true;

            _customIcon.DropDownStyle = ComboBoxStyle.DropDownList;
            _customIcon.Items.AddRange(new object[] { "无", "错误", "警告", "信息", "问号" });
            _customIcon.SelectedIndex = 1;

            _messageBoxButtonsCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _messageBoxButtonsCombo.Items.AddRange(new object[]
            {
                "确定",
                "确定|取消",
                "是|否",
                "是|否|取消",
                "重试|取消",
                "中止|重试|忽略",
                "取消|重试|继续",
            });
            _messageBoxButtonsCombo.SelectedIndex = 0;

            _messageBoxHelp.Text = "显示帮助按钮";
            _messageBoxHelp.AutoSize = true;
            _messageBoxHelp.Margin = new Padding(0, 8, 0, 4);

            _hideClose.Text = "隐藏右上角关闭按钮";
            _hideClose.AutoSize = true;

            _buttonsPanel.AutoSize = true;
            _buttonsPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _buttonsPanel.WrapContents = true;
            _buttonsPanel.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _buttonsPanel.Margin = new Padding(0);

            string[] buttonLabels = { "确定", "取消", "是", "否", "重试", "忽略", "中止", "继续" };
            _buttonChecks = new CheckBox[buttonLabels.Length];
            for (int i = 0; i < buttonLabels.Length; i++)
            {
                var checkBox = new CheckBox
                {
                    Text = buttonLabels[i],
                    AutoSize = true,
                    Margin = new Padding(0, 2, 16, 2),
                };
                checkBox.CheckedChanged += (_, _) => UpdatePreview();
                _buttonsPanel.Controls.Add(checkBox);
                _buttonChecks[i] = checkBox;
            }
            _buttonChecks[0].Checked = true;
            var customButtonsTip = new ToolTip();
            customButtonsTip.SetToolTip(_customButtonSpec, "填写按钮文字，用 | 分隔，最多 8 个。留空时使用上面的常用按钮。");
            _customButtonSpec.TextChanged += (_, _) =>
            {
                _buttonsPanel.Enabled = string.IsNullOrWhiteSpace(_customButtonSpec.Text);
                UpdatePreview();
            };

            foreach (TextBox textBox in new[]
                     {
                         _errorProgram, _missingDll, _errorName, _errorCode, _address,
                         _operate, _memoryAddress, _cannotBe, _customTitle, _customText,
                     })
            {
                textBox.TextChanged += (_, _) => UpdatePreview();
            }
            _customIcon.SelectedIndexChanged += (_, _) => UpdatePreview();
            _messageBoxButtonsCombo.SelectedIndexChanged += (_, _) => UpdatePreview();
            _messageBoxHelp.CheckedChanged += (_, _) => UpdatePreview();
            _hideClose.CheckedChanged += (_, _) => UpdatePreview();

            _logFolder.Text = GetDefaultLogFolder();
            _logFolder.Dock = DockStyle.Fill;
            _logFolder.Margin = new Padding(0, 4, 8, 4);

            _browseButton.Text = string.Empty;
            _browseButton.Image = _browseIcon;
            _browseButton.ImageAlign = ContentAlignment.MiddleCenter;
            _browseButton.AccessibleName = "选择日志文件夹";
            _browseButton.Width = 36;
            _browseButton.Height = 25;
            _browseButton.Margin = new Padding(0, 4, 0, 4);
            _browseButton.Click += (_, _) => BrowseLogFolder();
            var browseTip = new ToolTip();
            browseTip.SetToolTip(_browseButton, "选择日志文件夹");

            _useRuntimeFolder.Text = "日志生成在运行文件夹";
            _useRuntimeFolder.AutoSize = true;
            _useRuntimeFolder.Checked = true;
            _useRuntimeFolder.Margin = new Padding(0, 8, 0, 4);
            _useRuntimeFolder.CheckAlign = ContentAlignment.MiddleLeft;
            var runtimeTip = new ToolTip();
            runtimeTip.SetToolTip(
                _useRuntimeFolder,
                "勾选后，生成的程序会把日志写在它自己所在的文件夹，此时日志文件夹输入框被禁用；\n"
                + "取消勾选则日志固定写在上面指定的日志文件夹。");
            _useRuntimeFolder.CheckedChanged += (_, _) => UpdateLogFolderEnabledState();
            UpdateLogFolderEnabledState();

            _generateButton.Text = "生成 .exe";
            _generateButton.Width = 120;
            _generateButton.Height = 32;
            _generateButton.Margin = new Padding(0, 0, 12, 0);
            _generateButton.Click += (_, _) => GenerateExecutable();

            _statusLabel.AutoSize = false;
            _statusLabel.Width = 500;
            _statusLabel.Height = 24;
            _statusLabel.AutoEllipsis = true;
            _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            _statusLabel.ForeColor = Color.DimGray;
            _statusLabel.Margin = new Padding(0, 4, 0, 0);

            _okButton.Text = "确定";
            StyleButton(_okButton, primary: true, horizontalPadding: 18);
            _okButton.Click += (_, _) => ConfirmEdit();

            _cancelButton.Text = "取消";
            StyleButton(_cancelButton, horizontalPadding: 18);
            _cancelButton.DialogResult = DialogResult.Cancel;
        }

        private void BuildLayout()
        {
            _layout.Padding = new Padding(18, 14, 18, 14);
            _layout.RowCount = 2;
            _layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _viewport.Dock = DockStyle.Fill;
            _viewport.AutoScroll = true;
            _viewport.Margin = new Padding(0);
            _layout.Controls.Add(_viewport, 0, 0);

            _content.Dock = DockStyle.Top;
            _content.AutoSize = true;
            _content.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _content.RowCount = 2;
            _content.Margin = new Padding(0);
            _content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _viewport.Controls.Add(_content);

            var settings = NewSection();
            settings.AutoSize = true;
            settings.Margin = new Padding(0, 0, 0, 10);
            settings.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            settings.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            settings.Controls.Add(SectionHeader("弹窗设置", string.Empty), 0, 0);
            settings.Controls.Add(_paramsTable, 0, 1);
            _content.Controls.Add(settings, 0, 0);

            var previewCard = NewSection();
            previewCard.AutoSize = true;
            previewCard.Margin = new Padding(0);
            previewCard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            previewCard.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            previewCard.Controls.Add(SectionHeader("实时预览", string.Empty), 0, 0);
            previewCard.Controls.Add(_preview, 0, 1);
            _content.Controls.Add(previewCard, 0, 1);

            _footer.FlowDirection = FlowDirection.RightToLeft;
            _footer.Margin = new Padding(0, 10, 0, 0);
            _layout.Controls.Add(_footer, 0, 1);
            Controls.Add(_layout);
        }

        private static PopupDefinition CreateDefaultDefinition()
        {
            return new PopupDefinition
            {
                Function = ReportFunction.DllMissing,
                ErrorProgram = "Demo.exe",
                MissingDll = "MSVCP140.dll",
            };
        }

        private void LoadDefinition(PopupDefinition definition)
        {
            int functionIndex = (int)definition.Function;
            if (functionIndex < 0 || functionIndex >= _functions.Count)
            {
                functionIndex = 0;
            }
            _functionCombo.SelectedIndex = functionIndex;

            _callName.Text = definition.CallName;
            _errorProgram.Text = definition.ErrorProgram;
            _missingDll.Text = definition.MissingDll;
            _errorName.Text = definition.ErrorName;
            _errorCode.Text = definition.ErrorCode;
            _address.Text = definition.Address;
            _operate.Text = definition.Operate;
            _memoryAddress.Text = definition.MemoryAddress;
            _cannotBe.Text = definition.CannotBe;

            _customTitle.Text = definition.Title;
            _customText.Text = definition.Text;
            _customIcon.SelectedIndex = IconIndex(definition.Icon);
            _hideClose.Checked = definition.HideCloseButton != 0;

            SetMessageBoxButtons(definition.Buttons);
            CheckCustomButtons(definition.Buttons);
            _customButtonSpec.Text = string.Join("|", PopupDefinition.ParseCustomButtons(definition.Buttons))
                == GetCheckedButtonSpec() ? string.Empty : definition.Buttons;

            BuildParameterRows();
            UpdatePreview();
        }

        private void ConfirmEdit()
        {
            PopupDefinition definition = BuildDefinition();
            if (_validateCallName?.Invoke(definition.CallName) is string nameError)
            {
                MessageBox.Show(this, nameError, "调用名无效", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _callName.Focus();
                _callName.SelectAll();
                return;
            }
            if (definition.Function == ReportFunction.Custom &&
                PopupDefinition.ParseCustomButtons(definition.Buttons).Length > 8)
            {
                MessageBox.Show(this, "最多可配置 8 个按钮。", "ErrorReportMain",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Result = definition;
            DialogResult = DialogResult.OK;
            Close();
        }

        private PopupDefinition BuildDefinition()
        {
            var option = (FunctionOption)_functionCombo.SelectedItem!;
            var definition = new PopupDefinition
            {
                Function = option.Kind,
                CallName = _callName.Text.Trim(),
                ErrorProgram = _errorProgram.Text,
                MissingDll = _missingDll.Text,
                ErrorName = _errorName.Text,
                ErrorCode = _errorCode.Text,
                Address = _address.Text,
                Operate = _operate.Text,
                MemoryAddress = _memoryAddress.Text,
                CannotBe = _cannotBe.Text,
                Title = _customTitle.Text,
                Text = _customText.Text,
                Icon = GetSelectedIconKey(),
                RepeatCount = 1,
                Infinite = false,
            };

            switch (option.Kind)
            {
                case ReportFunction.Custom:
                    definition.Buttons = GetCustomButtonSpec();
                    definition.HideCloseButton = _hideClose.Checked ? 1 : 0;
                    break;
                case ReportFunction.CustomMessageBox:
                    definition.Buttons = GetMessageBoxButtonsSpec();
                    if (_messageBoxHelp.Checked)
                    {
                        definition.Buttons += "|help";
                    }
                    break;
            }

            return definition;
        }

        private string GetCheckedButtonSpec() =>
            string.Join("|", _buttonChecks.Where(checkBox => checkBox.Checked).Select(checkBox => checkBox.Text));

        private string GetCustomButtonSpec() =>
            string.IsNullOrWhiteSpace(_customButtonSpec.Text) ? GetCheckedButtonSpec() : _customButtonSpec.Text;

        private void CheckCustomButtons(string spec)
        {
            string[] selected = spec.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            bool any = false;
            foreach (CheckBox checkBox in _buttonChecks)
            {
                bool isChecked = selected.Any(
                    value => string.Equals(value.Trim(), checkBox.Text, StringComparison.Ordinal));
                checkBox.Checked = isChecked;
                any |= isChecked;
            }
            if (!any)
            {
                _buttonChecks[0].Checked = true;
            }
        }

        private void SetMessageBoxButtons(string spec)
        {
            string baseSpec = spec;
            bool hasHelp = false;
            string[] tokens = spec.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Any(token => string.Equals(token.Trim(), "help", StringComparison.OrdinalIgnoreCase)))
            {
                hasHelp = true;
                baseSpec = string.Join(
                    "|",
                    tokens.Where(token => !string.Equals(token.Trim(), "help", StringComparison.OrdinalIgnoreCase)));
            }

            string chinese = baseSpec.Trim().ToLowerInvariant() switch
            {
                "okcancel" => "确定|取消",
                "yesno" => "是|否",
                "yesnocancel" => "是|否|取消",
                "retrycancel" => "重试|取消",
                "abortretryignore" => "中止|重试|忽略",
                "canceltrycontinue" => "取消|重试|继续",
                _ => "确定",
            };

            int index = _messageBoxButtonsCombo.Items.IndexOf(chinese);
            _messageBoxButtonsCombo.SelectedIndex = index >= 0 ? index : 0;
            _messageBoxHelp.Checked = hasHelp;
        }

        private static int IconIndex(string icon)
        {
            return icon switch
            {
                "error" => 1,
                "warning" => 2,
                "info" => 3,
                "question" => 4,
                _ => 0,
            };
        }

        private void BuildParameterRows()
        {
            if (_functionCombo.SelectedItem is not FunctionOption option)
            {
                return;
            }

            _suspendPreview = true;
            _paramsTable.SuspendLayout();
            foreach (Control generated in _generatedControls)
            {
                // Keep the input controls for the next time this popup type is selected.
                generated.Controls.Clear();
                generated.Dispose();
            }
            _generatedControls.Clear();
            _paramsTable.Controls.Clear();
            _paramsTable.RowStyles.Clear();
            _paramsTable.RowCount = 0;
            AddRow("弹窗类型", _functionCombo);
            if (_validateCallName is not null)
            {
                AddRow("调用名", _callName);
            }

            switch (option.Kind)
            {
                case ReportFunction.DllMissing:
                    EnsureDefault(_errorProgram, "Demo.exe");
                    EnsureDefault(_missingDll, "MSVCP140.dll");
                    AddRow("程序名", _errorProgram);
                    AddRow("缺失模块", _missingDll);
                    break;

                case ReportFunction.ExeError:
                    EnsureDefault(_errorProgram, "Demo.exe");
                    EnsureDefault(_errorName, "0xC0000005");
                    EnsureDefault(_errorCode, "Access violation");
                    EnsureDefault(_address, "0x00007FF612340000");
                    AddRow("程序名", _errorProgram);
                    AddRow("异常名", _errorName);
                    AddRow("错误代码", _errorCode);
                    AddRow("地址", _address);
                    break;

                case ReportFunction.MemoryError:
                    EnsureDefault(_errorProgram, "Demo.exe");
                    EnsureDefault(_operate, "0x00401000");
                    EnsureDefault(_memoryAddress, "0x00000000");
                    EnsureDefault(_cannotBe, "read");
                    AddRow("程序名", _errorProgram);
                    AddRow("指令地址", _operate);
                    AddRow("被引用地址", _memoryAddress);
                    AddRow("访问类型", _cannotBe);
                    break;

                case ReportFunction.Custom:
                    AddRow("标题", _customTitle);
                    AddRow("正文", _customText, 74);
                    AddRow("图标", _customIcon);
                    AddRow("按钮", _buttonsPanel, height: null);
                    AddRow("自定义按钮", _customButtonSpec);
                    AddRow("选项", _hideClose);
                    break;

                case ReportFunction.CustomMessageBox:
                    AddRow("标题", _customTitle);
                    AddRow("正文", _customText, 74);
                    AddRow("图标", _customIcon);
                    AddRow("按钮组合", _messageBoxButtonsCombo);
                    AddRow("选项", _messageBoxHelp);
                    break;
            }

            _paramsTable.ResumeLayout(performLayout: true);
            _content.PerformLayout();
            _suspendPreview = false;
            UpdatePreview();
            if (_fitContent)
            {
                FitWindowToContent();
            }
        }

        private int S(int value) => (int)Math.Round(value * _scale);

        private void AddRow(string label, Control control, int? height = 36)
        {
            int row = _paramsTable.RowCount++;
            _paramsTable.RowStyles.Add(height is int fixedHeight
                ? new RowStyle(SizeType.Absolute, S(fixedHeight))
                : new RowStyle(SizeType.AutoSize));

            var caption = NewLabel(label);
            caption.ForeColor = MutedInk;
            caption.Margin = new Padding(S(3), 0, S(8), 0);
            _generatedControls.Add(caption);
            _paramsTable.Controls.Add(caption, 0, row);

            control.AccessibleName = label;
            Control field = control;
            if (control is TextBox text)
            {
                field = NewPathField(text, label);
                field.Padding = new Padding(S(8), text.Multiline ? S(6) : S(2), S(8), text.Multiline ? S(6) : S(2));
                _generatedControls.Add(field);
            }
            else
            {
                if (control is ComboBox)
                {
                    control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                    control.BackColor = SystemColors.Window;
                    control.ForeColor = Ink;
                }
                else if (control is CheckBox)
                {
                    control.Anchor = AnchorStyles.Left;
                }
            }
            field.Margin = new Padding(0, S(3), 0, S(3));
            _paramsTable.Controls.Add(field, 1, row);
        }

        private void EnsureDefault(TextBox textBox, string value)
        {
            if (string.IsNullOrEmpty(textBox.Text))
            {
                textBox.Text = value;
            }
        }

        private void UpdatePreview()
        {
            if (_suspendPreview)
            {
                return;
            }
            _preview.Data = BuildPreviewData();
        }

        private PreviewData BuildPreviewData()
        {
            if (_functionCombo.SelectedItem is not FunctionOption option)
            {
                return new PreviewData();
            }

            string program = TextOr(_errorProgram.Text, "未知程序");

            switch (option.Kind)
            {
                case ReportFunction.DllMissing:
                {
                    string missingDll = TextOr(_missingDll.Text, "未知模块");
                    return new PreviewData
                    {
                        Title = $"{program} - 系统错误",
                        Body = $"无法启动此程序，因为计算机中丢失 {missingDll}。尝试重新安装该程序以解决此问题。",
                        Icon = "error",
                        Buttons = new[] { "确定" },
                    };
                }

                case ReportFunction.ExeError:
                {
                    string errorName = TextOr(_errorName.Text, "未知异常");
                    string errorCode = TextOr(_errorCode.Text, "未知代码");
                    string address = TextOr(_address.Text, "未知地址");
                    return new PreviewData
                    {
                        Title = $"{program} - 应用程序错误",
                        Body = $"应用程序发生异常 {errorName} ({errorCode})，位置为 {address}。\r\n\r\n"
                               + "要终止程序，请单击“确定”。\r\n要调试程序，请单击“取消”。",
                        Icon = "error",
                        Buttons = new[] { "确定", "取消" },
                    };
                }

                case ReportFunction.MemoryError:
                {
                    string operate = TextOr(_operate.Text, "0x00000000");
                    string memoryAddress = TextOr(_memoryAddress.Text, "0x00000000");
                    string cannotBe = TextOr(_cannotBe.Text, "read");
                    return new PreviewData
                    {
                        Title = $"{program} - 应用程序错误",
                        Body = $"\"{operate}\" 指令引用的 \"{memoryAddress}\" 内存。该内存不能为 \"{cannotBe}\"。\r\n\r\n"
                               + "要终止程序，请单击“确定”。\r\n要调试程序，请单击“取消”。",
                        Icon = "error",
                        Buttons = new[] { "确定", "取消" },
                    };
                }

                case ReportFunction.Custom:
                {
                    string[] selectedButtons = PopupDefinition.ParseCustomButtons(GetCustomButtonSpec());
                    if (selectedButtons.Length == 0)
                    {
                        selectedButtons = new[] { "确定" };
                    }
                    return new PreviewData
                    {
                        Title = TextOr(_customTitle.Text, "错误"),
                        Body = _customText.Text,
                        Icon = GetSelectedIconKey(),
                        Buttons = selectedButtons,
                        HideClose = _hideClose.Checked,
                    };
                }

                case ReportFunction.CustomMessageBox:
                {
                    string buttons = GetMessageBoxButtonsSpec();
                    if (_messageBoxHelp.Checked)
                    {
                        buttons += "|help";
                    }
                    return new PreviewData
                    {
                        Title = TextOr(_customTitle.Text, "错误"),
                        Body = _customText.Text,
                        Icon = GetSelectedIconKey(),
                        Buttons = GetMessageBoxButtonLabels(buttons),
                    };
                }

                default:
                    return new PreviewData();
            }
        }

        private string GetMessageBoxButtonsSpec()
        {
            // 下拉框显示中文标签，写入配置/DLL 时转回标准按钮键。
            return _messageBoxButtonsCombo.Text.Trim() switch
            {
                "确定|取消" => "okcancel",
                "是|否" => "yesno",
                "是|否|取消" => "yesnocancel",
                "重试|取消" => "retrycancel",
                "中止|重试|忽略" => "abortretryignore",
                "取消|重试|继续" => "canceltrycontinue",
                _ => "ok",
            };
        }

        private static string[] GetMessageBoxButtonLabels(string spec)
        {
            bool hasHelp = false;
            string? setLabel = null;
            foreach (string token in spec.Split('|'))
            {
                string key = token.Trim();
                if (key.Length == 0)
                {
                    continue;
                }
                if (string.Equals(key, "help", StringComparison.OrdinalIgnoreCase))
                {
                    hasHelp = true;
                    continue;
                }

                setLabel = key.ToLowerInvariant() switch
                {
                    "ok" => "确定",
                    "okcancel" => "确定|取消",
                    "yesno" => "是|否",
                    "yesnocancel" => "是|否|取消",
                    "retrycancel" => "重试|取消",
                    "abortretryignore" => "中止|重试|忽略",
                    "canceltrycontinue" => "取消|重试|继续",
                    _ => null,
                };
            }

            string[] labels = (setLabel ?? "确定").Split('|');
            return hasHelp ? labels.Append("帮助").ToArray() : labels;
        }

        private string GetSelectedIconKey()
        {
            switch (_customIcon.SelectedIndex)
            {
                case 1:
                    return "error";
                case 2:
                    return "warning";
                case 3:
                    return "info";
                case 4:
                    return "question";
                default:
                    return "none";
            }
        }

        private void UpdateLogFolderEnabledState()
        {
            bool runtimeFolder = _useRuntimeFolder.Checked;
            _logFolder.Enabled = !runtimeFolder;
            _browseButton.Enabled = !runtimeFolder;
        }

        private void BrowseLogFolder()
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "选择日志输出文件夹",
                SelectedPath = Directory.Exists(_logFolder.Text) ? _logFolder.Text : string.Empty,
                ShowNewFolderButton = true,
            };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _logFolder.Text = dialog.SelectedPath;
            }
        }

        private void GenerateExecutable()
        {
            string logFolder = _logFolder.Text.Trim();
            if (!_useRuntimeFolder.Checked)
            {
                if (logFolder.Length == 0)
                {
                    MessageBox.Show(this, "请填写日志文件夹。", "ErrorReportMain",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                try
                {
                    logFolder = Path.GetFullPath(logFolder);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "日志文件夹路径无效：\n" + ex.Message, "ErrorReportMain",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (!Directory.Exists(logFolder))
                {
                    DialogResult create = MessageBox.Show(
                        this,
                        $"日志文件夹不存在：\n{logFolder}\n\n是否创建？",
                        "ErrorReportMain",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question);
                    if (create != DialogResult.Yes)
                    {
                        return;
                    }
                    try
                    {
                        Directory.CreateDirectory(logFolder);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, "无法创建日志文件夹：\n" + ex.Message, "ErrorReportMain",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                }
            }
            else
            {
                // 日志跟随生成程序的运行文件夹，这里只为“另存为”对话框准备一个初始目录。
                try
                {
                    logFolder = logFolder.Length > 0
                        ? Path.GetFullPath(logFolder)
                        : GetDefaultLogFolder();
                }
                catch (Exception)
                {
                    logFolder = GetDefaultLogFolder();
                }
            }

            string? dllPath = FindDllPath();
            if (dllPath is null)
            {
                MessageBox.Show(
                    this,
                    "找不到 ErrorReportMain.dll。\n\n"
                    + "请先构建 x64 Release 版本的 DLL，并把 DLL 放在启动器同目录，"
                    + "或者放在项目的 x64\\Release 目录。",
                    "ErrorReportMain",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            if (!IsX64Dll(dllPath))
            {
                MessageBox.Show(
                    this,
                    "找到的 ErrorReportMain.dll 不是 x64 版本。\n\n"
                    + "当前启动器是 x64，请使用 x64 Release 构建的 DLL。",
                    "ErrorReportMain",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            using var dialog = new SaveFileDialog
            {
                Title = "生成播放器",
                Filter = "可执行文件 (*.exe)|*.exe",
                FileName = "ErrorReportPlayer.exe",
                DefaultExt = "exe",
                AddExtension = true,
                OverwritePrompt = true,
                InitialDirectory = logFolder,
            };
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                _statusLabel.Text = "已取消";
                return;
            }

            try
            {
                Cursor = Cursors.WaitCursor;
                PlayerConfig config = BuildPlayerConfig(logFolder);
                Generator.Generate(Application.ExecutablePath, dllPath, dialog.FileName, config);
                _statusLabel.Text = "已生成：" + dialog.FileName;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "生成失败：\n" + ex.Message, "ErrorReportMain",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private PlayerConfig BuildPlayerConfig(string logFolder)
        {
            var option = (FunctionOption)_functionCombo.SelectedItem!;
            var config = new PlayerConfig
            {
                Function = option.Kind,
                LogFolder = logFolder,
                UseRuntimeFolder = _useRuntimeFolder.Checked,
            };

            switch (option.Kind)
            {
                case ReportFunction.DllMissing:
                    config.ErrorProgram = _errorProgram.Text;
                    config.MissingDll = _missingDll.Text;
                    break;
                case ReportFunction.ExeError:
                    config.ErrorProgram = _errorProgram.Text;
                    config.ErrorName = _errorName.Text;
                    config.ErrorCode = _errorCode.Text;
                    config.Address = _address.Text;
                    break;
                case ReportFunction.MemoryError:
                    config.ErrorProgram = _errorProgram.Text;
                    config.Operate = _operate.Text;
                    config.MemoryAddress = _memoryAddress.Text;
                    config.CannotBe = _cannotBe.Text;
                    break;
                case ReportFunction.Custom:
                    config.Title = _customTitle.Text;
                    config.Text = _customText.Text;
                    config.Icon = GetSelectedIconKey();
                    config.Buttons = GetCustomButtonSpec();
                    config.HideCloseButton = _hideClose.Checked ? 1 : 0;
                    break;
                case ReportFunction.CustomMessageBox:
                    config.Title = _customTitle.Text;
                    config.Text = _customText.Text;
                    config.Icon = GetSelectedIconKey();
                    config.Buttons = GetMessageBoxButtonsSpec();
                    if (_messageBoxHelp.Checked)
                    {
                        config.Buttons += "|help";
                    }
                    break;
            }

            return config;
        }

        private static string? FindDllPath()
        {
            string baseDirectory = AppContext.BaseDirectory;
            string localPath = Path.Combine(baseDirectory, "ErrorReportMain.dll");
            if (File.Exists(localPath))
            {
                return localPath;
            }

            var directory = new DirectoryInfo(baseDirectory);
            for (int i = 0; i < 8 && directory is not null; i++, directory = directory.Parent)
            {
                foreach (string configuration in new[] { "Release", "Debug" })
                {
                    string candidate = Path.Combine(
                        directory.FullName, "x64", configuration, "ErrorReportMain.dll");
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }

        private static bool IsX64Dll(string path)
        {
            try
            {
                using var stream = File.OpenRead(path);
                using var reader = new BinaryReader(stream);
                if (stream.Length < 0x40)
                {
                    return false;
                }

                stream.Seek(0x3C, SeekOrigin.Begin);
                int peOffset = reader.ReadInt32();
                if (peOffset <= 0 || peOffset + 6 > stream.Length)
                {
                    return false;
                }

                stream.Seek(peOffset, SeekOrigin.Begin);
                if (reader.ReadUInt32() != 0x00004550)
                {
                    return false;
                }

                ushort machine = reader.ReadUInt16();
                return machine == 0x8664;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static string GetDefaultLogFolder()
        {
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(documents))
            {
                documents = AppContext.BaseDirectory;
            }
            return Path.Combine(documents, "ErrorReportLogs");
        }

        private static string TextOr(string value, string fallback)
        {
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        private static Bitmap CreateFolderIcon(int size)
        {
            var bitmap = new Bitmap(size, size);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.Clear(Color.Transparent);
            graphics.ScaleTransform(size / 16f, size / 16f);
            using var tab = new SolidBrush(Color.FromArgb(220, 170, 60));
            using var body = new SolidBrush(Color.FromArgb(245, 205, 100));
            using var outline = new Pen(Color.FromArgb(150, 115, 40));
            graphics.FillRectangle(tab, 1, 3, 7, 3);
            graphics.FillRectangle(body, 1, 5, 14, 9);
            graphics.DrawRectangle(outline, 1, 5, 13, 8);
            return bitmap;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            _scale = DpiHelper.GetScale(Handle);
            SuspendLayout();
            if (_scale > 1.01F)
            {
                Scale(new SizeF(_scale, _scale));
            }
            _paramsTable.ColumnStyles[0].Width = S(96);
            _preview.Height = S(182);
            BuildParameterRows();
            ResumeLayout(performLayout: true);

            int iconSize = Math.Max(16, S(16));
            if (_browseIcon.Width != iconSize)
            {
                Bitmap icon = CreateFolderIcon(iconSize);
                _browseButton.Image = icon;
                _browseIcon.Dispose();
                _browseIcon = icon;
            }

            _fitContent = true;
            FitWindowToContent();
            CenterToParent();
        }

        private void FitWindowToContent()
        {
            Rectangle work = Screen.FromControl(Owner ?? this).WorkingArea;
            int frameX = Width - ClientSize.Width;
            int frameY = Height - ClientSize.Height;
            int width = Math.Min(S(700), work.Width - frameX - S(16));
            int innerWidth = Math.Max(1, width - _layout.Padding.Horizontal);
            var available = new Size(innerWidth, 0);
            int height = _content.GetPreferredSize(available).Height
                + _footer.GetPreferredSize(available).Height
                + _footer.Margin.Vertical + _layout.Padding.Vertical;
            ClientSize = new Size(width, Math.Min(height, work.Height - frameY - S(16)));
            if (Top + Height > work.Bottom)
            {
                Top = Math.Max(work.Top, work.Bottom - Height);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _browseIcon.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class FunctionOption
        {
            public FunctionOption(ReportFunction kind, string display)
            {
                Kind = kind;
                Display = display;
            }

            public ReportFunction Kind { get; }

            public string Display { get; }

            public override string ToString()
            {
                return Display;
            }
        }
    }
}
