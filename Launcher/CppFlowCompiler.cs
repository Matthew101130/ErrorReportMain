using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace ErrorReportLauncher
{
    internal sealed class CppFlowCompiler
    {
        private const string SelectCompilerHelp = "点击「选目录…」选择完整的 MinGW-w64 根目录或 bin 目录，也可以点「选 g++.exe…」直接选择编译器。";
        private const string CompileFlags =
            "-std=c++17 -O2 -static -municode -mwindows -finput-charset=UTF-8 -fdiagnostics-color=never " +
            "-D_WIN32_WINNT=0x0601 -DWINVER=0x0601 -DERRORREPORTMAIN_STATIC " +
            "-Wl,--major-subsystem-version,6,--minor-subsystem-version,1 ";
        private const string WindowsLibraries = " -luser32 -lgdi32 -lshell32";

        private readonly string _compiler;
        private readonly string _resources;
        private readonly string _bin;

        public CppFlowCompiler(string selection)
        {
            selection = selection.Trim();
            if (selection.Length >= 2 && selection[0] == '"' && selection[selection.Length - 1] == '"')
            {
                selection = selection.Substring(1, selection.Length - 2).Trim();
            }
            if (selection.Length == 0)
            {
                throw new ConfigurationException("请先选择编译器", SelectCompilerHelp);
            }

            string path;
            try
            {
                if (selection.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                {
                    throw new ArgumentException("编译器路径包含无效字符。", nameof(selection));
                }
                path = Path.GetFullPath(selection);
            }
            catch (Exception error) when (error is ArgumentException || error is NotSupportedException || error is PathTooLongException)
            {
                throw new ConfigurationException("编译器路径无效",
                    "请用浏览按钮重新选择 MinGW-w64 目录，或填写有效的 Windows 路径，例如 C:\\mingw64。", selection);
            }
            if (Directory.Exists(path))
            {
                string compiler = Path.Combine(path, "bin", "g++.exe");
                path = File.Exists(compiler) ? compiler : Path.Combine(path, "g++.exe");
            }
            if (!File.Exists(path) || !string.Equals(Path.GetFileName(path), "g++.exe", StringComparison.OrdinalIgnoreCase))
            {
                throw new ConfigurationException("找不到 g++.exe", SelectCompilerHelp, path);
            }
            _compiler = path;
            _bin = Path.GetDirectoryName(path)!;
            _resources = Path.Combine(_bin, "windres.exe");
            if (!File.Exists(_resources))
            {
                throw new ConfigurationException("缺少 windres.exe",
                    "请重新选择完整的 MinGW-w64 工具链。g++.exe 和用于处理 Windows 资源的 windres.exe 应位于同一个 bin 目录。", _resources);
            }
        }

        public string Probe()
        {
            using var build = new BuildFolder();
            string target = ReadTarget(build.Path);
            File.WriteAllText(Path.Combine(build.Path, "probe.cpp"),
                "#include <windows.h>\n#include <numeric>\n" +
                "int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int) { return std::lcm(2, 3) == 6 ? 0 : 1; }\n");
            File.WriteAllText(Path.Combine(build.Path, "probe.rc"), "1 RCDATA { 0 }\n");
            Run(_resources, "-i probe.rc -o probe-res.o -O coff", build.Path);
            Run(_compiler, CompileFlags + "probe.cpp probe-res.o -o probe.exe" + WindowsLibraries, build.Path);
            return target;
        }

        public string Build(IReadOnlyList<PopupDefinition> popups, string code,
            IReadOnlyDictionary<string, string>? package, string output, bool replaceExisting)
        {
            using var build = new BuildFolder();
            string target = ReadTarget(build.Path);
            CppFlowProject.WritePackage(build.Path, popups, code, package);
            Run(_resources, "-i player.rc -o player-res.o -O coff", build.Path);

            string native = string.Join(" ", Directory.GetFiles(Path.Combine(build.Path, "native"), "*.cpp")
                .Select(path => "native/" + Path.GetFileName(path)));
            string details = Run(_compiler, CompileFlags +
                "-I. -Iinclude flow.cpp popups.cpp PopupFlow.cpp " + native +
                " player-res.o -o player.exe" + WindowsLibraries, build.Path);

            // Leave any existing EXE intact until a replacement has compiled and copied successfully.
            string pending = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.Copy(Path.Combine(build.Path, "player.exe"), pending);
                if (replaceExisting && File.Exists(output))
                {
                    File.Replace(pending, output, null);
                }
                else
                {
                    File.Move(pending, output);
                }
            }
            finally
            {
                File.Delete(pending);
            }
            return string.IsNullOrWhiteSpace(details) ? target : target + Environment.NewLine + details;
        }

        private string ReadTarget(string directory)
        {
            string target = Run(_compiler, "-dumpmachine", directory).Trim();
            bool windowsX86 = target.StartsWith("i686-", StringComparison.Ordinal) ||
                target.StartsWith("i586-", StringComparison.Ordinal) ||
                target.StartsWith("x86_64-", StringComparison.Ordinal);
            if (!windowsX86 || !target.EndsWith("mingw32", StringComparison.Ordinal))
            {
                throw new ConfigurationException("编译器的目标平台不适用",
                    "请选择可生成 Windows x86 或 x64 EXE 的 MinGW-w64 工具链。", "当前目标平台：" + target);
            }
            return target;
        }

        private string Run(string executable, string arguments, string directory)
        {
            var start = new ProcessStartInfo(executable, arguments)
            {
                WorkingDirectory = directory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            start.EnvironmentVariables["PATH"] = _bin + Path.PathSeparator + start.EnvironmentVariables["PATH"];
            // Keep GCC and binutils severity markers consistent across compiler installations.
            start.EnvironmentVariables["LC_ALL"] = "C";

            using Process process = Process.Start(start) ?? throw new InvalidOperationException("无法启动编译工具。");
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(5 * 60 * 1000))
            {
                process.Kill();
                throw new TimeoutException(Path.GetFileName(executable) + " 执行超时。");
            }
            string details = (output.GetAwaiter().GetResult() + Environment.NewLine + errors.GetAwaiter().GetResult()).Trim();
            if (process.ExitCode != 0)
            {
                throw new ToolFailureException(Path.GetFileName(executable), process.ExitCode, directory, details);
            }
            return details;
        }

        internal sealed class ToolFailureException : Exception
        {
            public ToolFailureException(string tool, int exitCode, string directory, string output)
                : base($"{tool} 执行失败（退出码 {exitCode}）。")
            {
                Directory = directory;
                Output = output;
            }

            public string Directory { get; }
            public string Output { get; }
        }

        private sealed class BuildFolder : IDisposable
        {
            public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "errorreport-flow-" + Guid.NewGuid().ToString("N"));

            public BuildFolder() => Directory.CreateDirectory(Path);

            public void Dispose()
            {
                try
                {
                    Directory.Delete(Path, recursive: true);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        internal sealed class ConfigurationException : Exception
        {
            public ConfigurationException(string message, string guidance, string? diagnostics = null) : base(message)
            {
                Guidance = guidance;
                Diagnostics = diagnostics;
            }

            public string Guidance { get; }
            public string? Diagnostics { get; }
        }
    }
}
