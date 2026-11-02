//◆ Derive one deterministic identity per distinct lifecycle fact this unit proposes, and the activation digest.
//◆ Best-known arts: canonical content identity; functional core.
//◇ Minimal sufficiency: the protocol kind may not form integral text, and a counter would break retry convergence.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal static class LifecycleFactIdentity
    {
        //◆ The same activation and purpose always give the same identity, so an exact resubmission converges on
        //◆ that one Commands row instead of appending a second ending, closure or handoff fact.
        internal static string OfPurpose(string activationId, string purpose)
        { return ValueDigest.Of(ImmutableArray.Create(activationId, purpose)); }

        //◆ One fact per exact subject, process and receipt: two distinct observations stay distinct facts, while
        //◆ the observation's own exact birth identity stays in its Participant and never in this identity.
        internal static string OfObservation(string activationId, string purpose, string subject, int pid,
            long receiptTick)
        {
            string[] parts = new string[]
            {
                activationId,
                purpose,
                subject,
                pid.ToString(CultureInfo.InvariantCulture),
                receiptTick.ToString(CultureInfo.InvariantCulture)
            };
            return ValueDigest.Of(ImmutableArray.Create(parts));
        }

        //◆ One fact per exact browser loss: its own original sequence keeps two losses of the same participant
        //◆ and receipt distinct, so an owed one is retried as itself and never merged with another.
        internal static string OfBoundaryLoss(string activationId, string subject, long sequence, int pid,
            long receiptTick)
        {
            string[] parts = new string[]
            {
                activationId,
                "browser-loss",
                subject,
                sequence.ToString(CultureInfo.InvariantCulture),
                pid.ToString(CultureInfo.InvariantCulture),
                receiptTick.ToString(CultureInfo.InvariantCulture)
            };
            return ValueDigest.Of(ImmutableArray.Create(parts));
        }

        //◆ One identity per exact span of session diagnostics: the execution it belongs to and the producer
        //◆ sequence range the batch carries, first through last. The same span always derives the same identity,
        //◆ so an exact retry of a batch whose answer was unknown converges on that one Evidence row instead of
        //◆ appending the same console events twice.
        //◇ It is a retry identity over a range, not a catalog of the events: no per-event identifier is minted,
        //◇ and the events keep the producer's own sequence as their only identity.
        internal static string OfSessionDiagnosticsRange(string executionId, long firstSequence,
            long lastSequence)
        {
            string[] parts = new string[]
            {
                executionId,
                "session-diagnostics",
                firstSequence.ToString(CultureInfo.InvariantCulture),
                lastSequence.ToString(CultureInfo.InvariantCulture)
            };
            return ValueDigest.Of(ImmutableArray.Create(parts));
        }

        //◆ One identity per exact counter-only coverage disclosure: its own domain, this execution, the cursor
        //◆ the disclosure was observed at, and the six bounded coverage values it states. It is deliberately a
        //◆ different domain from OfSessionDiagnosticsRange above, so a coverage row and an event row can never
        //◆ collide on one identity even when both describe the same reading.
        //◆ The same unchanged disclosure always derives the same identity, so an exact retry of an uncertain
        //◆ coverage row converges on that one Evidence row rather than appending a second.
        //◇ A plain invariant string, not a digest: every part is already bounded and small, and the readable
        //◇ form keeps the row's own identity legible in the payload grammar without a second index.
        internal static string OfSessionDiagnosticsCoverage(string executionId, long cursor,
            DiagnosticsCollection collection, long received, long dropped, long droppedBytes, bool countsExact,
            int callbacksActing)
        {
            //◇ Concatenated rather than joined: string.Join is not an admitted target in this kind, and the
            //◇ parts are a fixed, bounded list, so an explicit separator between each is the whole need.
            return executionId
                + "/session-diagnostics-coverage/" + cursor.ToString(CultureInfo.InvariantCulture)
                + "/" + TextOf(collection)
                + "/" + received.ToString(CultureInfo.InvariantCulture)
                + "/" + dropped.ToString(CultureInfo.InvariantCulture)
                + "/" + droppedBytes.ToString(CultureInfo.InvariantCulture)
                + "/" + (countsExact ? "exact" : "inexact")
                + "/" + callbacksActing.ToString(CultureInfo.InvariantCulture);
        }

        //◆ The one identity of this execution's unknown-collection gap: its own domain and the cursor the
        //◆ observer's reading failed at. Stable, so an exact retry after a lost or refused reply converges on
        //◆ that one Evidence row rather than appending a second disclosure of the same unknown.
        internal static string OfSessionDiagnosticsUnknown(string executionId, long cursor)
        {
            return executionId + "/session-diagnostics-unknown/"
                + cursor.ToString(CultureInfo.InvariantCulture);
        }

        //◇ An explicit literal per standing rather than the enum's own ToString: only an integral primitive's
        //◇ ToString(IFormatProvider) is admitted invariant text here, and a switch keeps this identity's text
        //◇ stable even if a later member were renamed, which an enum name would silently change.
        private static string TextOf(DiagnosticsCollection collection)
        {
            switch (collection)
            {
                case DiagnosticsCollection.Observed: return "observed";
                case DiagnosticsCollection.Interrupted: return "interrupted";
                case DiagnosticsCollection.NotCollected: return "not-collected";
                default: return "not-applicable";
            }
        }

        //◆ The activation's authored meaning: the exact invocation, its external references, the runner identity
        //◆ and the frozen settings. A later deployment or a second attempt never rewrites this digest.
        internal static string OfActivationMeaning(string invocationId, string run, string test, string attempt,
            int runnerPid, TimeSpan duration, int softFailureMaximum)
        {
            string[] parts = new string[]
            {
                invocationId,
                run,
                test,
                attempt,
                runnerPid.ToString(CultureInfo.InvariantCulture),
                duration.Ticks.ToString(CultureInfo.InvariantCulture),
                softFailureMaximum.ToString(CultureInfo.InvariantCulture)
            };
            return ValueDigest.Of(ImmutableArray.Create(parts));
        }
    }
}
