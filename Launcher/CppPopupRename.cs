using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ErrorReportLauncher
{
    internal sealed class CppPopupRename
    {
        public string OriginalCode { get; }
        public string UpdatedCode { get; }
        public int CallCount { get; }
        public IReadOnlyList<int> Lines { get; }

        private CppPopupRename(string originalCode, string updatedCode, int callCount, List<int> lines)
        {
            OriginalCode = originalCode;
            UpdatedCode = updatedCode;
            CallCount = callCount;
            Lines = lines;
        }

        public static CppPopupRename Create(string code, string oldName, string newName)
        {
            var tokens = new List<Match>();
            int directiveEnd = -1;
            foreach (Match token in CppCodeEditor.Tokenize(code))
            {
                if (token.Index < directiveEnd)
                {
                    if (token.Index + token.Length > directiveEnd)
                    {
                        directiveEnd = EndOfDirective(code, token.Index + token.Length);
                    }
                    continue;
                }
                if (token.Groups["comment"].Success) continue;
                if (token.Groups["directive"].Success || token.Value == "#")
                {
                    // Keep the directive as a boundary, and skip its macro body and continuations.
                    directiveEnd = EndOfDirective(code, token.Index + token.Length);
                }
                tokens.Add(token);
            }

            var lines = new List<int>();
            var updated = new StringBuilder();
            string originalLiteral = '"' + oldName + '"';
            int copyFrom = 0;
            int line = 1;
            int scanned = 0;
            int calls = 0;
            for (int index = 0; index + 3 < tokens.Count; index++)
            {
                if (tokens[index].Value != "show" || tokens[index + 1].Value != "(" ||
                    tokens[index + 2].Value != originalLiteral || tokens[index + 3].Value != ")" ||
                    !IsPopupCall(tokens, index)) continue;

                int nameStart = tokens[index + 2].Index + 1;
                while (scanned < nameStart)
                {
                    if (code[scanned++] == '\n') line++;
                }
                if (lines.Count == 0 || lines[lines.Count - 1] != line) lines.Add(line);
                updated.Append(code, copyFrom, nameStart - copyFrom).Append(newName);
                copyFrom = nameStart + oldName.Length;
                calls++;
            }
            string updatedCode = calls == 0 ? code : updated.Append(code, copyFrom, code.Length - copyFrom).ToString();
            return new CppPopupRename(code, updatedCode, calls, lines);
        }

        public string PreviewLines()
        {
            int line = 1;
            int start = 0;
            var preview = new StringBuilder();
            foreach (int changedLine in Lines)
            {
                while (line < changedLine)
                {
                    start = UpdatedCode.IndexOf('\n', start) + 1;
                    line++;
                }
                int end = UpdatedCode.IndexOf('\n', start);
                if (end < 0) end = UpdatedCode.Length;
                preview.Append(changedLine.ToString(CultureInfo.CurrentCulture)).Append(" | ")
                    .Append(UpdatedCode, start, end - start).AppendLine();
            }
            return preview.ToString();
        }

        private static bool IsPopupCall(List<Match> tokens, int index)
        {
            if (index == 0) return true;
            if (tokens[index - 1].Value is "." or "->" or "~" or "\\") return false;
            if (index == 1 || tokens[index - 1].Value != "::") return true;

            Match beforeScope = tokens[index - 2];
            // A global ::show is valid after control-flow keywords and punctuation.
            if (beforeScope.Value is "return" or "co_return" or "co_yield" or "co_await" or "else" or "throw") return true;
            if (beforeScope.Value is "]" or ">" or "\\") return false;
            if (beforeScope.Value == ")")
            {
                int depth = 1;
                for (int i = index - 3; i >= 1; i--)
                {
                    if (tokens[i].Value == ")") depth++;
                    if (tokens[i].Value == "(" && --depth == 0) return tokens[i - 1].Value != "decltype";
                }
            }
            return !beforeScope.Groups["word"].Success;
        }

        private static int EndOfDirective(string code, int start)
        {
            while (true)
            {
                int end = code.IndexOf('\n', start);
                if (end < 0) return code.Length;
                int last = end > 0 && code[end - 1] == '\r' ? end - 2 : end - 1;
                if (last < 0 || code[last] != '\\') return end;
                start = end + 1;
            }
        }
    }
}
