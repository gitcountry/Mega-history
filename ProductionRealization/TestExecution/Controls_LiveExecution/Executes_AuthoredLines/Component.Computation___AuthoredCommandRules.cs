//◆ Resolve authored intent, classification and timeout meaning before command admission.
//◆ Best-known arts: functional core; parse once; semantic identity rather than textual replay.
//◇ Minimal sufficiency: command preparation only; outcome policy has one shared owner.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Keeps_ExecutionFacts;


namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal static class AuthoredCommandRules
    {
        //◆ REQ-021's frozen default; a reset always restores exactly this, never the caller's ambient value. It is
        //◆ also the execution's ambient setting before any authored set or reset wins it, so this stays its one home.
        internal static readonly TimeSpan DefaultOperationTimeout = TimeSpan.FromSeconds(10);
        //◆ The known provenance of that initial setting until an authored set or reset wins it; a reset's own
        //◆ winning source is that line's AuthoredId, never this marker.
        internal const string DefaultTimeoutSource = "product-default";
        private static readonly TimeSpan MinimumOperationTimeout = TimeSpan.FromMilliseconds(100);
        private static readonly TimeSpan MaximumOperationTimeout = TimeSpan.FromSeconds(90);

        //◆ REQ-021's one accepted range, inclusive at both ends. Every authored timeout this owner admits -- the
        //◆ ambient setting and a verification wait's own command-local one -- is judged by exactly this, so the
        //◆ two cannot drift apart.
        private static bool InRange(TimeSpan setting)
        {
            return setting >= MinimumOperationTimeout && setting <= MaximumOperationTimeout;
        }

        //◆ Which lines may state their own command-local operation timeout: a verification wait, and only where
        //◆ it actually states one. Every other intent, and a neutral wait, keep the ambient setting whatever
        //◆ their line happens to carry, so no existing authored input changes meaning and nothing here is
        //◆ refused that was previously accepted.
        internal static bool Overriding(AuthoredLine line)
        {
            return line.Intent == CommandIntent.WaitCondition
                && line.WaitIntent == WaitIntent.Verification
                && line.OperationTimeout.HasValue;
        }

        //◆ Whether a refusal on this line is about its own stated timeout rather than a misplaced verification
        //◆ input, so the recorded failure names the actual cause. Used only to name it; the refusal itself is
        //◆ Prepare's.
        internal static bool TimeoutOverrideRefused(AuthoredLine line)
        {
            return Overriding(line) && !InRange(line.OperationTimeout.Value);
        }

        //◆ currentPoint is the execution's ambient verification point, exactly like currentTimeout: this owner
        //◆  reads it and never sets it. It freezes a verification's own single-observation rule into its meaning
        //◆  and leaves the budget alone, so a later ambient change cannot alter an already frozen row.
        internal static CommandPreparation Prepare(AuthoredLine line, string currentSessionId,
            TimeSpan currentTimeout, string timeoutSource, bool currentPoint)
        {
            TimeSpan effectiveTimeout;
            string effectiveTimeoutSource;
            RefusalExplanation refusal = RefusalExplanation.None;
            if (line.Intent == CommandIntent.SetOperationTimeout)
            {
                //◆ A representable setting outside [100ms,90s] is not malformed and crosses unchanged into the
                //◆ frozen meaning (FitSharpVocabulary); this owner is the one that rejects the out-of-range
                //◆ value itself, per REQ-021's stated 100ms-90s inclusive bound.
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
                //◆ A verification wait may state its own operation timeout, and it is admitted under exactly the
                //◆ law and the provenance an authored setting gets: the stated value becomes THIS command's
                //◆ frozen effective timeout with this line as its winning source, and a value outside the
                //◆ accepted bounds is refused here, before any browser work, with the requested number still
                //◆ frozen into the meaning for the record exactly as a refused setting's is.
                //◆ It is command-local and nothing more. No ambient state is touched -- only an authored set or
                //◆ reset does that -- so the next ordinary line still runs on the ambient setting, and the
                //◆ execution cut keeps bounding this line's own budget.
                effectiveTimeout = line.OperationTimeout.Value;
                effectiveTimeoutSource = line.AuthoredId;
                if (!InRange(effectiveTimeout)) refusal = RefusalExplanation.Invalid;
            }
            else
            {
                effectiveTimeout = currentTimeout;
                effectiveTimeoutSource = timeoutSource;
            }
            //◆ The verification inputs belong to a property verification alone. Any other operation carrying a
            //◆ requested single observation, a comparison rule other than the ordinary one, or the negated
            //◆ polarity is refused here: its requested number stays in the frozen meaning for the record, exactly
            //◆ as a refused timeout's does, and no browser work is dispatched for it.
            if (line.Intent != CommandIntent.VerifyProperty
                && (line.SingleObservationRequested || line.Match != MatchRule.OrdinalEquals || line.Negated))
                refusal = RefusalExplanation.Invalid;
            //◆ A pattern vector is aligned to the expected values, so a present one must have exactly as many
            //◆  entries and must mark at least one: an all-literal vector states nothing and is a shape this
            //◆  owner refuses rather than freezes as absent. The vector still reaches the frozen meaning for the
            //◆  record, exactly as a refused timeout's requested number does, and no browser work is dispatched.
            if (!Shaped(line)) refusal = RefusalExplanation.Invalid;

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
                line.ExpectedPatternFlags);

            return new CommandPreparation(meaning, Classify(line.Intent, line.WaitIntent), refusal);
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
                //◆ How a value is to be read is frozen meaning too: the same spelling asked for as a literal
                //◆  and asked for as a pattern are two different requests, and the digest cannot tell them
                //◆  apart because it covers the consumed text and not its interpretation.
                && SameFlags(accepted.ExpectedPatternFlags, proposed.ExpectedPatternFlags)
                && SameSelection(accepted.ReadSelection, proposed.ReadSelection);
        }

        //◆ The session this operation actually consumes. An EstablishSession line creates the session it will own
        //◆ and selects none, so its frozen meaning binds the canonical empty session whatever the execution's
        //◆ current session was; every other intent consumes the actually selected session.
        //◇ Conducts_PageLifecycle's own establishment builds its OperationBinding with an empty session id, so a
        //◇ prior session id, or a null, could never match the receiver that has to authorise that effect.
        private static string ConsumedSession(CommandIntent intent, string currentSessionId)
        {
            return intent == CommandIntent.EstablishSession ? "" : currentSessionId;
        }

        //◆ Every supported operation's own safe default (REQ-020); WaitCondition alone distinguishes
        //◆ neutral standalone waits from verification-only soft failure (REQ-023).
        //◆ A pure read is continuation-permitted, so a read this page could not answer counts toward the existing
        //◆ soft limit and the page goes on. That is a stated difference from the legacy getter, which throws and
        //◆ continues without counting; it adds no second limit or policy.
        private static EffectiveClassification Classify(CommandIntent intent, WaitIntent wait)
        {
            if (intent == CommandIntent.WaitCondition)
                return wait == WaitIntent.Neutral
                    ? EffectiveClassification.Neutral
                    : EffectiveClassification.ContinuationPermitted;
            if (intent == CommandIntent.VerifyProperty || intent == CommandIntent.VerifyCollection
                || intent == CommandIntent.ObserveValue)
                return EffectiveClassification.ContinuationPermitted;
            //◆ A replacement is a state change like the typing it is built from, so it keeps the Blocking
            //◆ default every acting intent has: a page whose field could not be replaced does not go on.
            return EffectiveClassification.Blocking;
        }

        //◆ Which rows observe exactly once. A pure read is single by its own intent, whatever the ambient point.
        //◆ A property verification is single when its own line asks to be, which is how a converted getter
        //◆ observes once under either polarity with no ambient point set at all. The ambient verification point
        //◆ independently reaches VerifyProperty and VerifyCollection, so waits, acts, Navigate, End and the
        //◆ setting rows themselves keep their own behaviour under it.
        //◆ Precondition: a request on any other intent was refused above, so it cannot reach this rule.
        private static bool SingleObservation(CommandIntent intent, bool currentPoint, bool requested)
        {
            if (intent == CommandIntent.ObserveValue) return true;
            if (requested && intent == CommandIntent.VerifyProperty) return true;
            return currentPoint && (intent == CommandIntent.VerifyProperty
                || intent == CommandIntent.VerifyCollection);
        }

        //◆ Digest only the consumed protected value and expected values, in their authored order, never an
        //◆ unused field; the shared ValueDigest canonical encoding keeps null/empty/order distinct.
        //◆ EstablishSession/EndSession consume no authored value at all (Conducts_PageLifecycle's own
        //◆ OperationBinding digests the empty sequence for both); any authored ProtectedValue there is
        //◆ unused and never joins the digest, matching that real consumed-payload obligation exactly.
        private static string Digest(AuthoredLine line)
        {
            if (line.Intent == CommandIntent.EstablishSession || line.Intent == CommandIntent.EndSession)
                return ValueDigest.Of(ImmutableArray<string>.Empty);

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

        //◆ Whether this line's pattern vector, if it states one at all, is the shape a pattern vector may have:
        //◆  one entry per expected value, and at least one of them true.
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
                && accepted.AttributeName == proposed.AttributeName
                //◆ Both probe sides are part of the frozen meaning: they are the predicate this row asked for,
                //◆  and the digest above covers only the consumed value and expected values, so a row differing
                //◆  in either side would otherwise pass as the same operation.
                && accepted.ProbeValue == proposed.ProbeValue
                && accepted.ProbeText == proposed.ProbeText
                && SameFields(accepted.Columns, proposed.Columns);
        }
    }
}
