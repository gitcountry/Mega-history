//◆ Scope: Resolves authored intent, classification and timeout meaning before command admission.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Identifies_DeploymentFiles;
using Mega.TestExecution.Keeps_ExecutionFacts;


namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal static class AuthoredCommandRules
    {
        //◆ Invariant:    The frozen REQ-021 default applies before any authored setting and after each reset.
        internal static readonly TimeSpan DefaultOperationTimeout = TimeSpan.FromSeconds(10);
        //◆ Invariant:    The initial timeout has product-default provenance. A reset names its own AuthoredId.
        internal const string DefaultTimeoutSource = "product-default";
        //◆ Invariant:    An activation that declares a request states its word, target, marker, method, address,
        //◆               status and close in these leading public cells; body field cells follow them.
        private const int DeclarationCells = 7;
        //◆ Invariant:    An undeclared activation has only its word and target as public cells.
        private const int PlainActivationCells = 2;
        //◆ Invariant:    Stands in frozen meaning for a declared body path that is not a MemberPath, so a refused
        //◆               typed path keeps its position but never its text.
        private const string RefusedBodyPath = "[body path refused]";
        private static readonly TimeSpan MinimumOperationTimeout = TimeSpan.FromMilliseconds(100);
        private static readonly TimeSpan MaximumOperationTimeout = TimeSpan.FromSeconds(90);

        //◆ Invariant:    The same REQ-021 inclusive range applies to ambient settings and accepted line-local timeouts.
        private static bool InRange(TimeSpan setting)
        {
            return setting >= MinimumOperationTimeout && setting <= MaximumOperationTimeout;
        }

        internal static bool Overriding(AuthoredLine line)
        {
            if (!line.OperationTimeout.HasValue) return false;
            if (line.Intent == CommandIntent.WaitCondition)
                return line.WaitIntent == WaitIntent.Verification || IsSelectorCountWait(line);
            return line.WaitIntent == WaitIntent.NotAWait
                && (line.Intent == CommandIntent.EstablishSession || line.Intent == CommandIntent.ReplaceText
                    || line.Intent == CommandIntent.ActivateTarget);
        }

        private static bool IsSelectorCountWait(AuthoredLine line)
        {
            return line.Intent == CommandIntent.WaitCondition
                && (line.WaitIntent == WaitIntent.Neutral || line.WaitIntent == WaitIntent.Verification)
                && line.ReadSelection != null && line.ReadSelection.Kind == BrowserReadKind.SelectorMatchCount;
        }

        //◆ BoundInference:
        //◆   From:       A line-local timeout outside its permitted range.
        //◆   Warrants:   This predicate names the timeout-specific cause. Prepare separately rejects misplaced
        //◆               verification input and other invalid shapes.
        internal static bool TimeoutOverrideRefused(AuthoredLine line)
        {
            return Overriding(line) && !InRange(line.OperationTimeout.Value);
        }

        //◆ Invariant:    Read the ambient verification point and freeze the applicable single-observation rule without
        //◆               changing the budget.
        internal static CommandPreparation Prepare(AuthoredLine line, string currentSessionId,
            TimeSpan currentTimeout, string timeoutSource, bool currentPoint)
        {
            TimeSpan effectiveTimeout;
            string effectiveTimeoutSource;
            RefusalExplanation refusal = RefusalExplanation.None;
            if (line.Intent == CommandIntent.SetOperationTimeout)
            {
                //◆ Invariant:    A representable REQ-021 value outside the inclusive 100 ms to 90 s range reaches
                //◆               frozen meaning and refuses here.
                effectiveTimeout = line.OperationTimeout.Value;
                effectiveTimeoutSource = line.AuthoredId;
                if (!InRange(effectiveTimeout)) refusal = RefusalExplanation.Invalid;
            }
            else if (line.Intent == CommandIntent.ResetOperationTimeout)
            {
                effectiveTimeout = DefaultOperationTimeout;
                effectiveTimeoutSource = line.AuthoredId;
            }
            else if (line.Intent == CommandIntent.WaitUntil && line.WaitUntil != null)
            {
                effectiveTimeout = line.WaitUntil.Limit;
                effectiveTimeoutSource = line.AuthoredId;
            }
            else if (Overriding(line))
            {
                //◆ Invariant:    Freeze the requested line-local timeout even on refusal. The ambient setting stays
                //◆               unchanged.
                effectiveTimeout = line.OperationTimeout.Value;
                effectiveTimeoutSource = line.AuthoredId;
                if (!InRange(effectiveTimeout)) refusal = RefusalExplanation.Invalid;
            }
            else
            {
                effectiveTimeout = currentTimeout;
                effectiveTimeoutSource = timeoutSource;
            }
            if (line.Intent != CommandIntent.VerifyProperty
                && (line.SingleObservationRequested || line.Match != MatchRule.OrdinalEquals
                    || (line.Negated && !IsSelectorCountWait(line))))
                refusal = RefusalExplanation.Invalid;
            //◆ Invariant:    A supplied pattern vector has one entry per expected value and at least one true. Keep an
            //◆               invalid vector in frozen meaning for recording and refuse it before browser work.
            if (!Shaped(line)) refusal = RefusalExplanation.Invalid;
            AccessibleCommand accessible = AccessibleCommand.FromWord(line.Command);
            if (accessible != null && !ValidAccessibleLine(line, accessible)) refusal = RefusalExplanation.Invalid;
            if ((line.Intent == CommandIntent.PressKey || line.Command == "Press") && !ValidKeyPress(line))
                refusal = RefusalExplanation.Invalid;
            //◆ Invariant:    A declared request rides only an activation and closes strictly inside the frozen
            //◆               budget, with nonempty method and origin, a rooted path and a status from 100 to 599. A
            //◆               refused declaration on an activation stays in frozen meaning for recording; the line
            //◆               owner refuses one on any other intent before replay and admission.
            if (line.ExpectedRequest != null && !Declarable(line.Intent, line.ExpectedRequest, effectiveTimeout))
                refusal = RefusalExplanation.Invalid;
            if (line.Intent == CommandIntent.ActivateTarget && !BodyShaped(line)) refusal = RefusalExplanation.Invalid;
            ExpectedRequest declared = ValidatedPaths(line.ExpectedRequest);

            string publicCommand = line.Command;
            string publicTarget = line.Target;
            ImmutableArray<string> publicFields = line.OriginalFields;
            if (line.Intent == CommandIntent.SendRequest)
            {
                publicCommand = "SendRequest";
                string method = ServerMethod(line.ServerMethod);
                publicTarget = ServerPath(line.Target) ? line.Target : null;
                bool hasBody = !string.IsNullOrEmpty(line.ProtectedValue);
                publicFields = hasBody
                    ? ImmutableArray.Create(publicCommand, method ?? "[method refused]", publicTarget ?? "[path refused]", "[body withheld]")
                    : ImmutableArray.Create(publicCommand, method ?? "[method refused]", publicTarget ?? "[path refused]");
                if (!ServerRow(line, publicCommand) || method == null || publicTarget == null || !line.ExpectedValues.IsDefaultOrEmpty
                    || hasBody && (line.ProtectedValue.Length > 8192 || line.ServerMethod == ServerRequestMethod.Get
                        || line.ServerMethod == ServerRequestMethod.Head))
                    refusal = RefusalExplanation.Invalid;
            }
            else if (line.Intent == CommandIntent.CheckAnswer)
            {
                publicCommand = "CheckAnswer";
                publicTarget = null;
                int count = line.ExpectedValues.IsDefault ? 0 : line.ExpectedValues.Length;
                string expected = count == 1 || count == 2 ? line.ExpectedValues[0] : null;
                bool status = ServerStatus(expected);
                bool schema = count != 2 || DeploymentFileName.IsLiteral(line.ExpectedValues[1]);
                publicFields = !status ? ImmutableArray.Create(publicCommand)
                    : count == 2 && schema ? ImmutableArray.Create(publicCommand, expected, line.ExpectedValues[1])
                    : ImmutableArray.Create(publicCommand, expected);
                if (!ServerRow(line, publicCommand) || !status || !schema || line.Target != null
                    || line.ServerMethod != ServerRequestMethod.None || !string.IsNullOrEmpty(line.ProtectedValue))
                    refusal = RefusalExplanation.Invalid;
            }
            else if (line.ServerMethod != ServerRequestMethod.None) refusal = RefusalExplanation.Invalid;
            if (line.Intent == CommandIntent.ActivateTarget) publicFields = ActivationFields(line, declared);
            if (line.Intent == CommandIntent.WaitUntil)
            {
                if (!ValidWaitUntil(line)) refusal = RefusalExplanation.Invalid;
            }
            else if (line.WaitUntil != null) refusal = RefusalExplanation.Invalid;

            ProtectedCommandMeaning meaning = new ProtectedCommandMeaning(
                line.AuthoredId,
                line.Row,
                line.Intent,
                publicCommand,
                publicTarget,
                line.Group,
                ConsumedSession(line.Intent, currentSessionId),
                Digest(line),
                line.WaitIntent,
                line.Page,
                publicFields,
                line.CollectionRowKey,
                effectiveTimeout,
                effectiveTimeoutSource,
                line.ReadSelection,
                SingleObservation(line.Intent, currentPoint, line.SingleObservationRequested),
                line.Match,
                line.Negated,
                line.ExpectedPatternFlags,
                declared);

            return new CommandPreparation(meaning, Classify(line.Intent, line.WaitIntent), refusal);
        }

        private static bool ValidAccessibleLine(AuthoredLine line, AccessibleCommand accessible)
        {
            int fields = accessible.FieldCount;
            return line.Intent == accessible.Intent && line.ExpectedRequest == null
                && AccessibleCommand.HasName(line.Target) && !line.OriginalFields.IsDefault
                && line.OriginalFields.Length == fields && string.Equals(line.OriginalFields[0], line.Command)
                && string.Equals(line.OriginalFields[1], line.Target)
                && (fields == 2 ? string.IsNullOrEmpty(line.ProtectedValue)
                    : string.Equals(line.OriginalFields[2], line.ProtectedValue)
                        && (accessible.Role != AccessibleRole.Combobox || !string.IsNullOrEmpty(line.ProtectedValue)));
        }

        private static bool ServerRow(AuthoredLine line, string command)
        {
            return line.Command == command && line.WaitIntent == WaitIntent.NotAWait && !line.OperationTimeout.HasValue
                && line.CollectionRowKey == null && line.ExpectedRequest == null && line.ExpectedPatternFlags.IsDefault
                && line.ReadSelection != null && line.ReadSelection.Kind == BrowserReadKind.None;
        }

        private static bool ValidKeyPress(AuthoredLine line)
        {
            return line.Intent == CommandIntent.PressKey && ServerRow(line, "Press")
                && line.Target == null && BrowserKey.FromName(line.ProtectedValue) != null
                && !line.ExpectedValues.IsDefault && line.ExpectedValues.Length == 0
                && !line.SingleObservationRequested && !line.Negated
                && line.Match == MatchRule.OrdinalEquals && !line.OriginalFields.IsDefault
                && line.OriginalFields.Length == 2 && line.OriginalFields[0] == "Press"
                && line.OriginalFields[1] == line.ProtectedValue;
        }

        private static bool ValidWaitUntil(AuthoredLine line)
        {
            WaitUntilOptions options = line.WaitUntil;
            if (options == null || line.Command != "WaitUntil" || line.WaitIntent != WaitIntent.Verification
                || line.OperationTimeout.HasValue || !string.IsNullOrEmpty(line.ProtectedValue)
                || !line.ExpectedValues.IsDefaultOrEmpty || line.CollectionRowKey != null || line.ExpectedRequest != null
                || !line.ExpectedPatternFlags.IsDefault || line.ReadSelection?.Kind != BrowserReadKind.Visibility
                || string.IsNullOrEmpty(line.Target) || line.Target.Length > WaitUntilOptions.MaximumTargetLength
                || options.FailureTarget != null && (options.FailureTarget.Length == 0
                    || options.FailureTarget.Length > WaitUntilOptions.MaximumTargetLength)) return false;
            long limit = options.Limit.Ticks;
            if (limit % TimeSpan.TicksPerMillisecond != 0
                || limit < WaitUntilOptions.MinimumMilliseconds * TimeSpan.TicksPerMillisecond
                || limit > WaitUntilOptions.MaximumMilliseconds * TimeSpan.TicksPerMillisecond) return false;
            long? refresh = options.RefreshInterval?.Ticks;
            return !refresh.HasValue || refresh.Value % TimeSpan.TicksPerMillisecond == 0
                && refresh.Value >= WaitUntilOptions.MinimumRefreshMilliseconds * TimeSpan.TicksPerMillisecond
                && refresh.Value < limit;
        }

        private static string ServerMethod(ServerRequestMethod method)
        {
            switch (method)
            {
                case ServerRequestMethod.Get: return "GET";
                case ServerRequestMethod.Head: return "HEAD";
                case ServerRequestMethod.Post: return "POST";
                case ServerRequestMethod.Put: return "PUT";
                case ServerRequestMethod.Patch: return "PATCH";
                case ServerRequestMethod.Delete: return "DELETE";
                default: return null;
            }
        }

        private static bool ServerPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path[0] != '/' || path.Length > 1 && path[1] == '/') return false;
            for (int at = 0; at < path.Length; at++)
            {
                char unit = path[at];
                if (unit <= ' ' || unit == '\u007f' || unit == '?' || unit == '#' || unit == '\\') return false;
            }
            return true;
        }

        private static bool ServerStatus(string status)
        {
            return status != null && status.Length == 3 && status[0] >= '1' && status[0] <= '5'
                && status[1] >= '0' && status[1] <= '9' && status[2] >= '0' && status[2] <= '9';
        }

        private static bool Declarable(CommandIntent intent, ExpectedRequest declared, TimeSpan budget)
        {
            return intent == CommandIntent.ActivateTarget
                && !string.IsNullOrEmpty(declared.Method) && !string.IsNullOrEmpty(declared.Origin)
                && !string.IsNullOrEmpty(declared.Path) && declared.Path[0] == '/'
                && declared.Status >= 100 && declared.Status <= 599
                && declared.CloseAfter > TimeSpan.Zero && declared.CloseAfter < budget;
        }

        //◆ Invariant:    An activation's expected values are exactly its declared body paths' protected values, one
        //◆               per path in order and each within its bound, and the paths are well formed. Values without
        //◆               a declaration refuse, as do cells beyond the word and target. Whether each value is one
        //◆               JSON value is the vocabulary's and the provider's to judge.
        private static bool BodyShaped(AuthoredLine line)
        {
            int values = line.ExpectedValues.IsDefault ? 0 : line.ExpectedValues.Length;
            ExpectedRequest declared = line.ExpectedRequest;
            if (declared == null)
                return values == 0 && (line.OriginalFields.IsDefault || line.OriginalFields.Length <= PlainActivationCells);
            if (!declared.BodyFieldsWellFormed() || values != declared.BodyFields.Length) return false;
            for (int at = 0; at < values; at++)
                if (!ExpectedRequest.BodyLiteral(line.ExpectedValues[at])) return false;
            return true;
        }

        //◆ Invariant:    The same declaration when every body path is a MemberPath; otherwise a copy in which each
        //◆               other path is RefusedBodyPath. A refusal already follows from BodyShaped.
        private static ExpectedRequest ValidatedPaths(ExpectedRequest declared)
        {
            if (declared == null) return null;
            bool valid = true;
            for (int at = 0; at < declared.BodyFields.Length; at++)
                if (!ExpectedRequest.MemberPath(declared.BodyFields[at])) valid = false;
            if (valid) return declared;
            var paths = new string[declared.BodyFields.Length];
            for (int at = 0; at < paths.Length; at++)
                paths[at] = ExpectedRequest.MemberPath(declared.BodyFields[at]) ? declared.BodyFields[at] : RefusedBodyPath;
            return new ExpectedRequest(declared.Method, declared.Origin, declared.Path, declared.Status,
                declared.CloseAfter, ImmutableArray.Create(paths));
        }

        //◆ Invariant:    A declared activation's public cells come from its structured facts alone: word and
        //◆               target, the marker, the declaration's method, address, canonical status and close
        //◆               milliseconds, then each validated body path withheld. An authored row's cells already have
        //◆               this form, so a typed row's own cells, shortened or shifted, never stand in frozen meaning.
        //◆               A refused undeclared activation keeps only its word and target. A plain activation keeps its cells.
        private static ImmutableArray<string> ActivationFields(AuthoredLine line, ExpectedRequest declared)
        {
            if (declared == null)
                return BodyShaped(line) ? line.OriginalFields : ImmutableArray.Create(line.Command, line.Target);
            var fields = new string[DeclarationCells + declared.BodyFields.Length];
            fields[0] = line.Command;
            fields[1] = line.Target;
            fields[2] = ExpectedRequest.DeclarationMarker;
            fields[3] = declared.Method;
            fields[4] = declared.Origin + declared.Path;
            fields[5] = declared.Status.ToString(CultureInfo.InvariantCulture);
            fields[6] = (declared.CloseAfter.Ticks / TimeSpan.TicksPerMillisecond).ToString(CultureInfo.InvariantCulture);
            for (int at = 0; at < declared.BodyFields.Length; at++)
            {
                string path = declared.BodyFields[at];
                fields[DeclarationCells + at] = path == RefusedBodyPath ? path : ExpectedRequest.WithheldField(path);
            }
            return ImmutableArray.Create(fields);
        }

        //◆ Invariant:    Every declared field distinguishes requests; a declaration differs from its absence.
        private static bool SameDeclaration(ExpectedRequest accepted, ExpectedRequest proposed)
        {
            if (accepted == null || proposed == null) return accepted == null && proposed == null;
            return accepted.Method == proposed.Method && accepted.Origin == proposed.Origin
                && accepted.Path == proposed.Path && accepted.Status == proposed.Status
                && accepted.CloseAfter == proposed.CloseAfter && SameFields(accepted.BodyFields, proposed.BodyFields);
        }

        internal static bool SameRequest(ProtectedCommandMeaning accepted, ProtectedCommandMeaning proposed)
        {
            return accepted.AuthoredId == proposed.AuthoredId
                && accepted.Row == proposed.Row
                && accepted.Intent == proposed.Intent
                && accepted.OriginalCommand == proposed.OriginalCommand
                && accepted.OriginalTarget == proposed.OriginalTarget
                && accepted.Group == proposed.Group
                && accepted.SessionId == proposed.SessionId
                && accepted.ProtectedInputDigest == proposed.ProtectedInputDigest
                && accepted.WaitIntent == proposed.WaitIntent
                && accepted.Page == proposed.Page
                && SameFields(accepted.OriginalFields, proposed.OriginalFields)
                && accepted.CollectionRowKey == proposed.CollectionRowKey
                && accepted.EffectiveTimeout == proposed.EffectiveTimeout
                && accepted.TimeoutSource == proposed.TimeoutSource
                && accepted.SingleObservation == proposed.SingleObservation
                && accepted.Match == proposed.Match
                && accepted.Negated == proposed.Negated
                //◆ Invariant:    Pattern interpretation belongs to frozen meaning and distinguishes requests whose
                //◆               consumed text digest is equal.
                && SameFlags(accepted.ExpectedPatternFlags, proposed.ExpectedPatternFlags)
                && SameSelection(accepted.ReadSelection, proposed.ReadSelection)
                && SameDeclaration(accepted.ExpectedRequest, proposed.ExpectedRequest);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Freeze the canonical empty session for EstablishSession.
        //◇   Because:    The authorization receiver builds its operation binding with that empty session. Other
        //◇               operations consume the actually selected session.
        private static string ConsumedSession(CommandIntent intent, string currentSessionId)
        {
            return intent == CommandIntent.EstablishSession ? "" : currentSessionId;
        }

        //◆ Invariant:    REQ-020 classification uses each operation's safe default. REQ-023 distinguishes neutral
        //◆               standalone waits from verification-only soft failure. Pure-read failure uses the existing
        //◆               continuation allowance, and so does a status check, which changes no page state.
        private static EffectiveClassification Classify(CommandIntent intent, WaitIntent wait)
        {
            if (intent == CommandIntent.WaitCondition)
                return wait == WaitIntent.Neutral
                    ? EffectiveClassification.Neutral
                    : EffectiveClassification.ContinuationPermitted;
            if (intent == CommandIntent.VerifyProperty || intent == CommandIntent.VerifyCollection
                || intent == CommandIntent.ObserveValue || intent == CommandIntent.CheckHttpStatus
                || intent == CommandIntent.CheckAnswer || intent == CommandIntent.WaitUntil)
                return EffectiveClassification.ContinuationPermitted;
            //◆ Invariant:    Field replacement remains a Blocking state change.
            return EffectiveClassification.Blocking;
        }

        //◆ Invariant:    A pure read observes once. A property verification may independently request one observation,
        //◆               and the ambient point reaches VerifyProperty and VerifyCollection only. Other explicit
        //◆               requests refuse.
        private static bool SingleObservation(CommandIntent intent, bool currentPoint, bool requested)
        {
            if (intent == CommandIntent.ObserveValue || intent == CommandIntent.CheckAnswer) return true;
            if (requested && intent == CommandIntent.VerifyProperty) return true;
            return currentPoint && (intent == CommandIntent.VerifyProperty
                || intent == CommandIntent.VerifyCollection);
        }

        //◆ Invariant:    Digest only consumed protected and expected values in authored order, with canonical null and
        //◆               empty distinct. Omitted establishment profiles and EndSession use the empty sequence.
        private static string Digest(AuthoredLine line)
        {
            if (line.Intent == CommandIntent.SendRequest)
                return ValueDigest.Of(ImmutableArray.Create(((int)line.ServerMethod).ToString(CultureInfo.InvariantCulture),
                    line.Target, line.ProtectedValue));
            if (line.Intent == CommandIntent.WaitUntil && line.WaitUntil != null)
                return ValueDigest.Of(ImmutableArray.Create(line.WaitUntil.FailureTarget,
                    line.WaitUntil.RefreshInterval?.Ticks.ToString(CultureInfo.InvariantCulture),
                    line.WaitUntil.Limit.Ticks.ToString(CultureInfo.InvariantCulture)));
            if (line.Intent == CommandIntent.EndSession)
                return ValueDigest.Of(ImmutableArray<string>.Empty);
            if (line.Intent == CommandIntent.EstablishSession)
                return ValueDigest.Of(string.IsNullOrEmpty(line.ProtectedValue) ? ImmutableArray<string>.Empty
                    : ImmutableArray.Create(line.ProtectedValue));

            int expectedCount = line.ExpectedValues.IsDefault ? 0 : line.ExpectedValues.Length;
            string[] consumed = new string[1 + expectedCount];
            consumed[0] = line.ProtectedValue;
            for (int at = 0; at < expectedCount; at++)
                consumed[at + 1] = line.ExpectedValues[at];
            return ValueDigest.Of(ImmutableArray.Create(consumed));
        }

        private static bool SameFields(ImmutableArray<string> accepted, ImmutableArray<string> proposed)
        {
            if (accepted.IsDefault != proposed.IsDefault)
                return false;
            if (accepted.IsDefault)
                return true;
            if (accepted.Length != proposed.Length)
                return false;
            for (int at = 0; at < accepted.Length; at++)
                if (accepted[at] != proposed[at])
                    return false;
            return true;
        }

        private static bool Shaped(AuthoredLine line)
        {
            ImmutableArray<bool> flags = line.ExpectedPatternFlags;
            if (flags.IsDefault) return true;
            int expected = line.ExpectedValues.IsDefault ? 0 : line.ExpectedValues.Length;
            if (flags.Length != expected) return false;
            for (int at = 0; at < flags.Length; at++) if (flags[at]) return true;
            return false;
        }

        private static bool SameFlags(ImmutableArray<bool> accepted, ImmutableArray<bool> proposed)
        {
            if (accepted.IsDefault != proposed.IsDefault) return false;
            if (accepted.IsDefault) return true;
            if (accepted.Length != proposed.Length) return false;
            for (int at = 0; at < accepted.Length; at++)
                if (accepted[at] != proposed[at]) return false;
            return true;
        }

        private static bool SameSelection(BrowserReadSelection accepted, BrowserReadSelection proposed)
        {
            if (accepted == null || proposed == null)
                return accepted == proposed;
            return accepted.Kind == proposed.Kind
                && accepted.KeyColumn == proposed.KeyColumn
                && accepted.RowKey == proposed.RowKey
                && accepted.KeyElement == proposed.KeyElement
                && accepted.AttributeName == proposed.AttributeName
                //◆ Invariant:    Freeze both predicate sides as meaning. Equal digests of consumed values cannot
                //◆               establish equal predicates.
                && accepted.ProbeValue == proposed.ProbeValue
                && accepted.ProbeText == proposed.ProbeText
                && SameFields(accepted.Columns, proposed.Columns);
        }
    }
}
