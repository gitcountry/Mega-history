//◆ Scope: Admit one operation per stream and retain its accepted state and first terminal.
using System.Collections.Generic;
using System.Threading;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord
{
    internal sealed class RecordCourseState
    {
        //◆ Invariant:    One slot per stream serializes its prefix, standing and row map. Held Evidence work does not
        //◆               block an ordinary Commands append.
        private int _commandsOperation;
        private int _evidenceOperation;
        private RecordPrefix _commandsPrefix;
        private RecordPrefix _evidencePrefix;
        private TerminalSnapshot _terminal;
        //◆ Invariant:    Open publishes acquired state before marking the course open. Retirement clears that fence.
        private int _open;
        //◆ BoundInference:
        //◆   From:       A failed submission with an unknown end.
        //◆   Warrants:   Only that stream becomes unestablished. It refuses further append until a fresh open reads it
        //◆               again. An Evidence open or replay failure alone does not set this standing.
        private bool _commandsUnestablished;
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the Evidence standing with Interlocked while the Commands standing is a plain bool.
        //◇   Because:    The Evidence standing is read from the Commands slot as well as its own, by the course's
        //◇               end-unestablished question and by handoff selection, so it crosses slots. The Commands
        //◇               standing is only read under the Commands slot, whose own begin and end interlocks fence
        //◇               it. Making them symmetric would add a claim neither read needs.
        private int _evidenceUnestablished;
        //◆ Invariant:    Reflush a known uncertain end before acknowledging Existing for a key accepted under that
        //◆               unproved flush.
        private long _uncertainCommandsEnd;
        private long _uncertainEvidenceEnd;
        //◆ Invariant:    Keep locators and canonical payload digests rather than resident facts. A value the contract
        //◆               needs is read back from its bounded row.
        private RecordRow _activationRow;
        private bool _recordingClosed;
        private RecordRow _captureClosure;
        private RecordPrefix _finalizedCommands;
        private RecordPrefix _finalizedEvidence;
        private readonly Dictionary<string, CommandRows> _commands = new Dictionary<string, CommandRows>();
        //◆ Invariant:    Identified Commands facts are keyed by family and identity outside the per-command slots.
        private readonly Dictionary<string, RecordRow> _identified = new Dictionary<string, RecordRow>();
        //◆ Invariant:    Evidence keys belong to the Evidence slot. No ordinary append mutates a map owned by the other
        //◆               slot.
        private readonly Dictionary<string, RecordRow> _evidenceRows = new Dictionary<string, RecordRow>();
        //◆ Invariant:    Retain exact handles whose close is unestablished. The gate protects the shared set while
        //◆               actual closes run outside it.
        private readonly object _gate = new object();
        private readonly List<IRecordFile> _owed = new List<IRecordFile>();
        //◆ BoundInference:
        //◆   From:       Another cleanup is active.
        //◆   Warrants:   The request reports Owed and cannot acquire new custody or wait behind the native close.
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

        //◆ Invariant:    The first accepted terminal proposal remains latched.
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
            return stream == RecordStream.Commands ? _commandsUnestablished : Interlocked.CompareExchange(ref _evidenceUnestablished, 0, 0) != 0;
        }

        internal void MarkUnestablished(RecordStream stream)
        {
            if (stream == RecordStream.Commands) _commandsUnestablished = true;
            else Interlocked.Exchange(ref _evidenceUnestablished, 1);
        }

        internal bool RecordingClosed { get { return _recordingClosed; } }

        internal void MarkRecordingClosed() { _recordingClosed = true; }

        //◆ Invariant:    Accepting or replaying the CaptureClosed row restores the Evidence seal under its own slot.
        internal bool CaptureClosed { get { return _captureClosure != null; } }

        internal RecordRow CaptureClosureRow { get { return _captureClosure; } }

        internal void MarkCaptureClosed(RecordRow row) { _captureClosure = row; }

        //◆ Invariant:    The accepted finalized row fixes Commands at its post-append extent across reopen and later
        //◆               operational append. Finalization holds both stream slots.
        internal bool Finalized { get { return _finalizedCommands != null; } }

        internal RecordPrefix FinalizedCommands { get { return _finalizedCommands; } }

        //◆ BoundInference:
        //◆   From:       FinalizedEvidence.
        //◆   Warrants:   Replay latches Evidence from the decoded finalized row, even after reopen without a handle.
        //◆               Append latches the accepted course prefix only after Finalizable establishes equality with
        //◆               the row. Null means that row bound no Evidence.
        //◆               Null is never an unattempted read or a damaged finalized payload.
        internal RecordPrefix FinalizedEvidence { get { return _finalizedEvidence; } }

        //◆ Invariant:    The first finalized row latches both extents together. Exact retry cannot replace either one.
        internal void MarkFinalized(RecordPrefix finalizedCommands, RecordPrefix finalizedEvidence)
        {
            if (_finalizedCommands != null) return;
            _finalizedCommands = finalizedCommands;
            _finalizedEvidence = finalizedEvidence;
        }

        internal RecordRow ActivationRow { get { return _activationRow; } }

        internal void AcceptActivationRow(RecordRow row) { _activationRow = row; }

        internal RecordRow IdentifiedRow(string key)
        {
            RecordRow row;
            return _identified.TryGetValue(key, out row) ? row : null;
        }

        internal void AcceptIdentifiedRow(string key, RecordRow row) { _identified[key] = row; }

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

        //◆ BoundInference:
        //◆   From:       Cleanup admission true.
        //◆   Warrants:   The caller owns this cleanup. False means another cleanup already acts.
        internal bool TryBeginCleanup() { return Interlocked.CompareExchange(ref _cleaning, 1, 0) == 0; }

        internal void EndCleanup() { Interlocked.Exchange(ref _cleaning, 0); }

        //◆ Invariant:    Taking the owed set cannot erase a handle retained after the take. The live set is never
        //◆               replaced by a stale snapshot.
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
