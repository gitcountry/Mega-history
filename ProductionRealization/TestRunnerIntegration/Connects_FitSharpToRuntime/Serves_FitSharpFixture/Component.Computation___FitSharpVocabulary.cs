//◆ Translates supported FitSharp rows and typed line answers at the fixture boundary.
//◆ Best-known arts: anti-corruption layer; explicit vocabulary.
//◇ Minimal sufficiency: unknown and extra fields are refused; no free-form command language.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ Computation: Translate is the only place an outward command spelling or field syntax is read. It
    //◆  maps each supported outward command and its fields to one typed AuthoredLine: its CommandIntent and WaitIntent
    //◆  (WaitCondition Neutral or Verification, every other intent NotAWait); for a SetOperationTimeout line the
    //◆  setting normalized from its milliseconds field to whole milliseconds (OperationTimeout, null for every other
    //◆  intent) with an empty ProtectedValue and no ExpectedValues; otherwise the consumed values in order. Command
    //◆  and OriginalFields keep the row's command and fields exactly as written (REQ-022), independent of any
    //◆  normalization. An unsupported spelling; an unknown, missing, extra or malformed field; a negative,
    //◆  fractional or unrepresentable number; or any classification override is refused before crossing. A
    //◆  representable setting outside 100 ms to 90 s is not malformed and crosses unchanged (LE admits and fails it).
    //◆ PROVISIONAL development vocabulary, not the commissioned company vocabulary and not compatible with
    //◆  company PFBN scripts; it changes only by a reviewed vocabulary change, never by a runtime alias. A row's cells
    //◆  are positional: cell 0 is the command, exactly one current CommandIntent member's name (case-sensitive; no
    //◆  alias, no numeric form, no future member); cell 1 is Target, present in every row and empty where unused. The
    //◆  complete row shapes ("+" = one or more):
    //◆  EstablishSession (Target is the start location), Navigate, ActivateTarget: Command, Target.
    //◆  EndSession, ResetOperationTimeout: Command, Target(empty).
    //◆  SetOperationTimeout: Command, Target(empty), Milliseconds (whole, invariant decimal digits only).
    //◆  ConfigureViewport: Command, Target(empty), Value.
    //◆  EnterText, SelectOption: Command, Target, Value.
    //◆  VerifyProperty: Command, Target, text|value, Expected.
    //◆  VerifyCollection: Command, Target, KeyColumn, RowKey, (Column, Expected)+.
    //◆  WaitCondition: Command, Target, Neutral|Verification, visible/v1 (no Expected), or text_equals/v1, Expected.
    //◆  SetVerificationPoint: Command, Target(empty).
    //◆  ObserveValue: Command, Target, Property. Property is the closed alias set below and no Expected cell
    //◆   is carried, because this row observes and compares nothing.
    //◆ The ObserveValue Property aliases, closed and exact: "textContent" is the existing raw text read,
    //◆  "value" the existing native control-value read (a non-control target is refused by the browser, visibly),
    //◆  "childElementCount" the immediate element-children count, and every other spelling the named DOM
    //◆  attribute itself (AttributeName). Only that last case carries an AttributeName; the three named aliases
    //◆  leave it absent. No spelling reaches an arbitrary property getter or evaluated expression.
    //◆  Value, Property, RowKey and Condition are the ProtectedValue (RowKey is also CollectionRowKey); Expected cells
    //◆  are the ExpectedValues in order; a shape with no such field carries an empty ProtectedValue and no
    //◆  ExpectedValues, so no unused field is ever counted as a consumed value. "Target" (not marked empty) must be
    //◆  non-empty; a Target marked "(empty)" must be empty. A row with fewer or more cells than its shape, or any
    //◆  other field, is refused, never trimmed or padded. AuthoredId is the row number in invariant decimal; Group
    //◆  and Page are the request's own. KeyColumn and Columns are nonempty exact names; Columns are unique, in authored
    //◆  order. RowKey may be empty but must be supplied. Qualifiers never default, alias or trim.
    //◆ Answer maps named runtime LineStatus values to the boundary's closed ScriptRowStatus. Passed is
    //◆  true only for Passed; Neutral remains distinct from failure (REQ-041/042). Unestablished, no answer and an
    //◆  unknown kind stop; every other known kind preserves actual Continue/Stop. Message begins with the mapped
    //◆  status name, then ": " and the runtime's opaque message; it never determines status or continuation.
    internal static class FitSharpVocabulary
    {
        private const long MaximumMilliseconds = long.MaxValue / TimeSpan.TicksPerMillisecond;

        //◆ null when the row crosses; otherwise why it is refused, naming the command or field.
        internal static string Refusal(ScriptRowRequest row)
        {
            if (row == null || row.Cells.IsDefault || row.Cells.Length == 0) return "no command cell";
            ImmutableArray<string> cells = row.Cells;
            for (int at = 0; at < cells.Length; at++) if (cells[at] == null) return "a missing field";
            string command = cells[0];
            if (cells.Length < 2) return "missing Target field for " + command;
            string target = cells[1];
            if (Is(command, "EndSession") || Is(command, "ResetOperationTimeout")
                || Is(command, "SetVerificationPoint"))
                return Unused(target, command) ?? Exactly(cells, 2, command);
            if (Is(command, "EstablishSession") || Is(command, "Navigate") || Is(command, "ActivateTarget"))
                return Required(target, command) ?? Exactly(cells, 2, command);
            if (Is(command, "SetOperationTimeout"))
            {
                string shape = Unused(target, command) ?? Exactly(cells, 3, command);
                if (shape != null) return shape;
                return Milliseconds(cells[2]) < 0 ? "malformed Milliseconds field for SetOperationTimeout" : null;
            }
            if (Is(command, "ConfigureViewport")) return Unused(target, command) ?? Exactly(cells, 3, command);
            if (Is(command, "EnterText") || Is(command, "SelectOption"))
                return Required(target, command) ?? Exactly(cells, 3, command);
            if (Is(command, "VerifyProperty"))
            {
                string shape = Required(target, command) ?? Exactly(cells, 4, command);
                if (shape != null) return shape;
                return Is(cells[2], "text") || Is(cells[2], "value") ? null : "unsupported Property field";
            }
            if (Is(command, "ObserveValue"))
            {
                string shape = Required(target, command) ?? Exactly(cells, 3, command);
                if (shape != null) return shape;
                return string.IsNullOrEmpty(cells[2]) ? "missing Property field for ObserveValue" : null;
            }
            if (Is(command, "VerifyCollection"))
            {
                string shape = Required(target, command);
                if (shape != null) return shape;
                if (cells.Length < 6 || (cells.Length - 4) % 2 != 0) return "VerifyCollection needs KeyColumn, RowKey and Column/Expected pairs";
                if (string.IsNullOrEmpty(cells[2])) return "missing KeyColumn field";
                for (int at = 4; at < cells.Length; at += 2)
                {
                    if (string.IsNullOrEmpty(cells[at])) return "missing Column field";
                    for (int prior = 4; prior < at; prior += 2)
                        if (string.Equals(cells[prior], cells[at])) return "duplicate Column field";
                }
                return null;
            }
            if (Is(command, "WaitCondition"))
            {
                string shape = Required(target, command) ?? (cells.Length < 4 ? "missing field for WaitCondition" : null);
                if (shape != null) return shape;
                if (!Is(cells[2], "Neutral") && !Is(cells[2], "Verification")) return "malformed wait kind for WaitCondition";
                if (Is(cells[3], "visible/v1")) return Exactly(cells, 4, command);
                if (Is(cells[3], "text_equals/v1")) return Exactly(cells, 5, command);
                return "unsupported Condition field";
            }
            return "unsupported command " + command;
        }

        //◆ Precondition: Refusal(row) is null. The row's typed line.
        internal static AuthoredLine Translate(ScriptRowRequest row)
        {
            ImmutableArray<string> cells = row.Cells;
            string command = cells[0];
            string target = cells[1];
            string authoredId = row.Row.ToString(System.Globalization.CultureInfo.InvariantCulture);
            ImmutableArray<string> none = ImmutableArray<string>.Empty;
            if (Is(command, "SetOperationTimeout"))
            {
                TimeSpan setting = new TimeSpan(Milliseconds(cells[2]) * TimeSpan.TicksPerMillisecond);
                return Line(row, authoredId, CommandIntent.SetOperationTimeout, WaitIntent.NotAWait, setting, target, "", none, null, Selection(BrowserReadKind.None));
            }
            if (Is(command, "WaitCondition"))
            {
                WaitIntent wait = Is(cells[2], "Neutral") ? WaitIntent.Neutral : WaitIntent.Verification;
                BrowserReadKind kind = Is(cells[3], "visible/v1") ? BrowserReadKind.Visibility : BrowserReadKind.TextContent;
                return Line(row, authoredId, CommandIntent.WaitCondition, wait, null, target, cells[3], Tail(cells, 4), null, Selection(kind));
            }
            if (Is(command, "VerifyProperty"))
                return Line(row, authoredId, CommandIntent.VerifyProperty, WaitIntent.NotAWait, null, target, cells[2], Tail(cells, 3), null,
                    Selection(Is(cells[2], "text") ? BrowserReadKind.TextContent : BrowserReadKind.ControlValue));
            if (Is(command, "ObserveValue"))
                return Line(row, authoredId, CommandIntent.ObserveValue, WaitIntent.NotAWait, null, target, cells[2], none, null,
                    ObservedProperty(cells[2]));
            if (Is(command, "SetVerificationPoint"))
                return Line(row, authoredId, CommandIntent.SetVerificationPoint, WaitIntent.NotAWait, null, target, "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, "VerifyCollection"))
                return Line(row, authoredId, CommandIntent.VerifyCollection, WaitIntent.NotAWait, null, target, cells[3],
                    Alternating(cells, 5), cells[3], new BrowserReadSelection(BrowserReadKind.TableRow, cells[2], cells[3], Alternating(cells, 4)));
            if (Is(command, "ConfigureViewport"))
                return Line(row, authoredId, CommandIntent.ConfigureViewport, WaitIntent.NotAWait, null, target, cells[2], none, null, Selection(BrowserReadKind.None));
            if (Is(command, "EnterText"))
                return Line(row, authoredId, CommandIntent.EnterText, WaitIntent.NotAWait, null, target, cells[2], none, null, Selection(BrowserReadKind.None));
            if (Is(command, "SelectOption"))
                return Line(row, authoredId, CommandIntent.SelectOption, WaitIntent.NotAWait, null, target, cells[2], none, null, Selection(BrowserReadKind.None));
            if (Is(command, "Navigate"))
                return Line(row, authoredId, CommandIntent.Navigate, WaitIntent.NotAWait, null, target, "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, "ActivateTarget"))
                return Line(row, authoredId, CommandIntent.ActivateTarget, WaitIntent.NotAWait, null, target, "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, "EstablishSession"))
                return Line(row, authoredId, CommandIntent.EstablishSession, WaitIntent.NotAWait, null, target, "", none, null, Selection(BrowserReadKind.None));
            if (Is(command, "EndSession"))
                return Line(row, authoredId, CommandIntent.EndSession, WaitIntent.NotAWait, null, target, "", none, null, Selection(BrowserReadKind.None));
            return Line(row, authoredId, CommandIntent.ResetOperationTimeout, WaitIntent.NotAWait, null, target, "", none, null, Selection(BrowserReadKind.None));
        }

        internal static ScriptRowAnswer Answer(LineAnswer answer)
        {
            if (answer == null) return new ScriptRowAnswer(ScriptRowStatus.Unestablished, false, "Unestablished: no line answer");
            ScriptRowStatus status = RowStatus(answer.Status);
            return new ScriptRowAnswer(status, answer.Continuation == ContinuationKind.Continue, status + ": " + (answer.Message ?? ""), answer.ObservedValue);
        }

        private static ScriptRowStatus RowStatus(LineStatus status)
        {
            switch (status)
            {
                case LineStatus.Passed: return ScriptRowStatus.Passed;
                case LineStatus.FailedContinue: return ScriptRowStatus.FailedContinue;
                case LineStatus.FailedStop: return ScriptRowStatus.FailedStop;
                case LineStatus.Neutral: return ScriptRowStatus.Neutral;
                case LineStatus.Terminal: return ScriptRowStatus.Terminal;
                case LineStatus.Refused: return ScriptRowStatus.Refused;
                case LineStatus.Expired: return ScriptRowStatus.Expired;
                case LineStatus.Cancelled: return ScriptRowStatus.Cancelled;
                case LineStatus.Unestablished: return ScriptRowStatus.Unestablished;
                default: return ScriptRowStatus.Unestablished;
            }
        }

        private static AuthoredLine Line(ScriptRowRequest row, string authoredId, CommandIntent intent, WaitIntent wait, TimeSpan? timeout, string target, string value, ImmutableArray<string> expected, string rowKey, BrowserReadSelection selection)
        {
            return new AuthoredLine(authoredId, row.Row, row.Cells[0], intent, wait, timeout, target, value, expected, row.Group, row.Page, row.Cells, rowKey, selection);
        }

        private static BrowserReadSelection Selection(BrowserReadKind kind)
        {
            return new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty);
        }

        //◆ The closed alias set of the ObserveValue Property field: the three named reads select their own kind
        //◆ and carry no attribute name, and every other spelling is the DOM attribute of that exact name.
        //◆ Precondition: the field is non-empty (Refusal).
        private static BrowserReadSelection ObservedProperty(string property)
        {
            if (Is(property, "textContent")) return Selection(BrowserReadKind.TextContent);
            if (Is(property, "value")) return Selection(BrowserReadKind.ControlValue);
            if (Is(property, "childElementCount")) return Selection(BrowserReadKind.ChildElementCount);
            return new BrowserReadSelection(BrowserReadKind.Attribute, null, null,
                ImmutableArray<string>.Empty, property);
        }

        private static ImmutableArray<string> Alternating(ImmutableArray<string> cells, int first)
        {
            var values = new string[(cells.Length - first + 1) / 2];
            for (int at = first, index = 0; at < cells.Length; at += 2) values[index++] = cells[at];
            return ImmutableArray.Create(values);
        }

        private static ImmutableArray<string> Tail(ImmutableArray<string> cells, int from)
        {
            string[] tail = new string[cells.Length - from];
            for (int at = from; at < cells.Length; at++) tail[at - from] = cells[at];
            return ImmutableArray.Create(tail);
        }

        private static bool Is(string cell, string spelling)
        {
            return string.Equals(cell, spelling);
        }

        private static string Exactly(ImmutableArray<string> cells, int count, string command)
        {
            if (cells.Length < count) return "missing field for " + command;
            return cells.Length > count ? "extra field for " + command : null;
        }

        private static string Required(string target, string command)
        {
            return string.IsNullOrEmpty(target) ? "missing Target field for " + command : null;
        }

        private static string Unused(string target, string command)
        {
            return string.IsNullOrEmpty(target) ? null : "unused Target field for " + command + " is not empty";
        }

        //◆ the whole milliseconds of one or more invariant decimal digits whose ticks are representable;
        //◆  -1 for anything else (empty, a sign, a fraction, a separator, another digit form, or too large).
        private static long Milliseconds(string field)
        {
            if (string.IsNullOrEmpty(field)) return -1;
            long value = 0;
            for (int at = 0; at < field.Length; at++)
            {
                char digit = field[at];
                if (digit < '0' || digit > '9') return -1;
                long next = digit - '0';
                if (value > (MaximumMilliseconds - next) / 10) return -1;
                value = value * 10 + next;
            }
            return value;
        }
    }
}
