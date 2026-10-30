// ◆ A scripted execution read for the box cases: answers one activation with its frozen policy, counts reads, and can
//   move the controlled clock as the read returns.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] Not real ER: each case owns a finite closed source. Its declared test pin qualifies only those
    //   scripted values. Summary and each bounded selected page are separate arms, with original-pin continuations.
    //   This establishes no durable ER prefix/codec/runtime join. Unarranged selectors fail visibly.
    internal sealed class ScriptedExecutionRead : IExecutionRead
    {
        private readonly ExecutionBinding _binding;
        private readonly TimeProvider _time;
        private readonly Dictionary<string, Held> _held = new Dictionary<string, Held>(StringComparer.Ordinal);
        private int _reads;
        private int _releases;

        internal ScriptedExecutionRead(ExecutionBinding binding, FrozenPolicyResolution policy, TimeProvider time)
        { _binding = binding; Policy = policy; _time = time; }

        internal FrozenPolicyResolution Policy { get; set; }
        internal TerminalSnapshot Terminal { get; set; }
        internal CommandRecordingClosure Closure { get; set; }
        internal ImmutableArray<CommandFact> Commands { get; set; } = ImmutableArray<CommandFact>.Empty;
        internal ImmutableArray<LifecycleFact> Events { get; set; } = ImmutableArray<LifecycleFact>.Empty;
        internal long Revision { get; set; } = 1;
        internal LifecycleSettings Settings { get; set; } = new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false);
        // [Constraint] null answers the box's own binding.
        internal ExecutionBinding ActivationBinding { get; set; }
        internal ReadExecutionStatus Status { get; set; } = ReadExecutionStatus.Ready;
        internal int Reads { get { return Volatile.Read(ref _reads); } }
        internal int Releases { get { return Volatile.Read(ref _releases); } }
        // [Constraint] runs after the answer is formed and before it returns: logical time moved here lapses a cut
        //   exactly after the read.
        internal Action AfterRead { get; set; }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _reads);
            ReadExecutionResult answer = Answer(request, cancellation);
            Action after = AfterRead;
            if (after != null) after();
            return answer;
        }

        private ReadExecutionResult Answer(ReadExecutionRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Selection == null || request.PageBudget == null || request.WorkBudget == null
                || request.PageBudget.MaxItems < 1 || request.PageBudget.MaxPayloadBytes < 1
                || request.WorkBudget.MaxInputBytes < 1 || request.WorkBudget.MaxRevisions < 1)
                return Failure(ReadExecutionStatus.Refused, RefusalExplanation.Invalid);
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end != CutEnd.None) return new ReadExecutionResult(end == CutEnd.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Cancelled, (ExecutionReadProgress)null);
            if (Status != ReadExecutionStatus.Ready)
                return new ReadExecutionResult(Status, Status == ReadExecutionStatus.Unavailable ? ReadUnavailableReason.Storage : ReadUnavailableReason.None, RefusalExplanation.None);
            Held held;
            if (request.Continuation == null)
            {
                held = Capture(request.Selection, request.PageBudget);
                if (!SameBinding(request.Binding, held.Pin.Binding)) return Failure(ReadExecutionStatus.Refused, RefusalExplanation.Foreign);
                if (!Meets(request.Expectation, held)) return new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None);
            }
            else
            {
                if (!_held.TryGetValue(request.Continuation.Token, out held)) return Failure(ReadExecutionStatus.StaleContinuation);
                if (!SameBinding(request.Binding, held.Pin.Binding) || !SameSelection(request.Selection, held.Selection)
                    || request.PageBudget.MaxItems != held.Page.MaxItems || request.PageBudget.MaxPayloadBytes != held.Page.MaxPayloadBytes
                    || !Meets(request.Expectation, held)) return Failure(ReadExecutionStatus.Refused, RefusalExplanation.Invalid);
            }
            if (held.Selection.Kind == ExecutionReadKind.Summary) return new ReadExecutionResult(new ExecutionReadPage(held.Pin, held.Selection, held.Summary));
            if (held.Selection.Kind == ExecutionReadKind.CommandsPage || held.Selection.Kind == ExecutionReadKind.CommandSequence || held.Selection.Kind == ExecutionReadKind.CommandReference)
            {
                if (!held.CommandKeysKnown)
                    return new ReadExecutionResult(new ExecutionSelectionConclusion(held.Pin, held.Selection, ReadSelectionIssue.KeyUnavailable));
                ImmutableArray<CommandFact> selected = held.Commands;
                if (held.Selection.Kind != ExecutionReadKind.CommandsPage)
                {
                    CommandFact found = null;
                    if (!selected.IsDefault) foreach (CommandFact command in selected)
                        if (command != null && command.Admission != null && command.Admission.Reference != null
                            && (held.Selection.Kind == ExecutionReadKind.CommandSequence ? command.Admission.Reference.Sequence == held.Selection.Sequence
                                : SameReference(command.Admission.Reference, held.Selection.Reference))) found = command;
                    if (found == null) return new ReadExecutionResult(new ExecutionSelectionConclusion(held.Pin, held.Selection,
                        selected.IsDefault ? ReadSelectionIssue.KeyUnavailable : ReadSelectionIssue.None));
                    return new ReadExecutionResult(new ExecutionReadPage(held.Pin, held.Selection,
                        new CommandReadPage(ImmutableArray.Create(found), ExecutionPageEnd.Complete, null)));
                }
                int count = selected.IsDefault ? 0 : Math.Min(held.Page.MaxItems, selected.Length - held.Next);
                var rows = selected.IsDefault ? default(ImmutableArray<CommandFact>) : PageRows(selected, held.Next, count);
                held.Next += count;
                ExecutionReadCursor next = Continue(held, !selected.IsDefault && held.Next < selected.Length);
                return new ReadExecutionResult(new ExecutionReadPage(held.Pin, held.Selection,
                    new CommandReadPage(rows, next == null ? ExecutionPageEnd.Complete : ExecutionPageEnd.More, next)));
            }
            if (held.Selection.Kind == ExecutionReadKind.LifecyclePage)
            {
                if (held.Selection.LifecycleFilter != null) throw new InvalidOperationException("filtered lifecycle source was not arranged");
                int count = held.Events.IsDefault ? 0 : Math.Min(held.Page.MaxItems, held.Events.Length - held.Next);
                var rows = held.Events.IsDefault ? default(ImmutableArray<LifecycleFact>) : PageRows(held.Events, held.Next, count);
                held.Next += count;
                ExecutionReadCursor next = Continue(held, !held.Events.IsDefault && held.Next < held.Events.Length);
                return new ReadExecutionResult(new ExecutionReadPage(held.Pin, held.Selection,
                    new LifecycleReadPage(rows, next == null ? ExecutionPageEnd.Complete : ExecutionPageEnd.More, next)));
            }
            throw new InvalidOperationException("unarranged ER selection: " + held.Selection.Kind);
        }

        private static ImmutableArray<T> PageRows<T>(ImmutableArray<T> source, int from, int count)
        {
            var page = ImmutableArray.CreateBuilder<T>(count);
            for (int i = 0; i < count; i++) page.Add(source[from + i]);
            return page.ToImmutable();
        }

        private Held Capture(ExecutionReadSelection selection, ExecutionReadPageBudget page)
        {
            var activation = new ActivationSnapshot(ActivationBinding ?? _binding, "invocation-1", new ExternalReferences("run-1", "test-1", "attempt-1"), Settings, Policy, null,
                MaintainsEvidenceInventorySetup.Time(1), 1, "meaning-1", 3);
            var commands = new List<CommandFact>();
            var positions = new Dictionary<long, int>();
            bool unknown = Commands.IsDefault;
            long highWater = 0;
            if (!Commands.IsDefault) foreach (CommandFact command in Commands)
            {
                if (command == null || command.Admission == null || command.Admission.Reference == null
                    || command.Admission.Reference.ExecutionId == null || command.Admission.Reference.AdmissionId == null
                    || command.Admission.Reference.Sequence < 1)
                { unknown = true; continue; }
                long sequence = command.Admission.Reference.Sequence;
                highWater = Math.Max(highWater, sequence);
                int at;
                if (positions.TryGetValue(sequence, out at)) commands[at] = command;
                else { positions.Add(sequence, commands.Count); commands.Add(command); }
            }
            ObservedEffect? cleanup = null; long cleanupRevision = long.MinValue; bool delivered = false;
            if (!Events.IsDefault) foreach (LifecycleFact fact in Events)
            {
                if (fact == null) continue;
                if (fact.Kind == LifecycleFactKind.Cleanup && fact.Revision >= cleanupRevision) { cleanup = fact.Effect; cleanupRevision = fact.Revision; }
                if (fact.Kind == LifecycleFactKind.TerminalDelivery && (fact.Delivery == TerminalDeliveryStanding.Delivered || fact.Delivery == TerminalDeliveryStanding.Undeliverable)) delivered = true;
            }
            var summary = new ExecutionSummary(activation, Terminal, Closure, unknown ? (long?)null : commands.Count,
                highWater, Events.IsDefault ? 0 : Events.Length, cleanup, delivered);
            return new Held { Pin = new ExecutionHistoryPin(ActivationBinding ?? _binding, Revision, Revision, new string('b', 64)),
                Summary = summary, CommandKeysKnown = Commands.IsDefault || !unknown,
                Commands = Commands.IsDefault ? default(ImmutableArray<CommandFact>) : ImmutableArray.CreateRange(commands),
                Events = Events, Selection = selection, Page = page };
        }

        private ExecutionReadCursor Continue(Held held, bool more)
        {
            if (!more) { if (held.Token != null) _held.Remove(held.Token); return null; }
            if (held.Token == null) { held.Token = Guid.NewGuid().ToString("N"); _held.Add(held.Token, held); }
            return new ExecutionReadCursor(held.Token);
        }

        public void ReleaseRead(ExecutionReadCursor cursor)
        {
            Interlocked.Increment(ref _releases);
            if (cursor != null && cursor.Token != null) _held.Remove(cursor.Token);
        }

        private static ReadExecutionResult Failure(ReadExecutionStatus status, RefusalExplanation refusal = RefusalExplanation.None)
        { return new ReadExecutionResult(status, ReadUnavailableReason.None, refusal); }
        private static bool Meets(ExecutionReadExpectation expected, Held held)
        {
            if (expected == null) return true;
            return held.Pin.Revision >= expected.MinimumRevision
                && (string.IsNullOrEmpty(expected.TerminalIdentity) || held.Summary.Terminal != null && held.Summary.Terminal.Identity == expected.TerminalIdentity)
                && (expected.ExactPin == null || SameBinding(expected.ExactPin.Binding, held.Pin.Binding)
                    && expected.ExactPin.Revision == held.Pin.Revision && expected.ExactPin.CommittedEndOffset == held.Pin.CommittedEndOffset
                    && expected.ExactPin.TailDigest == held.Pin.TailDigest);
        }
        private static bool SameSelection(ExecutionReadSelection a, ExecutionReadSelection b)
        { return a.Kind == b.Kind && a.Sequence == b.Sequence && a.Identity == b.Identity
            && (a.Reference == null && b.Reference == null || SameReference(a.Reference, b.Reference))
            && a.LifecycleFilter == b.LifecycleFilter && a.ParticipantRole == b.ParticipantRole; }
        private static bool SameReference(CommandReference a, CommandReference b)
        { return a != null && b != null && SameExecution(a.ExecutionId, b.ExecutionId) && a.AdmissionId == b.AdmissionId && a.Sequence == b.Sequence; }
        internal static bool SameBinding(ExecutionBinding a, ExecutionBinding b)
        { return a != null && b != null && a.Root != null && b.Root != null && a.Root.Identity == b.Root.Identity
            && SameExecution(a.ExecutionId, b.ExecutionId) && a.ActivationId == b.ActivationId; }
        private static bool SameExecution(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int at = 0; at < a.Length; at++)
            { char x = a[at], y = b[at]; if (x >= 'A' && x <= 'Z') x = (char)(x + 32); if (y >= 'A' && y <= 'Z') y = (char)(y + 32); if (x != y) return false; }
            return true;
        }

        private sealed class Held
        {
            internal string Token;
            internal ExecutionHistoryPin Pin;
            internal ExecutionSummary Summary;
            internal bool CommandKeysKnown;
            internal ImmutableArray<CommandFact> Commands;
            internal ImmutableArray<LifecycleFact> Events;
            internal ExecutionReadSelection Selection;
            internal ExecutionReadPageBudget Page;
            internal int Next;
        }
    }
}
