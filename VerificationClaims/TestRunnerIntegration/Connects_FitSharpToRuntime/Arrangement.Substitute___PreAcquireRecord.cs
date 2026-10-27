// ◆ One local zero-command record for a Pair host; accepts only its actual activation and normal-ending facts.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    internal sealed class PreAcquireRecord : IExecutionActivation, IExecutionHistoryRecord, IExecutionRead
    {
        private readonly object _gate = new object();
        private readonly StorageRoot _root;
        private readonly PreAcquireAuthority _authority;
        private ActivationSnapshot _activation;
        private TerminalSnapshot _terminal;
        private CommandRecordingClosure _closure;
        private long _revision;
        private readonly List<LifecycleFact> _facts = new List<LifecycleFact>();
        private readonly Dictionary<string, LifecycleFact> _originals = new Dictionary<string, LifecycleFact>();
        internal readonly List<ActivateRequest> Activations = new List<ActivateRequest>();
        internal readonly ExecutionBinding Binding;
        internal TerminalSnapshot Terminal { get { lock (_gate) return _terminal; } }

        internal PreAcquireRecord(StorageRoot root, string invocation, PreAcquireAuthority authority)
        { _root = root; _authority = authority; Binding = BindInvocation(invocation); }

        public ExecutionBinding BindInvocation(string invocationId)
        {
            return new ExecutionBinding(_root, ValueDigest.Of(ImmutableArray.Create("execution", invocationId)), ValueDigest.Of(ImmutableArray.Create("activation", invocationId)));
        }

        public ActivateResult Activate(ActivateRequest request, CancellationToken cancellation)
        {
            CutEnd end = PreAcquireCase.End(request.Cut, cancellation);
            if (end != CutEnd.None) return new ActivateResult(end == CutEnd.Expired ? ActivateStatus.Expired : ActivateStatus.Cancelled, null, RefusalExplanation.None);
            PreAcquireCase.Require(_authority.Active(request.Grant) && PreAcquireCase.Same(Binding, request.Grant.Binding), "activation requires own live grant");
            lock (_gate)
            {
                if (_activation != null)
                {
                    bool exact = _activation.InvocationId == request.InvocationId && _activation.LiveEpoch == request.Grant.Epoch
                        && ReferenceEquals(_activation.Settings, request.Settings) && ReferenceEquals(_activation.Policy, request.Policy)
                        && ReferenceEquals(_activation.Deadline, request.Deadline) && ReferenceEquals(_activation.Activated, request.Observed)
                        && ReferenceEquals(_activation.ExternalReferences, request.ExternalReferences);
                    PreAcquireCase.Require(exact, "conflicting local activation retry");
                    return new ActivateResult(ActivateStatus.Existing, _activation, RefusalExplanation.None);
                }
                Activations.Add(request);
                _activation = new ActivationSnapshot(Binding, request.InvocationId, request.ExternalReferences, request.Settings, request.Policy, request.Deadline, request.Observed, ++_revision, "pair-activation", request.Grant.Epoch);
                return new ActivateResult(ActivateStatus.Accepted, _activation, RefusalExplanation.None);
            }
        }

        public LifecycleAnswer RecordLifecycle(LifecycleRequest request, CancellationToken cancellation)
        {
            CutEnd end = PreAcquireCase.End(request.Cut, cancellation);
            if (end != CutEnd.None) return new LifecycleAnswer(end == CutEnd.Expired ? LifecycleStatus.Expired : LifecycleStatus.Cancelled, null, null, 0, RefusalExplanation.None);
            PreAcquireCase.Require(_authority.Active(request.Grant), "record after grant release");
            lock (_gate)
            {
                PreAcquireCase.Require(_activation != null, "lifecycle before activation");
                LifecycleFact f = request.Fact;
                if (_originals.TryGetValue(f.Identity, out LifecycleFact original))
                {
                    PreAcquireCase.Require(ReferenceEquals(original, f), "conflicting repeated local fact");
                    return new LifecycleAnswer(LifecycleStatus.ExistingFact, _facts.Single(x => x.Identity == f.Identity), _terminal, _revision, RefusalExplanation.None);
                }
                PreAcquireCase.Require(f.Kind == LifecycleFactKind.NormalEnd || f.Kind == LifecycleFactKind.Cleanup || f.Kind == LifecycleFactKind.TerminalDelivery, "unarranged lifecycle fact " + f.Kind);
                bool elected = _terminal == null;
                PreAcquireCase.Require(!elected || f.Kind == LifecycleFactKind.NormalEnd, "only zero-command NormalEnd elects here");
                long revision = ++_revision;
                var committed = new LifecycleFact(f.Identity, f.Kind, f.Boundary, f.Observation, f.Effect, f.Delivery, f.ParticipantId, f.Participant, f.Command, f.Observed, f.Source, f.OwnClosureBegan, f.ClosureScope, f.ClosureTarget, f.Session, f.AuthorityEnd, revision);
                _facts.Add(committed); _originals.Add(f.Identity, f);
                if (elected) _terminal = new TerminalSnapshot("terminal-" + Binding.ExecutionId, TerminalOutcome.Succeeded, 0, revision, f.Observed, new TerminalBasis(BasisKind.Lifecycle, f.Identity));
                return new LifecycleAnswer(elected ? LifecycleStatus.Accepted : LifecycleStatus.AppendedAfterTerminal, committed, _terminal, revision, RefusalExplanation.None);
            }
        }

        public CloseRecordingAnswer CloseCommandRecording(CloseRecordingRequest request, CancellationToken cancellation)
        {
            CutEnd end = PreAcquireCase.End(request.Cut, cancellation);
            if (end != CutEnd.None) return new CloseRecordingAnswer(end == CutEnd.Expired ? CloseRecordingStatus.Expired : CloseRecordingStatus.Cancelled, null);
            PreAcquireCase.Require(_authority.Active(request.Grant), "close after grant release");
            lock (_gate)
            {
                PreAcquireCase.Require(_terminal != null, "close before terminal");
                if (_closure == null) _closure = new CommandRecordingClosure(++_revision, request.Observed);
                return new CloseRecordingAnswer(CloseRecordingStatus.Closed, _closure);
            }
        }

        internal ExecutionSnapshot Snapshot()
        { lock (_gate) return new ExecutionSnapshot(_activation, _revision, ImmutableArray<CommandFact>.Empty, _facts.ToImmutableArray(), _terminal, _closure); }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            CutEnd end = PreAcquireCase.End(request.Cut, cancellation);
            if (end != CutEnd.None) return new ReadExecutionResult(end == CutEnd.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Cancelled, null, ReadUnavailableReason.None, RefusalExplanation.None);
            PreAcquireCase.Require(PreAcquireCase.Same(request.Binding, Binding), "unsupported foreign local record read");
            ExecutionSnapshot snapshot = Snapshot();
            return new ReadExecutionResult(snapshot.Activation == null ? ReadExecutionStatus.Absent : ReadExecutionStatus.Found, snapshot.Activation == null ? null : snapshot, ReadUnavailableReason.None, RefusalExplanation.None);
        }

        public AdmitResult AdmitCommand(AdmitRequest request, CancellationToken cancellation) { throw new InvalidOperationException("no authored rows in this Pair"); }
        public ResultAnswer RecordCommandResult(ResultRequest request, CancellationToken cancellation) { throw new InvalidOperationException("no authored results in this Pair"); }
        public UncertaintyAnswer RecordCommandUncertainty(UncertaintyRequest request, CancellationToken cancellation) { throw new InvalidOperationException("no authored uncertainty in this Pair"); }
    }
}
