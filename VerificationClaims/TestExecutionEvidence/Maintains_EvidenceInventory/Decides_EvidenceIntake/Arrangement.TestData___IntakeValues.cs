// ◆ Closed intake values: frozen terms, producers, occurrences, uses, recorded items and gaps for the intake cases.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    internal static class IntakeValues
    {
        internal const string ExecutionId = "exec-1";
        internal const string Sha = "aa11";
        internal const string OtherSha = "bb22";
        internal const long Length = 100;

        internal static ObservationTime Time(long tick)
        {
            DateTimeOffset utc = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
            return new ObservationTime("boot-1", true, tick, tick, Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal static ProducerRef Producer(long generation = 1, string id = "capture", string execution = ExecutionId)
        {
            return new ProducerRef(execution, id, EvidenceSourceKind.BrowserFrames, generation);
        }

        // [Constraint] the frozen obligations: BlockingFailure footage Required, ContinuedFailure footage Optional, a
        //   per-run Required still and a BlockingFailure Optional still; no obligation for ExecutionTimeout.
        internal static PolicyTerms Terms(int maxWindows = 8, int maxExecutionFrames = 4096, long evidenceByteBound = 805306368, long reserve = 2097152, long maxJpegBytes = 196608)
        {
            ImmutableArray<EvidenceObligation> obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.ContinuedFailure),
                new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required, null),
                new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, TriggerClass.BlockingFailure));
            CaptureTerms capture = new CaptureTerms(TimeSpan.FromMilliseconds(250), 960, 600, 55, maxJpegBytes, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90),
                404, maxWindows, maxExecutionFrames, evidenceByteBound, reserve, TimeSpan.FromSeconds(1), 64);
            VideoSpecification video = new VideoSpecification(960, 600, 4, 700000, 100663296, 60, 11796480, 16);
            return new PolicyTerms("1", obligations, capture, video, new AdmissionTerms(50, 90, "machine", TimeSpan.FromMinutes(1)));
        }

        internal static SourceOccurrence Occurrence(string id = "frame-1", long tick = 10, bool held = false, string sha = Sha, long length = Length, string session = "s-1")
        {
            return new SourceOccurrence(id, new ObservedSession(session, 1), Time(tick), held, new ContentBinding(length, sha));
        }

        internal static CommandReference Command(long sequence = 3) { return new CommandReference(ExecutionId, "adm-" + sequence, sequence); }

        // [Constraint] the requested requirement is deliberately the opposite of the frozen one, so a rule that trusts
        //   it is seen.
        internal static ItemUse Window(string windowId = "w-1", TriggerClass triggerClass = TriggerClass.BlockingFailure)
        {
            return new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Optional, Command(), windowId, triggerClass);
        }

        internal static ItemUse Still(TriggerClass? triggerClass = null, long command = 3, string windowId = "")
        {
            return new ItemUse(ItemRole.AdmittedStill, EvidenceRequirement.Optional, Command(command), windowId, triggerClass);
        }

        internal static CandidateRequest Candidate(SourceOccurrence occurrence, ItemUse use, ProducerRef producer = null, CandidateKind kind = CandidateKind.Jpeg)
        {
            return new CandidateRequest(null, producer ?? Producer(), ImmutableArray.Create(new byte[] { 1, 2, 3 }), kind, occurrence, use, default(Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut));
        }

        internal static QualifiedRepresentation Qualified(long length = Length, string sha = Sha, RepresentationKind kind = RepresentationKind.Jpeg)
        {
            return new QualifiedRepresentation(kind, length, sha, 960, 600, "rule-under-test");
        }

        internal static ProducerSummary Registered(ProducerRef producer = null)
        {
            return new ProducerSummary(producer ?? Producer(), ProducerStanding.Registered, null);
        }

        internal static ProducerSummary Retired(ProducerRef producer = null, Mega.TestExecution.Enforces_SingleExecutionWriter.GrantPurpose by = Mega.TestExecution.Enforces_SingleExecutionWriter.GrantPurpose.Live)
        {
            return new ProducerSummary(producer ?? Producer(), ProducerStanding.Retired, by);
        }

        internal static ItemSummary Item(string itemId, SourceOccurrence occurrence, ImmutableArray<ItemUse> uses, bool marked = false, bool deleted = false, ProducerRef producer = null)
        {
            EvidenceReference reference = new EvidenceReference(ExecutionId, itemId, 2, itemId + "-r2", occurrence.Binding.Length, occurrence.Binding.Sha256);
            return new ItemSummary(reference, producer ?? Producer(), occurrence, uses, marked, deleted);
        }

        internal static ItemUse Owned(ItemUse use, EvidenceRequirement requirement)
        {
            return new ItemUse(use.Role, requirement, use.Command, use.WindowId, use.TriggerClass);
        }

        internal static IntakeView View(ImmutableArray<ProducerSummary> producers, ImmutableArray<ItemSummary> items = default(ImmutableArray<ItemSummary>),
            long acceptedBytes = 0, int acceptedFrames = 0, bool handoffBound = false, ImmutableArray<EvidenceGap> gaps = default(ImmutableArray<EvidenceGap>), long revision = 5)
        {
            return new IntakeView(ExecutionId, revision, producers, items.IsDefault ? ImmutableArray<ItemSummary>.Empty : items, acceptedBytes, acceptedFrames, handoffBound,
                gaps.IsDefault ? ImmutableArray<EvidenceGap>.Empty : gaps);
        }

        internal static EvidenceGap Gap(string gapId = "gap-1", string diagnostics = "lost", GapKind kind = GapKind.Degraded)
        {
            return new EvidenceGap(gapId, new EvidenceObligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional, null), EvidenceRequirement.Optional, kind,
                "Provider", Time(1), Time(2), diagnostics);
        }
    }
}
