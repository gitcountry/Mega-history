//◆ Scope: Scripts bounded Commands-prefix reads and counts access.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    //◆ BoundInference:
    //◆   From:       The scripted activation and Commands prefix.
    //◆   Warrants:   Which reads the line asked for. Unoffered reads throw.
    //◆   LeavesOpen: Durability, digest verification or native exclusion.
    internal sealed class ScriptedRecordRead : IRecordRead
    {
        private readonly List<RecordedCommand> _facts = new List<RecordedCommand>();
        private readonly Queue<ReaderCloseStatus> _closeStatuses = new Queue<ReaderCloseStatus>();
        private ScriptedCommandFactReader _reader;

        internal ScriptedRecordRead()
        {
            ActivationStatus = RecordReadStatus.Read;
            OpenStatus = RecordReadStatus.Read;
            PageStatus = RecordReadStatus.End;
            CloseStatus = ReaderCloseStatus.Retired;
        }

        internal RecordReadStatus ActivationStatus { get; set; }
        internal RecordReadStatus OpenStatus { get; set; }
        //◆ BoundInference:
        //◆   From:       The scripted page status.
        //◆   Warrants:   End completes this prefix. Read leaves it partial.
        internal RecordReadStatus PageStatus { get; set; }
        internal ReaderCloseStatus CloseStatus { get; set; }
        internal int ActivationReads { get; private set; }
        internal int OpenedCommandReaders { get; private set; }
        internal int ReaderCloses { get { return _reader == null ? 0 : _reader.Closes; } }

        //◆ Invariant:    Script separate close answers for one retained reader, including Owed followed by Retired.
        internal void ScriptClose(ReaderCloseStatus status) { _closeStatuses.Enqueue(status); }

        //◆ Invariant:    Return the exact stored command result and accepted terminal in the scripted prefix.
        internal void ScriptStoredResult(CommandAdmission admission, ObjectiveResultKind kind,
            ContinuationKind continuation, TerminalSnapshot terminal)
        {
            _facts.Add(new RecordedCommand(2, CommandFactKind.Result, null,
                new CommandFact(admission, CommandStage.Completed, null,
                    new ObjectiveResult(kind, null), UncertaintyKind.None, null, continuation, 0, 2),
                null, terminal, null, null, null, null));
        }

        internal void ScriptIssuance(CommandAdmission admission, string attemptId)
        {
            _facts.Add(new RecordedCommand(1, CommandFactKind.Issuance, null,
                new CommandFact(admission, CommandStage.Issued,
                    new EffectIssuance(attemptId, EffectReason.First, "scripted", 1), null,
                    UncertaintyKind.None, null, ContinuationKind.Continue, 0, 1),
                null, null, null, null, null, null));
        }

        public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        {
            ActivationReads++;
            if (ActivationStatus != RecordReadStatus.Read)
                return new ActivationRead(ActivationStatus, RecordFault.IoFailure, null, null);
            return new ActivationRead(RecordReadStatus.Read, RecordFault.None, null,
                new RecordPrefix(binding, RecordStream.Commands, "scripted-source", 0, 0, "scripted-digest"));
        }

        public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix,
            out ICommandFactReader reader, MonotonicCut cut, CancellationToken cancellation)
        {
            OpenedCommandReaders++;
            if (OpenStatus != RecordReadStatus.Read)
            {
                reader = null;
                return OpenStatus;
            }
            _reader = new ScriptedCommandFactReader(ImmutableArray.Create(_facts.ToArray()), PageStatus,
                _closeStatuses, CloseStatus);
            reader = _reader;
            return RecordReadStatus.Read;
        }

        public string ExecutionFolderKey(string executionId)
        {
            throw new System.InvalidOperationException("this line owner never names an execution folder");
        }

        public ActivationRead DiscoverFirstActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotSupportedException("this arrangement does not dispatch recovery"); }

        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        {
            throw new System.InvalidOperationException("this line owner never discovers an activation");
        }

        public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        {
            throw new System.InvalidOperationException("this line owner never reads whole sources");
        }

        public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands, MonotonicCut cut,
            CancellationToken cancellation)
        {
            throw new System.InvalidOperationException("this line owner never reads a released handoff");
        }

        public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix,
            out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close, MonotonicCut cut, CancellationToken cancellation)
        {
            fault = RecordFault.None;
            close = null;
            throw new System.InvalidOperationException("this line owner never reads Evidence");
        }

        //◆ Invariant:    Return scripted facts once and then the arranged end or partial status. Count every close
        //◆               separately.
        private sealed class ScriptedCommandFactReader : ICommandFactReader
        {
            private readonly ImmutableArray<RecordedCommand> _facts;
            private readonly RecordReadStatus _status;
            private readonly Queue<ReaderCloseStatus> _closeStatuses;
            private readonly ReaderCloseStatus _close;
            private bool _answered;

            internal ScriptedCommandFactReader(ImmutableArray<RecordedCommand> facts, RecordReadStatus status,
                Queue<ReaderCloseStatus> closeStatuses, ReaderCloseStatus close)
            { _facts = facts; _status = status; _closeStatuses = closeStatuses; _close = close; }

            internal int Closes { get; private set; }

            public CommandPage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut,
                CancellationToken cancellation)
            {
                if (_answered)
                    return new CommandPage(_status, RecordFault.None, null, 0,
                        ImmutableArray<RecordedCommand>.Empty);
                _answered = true;
                return new CommandPage(_status, RecordFault.None, null, _facts.Length, _facts);
            }

            public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            {
                Closes++;
                return new ReaderCloseAnswer(
                    _closeStatuses.Count == 0 ? _close : _closeStatuses.Dequeue(), RecordFault.None);
            }
        }
    }
}
