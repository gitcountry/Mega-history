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

        internal static CommandPreparation Prepare(AuthoredLine line, string currentSessionId,
            TimeSpan currentTimeout, string timeoutSource)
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
                if (effectiveTimeout < MinimumOperationTimeout || effectiveTimeout > MaximumOperationTimeout)
                    refusal = RefusalExplanation.Invalid;
            }
            else if (line.Intent == CommandIntent.ResetOperationTimeout)
            {
                effectiveTimeout = DefaultOperationTimeout;
                effectiveTimeoutSource = line.AuthoredId;
            }
            else
            {
                effectiveTimeout = currentTimeout;
                effectiveTimeoutSource = timeoutSource;
            }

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
                line.ReadSelection);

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
        private static EffectiveClassification Classify(CommandIntent intent, WaitIntent wait)
        {
            if (intent == CommandIntent.WaitCondition)
                return wait == WaitIntent.Neutral
                    ? EffectiveClassification.Neutral
                    : EffectiveClassification.ContinuationPermitted;
            if (intent == CommandIntent.VerifyProperty || intent == CommandIntent.VerifyCollection)
                return EffectiveClassification.ContinuationPermitted;
            return EffectiveClassification.Blocking;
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

        private static bool SameSelection(BrowserReadSelection accepted, BrowserReadSelection proposed)
        {
            if (accepted == null || proposed == null)
                return accepted == proposed;
            return accepted.Kind == proposed.Kind
                && accepted.KeyColumn == proposed.KeyColumn
                && accepted.RowKey == proposed.RowKey
                && SameFields(accepted.Columns, proposed.Columns);
        }
    }
}
