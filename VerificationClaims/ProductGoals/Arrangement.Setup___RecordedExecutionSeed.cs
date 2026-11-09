//◆ Scope: Seeds a real Record course through public offers for the shipping review CLI.
//◆ Best-known arts: public-box composition; owner-driven confirmed close.
//◇ Minimal sufficiency: one small scenario-specific seed; no internal cross-assembly import or second fixture.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.ProductGoals
{
    //◆ Scope:
    //◆   Covers:     Seed persisted input through the public Record box offers.
    //◆   Excludes:   Internal unit factories or cross-assembly test helpers.
    internal sealed class RecordedExecutionSeed
    {
        private static readonly TimeSpan Budget = TimeSpan.FromMinutes(2);
        private readonly TimeProvider time = TimeProvider.System;
        private readonly ExecutionFactsOffer offer;

        internal RecordedExecutionSeed(string dataRoot, string invocationId)
        {
            Root = new StorageRoot(dataRoot);
            Binding = ExecutionIdentity.BindInvocation(Root, invocationId);
            offer = ExecutionFactsBox.Create(time, 1048576L);
        }

        internal StorageRoot Root { get; }
        internal ExecutionBinding Binding { get; }

        internal MonotonicCut Cut() { return new MonotonicCut(time.GetTimestamp(), Budget); }

        internal RecordOpenAnswer Open()
        {
            return offer.Control.Open(Binding, RecordOpenPurpose.Live, Cut(), CancellationToken.None);
        }

        internal FactWriteAnswer Activate(ExternalReferences external = null)
        {
            return offer.Commands.Activate(Activation(external), Cut(), CancellationToken.None);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Record one admitted command with non-ASCII and lone-surrogate fields, then its failed result.
        //◇   Because:    Review gets independent raw-text and human failure input without an invented extreme row
        //◇               coordinate.
        internal CommandReference AdmitAndFail(string admissionId, string originalCommand, string originalTarget,
            long tick)
        {
            CommandReference reference = new CommandReference(Binding.ExecutionId, admissionId, 1L);
            ProtectedCommandMeaning meaning = new ProtectedCommandMeaning(admissionId, 1,
                CommandIntent.VerifyProperty, originalCommand, originalTarget, "group-seed", "session-seed",
                "input-digest-seed", WaitIntent.Verification, "page-seed", ImmutableArray<string>.Empty, null,
                TimeSpan.FromSeconds(30), "authored", BrowserReadSelection.None);
            CommandAdmission admission = new CommandAdmission(reference, meaning,
                EffectiveClassification.ContinuationPermitted, Observed(tick), 1L);
            offer.Commands.Admit(admission, Cut(), CancellationToken.None);
            CommandObservations observations = new CommandObservations("provider-seed",
                ImmutableArray<CommandDetail>.Empty,
                ImmutableArray.Create(new ResultDiagnostic("timeout", "verification never satisfied", 0,
                    Observed(tick + 10))),
                DiagnosticsCollection.Observed, ImmutableArray<ResultPoll>.Empty, null, Observed(tick + 1), true,
                true, TimeSpan.FromSeconds(5), Observed(tick + 11));
            ObjectiveResult result = new ObjectiveResult(ObjectiveResultKind.Failed, observations);
            offer.Commands.RecordResult(reference, null, result, ContinuationKind.Continue, 0, null, Cut(),
                CancellationToken.None);
            return reference;
        }

        //◆ Scope:
        //◆   Covers:     One real admitted/issued/Uncertain/Result sequence for the same reference and attempt.
        //◆   Excludes:   Judging Review's projection or rerunning the Record owner's retention proof.
        internal CommandReference AdmitIssueUncertainThenResult(string admissionId, string attemptId, long tick)
        {
            CommandReference reference = new CommandReference(Binding.ExecutionId, admissionId, 1L);
            ProtectedCommandMeaning meaning = new ProtectedCommandMeaning(admissionId, 1,
                CommandIntent.VerifyProperty, "phase command", "phase target", "group-seed", "session-seed",
                "input-digest-seed", WaitIntent.Verification, "page-seed", ImmutableArray<string>.Empty, null,
                TimeSpan.FromSeconds(30), "authored", BrowserReadSelection.None);
            CommandAdmission admission = new CommandAdmission(reference, meaning,
                EffectiveClassification.ContinuationPermitted, Observed(tick), 1L);
            offer.Commands.Admit(admission, Cut(), CancellationToken.None);
            OperationBinding operation = new OperationBinding(Binding, CommandIntent.VerifyProperty,
                "session-seed", "phase target", "input-digest-seed");
            offer.Commands.Issue(reference, operation, attemptId, EffectReason.First, "first", Cut(),
                CancellationToken.None);
            CommandObservations lost = new CommandObservations("provider-seed", ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.Observed,
                ImmutableArray<ResultPoll>.Empty, null, Observed(tick + 1), false, false, TimeSpan.FromSeconds(5),
                Observed(tick + 2));
            offer.Commands.RecordUncertainty(reference, attemptId, UncertaintyKind.CompletionUnobserved, lost,
                ContinuationKind.Continue, 0, null, Cut(), CancellationToken.None);
            CommandObservations observedResult = new CommandObservations("provider-seed",
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                DiagnosticsCollection.Observed, ImmutableArray<ResultPoll>.Empty, null, Observed(tick + 3), true,
                true, TimeSpan.FromSeconds(5), Observed(tick + 4));
            ObjectiveResult settled = new ObjectiveResult(ObjectiveResultKind.Succeeded, observedResult);
            offer.Commands.RecordResult(reference, attemptId, settled, ContinuationKind.Continue, 0, null, Cut(),
                CancellationToken.None);
            return reference;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Place a cumulative loss over 2^53 on Evidence's own sequence space.
        //◇   Because:    A long-running byte count can reach that magnitude. This independently checks exact text and
        //◇               preservation of the Evidence stream.
        internal FactWriteAnswer SessionDiagnosticsLossy(long tick)
        {
            UnassignedDiagnostics diagnostics = new UnassignedDiagnostics("diag-lossy",
                new ObservedSession("session-seed", 1),
                ImmutableArray.Create(new ResultDiagnostic("console", "asynchronous console text", 0,
                    Observed(tick))),
                DiagnosticsCollection.Observed, 500L, 37L, 9007199254740993L, false, 2, Observed(tick));
            return offer.Capture.RecordSessionDiagnostics(diagnostics, Cut(), CancellationToken.None);
        }

        internal FactWriteAnswer SessionDiagnosticsClean(long tick)
        {
            return SessionDiagnosticsClean("diag-clean", null, tick);
        }

        internal FactWriteAnswer SessionDiagnosticsClean(string identity, ObservedSession session, long tick)
        {
            UnassignedDiagnostics diagnostics = new UnassignedDiagnostics(identity, session,
                ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.Observed, 0L, 0L, 0L, true, 0,
                Observed(tick));
            return offer.Capture.RecordSessionDiagnostics(diagnostics, Cut(), CancellationToken.None);
        }

        //◆ Scope:
        //◆   Covers:     Write still bytes to the real relative path and use public Record acceptance with a binding
        //◆               over those bytes. Keep the still's artifact ID and null JobId.
        //◆   Excludes:   A real native JPEG qualifier. This is accepted prequalified input.
        internal FactWriteAnswer DefineArtifact(string artifactId, string relativePath, byte[] bytes,
            out QualifiedArtifact artifact)
        {
            string folder = Path.Combine(Root.Identity, Binding.ExecutionId.ToLowerInvariant());
            string full = Path.Combine(folder, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, bytes);
            string sha256;
            using (var sha = new SHA256Managed()) { sha256 = Hex(sha.ComputeHash(bytes)); }
            ContentBinding content = new ContentBinding(bytes.Length, sha256);
            //◇ CiteReliedOnFact:
            //◇   Source:     The production JPEG decoded-format constant and a representative still rule.
            //◇   Fact:       The seed supplies jpeg and a plausible rule without claiming the native qualifier ran.
            artifact = new QualifiedArtifact(artifactId, null, null, "jpeg", "jpeg-baseline-admitted-still",
                relativePath, content, "source-digest-seed", Observed(80000000L));
            return offer.Work.RecordArtifact(artifact, Cut(), CancellationToken.None);
        }

        internal FactWriteAnswer RecordLifecycle(LifecycleFact fact)
        {
            return offer.Commands.RecordLifecycle(fact, null, Cut(), CancellationToken.None);
        }

        //◆ Scope:
        //◆   Covers:     Append the exact caller-supplied ResourceSample and observation through public Evidence.
        //◆   Excludes:   Asserting scenario truth or fabricating a SourceTick for an unknown source.
        internal FactWriteAnswer RecordSample(ResourceSample sample)
        {
            return offer.Capture.RecordSample(sample, Cut(), CancellationToken.None);
        }

        internal FactWriteAnswer RecordGap(GapFact gap)
        {
            return offer.Capture.RecordGap(gap, Cut(), CancellationToken.None);
        }

        internal FactWriteAnswer RecordLifecycle(LifecycleFact fact, TerminalProposal terminal)
        {
            return offer.Commands.RecordLifecycle(fact, terminal, Cut(), CancellationToken.None);
        }

        internal FactWriteAnswer CloseRecording(RecordingClosure closure)
        {
            return offer.Commands.CloseRecording(closure, Cut(), CancellationToken.None);
        }

        internal SourceRead ReadSources()
        {
            return offer.Read.ReadSources(Root, Binding, Cut(), CancellationToken.None);
        }

        //◆ Scope:
        //◆   Covers:     Seal over exactly the extent the caller supplies, through the owner's public port.
        //◆   Excludes:   Any judgement of that extent. The record's own prerequisites decide.
        internal FactWriteAnswer Finalize(FinalizedFact finalized)
        {
            return offer.Work.Finalize(finalized, Cut(), CancellationToken.None);
        }

        //◆ Invariant:    Reads every command row in appended order through the record's own reader and
        //◆               observes its release. A reader this seed cannot release is its own fault, never a
        //◆               silent empty answer.
        internal List<RecordedCommand> CommandRows()
        {
            SourceRead sources = ReadSources();
            var rows = new List<RecordedCommand>();
            if (sources.Status != RecordReadStatus.Read || sources.Commands == null) return rows;
            ICommandFactReader reader;
            if (offer.Read.OpenCommands(Root, sources.Commands, out reader, Cut(), CancellationToken.None)
                != RecordReadStatus.Read || reader == null)
                return rows;
            try
            {
                while (true)
                {
                    CommandPage page = reader.ReadNext(1, sources.Commands.End, Cut(), CancellationToken.None);
                    if (page == null || page.Facts.IsDefault) break;
                    for (int at = 0; at < page.Facts.Length; at++)
                        if (page.Facts[at] != null) rows.Add(page.Facts[at]);
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                ReaderCloseAnswer released = reader.Close(Cut(), CancellationToken.None);
                if (released.Status != ReaderCloseStatus.Retired)
                    throw new InvalidOperationException("this seed's commands reader was not released: "
                        + released.Status);
            }
            return rows;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Probe the origin's own writer-strict exclusion over the current accepted extent.
        //◇   Because:    It is the one read that distinguishes a released origin from a held one.
        internal ReleaseRead ReleasedHandoff()
        {
            SourceRead sources = ReadSources();
            return offer.Read.ReadReleasedHandoff(Binding, sources.Commands, Cut(), CancellationToken.None);
        }

        //◆ Invariant:    The one identity a release observation of this execution may be taken about is the
        //◆               runtime host this seed's own activation records.
        internal ProcessRef Host
        {
            get
            {
                return new ProcessRef(4120, Moment(),
                    new OwnedScope(Binding.ExecutionId, OwnedScopeKind.Execution));
            }
        }

        internal IRecordRead Read { get { return offer.Read; } }

        private static string Hex(byte[] hash)
        {
            const string Digits = "0123456789abcdef";
            char[] text = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                text[2 * i] = Digits[hash[i] >> 4];
                text[2 * i + 1] = Digits[hash[i] & 0xF];
            }
            return new string(text);
        }

        internal RecordCloseAnswer Close()
        {
            return offer.Control.Close(Cut(), CancellationToken.None);
        }

        internal ObservationTime Observed(long tick)
        {
            return new ObservationTime("seed-clock-1", true, tick, tick, Disposition.Observed, Moment(), Moment(),
                TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        private static DateTimeOffset Moment() { return new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero); }

        private ActivationSnapshot Activation(ExternalReferences external)
        {
            ImmutableArray<EvidenceObligation> obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null));
            PolicyTerms terms = new PolicyTerms(EvidenceSettingsSchema.Current, obligations,
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, 400000L, TimeSpan.FromSeconds(10),
                    TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368L, 0L, TimeSpan.FromSeconds(5), 64),
                new VideoSpecification(1280, 720, 4, 1200000, 300000000L),
                new AdmissionTerms(55, 85, "mega-video-seed", TimeSpan.FromSeconds(30)));
            return new ActivationSnapshot(Binding, "invocation-seed",
                external ?? new ExternalReferences("run-seed", "SuiteSeed.ProductGoals", "attempt-1"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, false),
                new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest-seed", terms,
                    InvalidSettingsReason.None),
                new DeadlineCoordinates(880000000L, "seed-clock-1", TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(4120, Moment(), "runtime-host"),
                new ParticipantIdentity(915, Moment(), "runner"),
                Observed(1000000L), 1L, "meaning-seed");
        }
    }
}
