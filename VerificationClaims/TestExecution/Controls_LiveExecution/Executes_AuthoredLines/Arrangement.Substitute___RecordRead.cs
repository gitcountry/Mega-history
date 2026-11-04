//◆ Scripts one bounded Commands prefix read and counts the reads, so an ordinary line's rescan is observable.
//◆ Best-known arts: recording test double; bounded forward-only paging with an observed close.
//◇ Minimal sufficiency: one scripted prefix replaces real record files, framing and activation headers.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    //◆ Scripted port, not the real record: no durable prefix, digest or exclusion is established here. Only the
    //◆ activation header and the Commands prefix this owner declares it may read are answered; every other read
    //◆ refuses loudly so an unexpected history scan fails instead of passing silently.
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
        //◆ The status of the one answered page; End completes the prefix, Read leaves it partial and never ends.
        internal RecordReadStatus PageStatus { get; set; }
        //◆ The answer of every close this reader is not explicitly scripted for.
        internal ReaderCloseStatus CloseStatus { get; set; }
        internal int ActivationReads { get; private set; }
        internal int OpenedCommandReaders { get; private set; }
        internal int ReaderCloses { get { return _reader == null ? 0 : _reader.Closes; } }

        //◆ Script consecutive close answers for the one reader this substitute opens, so an Owed close followed by
        //◆ a later Retired one is the port's own offered sequence rather than a thrown or missing answer.
        internal void ScriptClose(ReaderCloseStatus status) { _closeStatuses.Enqueue(status); }

        //◆ A completed result row for this exact command, as a reopened prefix would decode it, with the accepted
        //◆ terminal the record latched beside it.
        internal void ScriptStoredResult(CommandAdmission admission, ObjectiveResultKind kind,
            ContinuationKind continuation, TerminalSnapshot terminal)
        {
            _facts.Add(new RecordedCommand(2, CommandFactKind.Result, null,
                new CommandFact(admission, CommandStage.Completed, null,
                    new ObjectiveResult(kind, null), UncertaintyKind.None, null, continuation, 0, 2),
                null, terminal, null, null, null, null, null, null));
        }

        internal void ScriptIssuance(CommandAdmission admission, string attemptId)
        {
            _facts.Add(new RecordedCommand(1, CommandFactKind.Issuance, null,
                new CommandFact(admission, CommandStage.Issued,
                    new EffectIssuance(attemptId, EffectReason.First, "scripted", 1), null,
                    UncertaintyKind.None, null, ContinuationKind.Continue, 0, 1),
                null, null, null, null, null, null, null, null));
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

        //◆ Answers its scripted facts once and then its scripted end or partial status; every close is counted and
        //◆ answered from its own scripted order, so a retained unretired reader is visible to the assertion.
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
