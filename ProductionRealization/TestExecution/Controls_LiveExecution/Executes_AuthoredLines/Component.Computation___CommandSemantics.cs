// ◆ Execution rules over a typed authored line: its typed validity, intent kind, protected meaning and digest, the
//   one attempt it asks issuance for, and the operation-timeout set and reset; no outward spelling is read here.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] Computation: Connects_FitSharpToRuntime alone translates outward spellings into the typed
    //   AuthoredLine; this owner applies execution rules to that typed meaning. Command and OriginalFields are only
    //   carried, verbatim, into the record.
    internal static class CommandSemantics
    {
        // [Constraint] REQ-021: 10 s by default; a set accepts 100 ms through 90 s inclusive; a reset restores 10 s.
        internal static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);
        internal static readonly TimeSpan ShortestTimeout = TimeSpan.FromMilliseconds(100);
        internal static readonly TimeSpan LongestTimeout = TimeSpan.FromSeconds(90);

        // [Constraint] The typed precondition of every line, checked before admission. Well-formed: a line with Command
        //   and its OriginalFields and ExpectedValues present; a supported intent; WaitCondition with Neutral or
        //   Verification and every other intent with NotAWait (no classification override exists); OperationTimeout
        //   exactly on a SetOperationTimeout line, in whole milliseconds and not negative; a set or reset line with an
        //   empty ProtectedValue and no ExpectedValues; every other line with a non-null Target (the operation's or
        //   session's exact authored target). Required-target intents also reject empty; EndSession and viewport may
        //   be genuinely targetless. ReadSelection is explicit and consistent with intent, expected count and exact
        //   table addressing; no qualifier or original-field parsing occurs here. Anything else is malformed and
        //   refused, never resolved by reading Command. A setting outside the product range is well-formed
        //   (InSettableRange decides it).
        internal static bool IsWellFormed(AuthoredLine line)
        {
            if (line == null || line.Command == null || line.OriginalFields.IsDefault || line.ExpectedValues.IsDefault) return false;
            if (!Supported(line.Intent)) return false;
            if (line.Target == null && !IsLocalSetting(line.Intent)) return false;
            if (RequiresTarget(line.Intent) && string.IsNullOrEmpty(line.Target)) return false;
            if (!ValidRead(line)) return false;
            if (line.Intent == CommandIntent.WaitCondition)
            {
                if (line.WaitIntent != WaitIntent.Neutral && line.WaitIntent != WaitIntent.Verification) return false;
            }
            else if (line.WaitIntent != WaitIntent.NotAWait) return false;
            bool setting = line.Intent == CommandIntent.SetOperationTimeout;
            if (setting != line.OperationTimeout.HasValue) return false;
            if (setting)
            {
                TimeSpan requested = line.OperationTimeout.Value;
                if (requested < TimeSpan.Zero || requested.Ticks % TimeSpan.TicksPerMillisecond != 0) return false;
            }
            if (setting || line.Intent == CommandIntent.ResetOperationTimeout)
            {
                if (!string.IsNullOrEmpty(line.ProtectedValue) || line.ExpectedValues.Length != 0) return false;
            }
            return true;
        }

        // [Constraint] Precondition: IsWellFormed(line). The protected meaning of one admitted line: authored identity,
        //   order, Command and Target verbatim as OriginalCommand and OriginalTarget, group, page, OriginalFields and
        //   collection row key unchanged, the typed intent and wait intent, the session the line acts in (empty for an
        //   establish line), the budget and its winning source the line arrived under, and ProtectedInputDigest =
        //   ValueDigest.Of(ConsumedValues(line)) (SharedPrimitives/Computes_ValueDigests), the same function the
        //   browser applies for an issued action. Read-only inputs additionally bind the typed selector and explicit
        //   partition counts, while the descriptor remains an actual stored fact independent of its digest.
        internal static ProtectedCommandMeaning Meaning(Mega.TestExecution.Controls_LiveExecution.AuthoredLine line, string sessionId, TimeSpan effectiveTimeout, string timeoutSource)
        {
            return new ProtectedCommandMeaning(line.AuthoredId, line.Row, line.Intent, line.Command, line.Target, line.Group, sessionId, ValueDigest.Of(ConsumedValues(line)), line.WaitIntent, line.Page, line.OriginalFields, line.CollectionRowKey, effectiveTimeout, timeoutSource, line.ReadSelection);
        }

        // [Constraint] Precondition: IsWellFormed(line). The values the operation consumes, in the ValueDigest order:
        //   actions keep ProtectedValue, then ExpectedValues. Read-only values start with browser-read/v1, kind,
        //   key-column, row-key, column count and ordered columns, then ProtectedValue, expected count and values. A
        //   SetOperationTimeout line's one consumed value is its setting, as invariant whole milliseconds, so request
        //   and retry identity follow the setting actually applied, never a second unsynchronized field. An establish-
        //   or end-session line consumes no value payload (its provider is given the session request, not
        //   ProtectedValue or ExpectedValues): its consumed values are the empty sequence, whatever authored value it
        //   carries, which the meaning keeps verbatim in OriginalFields.
        internal static ImmutableArray<string> ConsumedValues(AuthoredLine line)
        {
            if (line.Intent == CommandIntent.EstablishSession || line.Intent == CommandIntent.EndSession) return ImmutableArray<string>.Empty;
            if (line.Intent == CommandIntent.SetOperationTimeout)
            {
                long milliseconds = line.OperationTimeout.Value.Ticks / TimeSpan.TicksPerMillisecond;
                return ImmutableArray.Create(milliseconds.ToString(CultureInfo.InvariantCulture));
            }
            if (line.ReadSelection.Kind != BrowserReadKind.None)
            {
                BrowserReadSelection read = line.ReadSelection;
                var inputs = new string[7 + read.Columns.Length + line.ExpectedValues.Length];
                int at = 0;
                inputs[at++] = "browser-read/v1";
                inputs[at++] = ((int)read.Kind).ToString(CultureInfo.InvariantCulture);
                inputs[at++] = read.KeyColumn;
                inputs[at++] = read.RowKey;
                inputs[at++] = read.Columns.Length.ToString(CultureInfo.InvariantCulture);
                for (int column = 0; column < read.Columns.Length; column++) inputs[at++] = read.Columns[column];
                inputs[at++] = line.ProtectedValue;
                inputs[at++] = line.ExpectedValues.Length.ToString(CultureInfo.InvariantCulture);
                for (int value = 0; value < line.ExpectedValues.Length; value++) inputs[at++] = line.ExpectedValues[value];
                return ImmutableArray.Create(inputs);
            }
            var values = new string[line.ExpectedValues.Length + 1];
            values[0] = line.ProtectedValue;
            for (int at = 0; at < line.ExpectedValues.Length; at++) values[at + 1] = line.ExpectedValues[at];
            return ImmutableArray.Create(values);
        }

        // [Constraint] Precondition: IsWellFormed(line). The operation timeout a set or reset line asks to govern later
        //   lines: a set's requested setting (possibly outside the product range, which InSettableRange decides) or
        //   DefaultTimeout for a reset; null for every other line. A value, not out parameters: a pure body writes no
        //   by-reference state.
        internal static TimeSpan? RequestedTimeout(Mega.TestExecution.Controls_LiveExecution.AuthoredLine line)
        {
            if (line.Intent == CommandIntent.ResetOperationTimeout) return DefaultTimeout;
            if (line.Intent == CommandIntent.SetOperationTimeout) return line.OperationTimeout.Value;
            return null;
        }

        // [Constraint] 100 ms through 90 s, both inclusive.
        internal static bool InSettableRange(TimeSpan requested)
        {
            return requested >= ShortestTimeout && requested <= LongestTimeout;
        }

        // [Constraint] an action that changes page state, and so asks issuance; session lines ask it too but are not
        //   operations of IBrowserEffects.
        internal static bool IsStateChanging(CommandIntent intent)
        {
            return intent == CommandIntent.Navigate || intent == CommandIntent.ConfigureViewport || intent == CommandIntent.ActivateTarget
                || intent == CommandIntent.EnterText || intent == CommandIntent.SelectOption;
        }

        // [Constraint] a local setting: no provider operation.
        internal static bool IsLocalSetting(CommandIntent intent)
        {
            return intent == CommandIntent.SetOperationTimeout || intent == CommandIntent.ResetOperationTimeout;
        }

        private static bool RequiresTarget(CommandIntent intent)
        {
            return intent == CommandIntent.EstablishSession || intent == CommandIntent.Navigate
                || intent == CommandIntent.ActivateTarget || intent == CommandIntent.EnterText
                || intent == CommandIntent.SelectOption || intent == CommandIntent.VerifyProperty
                || intent == CommandIntent.VerifyCollection || intent == CommandIntent.WaitCondition;
        }

        private static bool ValidRead(AuthoredLine line)
        {
            BrowserReadSelection read = line.ReadSelection;
            if (read == null || read.Columns.IsDefault) return false;
            if (read.Kind == BrowserReadKind.TableRow)
            {
                if (line.Intent != CommandIntent.VerifyCollection || string.IsNullOrEmpty(read.KeyColumn)
                    || read.RowKey == null || !string.Equals(read.RowKey, line.CollectionRowKey)
                    || read.Columns.Length == 0 || read.Columns.Length != line.ExpectedValues.Length) return false;
                for (int at = 0; at < read.Columns.Length; at++)
                {
                    if (string.IsNullOrEmpty(read.Columns[at])) return false;
                    for (int prior = 0; prior < at; prior++)
                        if (string.Equals(read.Columns[prior], read.Columns[at])) return false;
                }
            }
            else
            {
                if (read.KeyColumn != null || read.RowKey != null || read.Columns.Length != 0) return false;
                if (line.Intent == CommandIntent.VerifyProperty)
                {
                    if (read.Kind != BrowserReadKind.TextContent && read.Kind != BrowserReadKind.ControlValue
                        || line.ExpectedValues.Length != 1) return false;
                }
                else if (line.Intent == CommandIntent.WaitCondition)
                {
                    if (!(read.Kind == BrowserReadKind.Visibility && line.ExpectedValues.Length == 0
                        || read.Kind == BrowserReadKind.TextContent && line.ExpectedValues.Length == 1)) return false;
                }
                else if (read.Kind != BrowserReadKind.None || line.Intent == CommandIntent.VerifyCollection) return false;
            }
            if (read.Kind != BrowserReadKind.None)
                for (int at = 0; at < line.ExpectedValues.Length; at++) if (line.ExpectedValues[at] == null) return false;
            return true;
        }

        // [Constraint] REQ-022 verification intent: a property or collection verification, or a verification wait.
        internal static bool IsVerification(AuthoredLine line)
        {
            return line.Intent == CommandIntent.VerifyProperty || line.Intent == CommandIntent.VerifyCollection
                || line.Intent == CommandIntent.WaitCondition && line.WaitIntent == WaitIntent.Verification;
        }

        // [Constraint] the one attempt a line asks issuance for: derived from the admitted command's AdmissionId alone,
        //   so a retried line asks again for the same attempt and the record's gate, never a new attempt, decides.
        internal static string AttemptId(CommandReference command)
        {
            return command.AdmissionId + "/attempt-1";
        }

        // [Constraint] the attempt a line asks issuance for: AttemptId for a state-changing or session line, null for a
        //   local setting or a read-only verification or wait, which ask none.
        internal static string AttemptFor(AuthoredLine line, CommandReference command)
        {
            bool asks = IsStateChanging(line.Intent) || line.Intent == CommandIntent.EstablishSession || line.Intent == CommandIntent.EndSession;
            return asks ? AttemptId(command) : null;
        }

        private static bool Supported(CommandIntent intent)
        {
            switch (intent)
            {
                case CommandIntent.EstablishSession:
                case CommandIntent.EndSession:
                case CommandIntent.Navigate:
                case CommandIntent.SetOperationTimeout:
                case CommandIntent.ResetOperationTimeout:
                case CommandIntent.ConfigureViewport:
                case CommandIntent.ActivateTarget:
                case CommandIntent.EnterText:
                case CommandIntent.SelectOption:
                case CommandIntent.VerifyProperty:
                case CommandIntent.VerifyCollection:
                case CommandIntent.WaitCondition:
                    return true;
                default:
                    return false;
            }
        }
    }
}
