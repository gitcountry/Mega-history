// ◆ A scripted execution record: history writes and the execution read, answering as each case scripts them and
//   keeping every request it received, in order.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] Contract-valid by default: an admission is Accepted with the next sequence (adm-N, revision 10N)
    //   and a classification by intent (a verification ContinuationPermitted, a Neutral wait Neutral, every other line
    //   Blocking); a result is Accepted with no terminal, continuing unless Stops says otherwise; an uncertainty
    //   and a lifecycle fact are Accepted; a read is Unavailable. A case replaces any answer. It never issues, so it
    //   holds no effect authorization. ResultHold, when set, is entered inside RecordCommandResult before it answers.
    //   HonorsToken, when set, makes RecordCommandResult answer Cancelled for a token already cancelled (as the real
    //   committer does) before any scripted answer.
    internal sealed class ScriptedRecord : IExecutionHistoryRecord, IExecutionRead
    {
        private readonly object _gate = new object();
        private readonly CallLog _log;
        private long _sequence;
        internal readonly List<AdmitRequest> Admits = new List<AdmitRequest>();
        internal readonly List<ResultRequest> Results = new List<ResultRequest>();
        internal readonly List<UncertaintyRequest> Uncertainties = new List<UncertaintyRequest>();
        internal readonly List<LifecycleRequest> Lifecycles = new List<LifecycleRequest>();
        internal readonly List<ReadExecutionRequest> Reads = new List<ReadExecutionRequest>();
        internal readonly List<ExecutionReadCursor> ReleasedReads = new List<ExecutionReadCursor>();
        internal Func<AdmitRequest, AdmitResult> OnAdmit;
        internal Func<ResultRequest, ResultAnswer> OnResult;
        internal Func<UncertaintyRequest, UncertaintyAnswer> OnUncertainty;
        internal Func<LifecycleRequest, LifecycleAnswer> OnLifecycle;
        internal Func<ReadExecutionRequest, ReadExecutionResult> OnRead;
        internal Rendezvous ResultHold;
        internal bool HonorsToken;
        private readonly Dictionary<string, EffectiveClassification> _classifications = new Dictionary<string, EffectiveClassification>();

        internal ScriptedRecord(CallLog log)
        {
            _log = log;
        }

        internal CommandAdmission LastAdmission { get; private set; }

        public AdmitResult AdmitCommand(AdmitRequest request, CancellationToken cancellation)
        {
            AdmitResult answer;
            lock (_gate)
            {
                Admits.Add(request);
                answer = OnAdmit != null ? OnAdmit(request) : Accepted(request, ++_sequence);
                if (answer != null && answer.Admission != null)
                {
                    LastAdmission = answer.Admission;
                    _classifications[answer.Admission.Reference.AdmissionId] = answer.Admission.Classification;
                }
            }
            _log.Add("record:admit");
            return answer;
        }

        public ResultAnswer RecordCommandResult(ResultRequest request, CancellationToken cancellation)
        {
            lock (_gate) Results.Add(request);
            _log.Add("record:result");
            if (ResultHold != null) ResultHold.Enter();
            if (HonorsToken && cancellation.IsCancellationRequested) return Status(ResultStatus.Cancelled);
            lock (_gate) return OnResult != null ? OnResult(request) : Receipt(Stops(request) ? ContinuationKind.Stop : ContinuationKind.Continue, null);
        }

        public UncertaintyAnswer RecordCommandUncertainty(UncertaintyRequest request, CancellationToken cancellation)
        {
            lock (_gate) Uncertainties.Add(request);
            _log.Add("record:uncertainty");
            lock (_gate) return OnUncertainty != null ? OnUncertainty(request) : new UncertaintyAnswer(ResultStatus.Accepted, null, RefusalExplanation.None);
        }

        public LifecycleAnswer RecordLifecycle(LifecycleRequest request, CancellationToken cancellation)
        {
            lock (_gate) Lifecycles.Add(request);
            _log.Add("record:lifecycle");
            lock (_gate) return OnLifecycle != null ? OnLifecycle(request) : new LifecycleAnswer(LifecycleStatus.Accepted, request.Fact, null, 50, RefusalExplanation.None);
        }

        public CloseRecordingAnswer CloseCommandRecording(CloseRecordingRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("the line never closes command recording");
        }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            lock (_gate) Reads.Add(request);
            _log.Add("record:read");
            lock (_gate) return OnRead != null ? OnRead(request) : new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.Storage, RefusalExplanation.None);
        }

        public void ReleaseRead(ExecutionReadCursor cursor) { lock (_gate) ReleasedReads.Add(cursor); }

        // [Constraint] the default continuation: a Blocking failure or WaitExpired, and a Neutral failure, stop; every
        //   other result continues. No terminal is elected by default.
        private bool Stops(ResultRequest request)
        {
            EffectiveClassification classification;
            if (request.Command == null || !_classifications.TryGetValue(request.Command.AdmissionId, out classification)) return false;
            ObjectiveResultKind kind = request.Result.Kind;
            if (classification == EffectiveClassification.Blocking) return kind == ObjectiveResultKind.Failed || kind == ObjectiveResultKind.WaitExpired;
            return classification == EffectiveClassification.Neutral && kind == ObjectiveResultKind.Failed;
        }

        internal static AdmitResult Accepted(AdmitRequest request, long sequence)
        {
            var reference = new CommandReference(LineInputs.ExecutionId, "adm-" + sequence, sequence);
            return new AdmitResult(AdmitStatus.Accepted, new CommandAdmission(reference, request.Meaning, ClassificationOf(request.Meaning), request.Started, 10 * sequence), RefusalExplanation.None);
        }

        internal static EffectiveClassification ClassificationOf(ProtectedCommandMeaning meaning)
        {
            if (meaning.Intent == CommandIntent.VerifyProperty || meaning.Intent == CommandIntent.VerifyCollection) return EffectiveClassification.ContinuationPermitted;
            if (meaning.Intent == CommandIntent.WaitCondition) return meaning.WaitIntent == WaitIntent.Neutral ? EffectiveClassification.Neutral : EffectiveClassification.ContinuationPermitted;
            return EffectiveClassification.Blocking;
        }

        internal static ResultAnswer Receipt(ContinuationKind continuation, TerminalSnapshot terminal)
        {
            return new ResultAnswer(ResultStatus.Accepted, new CommandReceipt(null, continuation, terminal != null, terminal, 100), RefusalExplanation.None);
        }

        internal static ResultAnswer Refused(RefusalExplanation refusal)
        {
            return new ResultAnswer(ResultStatus.Refused, null, refusal);
        }

        internal static ResultAnswer Status(ResultStatus status)
        {
            return new ResultAnswer(status, null, RefusalExplanation.None);
        }

        // [Constraint] one closed selection over the scripted command and terminal; no fallback to an all-history
        //   response. A reference that does not name the stored command is established exact selection absence.
        internal static ReadExecutionResult Holding(ReadExecutionRequest request, CommandAdmission admission, CommandStage stage, string attempt)
        {
            EffectIssuance issuance = attempt == null ? null : new EffectIssuance(attempt, EffectReason.First, null, admission.Revision + 1);
            var fact = new CommandFact(admission, stage, issuance, null, UncertaintyKind.None, null, ContinuationKind.Continue, 0, admission.Revision + 1);
            return Selected(request, fact, null);
        }

        internal static ReadExecutionResult Committed(ReadExecutionRequest request, CommandAdmission admission, CommandStage stage, ObjectiveResult result, UncertaintyKind uncertainty, ContinuationKind continuation, TerminalSnapshot terminal)
        {
            var fact = new CommandFact(admission, stage, null, result, uncertainty, null, continuation, 0, admission.Revision + 1);
            return Selected(request, fact, terminal);
        }

        internal static ExecutionHistoryPin Pin(CommandAdmission admission, TerminalSnapshot terminal)
        { return new ExecutionHistoryPin(LineInputs.Binding, Math.Max(admission.Revision + 1, terminal == null ? 0 : terminal.Revision), 256, new string('a', 64)); }

        private static ReadExecutionResult Selected(ReadExecutionRequest request, CommandFact fact, TerminalSnapshot terminal)
        {
            ExecutionHistoryPin pin = Pin(fact.Admission, terminal);
            if (request.Selection.Kind == ExecutionReadKind.Summary)
            {
                var activation = new ActivationSnapshot(LineInputs.Binding, "invocation", new ExternalReferences("run", "test", "attempt"),
                    new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false),
                    new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None),
                    new DeadlineCoordinates(0, "fixture-clock", TimeSpan.FromMinutes(20)), LineInputs.At(0), 1, "meaning", 3);
                return new ReadExecutionResult(new ExecutionReadPage(pin, request.Selection,
                    new ExecutionSummary(activation, terminal, null, 1, fact.Admission.Reference.Sequence, terminal == null ? 0 : 1, null, false)));
            }
            if (request.Selection.Kind != ExecutionReadKind.CommandReference) throw new InvalidOperationException("line requested an unsupported selector");
            CommandReference expected = request.Selection.Reference;
            CommandReference stored = fact.Admission.Reference;
            if (expected == null || expected.Sequence != stored.Sequence || !string.Equals(expected.AdmissionId, stored.AdmissionId)
                || !string.Equals(expected.ExecutionId, stored.ExecutionId, StringComparison.OrdinalIgnoreCase))
                return new ReadExecutionResult(new ExecutionSelectionConclusion(pin, request.Selection, ReadSelectionIssue.None));
            return new ReadExecutionResult(new ExecutionReadPage(pin, request.Selection,
                new CommandReadPage(ImmutableArray.Create(fact), ExecutionPageEnd.Complete, null)));
        }

        internal static ReadExecutionResult Read(ReadExecutionStatus status)
        {
            return new ReadExecutionResult(status, ReadUnavailableReason.None, RefusalExplanation.None);
        }
    }
}
