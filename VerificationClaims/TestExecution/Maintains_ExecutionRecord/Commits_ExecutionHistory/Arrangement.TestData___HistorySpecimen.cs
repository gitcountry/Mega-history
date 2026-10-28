// ◆ Closed history values for the unit's own tests: a record with every field populated by distinct edge values, a
//   sparse one, and plain activations.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] every distinct field gets a value no other field shares, so a codec that drops, swaps or defaults a
    //   field changes the flattened view. Text covers null versus empty, embedded NUL and unpaired surrogates; numbers
    //   cover the 64-bit extremes and negative ticks.
    internal static class HistorySpecimen
    {
        internal const string HighSurrogateAlone = "a\uD800b";
        internal const string LowSurrogateAlone = "\uDC00";
        internal const string EmbeddedNul = "x\u0000y";

        internal static ExecutionBinding Binding(string root, string executionId)
        {
            return new ExecutionBinding(new StorageRoot(root), executionId, "act-" + executionId);
        }

        internal static WriterGrant Grant(ExecutionBinding binding, long epoch)
        {
            return new WriterGrant(binding, "holder-1", epoch, "fence-" + epoch, GrantPurpose.Live);
        }

        internal static ObservationTime Time(int seed)
        {
            DateTimeOffset before = new DateTimeOffset(2026, 10, 24, 1, 2, 3, TimeSpan.FromMinutes(330)).AddTicks(seed);
            return new ObservationTime("boot-" + seed, seed % 2 == 0, long.MaxValue - seed, long.MinValue + seed, (Disposition)(seed % 3), before, before.AddTicks(7919 + seed).ToOffset(TimeSpan.FromHours(-11)), (TimeShape)(seed % 2), TimeSpan.FromTicks(-seed - 1));
        }

        // [Constraint] a plain activation: its meaning digest and live epoch distinguish retries from conflicts.
        internal static ActivationSnapshot Activation(ExecutionBinding binding, string meaningDigest, long liveEpoch)
        {
            return new ActivationSnapshot(binding, "invocation-" + binding.ExecutionId, new ExternalReferences("run-1", null, ""), new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false),
                new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None), new DeadlineCoordinates(123456789, "boot-a", TimeSpan.FromMinutes(20)), Time(1), 0, meaningDigest, liveEpoch);
        }

        // [Constraint] the revision count of FullDeltas: the activation, three commands, three lifecycle facts and
        //   the closure.
        internal const long FullRevision = 8;

        // [Constraint] a record this writer can encode, each stage carrying only its own payload: a Completed command
        //   keeps the rich result with its issuance, an Uncertain one keeps its own rich observations and no result,
        //   and a sparse read-only Completed one keeps a result of null and missing values. The Completed command's
        //   nonzero Uncertainty is codec field coverage only; the rules complete no command after an uncertainty, so
        //   a Completed fact they produce has Uncertainty None.
        internal static HistoryRecord Full(ExecutionBinding binding, long revision)
        {
            var completed = new CommandFact(RichAdmission(binding), CommandStage.Completed, RichIssuance(), RichResult(), UncertaintyKind.DeliveryUnconfirmed, null, ContinuationKind.Stop, int.MinValue, long.MaxValue - 11);
            var meaning = new ProtectedCommandMeaning("uncertain-" + LowSurrogateAlone, 5003, CommandIntent.EnterText, "type", "#field", "group-2", "session-2", "input-digest-2", WaitIntent.NotAWait, null,
                default(ImmutableArray<string>), null, TimeSpan.FromTicks(5004), "", BrowserReadSelection.None);
            var uncertain = new CommandFact(new CommandAdmission(new CommandReference(binding.ExecutionId, "admission-2", long.MaxValue - 17), meaning, EffectiveClassification.Blocking, Time(13), long.MaxValue - 18),
                CommandStage.Uncertain, new EffectIssuance("attempt-2", EffectReason.First, null, long.MaxValue - 19), null, UncertaintyKind.ProviderLost, FactObservations(), ContinuationKind.Continue, 7, long.MaxValue - 20);
            var sparse = new CommandFact(SparseAdmission(), CommandStage.Completed, null, SparseResult(), UncertaintyKind.None, null, ContinuationKind.Continue, 0, 0);
            return Record(binding, revision, ImmutableArray.Create(completed, uncertain, sparse));
        }

        // [Constraint] the record the version 2 writer was given (Version2HistoryLog), the value that log decodes to.
        //   Its two commands are tuples their stage does not carry (an Uncertain one and an Admitted one, each with a
        //   result): kept only to compare that old log's decoding, never valid input to this writer.
        internal static HistoryRecord Version2(ExecutionBinding binding)
        {
            var full = new CommandFact(RichAdmission(binding, true), CommandStage.Uncertain, RichIssuance(), RichResult(), UncertaintyKind.ProviderLost, null, ContinuationKind.Stop, int.MinValue, long.MaxValue - 11);
            var sparse = new CommandFact(SparseAdmission(), CommandStage.Admitted, null, SparseResult(), UncertaintyKind.None, null, ContinuationKind.Continue, 0, 0);
            return Record(binding, 7, ImmutableArray.Create(full, sparse));
        }

        // [Constraint] the Uncertain fact's own observations, every value distinct from the rich result's: a missing
        //   details array beside observed-empty diagnostics, a null poll element, negative ticks and an unpaired
        //   surrogate.
        internal static CommandObservations FactObservations()
        {
            return new CommandObservations("fact-code-" + HighSurrogateAlone, default(ImmutableArray<CommandDetail>), ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotCollected,
                ImmutableArray.Create(new ResultPoll(-3, true, Time(15)), null), new ObservedSession("", -4), Time(16), false, true, TimeSpan.FromTicks(long.MinValue + 17), null);
        }

        // [Constraint] the deltas that build Full(binding, FullRevision) revision by revision: the activation, each
        //   command, each lifecycle fact (the last with the terminal), then the closure.
        internal static HistoryDelta[] FullDeltas(ExecutionBinding binding) { return Deltas(Full(binding, FullRevision)); }

        // [Constraint] the deltas the version 2 writer was given for Version2HistoryLog, in the same order.
        internal static HistoryDelta[] Version2Deltas(ExecutionBinding binding) { return Deltas(Version2(binding)); }

        private static HistoryDelta[] Deltas(HistoryRecord full)
        {
            var deltas = new List<HistoryDelta> { new HistoryDelta(full.Activation, null, 0, null, null, null) };
            for (int i = 0; i < full.Commands.Length; i++) deltas.Add(new HistoryDelta(null, full.Commands[i], i == 0 ? full.CommandHighWater : 0, null, null, null));
            deltas.Add(new HistoryDelta(null, null, 0, full.Events[0], null, null));
            deltas.Add(new HistoryDelta(null, null, 0, full.Events[1], null, null));
            deltas.Add(new HistoryDelta(null, null, 0, full.Events[2], full.Terminal, null));
            deltas.Add(new HistoryDelta(null, null, 0, null, null, full.RecordingClosure));
            return deltas.ToArray();
        }

        private static HistoryRecord Record(ExecutionBinding binding, long revision, ImmutableArray<CommandFact> commands)
        {
            var terms = new PolicyTerms("schema-" + EmbeddedNul,
                ImmutableArray.Create(new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.ExecutionTimeout), null, new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null)),
                new CaptureTerms(TimeSpan.FromTicks(1001), 1002, 1003, 1004, 1005L << 33, TimeSpan.FromTicks(1006), TimeSpan.FromTicks(1007), 1008, 1009, 1010, 1011L << 34, 1012L << 35, TimeSpan.FromTicks(1013), 1014),
                new VideoSpecification(2001, 2002, 2003, 2004, 2005L << 36, 2006, 2007L << 37, 2008),
                new AdmissionTerms(3001, 3002, LowSurrogateAlone, TimeSpan.FromTicks(-3004)));
            var activation = new ActivationSnapshot(binding, HighSurrogateAlone, new ExternalReferences("", null, "attempt-" + LowSurrogateAlone),
                new LifecycleSettings(TimeSpan.FromTicks(4001), true, -4003, true), new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "digest-" + HighSurrogateAlone, terms, InvalidSettingsReason.OldFormat),
                new DeadlineCoordinates(long.MinValue, "", TimeSpan.MaxValue), Time(2), long.MaxValue - 5, "meaning-full", long.MaxValue);
            var events = ImmutableArray.Create(
                Fact("fact-none", OwnClosureScope.None, null, null, 9001, null, null),
                Fact("fact-session", OwnClosureScope.Session, new ObservedSession("session-1", 3), Time(9), 9002, new ParticipantIdentity(-9003, new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromMinutes(-150)).AddTicks(9004), "BrowserMember"), new ObservedSession("session-2" + EmbeddedNul, 4)),
                Fact("fact-execution", OwnClosureScope.Execution, null, Time(10), long.MaxValue - 12, null, new ObservedSession(LowSurrogateAlone, int.MaxValue)));
            var terminal = new TerminalSnapshot("terminal-1", TerminalOutcome.Interrupted, long.MaxValue - 13, long.MaxValue - 14, Time(11), new TerminalBasis(BasisKind.Lifecycle, "fact-session"));
            return new HistoryRecord(binding, revision, activation, commands, long.MaxValue - 15, events, terminal, new CommandRecordingClosure(long.MaxValue - 16, Time(12)));
        }

        private static CommandAdmission RichAdmission(ExecutionBinding binding, bool historical = false)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + EmbeddedNul, 5001, CommandIntent.VerifyCollection, "verify", null, "", "session-1", "input-digest", WaitIntent.Verification, "page-1",
                ImmutableArray.Create("field-a", null, "", HighSurrogateAlone), "row-key", TimeSpan.FromTicks(5002), "timeout-source", historical ? null : new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "row-key", ImmutableArray.Create("Column")));
            return new CommandAdmission(new CommandReference(binding.ExecutionId, "admission-1", long.MaxValue - 7), meaning, EffectiveClassification.ContinuationPermitted, Time(8), long.MaxValue - 9);
        }

        private static EffectIssuance RichIssuance() { return new EffectIssuance("attempt-1", EffectReason.ProvenIdempotent, "justified-" + EmbeddedNul, long.MaxValue - 10); }

        // [Constraint] a result whose observations fill every array with a null element beside real ones.
        private static ObjectiveResult RichResult()
        {
            var cells = ImmutableArray.Create(new ComparisonCell(6001, "column", "expected", Disposition.Absent, null, "matcher", true), null);
            var details = ImmutableArray.Create(new CommandDetail("detail-1", null, "stage-1", Disposition.Unavailable, Time(3), cells), new CommandDetail("detail-2", "detail-1", "", Disposition.Observed, null, default(ImmutableArray<ComparisonCell>)), null);
            var diagnostics = ImmutableArray.Create(new ResultDiagnostic("console", "message-" + LowSurrogateAlone, 7001, Time(4)), null);
            var polls = ImmutableArray.Create(new ResultPoll(0, false, Time(5)), new ResultPoll(int.MaxValue, true, null), null);
            return new ObjectiveResult(ObjectiveResultKind.Unobservable, new CommandObservations("provider-code", details, diagnostics, DiagnosticsCollection.Interrupted, polls, new ObservedSession("session-1", 2), Time(6), true, false, TimeSpan.FromTicks(-8001), Time(7)));
        }

        private static CommandAdmission SparseAdmission() { return new CommandAdmission(new CommandReference(null, "", 0), null, EffectiveClassification.Neutral, null, -1); }

        // [Constraint] nulls and missing arrays wherever the shapes allow them, and a measured zero Elapsed.
        private static ObjectiveResult SparseResult()
        {
            return new ObjectiveResult(ObjectiveResultKind.WaitExpired, new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, default(ImmutableArray<ResultDiagnostic>), DiagnosticsCollection.NotCollected, default(ImmutableArray<ResultPoll>), null, null, false, true, TimeSpan.Zero, null));
        }

        // [Constraint] the chunk frames of revisions 1..n of the given deltas, chained from genesis, and the head they
        //   end at.
        internal static byte[] Chain(ExecutionBinding binding, HistoryDelta[] deltas, out HistoryHead head)
        {
            var log = new System.IO.MemoryStream();
            string previous = HistoryFormat.GenesisDigest;
            for (int i = 0; i < deltas.Length; i++)
            {
                byte[] chunks = HistoryFormat.EncodeRevision(binding, i + 1, deltas[i], previous);
                previous = HistoryFormat.InspectChunks(chunks, i + 1, previous).TailDigest;
                log.Write(chunks, 0, chunks.Length);
            }
            head = new HistoryHead(deltas.Length, log.Length, previous);
            return log.ToArray();
        }

        internal static HistoryDelta ActivationDelta(ExecutionBinding binding, string meaningDigest)
        {
            ActivationSnapshot plain = Activation(binding, meaningDigest, 7);
            return new HistoryDelta(new ActivationSnapshot(binding, plain.InvocationId, plain.ExternalReferences, plain.Settings, plain.Policy, plain.Deadline, plain.Activated, 1, meaningDigest, 7), null, 0, null, null, null);
        }

        // [Constraint] a lifecycle fact delta whose identity text has the given length, to size a revision exactly.
        internal static HistoryDelta FactDelta(string identity, long revision)
        {
            return new HistoryDelta(null, null, 0, new LifecycleFact(identity, LifecycleFactKind.Cleanup, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.Observed, TerminalDeliveryStanding.None, null, null, null, Time(30), null, null, OwnClosureScope.Execution, null, null, null, revision), null, null);
        }

        private static LifecycleFact Fact(string identity, OwnClosureScope scope, ObservedSession target, ObservationTime closureBegan, long revision, ParticipantIdentity participant, ObservedSession session)
        {
            return new LifecycleFact(identity, LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.LiveAuthorityEnded, ObservedEffect.Unknown, TerminalDeliveryStanding.Undeliverable,
                "participant-" + identity, participant, new CommandReference("exec", identity, revision - 1), Time((int)(revision % 1000) + 20), closureBegan == null ? null : Time((int)(revision % 1000) + 40), closureBegan, scope, target,
                session, new LiveAuthorityEnd(revision - 2, revision - 3), revision);
        }
    }
}
