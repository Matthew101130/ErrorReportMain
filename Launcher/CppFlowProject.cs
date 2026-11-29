using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ErrorReportLauncher
{
    internal static class CppFlowProject
    {
        private const string ResourcePrefix = "CppFlow/";
        public const string FlowFile = "flow.cpp";
        private const string PopupsFile = "popups.cpp";
        private const string FlowHeader = "PopupFlow.h";
        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        public static string Create(string parent, IReadOnlyList<PopupDefinition> popups, string code, string? package)
        {
            string project = Path.Combine(parent, "ErrorReportFlow");
            for (int index = 2; Directory.Exists(project) || File.Exists(project); index++)
            {
                project = Path.Combine(parent, "ErrorReportFlow-" + index.ToString(CultureInfo.InvariantCulture));
            }

            WritePackage(project, popups, code, package);
            return Path.Combine(project, FlowFile);
        }

        public static string? FindPackage(string source)
        {
            string directory = Path.GetDirectoryName(Path.GetFullPath(source))!;
            return File.Exists(Path.Combine(directory, PopupsFile)) && File.Exists(Path.Combine(directory, FlowHeader))
                ? directory : null;
        }

        public static void WritePackage(string destination, IReadOnlyList<PopupDefinition> popups, string code, string? package)
        {
            if (package is null)
            {
                ValidateNames(popups);
            }

            Directory.CreateDirectory(destination);
            var assembly = typeof(CppFlowProject).Assembly;
            foreach (string resource in assembly.GetManifestResourceNames().Where(IsProjectResource))
            {
                string path = GetProjectPath(destination, resource);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                // The current API header also works with previously exported two-field PopupResult definitions.
                if (package is null || resource == ResourcePrefix + FlowHeader)
                {
                    using Stream data = assembly.GetManifestResourceStream(resource)!;
                    using var file = new FileStream(path, FileMode.CreateNew);
                    data.CopyTo(file);
                }
                else
                {
                    string source = GetProjectPath(package, resource);
                    if (!File.Exists(source))
                    {
                        throw new FileNotFoundException("源码包缺少文件，请复制整个项目文件夹：" + source);
                    }
                    File.Copy(source, path);
                }
            }

            string definitions = Path.Combine(destination, PopupsFile);
            if (package is null)
            {
                WriteNewFile(definitions, GeneratePopups(popups));
            }
            else
            {
                File.Copy(Path.Combine(package, PopupsFile), definitions);
            }
            WriteNewFile(Path.Combine(destination, FlowFile), code);
        }

        private static bool IsProjectResource(string name) => name.StartsWith(ResourcePrefix, StringComparison.Ordinal);

        private static string GetProjectPath(string project, string resource) =>
            Path.Combine(project, resource.Substring(ResourcePrefix.Length).Replace('/', Path.DirectorySeparatorChar));

        private static void WriteNewFile(string path, string text)
        {
            using var file = new FileStream(path, FileMode.CreateNew);
            using var writer = new StreamWriter(file, Utf8);
            writer.Write(text);
        }

        private static void ValidateNames(IReadOnlyList<PopupDefinition> popups)
        {
            if (popups.Count == 0)
            {
                throw new InvalidOperationException("请先添加至少一个弹窗。");
            }
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (PopupDefinition popup in popups)
            {
                if (!IsValidCallName(popup.CallName))
                {
                    throw new InvalidOperationException($"调用名“{popup.CallName}”只能包含英文字母、数字和下划线，并以字母或下划线开头。");
                }
                if (!names.Add(popup.CallName))
                {
                    throw new InvalidOperationException($"调用名“{popup.CallName}”已被使用。");
                }
            }
        }

        public static bool IsValidCallName(string name) => Regex.IsMatch(name, @"\A[A-Za-z_][A-Za-z_0-9]*\z");

        public static string GenerateTemplate(IEnumerable<string> names)
        {
            var code = new StringBuilder();
            code.AppendLine("#include \"PopupFlow.h\"");
            code.AppendLine();
            code.AppendLine("void RunFlow() {");
            foreach (string name in names)
            {
                if (IsValidCallName(name))
                {
                    code.AppendLine($"    show(\"{name}\");");
                }
            }
            code.AppendLine("}");
            code.AppendLine();
            code.AppendLine("// show() 返回 PopupResult。用 == 或 != 比较下面的常量。");
            code.AppendLine("// OK 确定 | CANCEL 取消 | YES 是 | NO 否 | RETRY 重试");
            code.AppendLine("// ABORT 中止 | PopupButton::Ignore 忽略 | CONTINUE 继续");
            code.AppendLine("// PopupButton::TryAgain 再试一次 | HELP 自定义的“帮助”按钮");
            code.AppendLine("// CLOSED 表示通过 X 或 Alt+F4 关闭自定义窗口。允许关闭时，Esc 选择最后一个按钮。");
            code.AppendLine("// 标准消息框的“帮助”只触发系统帮助事件，show() 会继续等待。");
            code.AppendLine("// 自定义常用按钮也识别对应英文，忽略大小写。其他自定义按钮用 .button 比较文字。");
            code.AppendLine("// .code 是原始编号，自定义按钮从 0 开始，标准消息框使用 Windows 按钮 ID。");
            code.AppendLine("// popup1 配置为“是/否”后，可以写 while (show(\"popup1\") != NO) {}");
            return code.ToString();
        }

        private static string GeneratePopups(IReadOnlyList<PopupDefinition> popups)
        {
            var code = new StringBuilder();
            code.AppendLine("#include \"PopupFlow.h\"");
            code.AppendLine("#include \"framework.h\"");
            code.AppendLine("#include \"ErrorReport.h\"");
            code.AppendLine("#include <stdexcept>");
            code.AppendLine("#include <string>");
            code.AppendLine();
            code.AppendLine("std::wstring_view StandardButtonLabel(int result);");
            code.AppendLine();
            code.AppendLine("PopupResult show(std::string_view name) {");
            foreach (PopupDefinition popup in popups)
            {
                code.AppendLine($"    if (name == \"{popup.CallName}\") {{");
                code.AppendLine($"        const int result = {MakeCall(popup)};");
                string failure = popup.Function == ReportFunction.Custom ? "result == -2" : "result == -2 || result == 0";
                code.AppendLine($"        if ({failure}) {{");
                code.AppendLine("            throw std::runtime_error(\"Cannot show popup: \" + std::string(name));");
                code.AppendLine("        }");
                if (popup.Function == ReportFunction.Custom)
                {
                    string[] labels = PopupDefinition.ParseCustomButtons(popup.Buttons);
                    if (labels.Length == 0)
                    {
                        labels = new[] { "确定" };
                    }
                    string values = string.Join(", ", labels.Select(WideLiteral));
                    code.AppendLine($"        static constexpr std::wstring_view buttons[] = {{ {values} }};");
                    code.AppendLine($"        return {{result, result >= 0 && result < {labels.Length} ? buttons[result] : L\"\"}};");
                }
                else
                {
                    code.AppendLine("        return {result, StandardButtonLabel(result)};");
                }
                code.AppendLine("    }");
            }
            code.AppendLine("    throw std::invalid_argument(\"Unknown popup: \" + std::string(name));");
            code.AppendLine("}");
            return code.ToString();
        }

        private static string MakeCall(PopupDefinition popup)
        {
            switch (popup.Function)
            {
                case ReportFunction.DllMissing:
                    return $"DllMissingError({WideLiteral(popup.ErrorProgram)}, {WideLiteral(popup.MissingDll)})";
                case ReportFunction.ExeError:
                    return $"ExeError({WideLiteral(popup.ErrorProgram)}, {WideLiteral(popup.ErrorName)}, {WideLiteral(popup.ErrorCode)}, {WideLiteral(popup.Address)})";
                case ReportFunction.MemoryError:
                    return $"MemoryError({WideLiteral(popup.ErrorProgram)}, {WideLiteral(popup.Operate)}, {WideLiteral(popup.MemoryAddress)}, {WideLiteral(popup.CannotBe)})";
                case ReportFunction.Custom:
                case ReportFunction.CustomMessageBox:
                    string arguments = string.Join(", ", new[] { popup.Title, popup.Text, popup.Icon, popup.Buttons }.Select(WideLiteral));
                    return popup.Function == ReportFunction.Custom
                        ? $"CustomError({arguments}, {(popup.HideCloseButton != 0 ? 1 : 0)})"
                        : $"CustomMessageBox({arguments})";
                default:
                    throw new InvalidOperationException("未知的弹窗类型。");
            }
        }

        private static string WideLiteral(string value)
        {
            var literal = new StringBuilder("L\"");
            foreach (char character in value)
            {
                // Escape each UTF-16 code unit so a following hex digit cannot extend an escape.
                literal.Append("\\x").Append(((int)character).ToString("X4", CultureInfo.InvariantCulture));
            }
            return literal.Append('"').ToString();
        }
    }
}
