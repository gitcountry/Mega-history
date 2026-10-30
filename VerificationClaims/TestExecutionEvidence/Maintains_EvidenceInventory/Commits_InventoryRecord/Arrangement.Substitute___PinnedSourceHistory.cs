// ◆ Declared ER neighbor for EI's own caller protocol; real history authentication belongs to the Box join.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class PinnedSourceHistory : IExecutionRead
    {
        private readonly ExecutionHistoryPin _pin;
        private readonly ImmutableArray<CommandFact> _commands;
        private int _serial;
        private string _held;
        internal PinnedSourceHistory(ExecutionHistoryPin pin, ImmutableArray<CommandFact> commands)
        { _pin = pin; _commands = commands; }
        internal bool Unavailable { get; set; }
        internal int Calls { get; private set; }
        internal int Releases { get; private set; }
        internal bool Held { get { return _held != null; } }
        internal ReadExecutionRequest Last { get; private set; }

        public ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation)
        {
            Calls++; Last = request;
            ExecutionHistoryPin pin = request.Expectation == null ? null : request.Expectation.ExactPin;
            if (pin == null || pin.Revision != _pin.Revision || pin.CommittedEndOffset != _pin.CommittedEndOffset ||
                pin.TailDigest != _pin.TailDigest || pin.Binding.Root.Identity != _pin.Binding.Root.Identity ||
                pin.Binding.ExecutionId != _pin.Binding.ExecutionId || pin.Binding.ActivationId != _pin.Binding.ActivationId ||
                request.Selection.Kind != ExecutionReadKind.CommandsPage)
                throw new InvalidOperationException("EI did not request the authenticated source's exact original command pin");
            if (Unavailable) return new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.Storage, RefusalExplanation.None);
            if (request.Continuation == null)
            {
                if (_held != null) throw new InvalidOperationException("unreleased neighbor cursor");
                _held = "source-history-" + (++_serial).ToString(System.Globalization.CultureInfo.InvariantCulture);
                return new ReadExecutionResult(new ExecutionReadPage(_pin, request.Selection,
                    new CommandReadPage(ImmutableArray.Create(_commands[0]), ExecutionPageEnd.More, new ExecutionReadCursor(_held))));
            }
            if (!string.Equals(request.Continuation.Token, _held, StringComparison.Ordinal))
                return new ReadExecutionResult(ReadExecutionStatus.StaleContinuation, ReadUnavailableReason.None, RefusalExplanation.None);
            return new ReadExecutionResult(new ExecutionReadPage(_pin, request.Selection,
                new CommandReadPage(ImmutableArray.Create(_commands[1]), ExecutionPageEnd.Complete, null)));
        }

        public void ReleaseRead(ExecutionReadCursor cursor)
        {
            if (cursor != null && string.Equals(cursor.Token, _held, StringComparison.Ordinal))
            { _held = null; Releases++; }
        }
    }
}
