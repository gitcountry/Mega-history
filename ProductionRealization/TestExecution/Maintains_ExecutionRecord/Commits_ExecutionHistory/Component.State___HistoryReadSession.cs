// ◆ One admitted reader's bounded scan position and current page; caller-owned returned payloads are not cached.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class HistoryReadSession
    {
        private ReadExecutionRequest _request;
        private ExecutionHistoryPin _pin;
        private HistoryHead _head;
        private readonly HistoryMemoryLimits _limits;
        private HistoryHead _frameHead;
        private List<CommandFact> _commands = new List<CommandFact>();
        private List<LifecycleFact> _lifecycle = new List<LifecycleFact>();
        private long _payloadBytes, _valueBytes;
        private long _passes;
        private int _nextCommand;
        private long _afterLifecycle, _lifecyclePosition, _lastAcceptedLifecycle;
        private bool _validating = true, _replayingLifecycle, _more, _unknown, _pageBudget, _capacity;
        private bool _awaitingNextPage;
        private HistoryCommandLocation _loading;
        private bool _metadataPass;
        private long _lastCommandOffset = -1;

        internal HistoryReadSession(HistoryMemoryLimits limits) { _limits = limits; }
        internal void Reset(ReadExecutionRequest request, ExecutionHistoryPin pin, HistoryHead head)
        { Clear(); _request = request; _pin = pin; _head = head; _frameHead = head; _validating = true; }
        internal void Clear()
        {
            _request = null; _pin = null; _head = null; _frameHead = null; _commands = new List<CommandFact>(); _lifecycle = new List<LifecycleFact>();
            _payloadBytes = 0; _valueBytes = 0; _passes = 0; _nextCommand = 0; _afterLifecycle = 0;
            _lifecyclePosition = 0; _lastAcceptedLifecycle = 0; _validating = false; _replayingLifecycle = false;
            _more = false; _unknown = false; _pageBudget = false; _capacity = false; _awaitingNextPage = false; _loading = null;
            _metadataPass = false; _lastCommandOffset = -1;
        }
        internal ExecutionHistoryPin Pin { get { return _pin; } }
        internal HistoryHead Head { get { return _head; } }
        internal HistoryHead FrameHead { get { return _frameHead; } }
        internal bool Validating { get { return _validating; } }
        internal bool ReplayingLifecycle { get { return _replayingLifecycle; } }
        internal bool AwaitingNextPage { get { return _awaitingNextPage; } }
        internal long Passes { get { return _passes; } }
        internal int NextCommand { get { return _nextCommand; } }
        internal int CommandItems { get { return _commands.Count; } }
        internal bool More { get { return _more; } }
        internal bool Unknown { get { return _unknown; } }
        internal bool PageBudget { get { return _pageBudget; } }
        internal bool Capacity { get { return _capacity; } }
        internal long HeldBytes { get { return _valueBytes; } }
        internal HistoryCommandLocation Loading { get { return _loading; } }
        internal bool MetadataPass { get { return _metadataPass; } }
        internal long LastCommandOffset { get { return _lastCommandOffset; } }
        internal void ResetCommandIndex() { _nextCommand = 0; }
        internal void BeginMetadataPass() { _metadataPass = true; _frameHead = _head; }
        internal void EndMetadataPass() { _metadataPass = false; _passes++; }
        internal void Validated() { _validating = false; _passes++; }
        internal void BeginCommand(HistoryCommandLocation location)
        { _loading = location; _frameHead = new HistoryHead(location.Revision, location.EndOffset, location.TailDigest); }
        internal void EndCommand() { _loading = null; _passes++; }

        internal void BeginNextPage(bool replay)
        {
            _awaitingNextPage = false; _more = false; _unknown = false; _pageBudget = false; _capacity = false;
            if (replay)
            {
                _frameHead = _head; _replayingLifecycle = true; _lifecyclePosition = 0;
            }
        }

        internal void ObserveLifecycle(LifecycleFact fact, long valueBytes, long otherRetained)
        {
            if (fact == null) return;
            _lifecyclePosition++;
            ExecutionReadSelection selection = _request.Selection;
            if (selection.Kind != ExecutionReadKind.LifecyclePage && selection.Kind != ExecutionReadKind.ParticipantsPage) return;
            if (selection.Kind == ExecutionReadKind.ParticipantsPage)
            {
                if (fact.Kind != LifecycleFactKind.Participant) return;
                if (selection.ParticipantRole.HasValue)
                {
                    if (fact.Participant == null || fact.Participant.Role == null) { _unknown = true; return; }
                    if (!HistoryReadShape.MatchesRole(fact.Participant.Role, selection.ParticipantRole.Value)) return;
                }
            }
            else if (!HistoryReadShape.MatchesLifecycle(fact, selection.LifecycleFilter)) return;
            if (_lifecyclePosition <= _afterLifecycle) return;
            long bytes = HistoryFormat.MeasureLifecycle(fact);
            if (_more) return;
            if (_lifecycle.Count == _request.PageBudget.MaxItems || bytes > _request.PageBudget.MaxPayloadBytes - _payloadBytes)
            {
                if (_lifecycle.Count == 0) _pageBudget = true;
                else _more = true;
                return;
            }
            if (valueBytes + 64 > _limits.Read.MaxRetainedBytesPerScan - otherRetained - _valueBytes) { _capacity = true; return; }
            _lifecycle.Add(fact); _payloadBytes += bytes; _valueBytes += valueBytes + 64;
            _lastAcceptedLifecycle = _lifecyclePosition;
        }

        internal bool AddCommand(CommandFact command, long firstOffset, long valueBytes, long otherRetained)
        {
            long bytes = HistoryFormat.MeasureCommand(command);
            if (_commands.Count == _request.PageBudget.MaxItems || bytes > _request.PageBudget.MaxPayloadBytes - _payloadBytes)
            {
                if (_commands.Count == 0) _pageBudget = true;
                else _more = true;
                return false;
            }
            if (valueBytes + 64 > _limits.Read.MaxRetainedBytesPerScan - otherRetained - _valueBytes) { _capacity = true; return false; }
            _commands.Add(command); _payloadBytes += bytes; _valueBytes += valueBytes + 64; _nextCommand++;
            _lastCommandOffset = firstOffset;
            return true;
        }
        internal void HasMoreCommands() { _more = true; }

        internal CommandReadPage TakeCommands(bool more, ExecutionReadCursor cursor)
        {
            CommandFact[] result = new CommandFact[_commands.Count];
            for (int i = 0; i < result.Length; i++) result[i] = _commands[i];
            _commands = new List<CommandFact>(); _payloadBytes = 0; _valueBytes = 0; _more = false; _awaitingNextPage = more;
            return new CommandReadPage(ImmutableArray.Create(result), more ? ExecutionPageEnd.More : ExecutionPageEnd.Complete, more ? cursor : null);
        }
        internal LifecycleReadPage TakeLifecycle(ExecutionReadCursor cursor)
        {
            LifecycleFact[] result = new LifecycleFact[_lifecycle.Count];
            for (int i = 0; i < result.Length; i++) result[i] = _lifecycle[i];
            bool more = _more;
            if (_replayingLifecycle) _passes++;
            _lifecycle = new List<LifecycleFact>(); _payloadBytes = 0; _valueBytes = 0; _afterLifecycle = _lastAcceptedLifecycle;
            _more = false; _awaitingNextPage = more; _replayingLifecycle = false;
            return new LifecycleReadPage(ImmutableArray.Create(result), more ? ExecutionPageEnd.More : ExecutionPageEnd.Complete, more ? cursor : null);
        }
    }
}
