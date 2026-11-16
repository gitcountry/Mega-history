//◆ Scope: Orders staging, verification and publication of the configured execution namespace.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal sealed partial class ExecutionRecovery
    {

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Stage exactly the qualified payloads named by the accepted Evidence prefix, with each full
        //◆               content binding and relative path. Report copied only if every payload was placed.
        //◆ Scope:
        //◆   Covers:     Exact streaming of accepted artifacts through the file port.
        //◆   Excludes:   Wildcard sweeps, unqualified frames, unnamed files, decoding, reconstructed inputs or
        //◆               rewritten paths.
        private ReconcileAnswer Payloads(ActivationSnapshot activation, FoldedEvidence evidence, StorageRoot stage,
            out bool copied, MonotonicCut cut, CancellationToken cancellation)
        {
            copied = true;
            ImmutableArray<QualifiedArtifact> retained = evidence.Artifacts;
            if (retained.IsDefault)
            {
                //◆ Invariant:    Unread artifact membership cannot establish a verified pair, even if no payload is
                //◆               available to stage.
                copied = false;
                return null;
            }
            for (int i = 0; i < retained.Length; i++)
            {
                QualifiedArtifact artifact = retained[i];
                if (artifact == null)
                {
                    copied = false;
                    continue;
                }
                OutputPublicationAnswer placed = _files.CopyRetainedArtifact(activation, artifact, stage, cut,
                    cancellation);
                if (placed == null)
                {
                    copied = false;
                    continue;
                }
                if (placed.Standing == OutputPublicationStanding.Expired
                    || placed.Standing == OutputPublicationStanding.Cancelled)
                    return Answer(placed.Standing == OutputPublicationStanding.Expired
                        ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, true,
                        "this execution's retained payload was not copied into its own stage: the cut ended"
                            + " first");
                //◆ BoundInference:
                //◆   From:       AlreadyPresent while staging a payload.
                //◆   Warrants:   The occupied name was neither replaced nor verified. It establishes no publication.
                //◆   LeavesOpen: Whether its bytes match the accepted binding.
                //◆ Duty:
                //◆   Actor:      Recovery.
                //◆   Do:         Release this execution's own unverified stage before a retry.
                if (placed.Standing != OutputPublicationStanding.Published) copied = false;
            }
            return null;
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Read the configured parent under the original cut. Require the original binding, exact
        //◆               Commands and Evidence prefixes, finalization bound to that extent, and every named payload's
        //◆               accepted bytes.
        //◆ Scope:
        //◆   Covers:     Read-only verification of an existing configured publication.
        //◆   Excludes:   Creating, writing, enumerating, removing, repairing or filling in the namespace.
        private bool Namespaced(ExecutionBinding binding, ActivationSnapshot activation, SourceRead sources,
            FoldedEvidence evidence, RecordPrefix finalCommands, out string unmatched, MonotonicCut cut,
            CancellationToken cancellation)
        {
            unmatched = null;
            SourceRead received = _read.ReadSources(new StorageRoot(_destination), binding, cut, cancellation);
            if (received == null || received.Status != RecordReadStatus.Read)
            {
                unmatched = "no readable record pair stands for it there";
                return false;
            }
            if (!SamePrefix(received.Commands, finalCommands) || !SamePrefix(received.Evidence, sources.Evidence))
            {
                unmatched = "the pair standing there is not the exact finalized prefixes this pass bound";
                return false;
            }
            if (received.Finalized == null || !SamePrefix(received.Finalized.Evidence, sources.Evidence))
            {
                unmatched = "the pair standing there carries no finalization of this exact evidence extent";
                return false;
            }
            //◆ BoundInference:
            //◆   From:       An empty established artifact set.
            //◆   Warrants:   The pair has no named payloads to verify.
            //◆ BoundInference:
            //◆   From:       Unread artifact membership.
            //◆   Warrants:   Configured verification stays unestablished. Earlier local verification cannot establish
            //◆               the unread set.
            if (evidence.Artifacts.IsDefault)
            {
                unmatched = "its own retained artifact membership was not read, so what that namespace must"
                    + " carry is unknown";
                return false;
            }
            for (int i = 0; i < evidence.Artifacts.Length; i++)
            {
                QualifiedArtifact artifact = evidence.Artifacts[i];
                if (artifact == null)
                {
                    unmatched = "one retained artifact of its own prefix could not be read";
                    return false;
                }
                Disposition held = _files.VerifyPublishedPayload(activation, artifact, _destination, cut,
                    cancellation);
                if (held == Disposition.Observed) continue;
                unmatched = held == Disposition.Absent
                    ? "the payload its own prefix names at " + artifact.RelativePath
                        + " is not there or is not those bytes"
                    : "the payload its own prefix names at " + artifact.RelativePath
                        + " could not be established";
                return false;
            }
            return true;
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Verify the exact stable pair in its own stage before optional configured publication.
        //◆ BoundInference:
        //◆   From:       Local Verified.
        //◆   Warrants:   This pass checked the staged prefix pair against the exact request. AlreadyPresent itself
        //◆               establishes no publication.
        //◆   LeavesOpen: Whether the configured publication verifies.
        private ReconcileAnswer Published(ExecutionBinding binding, IRecordWork work,
            ActivationSnapshot activation, SourceRead sources, FoldedCommands folded, FoldedEvidence evidence,
            RecordPrefix finalCommands, ObservationTime stamp, string owed, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(_destination))
                return Pending(ReconcilePending.PublicationOwed,
                    "this execution's recovery was supplied no configured publication destination, so its"
                    + " finalized pair is not published");
            StorageRoot stage = _files.PublicationStage(activation, _destination);
            if (stage == null)
                return Pending(ReconcilePending.PublicationOwed,
                    "this execution's own publication stage could not be named under the configured"
                    + " destination, so nothing is copied into one");
            if (folded.ConfiguredPublication != null
                && folded.ConfiguredPublication.Standing == PublicationStanding.Verified)
                return Answer(ReconcileStatus.Settled, true,
                    "this execution's facts are reconciled, finalized and published"
                        + (owed == null ? "" : ", with one arm still owed: " + owed));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Verify the existing configured publication before rebuilding a stage.
            //◇   Because:    A rename with a lost reply may already have published it and consumed the stage.
            string unmatched;
            if (Namespaced(binding, activation, sources, evidence, finalCommands, out unmatched, cut,
                    cancellation))
                return Sealed(binding, work, activation, sources, finalCommands, stage, stamp, owed,
                    "this execution's own finalized pair and every retained payload it names already stand in"
                        + " its configured namespace", cut, cancellation);
            //◆ BoundInference:
            //◆   From:       A durable local Verified fact.
            //◆   Warrants:   The pair was verified in an earlier pass.
            //◆   LeavesOpen: Whether its transient stage still exists.
            bool stood = folded.LocalPublication != null
                && folded.LocalPublication.Standing == PublicationStanding.Verified;
            if (!stood)
            {
                ReconcileAnswer built = Built(binding, work, activation, sources, evidence, finalCommands, stage,
                    false, stamp, cut, cancellation);
                if (built != null) return built;
            }
            OutputPublicationAnswer made = _files.PublishStagedNamespace(activation, stage, _destination, cut,
                cancellation);
            ReconcileAnswer unsubmitted = Submitted(made);
            if (unsubmitted != null) return unsubmitted;
            if (made.Standing == OutputPublicationStanding.Published)
                return Sealed(binding, work, activation, sources, finalCommands, stage, stamp, owed,
                    made.Reason ?? "this execution's own staged namespace was published no-replace", cut,
                    cancellation);
            //◆ Duty:
            //◆   When:       A seal answers AlreadyPresent or the expected stage is missing.
            //◆   Actor:      Recovery.
            //◆   Do:         Verify what actually stands in the configured namespace.
            if (Namespaced(binding, activation, sources, evidence, finalCommands, out unmatched, cut,
                    cancellation))
                return Sealed(binding, work, activation, sources, finalCommands, stage, stamp, owed,
                    "this execution's configured namespace already held its own exact finalized pair and"
                        + " payloads, so this publication converged on it", cut, cancellation);
            //◆ Duty:
            //◆   When:       The stage is missing and the configured namespace is not this execution's verified
            //◆               publication.
            //◆   Actor:      Recovery.
            //◆   Do:         Rebuild the stage once from the sealed origin and retry the seal without re-encoding.
            if (stood && made.Standing == OutputPublicationStanding.Refused)
            {
                ReconcileAnswer rebuilt = Built(binding, work, activation, sources, evidence, finalCommands,
                    stage, true, stamp, cut, cancellation);
                if (rebuilt != null) return rebuilt;
                made = _files.PublishStagedNamespace(activation, stage, _destination, cut, cancellation);
                unsubmitted = Submitted(made);
                if (unsubmitted != null) return unsubmitted;
                if (made.Standing == OutputPublicationStanding.Published)
                    return Sealed(binding, work, activation, sources, finalCommands, stage, stamp, owed,
                        made.Reason ?? "this execution's rebuilt staged namespace was published no-replace",
                        cut, cancellation);
                if (Namespaced(binding, activation, sources, evidence, finalCommands, out unmatched, cut,
                        cancellation))
                    return Sealed(binding, work, activation, sources, finalCommands, stage, stamp, owed,
                        "this execution's configured namespace already held its own exact finalized pair and"
                            + " payloads, so this publication converged on it", cut, cancellation);
            }
            //◆ Invariant:    Only established configured verification uses its fixed record key. Report missing,
            //◆               damaged or foreign content without overwriting, merging or repairing the target.
            return Pending(ReconcilePending.PublicationOwed,
                "this execution's configured namespace is not its own published work: "
                    + (unmatched ?? made.Reason));
        }

        private static ReconcileAnswer Submitted(OutputPublicationAnswer made)
        {
            if (made == null)
                return Pending(ReconcilePending.PublicationOwed,
                    "this execution's file surface gave no answer for its configured publication");
            if (made.Standing == OutputPublicationStanding.Expired
                || made.Standing == OutputPublicationStanding.Cancelled)
                return Answer(made.Standing == OutputPublicationStanding.Expired
                    ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, true,
                    "this execution's configured publication was not submitted: the cut ended first");
            return null;
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Stage the stable source pair and all named retained payloads. On failed verification release
        //◆               only this execution's partial stage, preserving any published namespace.
        //◆ Invariant:    A stage rebuild retains the durable local Verified fact instead of appending it again with a
        //◆               new observation.
        private ReconcileAnswer Built(ExecutionBinding binding, IRecordWork work, ActivationSnapshot activation,
            SourceRead sources, FoldedEvidence evidence, RecordPrefix finalCommands, StorageRoot stage,
            bool rebuilding, ObservationTime stamp, MonotonicCut cut, CancellationToken cancellation)
        {
            SourceRead copied = work.CopyStablePrefixes(finalCommands, sources.Evidence, stage, cut,
                cancellation);
            bool pair = copied != null && copied.Status == RecordReadStatus.Read
                && SamePrefix(copied.Commands, finalCommands) && SamePrefix(copied.Evidence, sources.Evidence);
            bool payloads;
            ReconcileAnswer ended = Payloads(activation, evidence, stage, out payloads, cut, cancellation);
            if (ended != null) return ended;
            if (!pair || !payloads)
            {
                Disposition released = _files.RemovePublicationStage(activation, stage, _destination, cut,
                    cancellation);
                return Pending(ReconcilePending.PublicationOwed,
                    (pair
                        ? "this execution's finalized pair was copied and re-validated, but a retained payload"
                            + " it names was not placed beside it"
                        : "this execution's finalized pair was not re-validated as the exact prefixes this call"
                            + " asked for")
                    + (released == Disposition.Absent
                        ? ", so its own partial stage was released and a later pass copies into an empty one"
                        : ", and its own partial stage was not observed released"));
            }
            if (rebuilding) return null;
            return Append(work.RecordPublication(new PublicationFact(
                Identity("published-local", binding), finalCommands, sources.Evidence, PublicationScope.Local,
                stage.Identity, PublicationStanding.Verified,
                "this call re-validated the copied pair against the exact prefixes it asked for, and every"
                    + " retained payload that pair names was copied beside it",
                stamp), cut, cancellation), "this execution's local publication");
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Record the configured standing, then release its emptied stage shell. Report unobserved
        //◆               removal as such and preserve the published namespace.
        private ReconcileAnswer Sealed(ExecutionBinding binding, IRecordWork work, ActivationSnapshot activation,
            SourceRead sources, RecordPrefix finalCommands, StorageRoot stage, ObservationTime stamp,
            string owed, string reason, MonotonicCut cut, CancellationToken cancellation)
        {
            ReconcileAnswer rejected = Append(work.RecordPublication(new PublicationFact(
                Identity("published-configured", binding), finalCommands, sources.Evidence,
                PublicationScope.Configured, _destination, PublicationStanding.Verified, reason, stamp), cut,
                cancellation), "this execution's configured publication");
            if (rejected != null) return rejected;
            Disposition released = _files.RemovePublicationStage(activation, stage, _destination, cut,
                cancellation);
            return Answer(ReconcileStatus.Settled, true,
                "this execution's facts are reconciled, finalized and published"
                    + (released == Disposition.Absent ? "" : ", though its emptied publication stage was not"
                        + " observed removed")
                    + (owed == null ? "" : ", with one arm still owed: " + owed));
        }
    }
}
