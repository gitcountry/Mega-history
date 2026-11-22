//◆ Scope: Resolves authored intent, classification and timeout meaning before command admission.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Keeps_ExecutionFacts;


namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal static class AuthoredCommandRules
    {
        //◆ Invariant:    The frozen REQ-021 default applies before any authored setting and after each reset.
        internal static readonly TimeSpan DefaultOperationTimeout = TimeSpan.FromSeconds(10);
        //◆ Invariant:    The initial timeout has product-default provenance. A reset names its own AuthoredId.
        internal const string DefaultTimeoutSource = "product-default";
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
            //◆ Invariant:    A declared request rides only an activation and closes strictly inside the frozen
            //◆               budget, with nonempty method and origin, a rooted path and a status from 100 to 599. A
            //◆               refused declaration on an activation stays in frozen meaning for recording; the line
            //◆               owner refuses one on any other intent before replay and admission.
            if (line.ExpectedRequest != null && !Declarable(line.Intent, line.ExpectedRequest, effectiveTimeout))
                refusal = RefusalExplanation.Invalid;

            ProtectedCommandMeaning meaning = new ProtectedCommandMeaning(
                line.AuthoredId,
                line.Row,
                line.Intent,
                line.Command,
                line.Target,
                line.Group,
                ConsumedSession(line.Intent, currentSessionId),
                Digest(line),
                line.WaitIntent,
                line.Page,
                line.OriginalFields,
                line.CollectionRowKey,
                effectiveTimeout,
                effectiveTimeoutSource,
                line.ReadSelection,
                SingleObservation(line.Intent, currentPoint, line.SingleObservationRequested),
                line.Match,
                line.Negated,
                line.ExpectedPatternFlags,
                line.ExpectedRequest);

            return new CommandPreparation(meaning, Classify(line.Intent, line.WaitIntent), refusal);
        }

        private static bool Declarable(CommandIntent intent, ExpectedRequest declared, TimeSpan budget)
        {
            return intent == CommandIntent.ActivateTarget
                && !string.IsNullOrEmpty(declared.Method) && !string.IsNullOrEmpty(declared.Origin)
                && !string.IsNullOrEmpty(declared.Path) && declared.Path[0] == '/'
                && declared.Status >= 100 && declared.Status <= 599
                && declared.CloseAfter > TimeSpan.Zero && declared.CloseAfter < budget;
        }

        //◆ Invariant:    Every declared field distinguishes requests; a declaration differs from its absence.
        private static bool SameDeclaration(ExpectedRequest accepted, ExpectedRequest proposed)
        {
            if (accepted == null || proposed == null) return accepted == null && proposed == null;
            return accepted.Method == proposed.Method && accepted.Origin == proposed.Origin
                && accepted.Path == proposed.Path && accepted.Status == proposed.Status
                && accepted.CloseAfter == proposed.CloseAfter;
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
                || intent == CommandIntent.ObserveValue || intent == CommandIntent.CheckHttpStatus)
                return EffectiveClassification.ContinuationPermitted;
            //◆ Invariant:    Field replacement remains a Blocking state change.
            return EffectiveClassification.Blocking;
        }

        //◆ Invariant:    A pure read observes once. A property verification may independently request one observation,
        //◆               and the ambient point reaches VerifyProperty and VerifyCollection only. Other explicit
        //◆               requests refuse.
        private static bool SingleObservation(CommandIntent intent, bool currentPoint, bool requested)
        {
            if (intent == CommandIntent.ObserveValue) return true;
            if (requested && intent == CommandIntent.VerifyProperty) return true;
            return currentPoint && (intent == CommandIntent.VerifyProperty
                || intent == CommandIntent.VerifyCollection);
        }

        //◆ Invariant:    Digest only consumed protected and expected values in authored order, with canonical null and
        //◆               empty distinct. Omitted establishment profiles and EndSession use the empty sequence.
        private static string Digest(AuthoredLine line)
        {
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
