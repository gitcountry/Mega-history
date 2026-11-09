//◆ Scope: Derives deterministic lifecycle identities and the frozen activation digest.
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
        //◆ Invariant:    The same activation and purpose converge on one Commands identity for an exact retry.
        internal static string OfPurpose(string activationId, string purpose)
        { return ValueDigest.Of(ImmutableArray.Create(activationId, purpose)); }

        //◆ Invariant:    Derive one identity per exact subject, process and receipt. Carry exact birth in Participant.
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

        //◆ Invariant:    Use the browser loss's original sequence so distinct losses of one participant and receipt
        //◆               stay distinct.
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

        //◆ Invariant:    Use execution and the first through last producer sequences to identify one retryable
        //◆               diagnostics span. Events keep their original sequence without a second identity.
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

        //◆ Invariant:    Key counter-only coverage by its distinct domain, execution, cursor and six bounded coverage
        //◆               values. Equal disclosures converge.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use invariant text for these bounded parts.
        //◇   Because:    The identity stays legible in the payload grammar without a digest or index.
        internal static string OfSessionDiagnosticsCoverage(string executionId, long cursor,
            DiagnosticsCollection collection, long received, long dropped, long droppedBytes, bool countsExact,
            int callbacksActing)
        {
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Concatenate this fixed list with explicit separators.
            //◇   Because:    This kind cannot call string.Join.
            return executionId
                + "/session-diagnostics-coverage/" + cursor.ToString(CultureInfo.InvariantCulture)
                + "/" + TextOf(collection)
                + "/" + received.ToString(CultureInfo.InvariantCulture)
                + "/" + dropped.ToString(CultureInfo.InvariantCulture)
                + "/" + droppedBytes.ToString(CultureInfo.InvariantCulture)
                + "/" + (countsExact ? "exact" : "inexact")
                + "/" + callbacksActing.ToString(CultureInfo.InvariantCulture);
        }

        //◆ Invariant:    Key the unknown-collection gap by its domain and the cursor the observer failed at. An exact
        //◆               retry converges on one Evidence row.
        internal static string OfSessionDiagnosticsUnknown(string executionId, long cursor)
        {
            return executionId + "/session-diagnostics-unknown/"
                + cursor.ToString(CultureInfo.InvariantCulture);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a stable literal for each standing.
        //◇   Because:    Renaming an enum member cannot change the identity text.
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

        //◆ Invariant:    The digest covers the exact invocation, external references, runner identity and frozen
        //◆               settings. Retries and later deployment cannot rewrite it.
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
