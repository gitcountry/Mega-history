//◆ Scope: Shared row-shape and line-construction primitives the fixture vocabulary needs.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls
{
    internal static class ScriptRowFields
    {
        internal static bool Is(string cell, string spelling)
        {
            return string.Equals(cell, spelling);
        }

        internal static string Exactly(ImmutableArray<string> cells, int count, string command)
        {
            if (cells.Length < count) return "missing field for " + command;
            return cells.Length > count ? "extra field for " + command : null;
        }

        internal static string Required(string target, string command)
        {
            return string.IsNullOrEmpty(target) ? "missing Target field for " + command : null;
        }

        internal static BrowserReadSelection Selection(BrowserReadKind kind)
        {
            return new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty);
        }

        //◆ Invariant:    Return ASCII decimal digits within the supplied bound. Return -1 for empty, malformed or
        //◆               over-bound text.
        internal static long Digits(string field, long bound)
        {
            if (string.IsNullOrEmpty(field)) return -1;
            long value = 0;
            for (int at = 0; at < field.Length; at++)
            {
                char digit = field[at];
                if (digit < '0' || digit > '9') return -1;
                long next = digit - '0';
                if (value > (bound - next) / 10) return -1;
                value = value * 10 + next;
            }
            return value;
        }

        //◆ BoundInference:
        //◆   From:       XmlBlank true.
        //◆   Warrants:   The field is empty or entirely the four XML whitespace characters. NBSP remains real text.
        internal static bool XmlBlank(string field)
        {
            for (int at = 0; at < field.Length; at++)
            {
                char unit = field[at];
                if (unit != ' ' && unit != '\t' && unit != '\r' && unit != '\n') return false;
            }
            return true;
        }

        //◆ Precondition: Nonnegative start and length, with start + length within text.Length.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Copy code units into a local buffer.
        //◇   Because:    The pure Computation kind does not admit Substring.
        internal static string CopyText(string text, int start, int length)
        {
            char[] buffer = new char[length];
            for (int at = 0; at < buffer.Length; at++) buffer[at] = text[start + at];
            return new string(buffer);
        }

        //◆ Precondition:
        //◆   Requires:   A nonempty property field.
        //◆   By:         Vocabulary refusal before translation.
        //◆ Invariant:    textContent, value and childElementCount select named read kinds with no attribute name. Every
        //◆               other property is an exact DOM attribute name.
        internal static BrowserReadSelection ObservedProperty(string property)
        {
            if (Is(property, "textContent")) return Selection(BrowserReadKind.TextContent);
            if (Is(property, "value")) return Selection(BrowserReadKind.ControlValue);
            if (Is(property, "childElementCount")) return Selection(BrowserReadKind.ChildElementCount);
            return new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                ImmutableArray<string>.Empty, property);
        }

        //◆ Invariant:    REQ-022 keeps Command, OriginalFields and coordinates from the authored row, independently of
        //◆               the supplied typed intent, target and value. A send substitutes public cells for its body.
        internal static AuthoredLine Line(ScriptRowRequest row, string authoredId, CommandIntent intent, WaitIntent wait, TimeSpan? timeout, string target, string value, ImmutableArray<string> expected, string rowKey, BrowserReadSelection selection, ImmutableArray<bool> expectedPatternFlags = default(ImmutableArray<bool>), ExpectedRequest expectedRequest = null,
            ServerRequestMethod serverMethod = ServerRequestMethod.None, ImmutableArray<string> publicFields = default(ImmutableArray<string>),
            WaitUntilOptions waitUntil = null)
        {
            return new AuthoredLine(authoredId, row.Row, row.Cells[0], intent, wait, timeout, target, value, expected, row.Group, row.Page,
                publicFields.IsDefault ? row.Cells : publicFields, rowKey, selection,
                expectedPatternFlags: expectedPatternFlags, expectedRequest: expectedRequest, serverMethod: serverMethod,
                waitUntil: waitUntil);
        }
    }
}
