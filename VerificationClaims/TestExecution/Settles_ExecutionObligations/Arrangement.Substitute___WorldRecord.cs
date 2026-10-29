// ◆ Consumer-local execution-record neighbour over the world's state: history reads, the catalog traversal and the
//   recovery record's writes, each answering by the record's public Contract and journaled.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    internal sealed class WorldRecord : IExecutionRead, IInvocationRead, IExecutionRecoveryRecord
    {
        private readonly ObligationsWorld _world;
        private readonly Dictionary<WorldExecution, Dictionary<long, HistoryPrefix>> _prefixes = new Dictionary<WorldExecution, Dictionary<long, HistoryPrefix>>();
        private readonly Dictionary<string, HistoryRead> _reads = new Dictionary<string, HistoryRead>();

        internal WorldRecord(ObligationsWorld world) { _world = world; }

        internal int ReadHolds { get { lock (_world.Gate) return _reads.Count; } }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                _world.Note("ReadExecution " + request.Binding.ExecutionId);
                if (cancellation.IsCancellationRequested) return Unread(ReadExecutionStatus.Cancelled);
                if (_world.Lapsed(request.Cut)) return Unread(ReadExecutionStatus.Expired);
                if (request.PageBudget.MaxItems <= 0 || request.PageBudget.MaxPayloadBytes < 64 * 1024
                    || request.WorkBudget.MaxInputBytes < 1024 * 1024 || request.WorkBudget.MaxRevisions < 64)
                    throw new InvalidOperationException("this finite corpus requires the explicit box TEST read profile");
                WorldExecution execution = _world.Find(request.Binding);
                ExecutionHistoryPin expected = request.Expectation == null ? null : request.Expectation.ExactPin;
                if (execution == null || !execution.Recorded)
                {
                    bool missingExpected = expected != null || request.Expectation != null && (request.Expectation.MinimumRevision != 0 || !string.IsNullOrEmpty(request.Expectation.TerminalIdentity));
                    return new ReadExecutionResult(missingExpected ? ReadExecutionStatus.Unavailable : ReadExecutionStatus.ExecutionAbsent,
                        missingExpected ? ReadUnavailableReason.ExpectedRecordMissing : ReadUnavailableReason.None, RefusalExplanation.None);
                }
                Dictionary<long, HistoryPrefix> versions;
                if (!_prefixes.TryGetValue(execution, out versions)) _prefixes.Add(execution, versions = new Dictionary<long, HistoryPrefix>());
                HistoryPrefix prefix;
                if (expected != null)
                {
                    if (!versions.TryGetValue(expected.Revision, out prefix) || !SamePin(prefix.Pin, expected))
                        return new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None);
                }
                else if (!versions.TryGetValue(execution.Revision, out prefix))
                {
                    prefix = new HistoryPrefix(execution);
                    versions.Add(execution.Revision, prefix);
                }
                if (request.Expectation != null && (prefix.Pin.Revision < request.Expectation.MinimumRevision
                    || !string.IsNullOrEmpty(request.Expectation.TerminalIdentity) && (prefix.Summary.Terminal == null || prefix.Summary.Terminal.Identity != request.Expectation.TerminalIdentity)))
                    return new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None);
                ExecutionReadSelection selection = request.Selection;
                if (selection.Kind == ExecutionReadKind.Summary)
                {
                    if (request.Continuation != null) return Unread(ReadExecutionStatus.StaleContinuation);
                    return new ReadExecutionResult(new ExecutionReadPage(prefix.Pin, selection, prefix.Summary));
                }
                ImmutableArray<LifecycleFact> selected;
                if (selection.Kind == ExecutionReadKind.LifecycleIdentity)
                {
                    LifecycleFact fact = prefix.Events.LastOrDefault(f => f.Identity == selection.Identity);
                    if (fact == null) return new ReadExecutionResult(new ExecutionSelectionConclusion(prefix.Pin, selection, ReadSelectionIssue.None));
                    selected = ImmutableArray.Create(fact);
                }
                else if (selection.Kind == ExecutionReadKind.ParticipantsPage)
                    selected = prefix.Events.Where(f => f.Kind == LifecycleFactKind.Participant
                        && (!selection.ParticipantRole.HasValue || f.Participant != null && f.Participant.Role == selection.ParticipantRole.Value.ToString())).ToImmutableArray();
                else if (selection.Kind == ExecutionReadKind.LifecyclePage)
                {
                    LifecycleReadFilter filter = selection.LifecycleFilter;
                    selected = prefix.Events.Where(f => filter == null || (!filter.Kind.HasValue || f.Kind == filter.Kind)
                        && (!filter.Boundary.HasValue || f.Boundary == filter.Boundary) && (!filter.Observation.HasValue || f.Observation == filter.Observation)).ToImmutableArray();
                }
                else throw new InvalidOperationException("this box does not select command rows");
                HistoryRead state = null;
                int from = 0;
                if (request.Continuation != null)
                {
                    if (!_reads.TryGetValue(request.Continuation.Token, out state)) return Unread(ReadExecutionStatus.StaleContinuation);
                    if (!SamePin(state.Prefix.Pin, prefix.Pin) || !SameSelection(state.Selection, selection)
                        || state.Items != request.PageBudget.MaxItems || state.Bytes != request.PageBudget.MaxPayloadBytes)
                        return new ReadExecutionResult(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.Invalid);
                    from = state.Position;
                }
                ImmutableArray<LifecycleFact> rows = selected.Skip(from).Take(request.PageBudget.MaxItems).ToImmutableArray();
                bool more = from + rows.Length < selected.Length;
                ExecutionReadCursor next = null;
                if (more)
                {
                    next = request.Continuation ?? new ExecutionReadCursor(Guid.NewGuid().ToString("N"));
                    _reads[next.Token] = new HistoryRead(prefix, selection, from + rows.Length, request.PageBudget.MaxItems, request.PageBudget.MaxPayloadBytes);
                }
                else if (request.Continuation != null) _reads.Remove(request.Continuation.Token);
                return new ReadExecutionResult(new ExecutionReadPage(prefix.Pin, selection,
                    new LifecycleReadPage(rows, more ? ExecutionPageEnd.More : ExecutionPageEnd.Complete, next)));
            }
        }

        public void ReleaseRead(ExecutionReadCursor cursor) { lock (_world.Gate) if (cursor != null) _reads.Remove(cursor.Token); }

        // [Constraint] finite case facts captured at the actual scenario revision, never a public whole snapshot.
        //   Prefixes preserve old answers across writes; only selected rows cross the received port. These trusted
        //   in-memory fixtures do not exercise the real format's byte-integrity qualification.
        private sealed class HistoryPrefix
        {
            internal HistoryPrefix(WorldExecution execution)
            {
                Pin = new ExecutionHistoryPin(execution.Binding, execution.Revision, execution.Revision * 128, new string('a', 64));
                Events = execution.Events.ToImmutableArray();
                LifecycleFact cleanup = Events.Where(f => f.Kind == LifecycleFactKind.Cleanup).OrderByDescending(f => f.Revision).FirstOrDefault();
                long? commands = execution.Commands.Any(c => c.Admission == null || c.Admission.Reference == null) ? (long?)null
                    : execution.Commands.Select(c => c.Admission.Reference.Sequence).Distinct().LongCount();
                long high = execution.Commands.Where(c => c.Admission != null && c.Admission.Reference != null).Select(c => c.Admission.Reference.Sequence).DefaultIfEmpty(0).Max();
                Summary = new ExecutionSummary(execution.Activation, execution.Terminal, execution.Closure, commands, high, Events.Length,
                    cleanup == null ? (ObservedEffect?)null : cleanup.Effect, Events.Any(f => f.Kind == LifecycleFactKind.TerminalDelivery
                        && (f.Delivery == TerminalDeliveryStanding.Delivered || f.Delivery == TerminalDeliveryStanding.Undeliverable)));
            }
            internal ExecutionHistoryPin Pin { get; }
            internal ExecutionSummary Summary { get; }
            internal ImmutableArray<LifecycleFact> Events { get; }
        }

        private sealed class HistoryRead
        {
            internal HistoryRead(HistoryPrefix prefix, ExecutionReadSelection selection, int position, int items, long bytes)
            { Prefix = prefix; Selection = selection; Position = position; Items = items; Bytes = bytes; }
            internal HistoryPrefix Prefix { get; }
            internal ExecutionReadSelection Selection { get; }
            internal int Position { get; }
            internal int Items { get; }
            internal long Bytes { get; }
        }

        private static ReadExecutionResult Unread(ReadExecutionStatus status) { return new ReadExecutionResult(status, ReadUnavailableReason.None, RefusalExplanation.None); }

        private static bool SamePin(ExecutionHistoryPin a, ExecutionHistoryPin b)
        {
            return a != null && b != null && a.Binding != null && b.Binding != null && a.Binding.Root != null && b.Binding.Root != null
                && a.Binding.Root.Identity == b.Binding.Root.Identity && a.Binding.ActivationId == b.Binding.ActivationId
                && ObligationsWorld.Lower(a.Binding.ExecutionId) == ObligationsWorld.Lower(b.Binding.ExecutionId)
                && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset && a.TailDigest == b.TailDigest;
        }

        private static bool SameSelection(ExecutionReadSelection a, ExecutionReadSelection b)
        {
            if (a.Kind != b.Kind || a.Identity != b.Identity || a.ParticipantRole != b.ParticipantRole) return false;
            LifecycleReadFilter x = a.LifecycleFilter, y = b.LifecycleFilter;
            return x == null || y == null ? x == null && y == null : x.Kind == y.Kind && x.Boundary == y.Boundary && x.Observation == y.Observation;
        }

        // [Constraint] ordinal bounded pages of this case's catalogued executions; continuation repeats its exact
        //   root/selector/limits, with known clean traversal only at the final page.
        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                _world.Note("Enumerate");
                if (cancellation.IsCancellationRequested) return new EnumerateResult(EnumerateStatus.Cancelled, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty);
                if (_world.Lapsed(request.Cut)) return new EnumerateResult(EnumerateStatus.Expired, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty);
                if (request.Selector != null || request.MaxItems < 1 || request.MaxBytes < 1024 * 1024)
                    throw new InvalidOperationException("this corpus uses the explicit TEST dispatch window/byte profile");
                CatalogContinuation previous = request.Continuation;
                if (previous != null && (previous.Root.Identity != request.Root.Identity || previous.Selector != null
                    || previous.MaxItems != request.MaxItems || previous.MaxBytes != request.MaxBytes))
                    return new EnumerateResult(EnumerateStatus.Refused, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty);
                WorldExecution[] remaining = _world.Catalogued().Where(e => e.Binding.Root.Identity == request.Root.Identity
                    && (previous == null || string.CompareOrdinal(e.Lower, previous.AfterKey) > 0)).OrderBy(e => e.Lower, StringComparer.Ordinal).ToArray();
                ImmutableArray<CatalogItem> items = remaining.Take(request.MaxItems).Select(e => new CatalogItem(e.Binding, null)).ToImmutableArray();
                bool more = items.Length < remaining.Length;
                bool fromStart = previous == null || previous.FromStart, clean = previous == null || previous.CleanSoFar;
                CatalogContinuation next = more ? new CatalogContinuation(request.Root, null, ObligationsWorld.Lower(items[items.Length - 1].Binding.ExecutionId), request.MaxItems, request.MaxBytes, fromStart, clean) : null;
                return new EnumerateResult(EnumerateStatus.Page, items, !more && fromStart && clean, next, ImmutableArray<string>.Empty);
            }
        }

        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation) { throw new InvalidOperationException("ReadActivation is not part of this box's use of the record"); }

        // [Constraint] the record elects Interrupted when no terminal exists (ExistingTerminal otherwise), under the
        //   current Recovery grant only.
        public BoundaryLossAnswer RecordBoundaryLoss(BoundaryLossRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.RecoveryGrant.Binding);
                _world.Note("RecordBoundaryLoss " + execution.Binding.ExecutionId + " epoch " + request.RecoveryGrant.Epoch);
                if (_world.Lapsed(request.Cut)) return new BoundaryLossAnswer(BoundaryLossStatus.Expired, null, RefusalExplanation.None);
                if (!ObligationsWorld.Current(execution, request.RecoveryGrant)) return new BoundaryLossAnswer(BoundaryLossStatus.StaleAuthority, null, RefusalExplanation.None);
                if (execution.Terminal != null) return new BoundaryLossAnswer(BoundaryLossStatus.ExistingTerminal, execution.Terminal, RefusalExplanation.None);
                execution.Terminal = new TerminalSnapshot("terminal-" + execution.Lower, TerminalOutcome.Interrupted, 2, ++execution.Revision, request.Observed, null);
                return new BoundaryLossAnswer(BoundaryLossStatus.Elected, execution.Terminal, RefusalExplanation.None);
            }
        }

        public CloseRecordingAnswer CloseCommandRecording(CloseRecordingRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("CloseCommandRecording " + execution.Binding.ExecutionId);
                if (_world.Lapsed(request.Cut)) return new CloseRecordingAnswer(CloseRecordingStatus.Expired, null);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new CloseRecordingAnswer(CloseRecordingStatus.StaleAuthority, null);
                if (execution.Closure == null) execution.Closure = new CommandRecordingClosure(++execution.Revision, null);
                return new CloseRecordingAnswer(CloseRecordingStatus.Closed, execution.Closure);
            }
        }

        // [Constraint] an equal fact identity already recorded is ExistingFact; otherwise appended after the terminal
        //   at the next revision.
        public LifecycleAnswer RecordRecoveredCleanup(LifecycleRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("RecordRecoveredCleanup " + execution.Binding.ExecutionId + " " + request.Fact.Effect);
                if (_world.Lapsed(request.Cut)) return new LifecycleAnswer(LifecycleStatus.Expired, null, null, 0, RefusalExplanation.None);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new LifecycleAnswer(LifecycleStatus.StaleAuthority, null, null, 0, RefusalExplanation.None);
                LifecycleFact existing = execution.Events.FirstOrDefault(e => e.Identity == request.Fact.Identity);
                if (existing != null) return new LifecycleAnswer(LifecycleStatus.ExistingFact, existing, execution.Terminal, existing.Revision, RefusalExplanation.None);
                LifecycleFact fact = ObligationsWorld.Cleanup(request.Fact.Identity, request.Fact.Effect, ++execution.Revision);
                execution.Events.Add(fact);
                return new LifecycleAnswer(LifecycleStatus.AppendedAfterTerminal, fact, execution.Terminal, fact.Revision, RefusalExplanation.None);
            }
        }

        public LifecycleAnswer RecordRecoveredProcessObservation(LifecycleRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("RecordRecoveredProcessObservation " + execution.Binding.ExecutionId);
                if (_world.Lapsed(request.Cut)) return new LifecycleAnswer(LifecycleStatus.Expired, null, null, 0, RefusalExplanation.None);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new LifecycleAnswer(LifecycleStatus.StaleAuthority, null, null, 0, RefusalExplanation.None);
                LifecycleFact existing = execution.Events.FirstOrDefault(e => e.Identity == request.Fact.Identity);
                if (existing != null) return new LifecycleAnswer(LifecycleStatus.ExistingFact, existing, execution.Terminal, existing.Revision, RefusalExplanation.None);
                LifecycleFact value = request.Fact;
                var fact = new LifecycleFact(value.Identity, value.Kind, value.Boundary, value.Observation, value.Effect, value.Delivery,
                    value.ParticipantId, value.Participant, value.Command, value.Observed, value.Source, value.OwnClosureBegan,
                    value.ClosureScope, value.ClosureTarget, value.Session, value.AuthorityEnd, ++execution.Revision);
                execution.Events.Add(fact);
                return new LifecycleAnswer(LifecycleStatus.AppendedAfterTerminal, fact, execution.Terminal, fact.Revision, RefusalExplanation.None);
            }
        }
    }
}
