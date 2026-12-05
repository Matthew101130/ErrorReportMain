# ErrorReportMain 官方启动器

这是一个可选的图形化工具，用来自定义并生成“点开就弹错误框”的小 exe。
不想自己写 C/C++/C# 调用代码时，可以直接用这个启动器。

## 环境

- Windows 7 SP1 x64 或更新的 x64 Windows
- .NET Framework 4.8（Windows 10 1903+ / Windows 11 自带）
- Visual Studio 2026 或 .NET SDK，用来构建启动器
- “顺序播放”模式和实际弹窗预览需要先构建 **x64 Release DLL**
- 当前启动器按 **x64** 构建；生成顺序播放器时需要同目录的 x64 `ErrorReportMain.dll`，
  生成出的 exe 会把 x64 DLL 内嵌，可以单独移动
- 启动器和生成 exe 内嵌 comctl32 v6 manifest；启动器通过 `DpiHelper` 读取实际 DPI 并手动缩放，
  不再需要 `ErrorReportLauncher.exe.config`，175% 缩放下字体和控件按物理像素渲染，
  不需要手动设置兼容性里的高 DPI 覆盖
- 如果把 DLL 嵌入到没有 manifest 的原生宿主里，控件会退回经典样式

## 构建

在仓库根目录：

```powershell
# 1. 构建 DLL
msbuild ErrorReportMain.slnx /m /p:Configuration=Release /p:Platform=x64

# 2. 构建启动器
dotnet build Launcher/ErrorReportLauncher.csproj -c Release
```

启动器输出在：

```text
Launcher\bin\Release\net48\ErrorReportLauncher.exe
```

如果第 1 步已经生成 `x64\Release\ErrorReportMain.dll`，启动器的构建后步骤会把它复制到
`Launcher\bin\Release\net48\`。如果没复制，手动把 DLL 放到启动器 exe 旁边即可。

## 打开和保存项目

启动器打开后先选择「顺序播放」或「C++ 流程」。项目类型在创建时确定，保存在 `.ermproj` 里，下次打开会直接进入对应的编辑界面。旧项目会按上次保存的页签识别类型。

「项目 → 新建项目」（Ctrl+N）会另开一个窗口选择类型。「项目」菜单也支持打开（Ctrl+O）、保存（Ctrl+S）和另存为（Ctrl+Shift+S）。打开不同类型的项目会另开窗口。在当前窗口换项目或退出时，启动器会提醒保存未保存的修改，标题中的 `*` 表示有未保存的修改。

首次保存时选择上级目录和项目名称，启动器会创建同名项目文件夹。其中的 `.ermproj` 保存项目类型、弹窗配置、顺序、重复次数和日志设置。C++ 项目还包含可用普通编辑器打开的 UTF-8 `flow.cpp` 和 API 参考头文件 `PopupFlow.h`。外部编辑后可以重新打开项目或点击「刷新源码」。启动器和外部编辑器同时改了代码时，保存会提示冲突，可先另存为备份。旧版单文件项目可直接打开，再保存为新的项目文件夹。

启动器首次运行时会向当前 Windows 用户登记 `.ermproj` 文件类型。可以双击已关联的项目文件，也可以右键选择「打开方式」，手动选择 `ErrorReportLauncher.exe`。Windows 中已有的默认应用选择会保留。

导入已有 C++ 源码包后，保存项目会把编译所需的包内文件复制到项目文件夹的 `cpp-source` 子目录。换电脑时请复制整个项目文件夹，再打开里面的 `.ermproj`。编译器路径作为当前 Windows 用户的本机设置保存，换电脑后可以重新选择。

## 顺序播放

1. 主界面是**弹窗组**列表，每一行表示一个弹窗。默认带一个 `DllMissingError` 弹窗。
2. 点击“＋ 添加弹窗”，会打开原来的弹窗编辑界面：
   - 选择五个接口之一：
     - `DllMissingError`：程序名、缺失模块；
     - `ExeError`：程序名、异常名、错误代码、地址；
     - `MemoryError`：程序名、指令地址、被引用地址、访问类型；
     - `CustomError`：标题、正文、图标、按钮勾选框、隐藏关闭按钮；
     - `CustomMessageBox`：标题、正文、图标、标准按钮组合，可勾选“显示帮助按钮”；
   - 中间是实时预览图；
   - 点“确定”后，这个弹窗加入弹窗组；点“取消”不修改。
3. 每一行右侧有“编辑”和“删除”：
   - 编辑会重新打开同一个编辑界面，并保留原来的弹出次数和无限循环设置；
   - 删除会先确认。
4. “弹出次数”：
   - 未勾选“无限循环”时，必须输入正整数；
   - 勾选“无限循环”后，次数显示为 `∞`，输入框变灰且不可编辑；
   - 取消勾选后，次数自动恢复为 `1`。
5. 行可以直接拖动调整顺序。若某个弹窗勾了无限循环，但它后面还有弹窗，生成时会报错，
   因为这些弹窗永远不会执行。
6. 底部“日志文件夹”：
   - 直接输入路径，或点右侧文件夹图标选择；
   - 勾选“日志生成在运行文件夹”后，输入框和浏览按钮禁用，生成 exe 会把日志写在自身所在目录；
   - 弹窗组含有无限循环时，底部日志设置全部变灰。取消无限循环后会恢复之前的设置。
7. 点击“生成 .exe”，选择保存位置。

自定义模式可以勾选这些常用按钮：

```text
确定 / 取消 / 是 / 否 / 重试 / 忽略 / 中止 / 继续
```

也可以在“自定义按钮”里按显示顺序输入按钮文字，用 `|` 分隔，例如 `继续|稍后再说`。最多 8 个。

`CustomMessageBox` 的标准按钮组合：

```text
确定 / 确定|取消 / 是|否 / 是|否|取消 / 重试|取消 / 中止|重试|忽略 / 取消|重试|继续
```

可勾选“显示帮助按钮”，在下拉框选项后追加 `|help`；生成 exe 时会自动转回
`ok` / `okcancel` 等标准按钮键传给 DLL。

`CustomError` 的按钮全部不勾选时，DLL 会使用默认的“确定”。

### 界面预览

添加/编辑弹窗：

![弹窗编辑](launcher-custom.png)

## 顺序播放器的生成与播放

生成时会做三件事：

1. 把启动器自身复制成目标 exe；
2. 读取 x64 `ErrorReportMain.dll`，和配置一起追加到目标 exe 末尾；
3. 目标 exe 首次运行时会从内嵌数据释放 DLL 到本地缓存并加载。

目标 exe 运行时：

- 检测到末尾配置，就进入**播放模式**，不显示启动器界面；
- 按弹窗组顺序逐个调用 DLL；
- 每个弹窗按“弹出次数”重复；无限循环会一直重复到进程被关闭；
- 全组均为有限循环时，每个弹窗关闭后写入同一个 `.log`。勾选“日志生成在运行文件夹”时写在 exe 旁边，
  否则写到指定日志文件夹。含有无限循环的组会禁用日志。

实际效果（`DllMissingError`，175% DPI，已带 comctl32 v6 清单）：

![生成 exe 的实际弹窗](generated-popup.png)

## 日志

文件名：

```text
ErrorReport-yyyyMMdd-HHmmss.log
```

一次运行写一个文件，弹窗组中的每个弹窗/每次重复追加一段：

```text
Local Time: 2026-11-14 18:47:45
Popup Count: 2

--- Popup 1/2 ---
Function: DllMissingError
ErrorProgram: Demo.exe
MissingDll: MSVCP140.dll
Repeat: 1/1
User Choice: 1

--- Popup 2/2 ---
Function: DllMissingError
ErrorProgram: Second.exe
MissingDll: VCRUNTIME140.dll
Repeat: 1/2
User Choice: 1
```

`User Choice` 是 DLL 的返回值：

- 前三个接口：`IDOK` = 1，`IDCANCEL` = 2；
- `CustomError`：0 基按钮索引，`-1` 关闭，`-2` 失败；
- `CustomMessageBox`：标准 MessageBox 按钮 ID，例如 `IDYES` = 6、`IDNO` = 7、`IDCANCEL` = 2；
- `MessageBoxW` 自身失败时可能是 0。

配置格式为 `ERLPAY06`，读取时兼容 `ERLPAY01` 至 `ERLPAY05`。

## 生成物说明

```text
你选择的目录\
└─ ErrorReportPlayer.exe   # 启动器副本 + 配置 + 内嵌 x64 DLL
```

生成 exe 需要 .NET Framework 4.8 才能运行；但它已经把 x64 DLL 内嵌，可以单独移动，
不需要旁边再放 `ErrorReportMain.dll`。首次运行会把 DLL 释放到
`%LOCALAPPDATA%\ErrorReportMain\Native\`，之后复用缓存。

生成顺序播放器需要同目录的 `ErrorReportMain.dll`；发布用的
`Launcher.zip` 已包含这个 DLL，不需要额外的 `ErrorReportLauncher.exe.config`。

## 限制

- 启动器和顺序播放器是 x64。C++ 流程播放器的架构取决于所选工具链。
- 顺序播放器依赖 .NET Framework 4.8。
- 图标只支持 `none` / `error` / `warning` / `info` / `question` 这些系统图标。
- 自定义按钮最多 8 个，排成一行；`CustomMessageBox` 只能使用标准按钮组合和系统语言文本。
- 一个弹窗组最多 1000 个弹窗。
- 无限循环弹窗必须是最后一个；它后面的弹窗不会执行，生成时会报错。
- 含有无限循环的弹窗组禁用日志。需要停止无限循环时，只能结束播放器进程。
- 勾选“日志生成在运行文件夹”时，如果 exe 放在 Program Files 等只读目录，日志会写入失败；
  此时请取消勾选并指定可写目录。
- 不勾选运行目录时，日志文件夹是绝对路径，生成后换机器运行可能失效。
- 生成 exe 里仍包含启动器代码（用于预览和生成），但检测到末尾配置后只执行播放逻辑。

## C++ 流程

1. 打开“C++ 流程”页，添加弹窗，或选中已有弹窗点“编辑”。在编辑窗口的“调用名”中输入唯一的名字，例如 `confirm`。双击列表里的调用名也可以打开编辑窗口。
2. 可以直接编辑右侧代码，也可以点“导入 C++ 文件…”读取 UTF-8 源码。导入源码包里的 `flow.cpp` 时，编译和导出使用该包的弹窗配置；单独导入一个 `.cpp` 时，使用当前弹窗列表。
3. 选择完整的 MinGW-w64 工具链目录、`bin` 目录或 `g++.exe` 文件。工具链需支持 C++17，并包含 Windows 头文件、库、链接器及 `windres.exe`。
4. 点“测试编译环境”会试编译一个内置小程序，检查生成 Windows EXE 所需的编译器、头文件、库和链接器。成功后会显示目标架构。
5. 点“编译生成 EXE…”选择输出路径并编译当前流程。失败弹窗会说明原因和处理办法，并附上可复制的诊断。关闭后可从页脚的“查看详情”再次打开。

代码超过 4000 字符时，编辑框只显示开头并变为只读。编译及“导出 C++ 源码包”仍使用完整代码。
框内编辑时，Tab 补空格到下一处四列缩进位，回车延续当前缩进。输入 `()`、`[]`、`{}` 或引号的左半边时会自动补上右半边。
框内编辑不会写回导入的文件。“刷新源码”会重新读取原文件。“恢复模板”可以在导入后使用，会解除导入并按当前弹窗列表生成模板。两项操作都会先确认，再替换框内代码。
点“清空代码”并确认后，会解除当前导入，腾出空白且可编辑的代码框。原文件会保留。
要在外部编辑，可先导出源码包，修改其中的 `flow.cpp`，再导入。换电脑编译时，请复制整个 `ErrorReportFlow` 文件夹。

```cpp
#include "PopupFlow.h"

void RunFlow() {
    while (show("confirm") != OK) {
        // show() 每次都会等用户操作，然后才返回。
    }
    show("done");
}
```

示例使用名为 `confirm` 和 `done` 的两个弹窗。每次 `show()` 显示一次，返回 `PopupResult`。
可以用 `==` 或 `!=` 直接比较 `OK`（确定）、`CANCEL`（取消）、`YES`（是）、`NO`（否）、
`RETRY`（重试）、`ABORT`（中止）、`CONTINUE`（继续）和 `CLOSED`（关闭自定义窗口）。
还可用 `PopupButton::Ignore`（忽略）、`PopupButton::TryAgain`（再试一次）和 `HELP`（自定义的“帮助”按钮）。
常量也识别对应的英文自定义按钮文字，大小写均可。标准消息框的“帮助”触发系统帮助事件，`show()` 会继续等待。
默认流程模板的尾部列出了这些常量和比较示例。
`.button` 是逻辑按钮文字，`.code` 是原始返回值（自定义按钮的零基索引或标准 Windows 按钮 ID）。
自定义窗口经关闭按钮退出时，`.code` 为 `-1`，`.button` 为空。流程的分支、重复、计数和记录由 `flow.cpp` 控制。

生成的原生 EXE 已包含弹窗实现和配置，默认静态链接 GCC 运行库；接收方只需复制 EXE。
Windows 版本兼容性还取决于工具链使用的系统 API 和 C 运行库。希望在 Win7 SP1 上编译及运行时，请选用本身支持 Win7 的工具链和运行库，优先使用面向 Win7 的 MSVCRT 版本，并在目标系统验证。

## Windows 7 说明

- Windows 7 没有官方 SP2，最后版本是 **SP1**；且必须是 **x64**，并已安装 .NET Framework 4.8。
- 两个页面的输入框都使用原生 `EDIT` 控件。Win7/8/8.1 上使用系统配色和按钮样式。
- DLL 以 `_WIN32_WINNT=0x0601` 构建，Win10+ DPI API 全部动态加载；缺少时回退 GDI。
- **弹窗组行、表头、拖拽柄、预览面板是自绘的，不会自动变成 Win7 原生控件的外观。**
  如果需要“所有元素逐像素 Win7 原生”，必须把启动器改为完全使用系统控件。
- 目前只做了静态 API/导入检查，没有在真实 Win7 上运行验证，不能给出 100% 保证。

## 实现位置

- `Program.cs`：检测末尾配置，决定进入启动器还是播放模式。
- `PopupDefinition.cs`：单个弹窗的数据结构、复制、列表摘要和 C++ 调用名。
- `PopupEditorForm.cs`：添加/编辑弹窗的模态界面。
- `MainForm.cs`：弹窗组列表、添加/编辑/删除、拖动排序、次数/无限循环、顺序播放器生成。
- `PopupRowControl.cs`：自绘的弹窗组行（次数输入、无限循环、编辑/删除、拖拽柄）。
- `UiTheme.cs`：顺序播放和 C++ 流程共用的布局、按钮、输入框和配色。
- `PlayerConfig.cs`：配置结构（含弹窗组、运行目录日志开关、内嵌 DLL）和追加/读取逻辑。
- `PlayerRunner.cs`：释放/加载内嵌 DLL、按弹窗组顺序调用五个导出函数、写点击日志。
- `Generator.cs`：复制启动器、读取 DLL、追加配置。
- `CppFlowPage.cs`、`CppFlowProject.cs`、`CppFlowCompiler.cs`：C++ 流程界面、源码包导出和 MinGW-w64 编译。
- `app.manifest`：comctl32 v6 视觉样式和 DPI awareness 清单。
- `DpiHelper.cs`：优先用 `GetDpiForWindow`，Win7 上回退 GDI `GetDeviceCaps`。
- `PreviewPanel.cs`：GDI+ 绘制现代图标/按钮预览图。
