using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ErrorReportLauncher
{
    internal sealed class CppCodeEditor : RichTextBox
    {
        private const int TabColumns = 4;
        private const int EmGetOleInterface = 0x043C;
        private const int EmSetParaFormat = 0x0447;
        private const int EmGetScrollPos = 0x04DD;
        private const int EmSetScrollPos = 0x04DE;
        private const int WmPaste = 0x0302;
        private const int WmImeStartComposition = 0x010D;
        private const int WmImeEndComposition = 0x010E;
        private const uint PfmTabStops = 0x00000010;
        private const uint PfmLineSpacing = 0x00000100;
        private const int TomSuspend = -9999995;
        private const int TomResume = -9999994;

        private static readonly Regex Tokens = new Regex(
            @"(?<comment>//[^\r\n]*|/\*[\s\S]*?(?:\*/|\z))" +
            @"|(?<literal>(?:u8|u|U|L)?(?:R""(?<delimiter>[^ ()\\\t\r\n]{0,16})\([\s\S]*?\)\k<delimiter>""|" +
            @"""(?:\\[^\r\n]|[^""\\\r\n])*(?:""|(?<unfinished>(?=\r?$)))|'(?:\\[^\r\n]|[^'\\\r\n])*(?:'|(?<unfinished>(?=\r?$)))))" +
            @"|(?<directive>^[ \t]*#[ \t]*\w+)" +
            @"|(?<number>\b(?:0[xX][0-9a-fA-F']+|0[bB][01']+|\d[\d']*(?:\.[\d']*)?(?:[eE][+-]?\d+)?)(?:[fFlLuU]+)?\b)" +
            @"|(?<word>\b[A-Za-z_][A-Za-z_0-9]*\b)|(?<brace>[{}])", RegexOptions.Multiline);

        private static readonly HashSet<string> Keywords = new HashSet<string>((
            "alignas alignof asm auto bool break case catch char char8_t char16_t char32_t class concept const constexpr " +
            "consteval constinit const_cast continue co_await co_return co_yield decltype default delete do double dynamic_cast " +
            "else enum explicit export extern false float for friend goto if inline int long mutable namespace new noexcept " +
            "nullptr operator private protected public register reinterpret_cast requires return short signed sizeof static " +
            "static_assert static_cast struct switch template this thread_local throw true try typedef typeid typename union " +
            "unsigned using virtual void volatile wchar_t while show RunFlow").Split(' '), StringComparer.Ordinal);

        private readonly Timer _highlightTimer = new Timer { Interval = 110 };
        private bool _formatting;
        private bool _composing;

        public CppCodeEditor()
        {
            _highlightTimer.Tick += (_, _) => HighlightSyntax();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ParagraphFormat
        {
            public uint Size;
            public uint Mask;
            public ushort Numbering, Effects;
            public int StartIndent, RightIndent, Offset;
            public ushort Alignment;
            public short TabCount;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
            public int[] Tabs;
            public int SpaceBefore, SpaceAfter, LineSpacing;
            public short Style;
            public byte LineSpacingRule, OutlineLevel;
            public ushort ShadingWeight, ShadingStyle, NumberingStart, NumberingStyle, NumberingTab;
            public ushort BorderSpace, BorderWidth, Borders;
        }

        // Methods are declared in the native dual interface's vtable order, up to Undo.
        [ComImport, Guid("8CC497C0-A1DF-11CE-8098-00AA0047BE5D"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        private interface ITextDocument
        {
            [PreserveSig] int GetName(out IntPtr name);
            [PreserveSig] int GetSelection(out IntPtr selection);
            [PreserveSig] int GetStoryCount(out int count);
            [PreserveSig] int GetStoryRanges(out IntPtr ranges);
            [PreserveSig] int GetSaved(out int saved);
            [PreserveSig] int SetSaved(int saved);
            [PreserveSig] int GetDefaultTabStop(out float points);
            [PreserveSig] int SetDefaultTabStop(float points);
            [PreserveSig] int New();
            [PreserveSig] int Open(IntPtr variant, int flags, int codePage);
            [PreserveSig] int Save(IntPtr variant, int flags, int codePage);
            [PreserveSig] int Freeze(out int count);
            [PreserveSig] int Unfreeze(out int count);
            [PreserveSig] int BeginEditCollection();
            [PreserveSig] int EndEditCollection();
            [PreserveSig] int Undo(int count, out int actual);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr parameter, ref ParagraphFormat format);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr parameter, out IntPtr ole);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr parameter, ref Point point);

        public void ApplyParagraphStyle()
        {
            using Graphics graphics = CreateGraphics();
            int width = TextRenderer.MeasureText(graphics, new string('0', TabColumns), Font,
                new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
            int tabTwips = (int)Math.Round(width * 1440F / graphics.DpiX);
            var format = new ParagraphFormat
            {
                Size = (uint)Marshal.SizeOf<ParagraphFormat>(),
                Mask = PfmLineSpacing | PfmTabStops,
                TabCount = 32,
                Tabs = new int[32],
                // Rule 5 measures spacing in twentieths of a line.
                LineSpacingRule = 5,
                LineSpacing = 23,
            };
            for (int i = 0; i < format.Tabs.Length; i++)
            {
                format.Tabs[i] = (i + 1) * tabTwips;
            }
            SelectAll();
            SelectionFont = Font;
            SendMessage(Handle, EmSetParaFormat, IntPtr.Zero, ref format);
            Select(0, 0);
        }

        public void HighlightSyntax()
        {
            _highlightTimer.Stop();
            if (_composing || _formatting || TextLength == 0)
            {
                return;
            }

            SendMessage(Handle, EmGetOleInterface, IntPtr.Zero, out IntPtr ole);
            if (ole == IntPtr.Zero)
            {
                return;
            }
            object richEdit;
            try
            {
                richEdit = Marshal.GetObjectForIUnknown(ole);
            }
            finally
            {
                Marshal.Release(ole);
            }
            try
            {
                if (richEdit is ITextDocument document && document.Undo(TomSuspend, out _) >= 0)
                {
                    ApplyColors(document);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(richEdit);
            }
        }

        private void ApplyColors(ITextDocument document)
        {
            int start = SelectionStart;
            int length = SelectionLength;
            var scrollPosition = Point.Empty;
            SendMessage(Handle, EmGetScrollPos, IntPtr.Zero, ref scrollPosition);
            bool frozen = document.Freeze(out _) >= 0;
            _formatting = true;
            try
            {
                string code = Text;
                SelectAll();
                SelectionFont = Font;
                SelectionColor = ForeColor;
                if (!UiTheme.UseSystemColors)
                {
                    foreach (Match token in Tokens.Matches(code))
                    {
                        Color color = GetTokenColor(token);
                        if (!color.IsEmpty)
                        {
                            Select(token.Index, token.Length);
                            SelectionColor = color;
                        }
                    }
                }
            }
            finally
            {
                Select(start, length);
                SendMessage(Handle, EmSetScrollPos, IntPtr.Zero, ref scrollPosition);
                if (frozen)
                {
                    document.Unfreeze(out _);
                }
                document.Undo(TomResume, out _);
                _formatting = false;
            }
        }

        private static Color GetTokenColor(Match token)
        {
            if (token.Groups["comment"].Success) return Color.FromArgb(55, 105, 78);
            if (token.Groups["literal"].Success) return Color.FromArgb(145, 57, 32);
            if (token.Groups["number"].Success) return Color.FromArgb(112, 56, 151);
            if (token.Groups["directive"].Success || Keywords.Contains(token.Value)) return UiTheme.Accent;
            return Color.Empty;
        }

        protected override void OnTextChanged(EventArgs e)
        {
            if (_formatting)
            {
                return;
            }
            base.OnTextChanged(e);
            ScheduleHighlight();
        }

        private void ScheduleHighlight()
        {
            _highlightTimer.Stop();
            if (!_composing)
            {
                _highlightTimer.Start();
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WmPaste)
            {
                PasteText();
                return;
            }
            if (message.Msg == WmImeStartComposition)
            {
                _composing = true;
                _highlightTimer.Stop();
            }
            base.WndProc(ref message);
            if (message.Msg == WmImeEndComposition)
            {
                _composing = false;
                ScheduleHighlight();
            }
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.V) || keyData == (Keys.Shift | Keys.Insert))
            {
                PasteText();
                return true;
            }
            return base.ProcessCmdKey(ref message, keyData);
        }

        protected override bool IsInputKey(Keys keyData) =>
            (!ReadOnly && (keyData == Keys.Tab || keyData == Keys.Enter)) || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!ReadOnly && !_composing && (e.KeyData == Keys.Tab || e.KeyData == Keys.Enter))
            {
                e.SuppressKeyPress = true;
                if (e.KeyData == Keys.Tab)
                {
                    InsertIndent();
                }
                else
                {
                    InsertIndentedLine();
                }
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (e.Handled || ReadOnly || _composing)
            {
                return;
            }

            // Some input methods send a newline character without a separate Enter key event.
            if (e.KeyChar == '\r' || e.KeyChar == '\n')
            {
                InsertIndentedLine();
                e.Handled = true;
            }
            else if (TryCompleteDelimiter(e.KeyChar))
            {
                e.Handled = true;
            }
        }

        private static int LineStart(string code, int index) =>
            index > 0 ? code.LastIndexOf('\n', index - 1) + 1 : 0;

        private static int CountColumns(string code, int start, int end)
        {
            int column = 0;
            for (int i = start; i < end; i++)
            {
                column += code[i] == '\t' ? TabColumns - column % TabColumns : 1;
            }
            return column;
        }

        private void InsertIndent()
        {
            int caret = SelectionStart;
            string code = Text;
            int column = CountColumns(code, LineStart(code, caret), caret);
            SelectedText = new string(' ', TabColumns - column % TabColumns);
        }

        private void InsertIndentedLine()
        {
            string code = Text;
            int start = SelectionStart;
            int end = start + SelectionLength;
            int first = LineStart(code, start);
            int indent = LeadingIndent(code, first, start);
            int previous = start - 1;
            while (previous >= first && (code[previous] == ' ' || code[previous] == '\t'))
            {
                previous--;
            }
            char close = previous >= first ? ClosingBracket(code[previous]) : '\0';
            bool opensBlock = close != '\0' && IsCodeAt(code, previous);
            if (indent == 0)
            {
                indent = BlockIndentAt(code, opensBlock ? previous : start);
            }
            if (opensBlock)
            {
                while (end < code.Length && (code[end] == ' ' || code[end] == '\t'))
                {
                    end++;
                }
                if (end < code.Length && code[end] == close && IsCodeAt(code, end))
                {
                    Select(start, end - start);
                    SelectedText = "\n" + new string(' ', indent + TabColumns) + "\n" + new string(' ', indent);
                    if (!ReadOnly)
                    {
                        Select(start + 1 + indent + TabColumns, 0);
                    }
                    return;
                }
            }
            SelectedText = "\n" + new string(' ', opensBlock ? indent + TabColumns : indent);
        }

        private static int LeadingIndent(string code, int first, int end)
        {
            int leading = first;
            while (leading < end && (code[leading] == ' ' || code[leading] == '\t'))
            {
                leading++;
            }
            return CountColumns(code, first, leading);
        }

        private static int BlockIndentAt(string code, int position)
        {
            var openings = new Stack<int>();
            foreach (Match token in Tokens.Matches(code))
            {
                if (token.Index >= position)
                {
                    break;
                }
                if (!token.Groups["brace"].Success)
                {
                    continue;
                }
                if (token.Value[0] == '{')
                {
                    openings.Push(token.Index);
                }
                else if (openings.Count > 0)
                {
                    openings.Pop();
                }
            }
            if (openings.Count == 0)
            {
                return 0;
            }

            int opening = openings.Peek();
            return Math.Max(LeadingIndent(code, LineStart(code, opening), opening) + TabColumns,
                openings.Count * TabColumns);
        }

        private bool TryCompleteDelimiter(char key)
        {
            bool quote = key == '"' || key == '\'';
            char close = quote ? key : ClosingBracket(key);
            bool isCloser = key == ')' || key == ']' || key == '}';
            if (close == '\0' && !isCloser)
            {
                return false;
            }

            string code = Text;
            int start = SelectionStart;
            int length = SelectionLength;
            bool inCode = IsCodeAt(code, start);
            if (length == 0 && start < code.Length && code[start] == key
                && (isCloser && inCode || quote && IsClosingQuote(code, start)))
            {
                Select(start + 1, 0);
                return true;
            }
            if (!inCode || close == '\0' || (key == '\'' && start > 0 && char.IsDigit(code[start - 1])))
            {
                return false;
            }

            SelectedText = key + SelectedText + close;
            if (!ReadOnly)
            {
                Select(start + 1, length);
            }
            return true;
        }

        private static char ClosingBracket(char opening) => opening switch
        {
            '(' => ')',
            '[' => ']',
            '{' => '}',
            _ => '\0',
        };

        private static bool IsCodeAt(string code, int index)
        {
            foreach (Match token in Tokens.Matches(code))
            {
                if (token.Index >= index)
                {
                    break;
                }
                int end = token.Index + token.Length;
                if (token.Groups["comment"].Success
                    && (index < end || (index == end && (!token.Value.EndsWith("*/", StringComparison.Ordinal)
                        || token.Value.StartsWith("//", StringComparison.Ordinal)))))
                {
                    return false;
                }
                if (token.Groups["literal"].Success && (index < end || (index == end && token.Groups["unfinished"].Success)))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsClosingQuote(string code, int index)
        {
            foreach (Match token in Tokens.Matches(code))
            {
                if (token.Index >= index)
                {
                    break;
                }
                if (token.Index + token.Length == index + 1 && token.Groups["literal"].Success
                    && !token.Groups["unfinished"].Success)
                {
                    return true;
                }
            }
            return false;
        }

        private void PasteText()
        {
            var format = DataFormats.GetFormat(DataFormats.UnicodeText);
            if (!ReadOnly && CanPaste(format))
            {
                Paste(format);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _highlightTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
