//◆ Admit one operation per stream and retain the accepted prefixes, row locators and first terminal independently.
//◆ Best-known arts: explicit state transitions; separation of independent consistency courses.
//◇ Minimal sufficiency: per-stream slots, one latch and one owed-set gate replace epochs and fact residency.
using System.Collections.Generic;
using System.Threading;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal sealed class RecordCourseState
    {
        //◆ One slot per stream: Commands and Evidence progress independently, so a held Evidence operation never
        //◆  blocks a Commands append. Each slot admits one operation at a time — the exclusion keeping each
        //◆  stream's own prefix, standings and row map single-writer, with no monitor and no cross-stream wait.
        private int _commandsOperation;
        private int _evidenceOperation;
        private RecordPrefix _commandsPrefix;
        private RecordPrefix _evidencePrefix;
        private TerminalSnapshot _terminal;
        //◆ Set last by an acquiring open and cleared by retirement, through an atomic exchange so the prefixes,
        //◆  rows and handles that open established are published before any other stream's operation can read
        //◆  this as open.
        private int _open;
        //◆ A submission that failed with that stream's own end unknown leaves that one stream unestablished: further
        //◆  appends to it would land after bytes nobody authenticated, so they are refused until a fresh open re-reads
        //◆  them. The standing is per stream, so a lost Evidence append never refuses an ordinary Commands append,
        //◆  and an Evidence stream that merely failed to open or replay sets nothing at all.
        private bool _commandsUnestablished;
        private bool _evidenceUnestablished;
        //◆ Zero means this tenure holds no uncertain completed prefix; a positive end must be re-flushed before any
        //◆  writer may answer Existing for a key accepted while that flush was unproved.
        private long _uncertainCommandsEnd;
        private long _uncertainEvidenceEnd;
        //◆ The accepted rows, never the accepted facts: one activation row, one recording-closure row and one slot
        //◆  set per command. A retry is judged against the row's canonical payload digest, and a value the contract
        //◆  must return is read back from its own bounded row. Residency is therefore independent of payload size.
        private RecordRow _activationRow;
        private bool _recordingClosed;
        private RecordRow _captureClosure;
        private RecordPrefix _finalizedCommands;
        private RecordPrefix _finalizedEvidence;
        private readonly Dictionary<string, CommandRows> _commands = new Dictionary<string, CommandRows>();
        //◆ The rows of the Commands families keyed by their own identity rather than by a command: lifecycle,
        //◆  unassigned diagnostics, the handoff and the recording closure. One key space, formed by the caller from
        //◆  the fact kind and identity, so no field lives in two registries.
        private readonly Dictionary<string, RecordRow> _identified = new Dictionary<string, RecordRow>();
        //◆ Evidence-family rows keyed by identity (resource sample, gap): the Evidence stream's own bookkeeping,
        //◆  kept separate from _commands/_identified/_activationRow/_terminal because the two streams' writers
        //◆  run under different slots. No dictionary is mutated from both slots, so the writers stay exclusive
        //◆  with no lock on the ordinary append path.
        private readonly Dictionary<string, RecordRow> _evidenceRows = new Dictionary<string, RecordRow>();
        //◆ The exact handles this course asked to close and whose custody it has not yet observed end, held opaquely
        //◆  and never called from here. A close request is not an ended custody.
        //◆ This small set is the one piece of bookkeeping both streams and the slotless read probes reach, so one
        //◆  private gate guards it. Only adding to and taking from the set happens under that gate: closing a handle
        //◆  is native work and stays outside it, and the cleanup admission below never blocks on it.
        private readonly object _gate = new object();
        private readonly List<IRecordFile> _owed = new List<IRecordFile>();
        //◆ Nonzero while one cleanup of this course's owed handles is actually running. A second caller meeting
        //◆  it is told the duty is still owed, never that cleanup is complete or that new native custody may be
        //◆  acquired. Compare-and-set, never a gate: a caller that meets a running cleanup is answered at once
        //◆  instead of waiting behind native work.
        private int _cleaning;

        internal bool TryBegin(RecordStream stream)
        {
            if (stream == RecordStream.Commands) return Interlocked.CompareExchange(ref _commandsOperation, 1, 0) == 0;
            return Interlocked.CompareExchange(ref _evidenceOperation, 1, 0) == 0;
        }

        internal void EndOperation(RecordStream stream)
        {
            if (stream == RecordStream.Commands) Interlocked.Exchange(ref _commandsOperation, 0);
            else Interlocked.Exchange(ref _evidenceOperation, 0);
        }

        internal void AcceptPrefix(RecordPrefix prefix)
        {
            if (prefix.Stream == RecordStream.Commands) _commandsPrefix = prefix;
            else _evidencePrefix = prefix;
        }

        internal RecordPrefix Prefix(RecordStream stream)
        {
            return stream == RecordStream.Commands ? _commandsPrefix : _evidencePrefix;
        }

        //◆ First proposal wins: a later proposal, however it arrives, never replaces the accepted terminal.
        internal bool TryLatchTerminal(TerminalSnapshot terminal)
        {
            if (_terminal != null) return false;
            _terminal = terminal;
            return true;
        }

        internal TerminalSnapshot Terminal { get { return _terminal; } }

        internal bool Opened { get { return Interlocked.CompareExchange(ref _open, 0, 0) != 0; } }

        internal void MarkOpened() { Interlocked.Exchange(ref _open, 1); }

        internal void MarkRetired() { Interlocked.Exchange(ref _open, 0); }

        internal bool Unestablished(RecordStream stream)
        {
            return stream == RecordStream.Commands ? _commandsUnestablished : _evidenceUnestablished;
        }

        internal void MarkUnestablished(RecordStream stream)
        {
            if (stream == RecordStream.Commands) _commandsUnestablished = true;
            else _evidenceUnestablished = true;
        }

        //◆ Derived from accepting a recording-closure row, so it can never disagree with the accepted rows.
        internal bool RecordingClosed { get { return _recordingClosed; } }

        internal void MarkRecordingClosed() { _recordingClosed = true; }

        //◆ The same derivation for the capture closure on the Evidence stream: set by accepting a CaptureClosed row,
        //◆  whether this tenure appended it or a replay restored it, so the seal survives close and reopen and can
        //◆  never disagree with the accepted rows. Reached only under the Evidence slot.
        internal bool CaptureClosed { get { return _captureClosure != null; } }

        internal RecordRow CaptureClosureRow { get { return _captureClosure; } }

        internal void MarkCaptureClosed(RecordRow row) { _captureClosure = row; }

        //◆ Derived from accepting a finalized row, exactly as the two closures above are, so it survives close and
        //◆  reopen and can never disagree with the accepted rows. The retained prefix is that row's own post-append
        //◆  Commands extent: the stable finalized boundary, which an operational Publication tail appended later
        //◆  does not move. Reached under the Commands slot, and read under the Evidence slot only by an operation
        //◆  that holds both, which is why finalizing takes both slots.
        internal bool Finalized { get { return _finalizedCommands != null; } }

        internal RecordPrefix FinalizedCommands { get { return _finalizedCommands; } }

        //◆ The Evidence extent that same accepted row bound, kept beside the Commands one because a course that
        //◆  reopened a finalized record holds no Evidence prefix of its own, and this is the only extent its
        //◆  publication may name. Two callers supply it: a replay takes it from that row's own decoded body, and an
        //◆  append supplies this course's accepted prefix, which Finalizable has just proved equal to that row's
        //◆  extent or SealExistingEvidence has just accepted from it -- so that equality is this latch's own
        //◆  precondition. Null means, and means only, that the accepted row bound no Evidence, and a finalized row
        //◆  whose body did not decode is damage that latches neither extent, so an absence here is never a reading
        //◆  somebody failed to take.
        internal RecordPrefix FinalizedEvidence { get { return _finalizedEvidence; } }

        //◆ First finalized boundary wins, like the terminal latch: an exact retry converges on the accepted row and
        //◆  never re-latches, so the boundary a reader was given stays the one it was given. Both extents are latched
        //◆  in the one step, so they can never name two different rows.
        internal void MarkFinalized(RecordPrefix finalizedCommands, RecordPrefix finalizedEvidence)
        {
            if (_finalizedCommands != null) return;
            _finalizedCommands = finalizedCommands;
            _finalizedEvidence = finalizedEvidence;
        }

        internal RecordRow ActivationRow { get { return _activationRow; } }

        internal void AcceptActivationRow(RecordRow row) { _activationRow = row; }

        //◆ Null unless this exact key is the accepted one, so a different identity of the same family is a new fact
        //◆  rather than something that converges on an accepted row.
        internal RecordRow IdentifiedRow(string key)
        {
            RecordRow row;
            return _identified.TryGetValue(key, out row) ? row : null;
        }

        internal void AcceptIdentifiedRow(string key, RecordRow row) { _identified[key] = row; }

        //◆ The same law on the Evidence stream's own map, reached only under the Evidence slot.
        internal RecordRow EvidenceRow(string key)
        {
            RecordRow row;
            return _evidenceRows.TryGetValue(key, out row) ? row : null;
        }

        internal void AcceptEvidenceRow(string key, RecordRow row) { _evidenceRows[key] = row; }

        internal CommandRows Command(string admissionId)
        {
            CommandRows rows;
            return _commands.TryGetValue(admissionId, out rows) ? rows : null;
        }

        //◆ Fill this command's named slot and keep the other two as they stand, so a stage transition replaces one
        //◆  locator and never accumulates a history.
        internal void AcceptCommandRow(string admissionId, CommandFactKind kind, RecordRow row)
        {
            CommandRows existing = Command(admissionId);
            RecordRow admission = existing == null ? null : existing.Admission;
            RecordRow issuance = existing == null ? null : existing.Issuance;
            RecordRow uncertainty = existing == null ? null : existing.Uncertainty;
            RecordRow result = existing == null ? null : existing.Result;
            if (kind == CommandFactKind.Admission) admission = row;
            else if (kind == CommandFactKind.Issuance) issuance = row;
            else if (kind == CommandFactKind.Uncertainty) uncertainty = row;
            else result = row;
            _commands[admissionId] = new CommandRows(admission, issuance, uncertainty, result);
        }

        //◆ Admit exactly one cleanup of the owed handles at a time. True means this caller owns that duty and must
        //◆  end it; false means another cleanup is acting right now.
        internal bool TryBeginCleanup() { return Interlocked.CompareExchange(ref _cleaning, 1, 0) == 0; }

        internal void EndCleanup() { Interlocked.Exchange(ref _cleaning, 0); }

        //◆ Take the whole owed set and leave none behind, in one step. A handle retained after this step therefore
        //◆  stays retained: it is added to the live set, and no cleanup ever writes its own stale view back over it.
        internal IRecordFile[] TakeOwed()
        {
            lock (_gate)
            {
                IRecordFile[] taken = new IRecordFile[_owed.Count];
                for (int i = 0; i < taken.Length; i++) taken[i] = _owed[i];
                _owed.Clear();
                return taken;
            }
        }

        internal void RetainOwed(IRecordFile file)
        {
            lock (_gate) { _owed.Add(file); }
        }

        internal long UncertainEnd(RecordStream stream)
        {
            return stream == RecordStream.Commands ? _uncertainCommandsEnd : _uncertainEvidenceEnd;
        }

        internal void MarkUncertain(RecordStream stream, long end)
        {
            if (stream == RecordStream.Commands) _uncertainCommandsEnd = end;
            else _uncertainEvidenceEnd = end;
        }

        internal void ClearUncertain(RecordStream stream) { MarkUncertain(stream, 0); }
    }
}
