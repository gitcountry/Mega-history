//◆ Shared row-shape and line-construction primitives both fixture vocabularies genuinely need.
//◆ Best-known arts: pure functional core; one shared primitive instead of a cross-vocabulary call.
//◇ Minimal sufficiency: names no command spelling and knows neither vocabulary, so it adds no second parser.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    internal static class ScriptRowFields
    {
        //◆ The long-standing milliseconds bound: the largest value whose ticks are representable.
        internal const long MaximumMilliseconds = long.MaxValue / TimeSpan.TicksPerMillisecond;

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

        //◆ whole decimal digits at most bound; -1 for anything else (empty, a sign, a fraction,
        //◆  a separator, another digit form, or too large). Each caller supplies its own bound.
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

        //◆ Nothing the predicate can ask for: empty, or only the four characters XML whitespace normalization
        //◆  collapses. Every other space, U+00A0 included, is real text here.
        internal static bool XmlBlank(string field)
        {
            for (int at = 0; at < field.Length; at++)
            {
                char unit = field[at];
                if (unit != ' ' && unit != '\t' && unit != '\r' && unit != '\n') return false;
            }
            return true;
        }

        //◆ Precondition: 0 <= start, length >= 0, start + length <= text.Length. Built one code unit at a
        //◆  time into a fresh local buffer (a pure Computation kind admits no Substring).
        internal static string CopyText(string text, int start, int length)
        {
            char[] buffer = new char[length];
            for (int at = 0; at < buffer.Length; at++) buffer[at] = text[start + at];
            return new string(buffer);
        }

        //◆ The closed alias set of the Property field: the three named reads select their own kind
        //◆ and carry no attribute name, and every other spelling is the DOM attribute of that exact name.
        //◆ Precondition: the field is non-empty (Refusal).
        internal static BrowserReadSelection ObservedProperty(string property)
        {
            if (Is(property, "textContent")) return Selection(BrowserReadKind.TextContent);
            if (Is(property, "value")) return Selection(BrowserReadKind.ControlValue);
            if (Is(property, "childElementCount")) return Selection(BrowserReadKind.ChildElementCount);
            return new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                ImmutableArray<string>.Empty, property);
        }

        //◆ REQ-022: the authored Command, OriginalFields and coordinates are always the row's own, from
        //◆  row.Cells[0] and row.Cells, independent of the typed intent/target/value a caller supplies here.
        internal static AuthoredLine Line(ScriptRowRequest row, string authoredId, CommandIntent intent, WaitIntent wait, TimeSpan? timeout, string target, string value, ImmutableArray<string> expected, string rowKey, BrowserReadSelection selection, ImmutableArray<bool> expectedPatternFlags = default(ImmutableArray<bool>))
        {
            return new AuthoredLine(authoredId, row.Row, row.Cells[0], intent, wait, timeout, target, value, expected, row.Group, row.Page, row.Cells, rowKey, selection, expectedPatternFlags: expectedPatternFlags);
        }
    }
}
