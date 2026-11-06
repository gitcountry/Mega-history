//◆ Builds the recorded Commands/Evidence facts and bound prefixes one rows read is folded over.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal static class ReviewFacts
    {
        //◆ PRODUCT: maximum frames per protected window. One window can therefore exceed any sane page bound.
        internal const int MaximumFramesPerWindow = 404;

        internal static StorageRoot Root() { return new StorageRoot("C:/MW/t/rs32/read-root"); }

        internal static ExecutionBinding Binding() { return new ExecutionBinding(Root(), "exec-\u00e9\u4e2d-01", "act-01"); }

        internal static RecordPrefix Commands(ExecutionBinding binding, long end, long lastSequence)
        {
            return new RecordPrefix(binding, RecordStream.Commands, "commands-source-01", end, lastSequence, "chain-commands-\u00e9");
        }

        internal static RecordPrefix Evidence(ExecutionBinding binding, long end, long lastSequence)
        {
            return new RecordPrefix(binding, RecordStream.Evidence, "evidence-source-01", end, lastSequence, "chain-evidence-\u00e9");
        }

        //◆ The same prefix with a rewritten chain digest: the original a continuation named has changed.
        internal static RecordPrefix WithOtherDigest(RecordPrefix prefix)
        {
            return new RecordPrefix(prefix.Binding, prefix.Stream, prefix.SourceId, prefix.End, prefix.LastSequence,
                prefix.ChainDigest + "-rewritten");
        }

        internal static ObservationTime Observed(long tick)
        {
            return new ObservationTime("host-monotonic", true, tick, tick + 1, Disposition.Absent,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        //◆ The finalized boundary fact a final selection is chosen through, over the supplied Evidence prefix.
        internal static FinalizedFact Finalized(RecordPrefix evidence)
        {
            return new FinalizedFact("fin-1", new TerminalBasis(BasisKind.Lifecycle, "end-1"), evidence,
                EvidenceCompleteness.Owed, ObservedEffect.Observed, Observed(90000));
        }

        //◆ One publication report row naming the supplied source pair. The pair is a parameter precisely so a case
        //◆  can state a report that names the stable finalized pair and one that names a different pair, which is
        //◆  the shape the record's own writer refuses and a reader must therefore never fold into a standing.
        internal static RecordedCommand Publication(long sequence, PublicationScope scope,
            PublicationStanding standing, RecordPrefix commands, RecordPrefix evidence)
        {
            PublicationFact fact = new PublicationFact("pub-" + scope, commands, evidence, scope, "destination",
                standing, null, Observed(91000 + sequence));
            return new RecordedCommand(sequence, CommandFactKind.Publication, null, null, null, null, null, null,
                null, null, fact, null);
        }

        //◆ One admitted command result whose exact admission identity must survive the fold unchanged.
        internal static RecordedCommand Result(long sequence, string admissionId)
        {
            CommandReference reference = new CommandReference(Binding().ExecutionId, admissionId, sequence);
            CommandAdmission admission = new CommandAdmission(reference, null, EffectiveClassification.Neutral, Observed(sequence), sequence);
            CommandFact command = new CommandFact(admission, CommandStage.Completed, null, null, UncertaintyKind.None,
                null, ContinuationKind.Continue, 0, sequence);
            return new RecordedCommand(sequence, CommandFactKind.Result, null, command, null, null, null, null, null, null, null, null);
        }

        //◆ An activation row belongs to the overview, never to the timeline: the fold must skip it without charging.
        //◆ This one records no frozen policy, so a classification that needs the allowance has none to read.
        internal static RecordedCommand Activation(long sequence)
        {
            return new RecordedCommand(sequence, CommandFactKind.Activation, null, null, null, null, null, null, null, null, null, null);
        }

        //◆ The production-faithful activation that precedes admitted commands, carrying the frozen soft-failure
        //◆ allowance a continuation-permitted failure is compared against.
        internal static RecordedCommand Activation(long sequence, int softFailureMaximum)
        {
            ActivationSnapshot snapshot = new ActivationSnapshot(Binding(), "invocation-01", null,
                new LifecycleSettings(TimeSpan.FromMinutes(5), false, softFailureMaximum, false),
                null, null, null, null, Observed(sequence), sequence, "meaning-01");
            return new RecordedCommand(sequence, CommandFactKind.Activation, snapshot, null, null, null, null, null, null, null, null, null);
        }

        //◆ An actually recorded activation whose settings were never established, distinct from no activation row
        //◆ at all: the frozen allowance this execution read stays unknown rather than guessed from its absence.
        internal static RecordedCommand ActivationWithoutSettings(long sequence)
        {
            ActivationSnapshot snapshot = new ActivationSnapshot(Binding(), "invocation-01", null, null,
                null, null, null, null, Observed(sequence), sequence, "meaning-01");
            return new RecordedCommand(sequence, CommandFactKind.Activation, snapshot, null, null, null, null, null, null, null, null, null);
        }

        //◆ A conclusive failure. Its own result observation is a distinct tick from the admission start, so a
        //◆ trigger that borrowed the admission's time would be visible; timeObserved false records no time at all.
        internal static RecordedCommand FailedResult(long sequence, string admissionId,
            EffectiveClassification classification, int softFailureCount, bool timeObserved)
        {
            return ResultOf(sequence, admissionId, classification, softFailureCount, timeObserved, ObjectiveResultKind.Failed, null);
        }

        internal static RecordedCommand SucceededResult(long sequence, string admissionId, EffectiveClassification classification)
        {
            return ResultOf(sequence, admissionId, classification, 0, true, ObjectiveResultKind.Succeeded, null);
        }

        //◆ A result row whose own observations record the session, which is the only session a command row carries.
        internal static RecordedCommand ResultWithSession(long sequence, string admissionId, string sessionId)
        {
            return ResultOf(sequence, admissionId, EffectiveClassification.Neutral, 0, true, ObjectiveResultKind.Succeeded, sessionId);
        }

        private static RecordedCommand ResultOf(long sequence, string admissionId, EffectiveClassification classification,
            int softFailureCount, bool timeObserved, ObjectiveResultKind kind, string sessionId)
        {
            CommandReference reference = new CommandReference(Binding().ExecutionId, admissionId, sequence);
            CommandAdmission admission = new CommandAdmission(reference, null, classification, Observed(sequence), sequence);
            CommandObservations observations = timeObserved
                ? new CommandObservations("provider-01", default(ImmutableArray<CommandDetail>),
                    default(ImmutableArray<ResultDiagnostic>), DiagnosticsCollection.Observed,
                    default(ImmutableArray<ResultPoll>),
                    sessionId == null ? null : new ObservedSession(sessionId, 1),
                    Observed(sequence), true, true, null, Observed(sequence + ObservationOffset))
                : null;
            CommandFact command = new CommandFact(admission, CommandStage.Completed, null,
                new ObjectiveResult(kind, observations), UncertaintyKind.None, observations,
                ContinuationKind.Continue, softFailureCount, sequence);
            return new RecordedCommand(sequence, CommandFactKind.Result, null, command, null, null, null, null, null, null, null, null);
        }

        //◆ The tick offsets that keep a result observation and a lifecycle observation distinguishable from the
        //◆ admission start and from each other.
        internal const long ObservationOffset = 100;
        internal const long LifecycleOffset = 200;

        internal static RecordedCommand Lifecycle(long sequence, string identity, LifecycleFactKind kind,
            BoundaryKind boundary, BoundaryObservationKind observation, OwnClosureScope closure)
        {
            return LifecycleOf(sequence, identity, kind, boundary, observation, closure, null);
        }

        //◆ A lifecycle row recording its own session, which is that row's own member and nobody else's.
        internal static RecordedCommand LifecycleWithSession(long sequence, string identity, string sessionId)
        {
            return LifecycleOf(sequence, identity, LifecycleFactKind.Cleanup, BoundaryKind.None,
                BoundaryObservationKind.None, OwnClosureScope.None, sessionId);
        }

        private static RecordedCommand LifecycleOf(long sequence, string identity, LifecycleFactKind kind,
            BoundaryKind boundary, BoundaryObservationKind observation, OwnClosureScope closure, string sessionId)
        {
            LifecycleFact lifecycle = new LifecycleFact(identity, kind, boundary, observation, ObservedEffect.Observed,
                TerminalDeliveryStanding.None, null, null, null, Observed(sequence + LifecycleOffset), Observed(sequence),
                closure == OwnClosureScope.None ? null : Observed(sequence + 1), closure, null,
                sessionId == null ? null : new ObservedSession(sessionId, 1), sequence);
            return new RecordedCommand(sequence, CommandFactKind.Lifecycle, null, null, lifecycle, null, null, null, null, null, null, null);
        }

        //◆ A session diagnostics row recording its own session: the Evidence-stream member a timeline row can
        //◆ carry.
        //◇ Received/Dropped/DroppedBytes/CountsExact/CallbacksActing (ROOT-DIAGNOSTIC-COVERAGE-RULING30) are
        //◇ mechanically supplied here as explicit, genuinely nonzero fixture values, not a manufactured zero:
        //◇ this unit's own reads carry the whole UnassignedDiagnostics value through unexamined, so no case
        //◇ here exercises these five fields for their own sake.
        internal static RecordedEvidence SessionDiagnosticsWithSession(long sequence, string identity, string sessionId)
        {
            UnassignedDiagnostics diagnostics = new UnassignedDiagnostics(identity,
                sessionId == null ? null : new ObservedSession(sessionId, 1),
                default(ImmutableArray<ResultDiagnostic>), DiagnosticsCollection.Observed, 41L, 6L, 2048L, true, 1,
                Observed(sequence));
            return new RecordedEvidence(sequence, EvidenceFactKind.SessionDiagnostics, null, null, null, null, null,
                null, null, null, null, null, diagnostics);
        }

        internal static RecordedEvidence Gap(long sequence, string identity)
        {
            return Gap(sequence, identity, GapKind.Missing);
        }

        internal static RecordedEvidence Gap(long sequence, string identity, GapKind kind)
        {
            return GapOf(sequence, identity, kind, "window-01");
        }

        //◆ A gap scoped to a named window, or to none at all when windowId is null: the gap's own recorded member.
        internal static RecordedEvidence GapInWindow(long sequence, string identity, string windowId)
        {
            return GapOf(sequence, identity, GapKind.Missing, windowId);
        }

        private static RecordedEvidence GapOf(long sequence, string identity, GapKind kind, string windowId)
        {
            EvidenceObligation obligation = new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.BlockingFailure);
            GapFact gap = new GapFact(identity, "capture", EvidenceSourceKind.FailureVideo, kind,
                "frames were not observed", null, windowId,
                new MissingExtent(Observed(sequence), Observed(sequence + 2), "no frames"), obligation, Observed(sequence));
            return new RecordedEvidence(sequence, EvidenceFactKind.Gap, null, null, null, null, gap, null, null, null, null, null);
        }

        //◆ An admitted still: an index row whose role is never VideoOutput, so a role filter can exclude it as a
        //◆ known nonmatch rather than an unknown.
        internal static RecordedEvidence Still(long sequence, string stillId)
        {
            FrameReference frame = new FrameReference(stillId + "-frame", "stills/" + stillId + ".jpg",
                new ContentBinding(512, "sha-" + stillId), null, Observed(sequence), Observed(sequence),
                FrameRepresentation.Observed, sequence);
            StillFact still = new StillFact(stillId, null, null, frame);
            return new RecordedEvidence(sequence, EvidenceFactKind.Still, null, null, still, null, null, null, null, null, null, null);
        }

        //◆ A failed result that also proposes a terminal, so an overview has an actual recorded terminal to carry.
        internal static RecordedCommand FailedResultWithTerminal(long sequence, string admissionId, TerminalOutcome outcome)
        {
            RecordedCommand result = FailedResult(sequence, admissionId, EffectiveClassification.Blocking, 0, true);
            TerminalSnapshot terminal = new TerminalSnapshot("terminal-" + admissionId, outcome, sequence, sequence,
                Observed(sequence + LifecycleOffset), new TerminalBasis(BasisKind.Command, admissionId));
            return new RecordedCommand(sequence, CommandFactKind.Result, null, result.Command, null, terminal,
                null, null, null, null, null, null);
        }

        //◆ One observed resource reading, the one evidence source every execution owes.
        internal static RecordedEvidence ResourceSample(long sequence)
        {
            ResourceSample sample = new ResourceSample("tick-" + sequence.ToString(CultureInfo.InvariantCulture),
                new Measured<double>(Disposition.Observed, 12.5), new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(1)),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(8)),
                new Measured<long>(Disposition.Observed, 2048L), new Measured<long>(Disposition.Observed, 4096L),
                new Measured<long>(Disposition.Observed, 8192L), ImmutableArray.Create<ProcessResources>(),
                Observed(sequence));
            return new RecordedEvidence(sequence, EvidenceFactKind.ResourceSample, null, null, null, sample, null,
                null, null, null, null, null);
        }

        //◆ A gap against the per-run resource obligation: an observed shortfall of the evidence every run owes.
        internal static RecordedEvidence ResourceGap(long sequence, string identity)
        {
            EvidenceObligation obligation = new EvidenceObligation(EvidenceSourceKind.ResourceSeries,
                EvidenceRequirement.Required, null);
            GapFact gap = new GapFact(identity, "resource", EvidenceSourceKind.ResourceSeries, GapKind.Missing,
                "no interval was sampled", null, null,
                new MissingExtent(Observed(sequence), Observed(sequence + 2), "no samples"), obligation, Observed(sequence));
            return new RecordedEvidence(sequence, EvidenceFactKind.Gap, null, null, null, null, gap, null, null,
                null, null, null);
        }

        internal static RecordedEvidence Progress(long sequence, string jobId, JobStanding standing)
        {
            JobProgress progress = new JobProgress(jobId, "attempt-01", standing, null, null, "recorded standing", null,
                Observed(sequence + ObservationOffset));
            return new RecordedEvidence(sequence, EvidenceFactKind.JobProgress, null, null, null, null, null, null, progress, null, null, null);
        }

        //◆ An accepted artifact: its availability on disk is not a recorded fact, so a rows read reports it Unknown.
        internal static RecordedEvidence Artifact(long sequence, string artifactId, string jobId)
        {
            QualifiedArtifact artifact = new QualifiedArtifact(artifactId, jobId, null, "video/mp4", "mp4-baseline-v1",
                "evidence/" + artifactId + ".mp4", new ContentBinding(1024, "sha-" + artifactId), "source-" + artifactId, Observed(sequence));
            return new RecordedEvidence(sequence, EvidenceFactKind.QualifiedArtifact, null, null, null, null, null, null, null, artifact, null, null);
        }

        //◆ An accepted artifact at an exact relative location with an exact accepted content binding, for a case
        //◆ whose payload is a real file: the recorded address and binding are the file's own, not invented.
        internal static RecordedEvidence ArtifactAt(long sequence, string artifactId, string relativePath,
            ContentBinding content)
        {
            QualifiedArtifact artifact = new QualifiedArtifact(artifactId, "job-" + artifactId, null, "video/mp4",
                "mp4-baseline-v1", relativePath, content, "source-" + artifactId, Observed(sequence));
            return new RecordedEvidence(sequence, EvidenceFactKind.QualifiedArtifact, null, null, null, null, null, null, null, artifact, null, null);
        }

        //◆ One protected window carrying frameCount raw frames. Each frame is one addressable index item, so this
        //◆ single fact is what a page bound has to be able to split.
        internal static RecordedEvidence Window(long sequence, string windowId, int frameCount)
        {
            return WindowOf(sequence, windowId, frameCount, ImmutableArray.Create<MissingExtent>());
        }

        //◆ A window whose own Missing extents record a derived per-window shortage. That shortage is a projection,
        //◆ not an observed source-loss event, so it must yield no trigger row.
        internal static RecordedEvidence WindowWithShortage(long sequence, string windowId, int frameCount)
        {
            return WindowOf(sequence, windowId, frameCount, ImmutableArray.Create(
                new MissingExtent(Observed(sequence), Observed(sequence + 4), "frames were never covered")));
        }

        private static RecordedEvidence WindowOf(long sequence, string windowId, int frameCount, ImmutableArray<MissingExtent> missing)
        {
            List<FrameReference> frames = new List<FrameReference>();
            for (int ordinal = 0; ordinal < frameCount; ordinal++)
            {
                string identity = FrameIdentity(windowId, ordinal);
                frames.Add(new FrameReference(identity, "frames/" + identity + ".jpg",
                    new ContentBinding(2048, "sha-" + identity), null, Observed(sequence), Observed(sequence),
                    FrameRepresentation.Observed, ordinal));
            }
            WindowFact window = new WindowFact(windowId, null, TriggerClass.BlockingFailure, null, "profile-01",
                Observed(sequence), Observed(sequence + 10), false, Observed(sequence + 5),
                ImmutableArray.Create(frames.ToArray()), missing);
            return new RecordedEvidence(sequence, EvidenceFactKind.Window, null, window, null, null, null, null, null, null, null, null);
        }

        //◆ The expected frame row identity, computed here so the assertions do not restate the projection.
        internal static string FrameIdentity(string windowId, int ordinal)
        {
            return windowId + "-f" + ordinal.ToString(CultureInfo.InvariantCulture);
        }

        internal static ReviewFilter Unconstrained()
        {
            return new ReviewFilter(0, 0, default(ImmutableArray<ArtifactRole>), false, null, null,
                default(ImmutableArray<ArtifactAvailability>), default(ImmutableArray<string>),
                default(ImmutableArray<string>), default(ImmutableArray<string>));
        }

        //◆ Constrains availability to Retained, which no recorded fact establishes: every index candidate is
        //◆ materialized, charged and then excluded as an unknown constrained field.
        internal static ReviewFilter RetainedOnly()
        {
            return new ReviewFilter(0, 0, default(ImmutableArray<ArtifactRole>), false, null, null,
                ImmutableArray.Create(ArtifactAvailability.Retained), default(ImmutableArray<string>),
                default(ImmutableArray<string>), default(ImmutableArray<string>));
        }

        //◆ One filter per constrained dimension, so each one's applicable groups can be observed on its own.
        internal static ReviewFilter RolesNamed(ArtifactRole role)
        {
            return new ReviewFilter(0, 0, ImmutableArray.Create(role), false, null, null,
                default(ImmutableArray<ArtifactAvailability>), default(ImmutableArray<string>),
                default(ImmutableArray<string>), default(ImmutableArray<string>));
        }

        internal static ReviewFilter WindowsNamed(string windowId)
        {
            return new ReviewFilter(0, 0, default(ImmutableArray<ArtifactRole>), false, null, null,
                default(ImmutableArray<ArtifactAvailability>), ImmutableArray.Create(windowId),
                default(ImmutableArray<string>), default(ImmutableArray<string>));
        }

        internal static ReviewFilter SessionsNamed(string sessionId)
        {
            return new ReviewFilter(0, 0, default(ImmutableArray<ArtifactRole>), false, null, null,
                default(ImmutableArray<ArtifactAvailability>), default(ImmutableArray<string>),
                default(ImmutableArray<string>), ImmutableArray.Create(sessionId));
        }

        internal static ReviewFilter OnlyGaps()
        {
            return new ReviewFilter(0, 0, default(ImmutableArray<ArtifactRole>), true, null, null,
                default(ImmutableArray<ArtifactAvailability>), default(ImmutableArray<string>),
                default(ImmutableArray<string>), default(ImmutableArray<string>));
        }

        //◆ Names one derived trigger view identity, so a trigger filter that were silently ignored would show.
        internal static ReviewFilter TriggersNamed(string identity)
        {
            return new ReviewFilter(0, 0, default(ImmutableArray<ArtifactRole>), false, null, null,
                default(ImmutableArray<ArtifactAvailability>), default(ImmutableArray<string>),
                ImmutableArray.Create(identity), default(ImmutableArray<string>));
        }

        //◆ A different filter over the same sources: a continuation formed under one must not bind to the other.
        internal static ReviewFilter VideoOutputOnly()
        {
            return new ReviewFilter(0, 0, ImmutableArray.Create(ArtifactRole.VideoOutput), false, null, null,
                default(ImmutableArray<ArtifactAvailability>), default(ImmutableArray<string>),
                default(ImmutableArray<string>), default(ImmutableArray<string>));
        }
    }
}
