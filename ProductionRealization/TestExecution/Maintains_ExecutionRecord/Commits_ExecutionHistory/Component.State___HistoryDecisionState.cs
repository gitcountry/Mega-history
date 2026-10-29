// ◆ Bounded header, latest-command metadata and exact writer candidates derived from validated revisions.
using System;
using System.Collections.Generic;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] metadata capacity is memory admission, never a claimed distinct count or product command cap.
    //   An overflow cannot establish complete command predicates; callers must continue with bounded extra passes
    //   before asking a decision rule. No partial table is a history, and high water is never substituted for count.
    internal sealed class HistoryDecisionState
    {
        private readonly HistoryMemoryLimits _limits;
        private HistoryDecisionProbe _probe;
        private Dictionary<long, int> _positions;
        private Slot[] _slots;
        private long _baseBytes;
        private int _count;
        private bool _keyless;
        private bool _overflow;
        private bool _factKeyless;
        private bool _complete;
        private ExecutionBinding _binding;
        private long _revision;
        private ActivationSnapshot _activation;
        private long _highWater;
        private TerminalSnapshot _terminal;
        private CommandRecordingClosure _closure;
        private long _headerBytes;
        private long _bindingBytes;
        private long _candidateBytes;
        private long _firstBytes;
        private long _lastBytes;
        private long _sessionBytes;
        private CommandFact _candidate;
        private long? _candidateSequence;
        private LifecycleFact _firstIdentity;
        private LifecycleFact _lastIdentity;
        private ObservedSession _matchingEndedSession;
        private ObservedEffect? _lastCleanup;
        private ObservedEffect? _latestCleanup;
        private long _latestCleanupRevision = long.MinValue;
        private bool _deadline;
        private bool _participant;
        private bool _delivery;
        private long _lifecycleCount;
        private long? _windowLower;
        private bool _windowMore, _windowsComplete, _windowClosed;
        private long _allCommands;
        private int _allMaximum, _allAuthored;
        private bool _allAdmission, _allEnded, _allAuthoredUnknown;
        private HistoryCommandLocation _firstAuthored;
        private CommandOutcomeView _outcomeFold;
        private List<HistoryCommandLocation> _pageLocations;
        private int _pageMaximum;
        private long _pageAfter, _pageEligible, _pageReservation;

        internal HistoryDecisionState(HistoryMemoryLimits limits) { _limits = limits; }
        internal void Reset(HistoryDecisionProbe probe, long retainedContextBytes)
        {
            Clear();
            HistoryMemoryLimits limits = _limits; _probe = probe;
            _baseBytes = checked(4096L + 512L * limits.CommandCapacity + limits.Read.MaxEncodedRevisionBytes + HistoryProbe.RetainedBytes(probe) + retainedContextBytes);
            if (_baseBytes > limits.Read.MaxRetainedBytesPerScan) throw new ArgumentException("compact history configuration exceeds retained capacity");
            _slots = new Slot[limits.CommandCapacity];
            _positions = new Dictionary<long, int>(limits.CommandCapacity);
            _outcomeFold = new CommandOutcomeView(false, probe == null ? null : probe.ExcludedSequence, 0, false, false, false, false, null, null);
            if (probe != null && probe.Command != null)
            {
                if (probe.Command.Kind == ExecutionReadKind.CommandSequence) _candidateSequence = probe.Command.Sequence;
                if (probe.Command.Kind == ExecutionReadKind.CommandReference && probe.Command.Reference != null) _candidateSequence = probe.Command.Reference.Sequence;
            }
        }

        internal void Clear()
        {
            _probe = null; _positions = null; _slots = null; _baseBytes = 0; _count = 0;
            _keyless = false; _overflow = false; _factKeyless = false; _complete = false;
            _binding = null; _revision = 0; _activation = null; _highWater = 0; _terminal = null; _closure = null;
            _headerBytes = 0; _bindingBytes = 0; _candidateBytes = 0; _firstBytes = 0; _lastBytes = 0; _sessionBytes = 0;
            _candidate = null; _candidateSequence = null; _firstIdentity = null; _lastIdentity = null; _matchingEndedSession = null;
            _lastCleanup = null; _latestCleanup = null; _latestCleanupRevision = long.MinValue;
            _deadline = false; _participant = false; _delivery = false; _lifecycleCount = 0;
            _windowLower = null; _windowMore = false; _windowsComplete = false; _windowClosed = false; _allCommands = 0; _allMaximum = 0; _allAuthored = 0;
            _allAdmission = false; _allEnded = false; _allAuthoredUnknown = false; _firstAuthored = null; _outcomeFold = null;
            _pageLocations = null; _pageMaximum = 0; _pageAfter = -1; _pageEligible = 0; _pageReservation = 0;
        }
        internal long RetainedBytes { get { return _baseBytes + _headerBytes + _bindingBytes + _candidateBytes + _firstBytes + _lastBytes + _sessionBytes + _pageReservation; } }
        internal bool WithinCapacity { get { return RetainedBytes <= _limits.Read.MaxRetainedBytesPerScan; } }
        internal bool CommandKeysEstablished { get { return !_keyless; } }
        internal bool CommandTableComplete { get { return _complete && (!_overflow || _windowsComplete) && !_keyless; } }
        internal bool Overflowed { get { return _overflow; } }
        internal bool WindowsComplete { get { return _windowsComplete; } }
        internal bool MoreWindows { get { return _windowMore; } }
        internal CommandOutcomeView OutcomeFold { get { return _outcomeFold; } }
        internal void SaveOutcomeFold(CommandOutcomeView fold) { _outcomeFold = fold; }
        internal bool FactKeysEstablished { get { return !_factKeyless; } }
        internal bool AuthoredKeysEstablished
        { get { if (_keyless || _overflow && !_windowsComplete || _allAuthoredUnknown) return false; for (int i = 0; i < _count; i++) if (_slots[i].AuthoredUnknown) return false; return true; } }
        internal int IndexedCommands { get { return _count; } }
        internal CommandFact Candidate { get { return _candidate; } }
        internal LifecycleFact LastIdentity { get { return _lastIdentity; } }
        internal HistoryHeader Header { get { return new HistoryHeader(_binding, _revision, _activation, _highWater, _terminal, _closure); } }
        internal long? DistinctCount { get { return _keyless ? (long?)null : _overflow ? _allCommands : _count; } }
        internal long LifecycleCount { get { return _lifecycleCount; } }
        internal ObservedEffect? LatestCleanup { get { return _latestCleanup; } }
        internal bool TerminalDeliverySettled { get { return _delivery; } }

        // [Constraint] accepted only after the same codec validates this next revision. A failed capacity check
        //   invalidates this derivation; the caller must discard it, never expose its partial header/candidate.
        internal bool Observe(HistoryDecodedRevision decoded, long startOffset, long endOffset, string previousDigest, bool hadTerminal, bool hadClosure)
        {
            if (decoded == null || decoded.Status != HistoryFrameStatus.Valid || decoded.Revision != _revision + 1) return false;
            HistoryDelta delta = decoded.Delta;
            long headerCharge = decoded.Parts.Activation + decoded.Parts.Terminal + decoded.Parts.Closure;
            long bindingCharge = HistoryFormat.RetainedBindingBytes(decoded.Binding);
            if (headerCharge + bindingCharge - _bindingBytes > _limits.Read.MaxRetainedBytesPerScan - RetainedBytes) return false;
            _bindingBytes = bindingCharge;
            _binding = decoded.Binding; _revision = decoded.Revision;
            if (delta.Activation != null) _activation = delta.Activation;
            if (delta.Terminal != null) _terminal = delta.Terminal;
            if (delta.Closure != null) _closure = delta.Closure;
            _headerBytes += headerCharge;
            _highWater = Math.Max(_highWater, delta.HighWater);
            if (delta.Command != null && !ObserveCommand(delta.Command, decoded.Parts.Command, decoded.Revision, startOffset, endOffset, previousDigest, decoded.TailDigest, hadTerminal, hadClosure)) return false;
            if (delta.Appended != null && !ObserveLifecycle(delta.Appended, decoded.Parts.Fact)) return false;
            return WithinCapacity;
        }

        internal void Establish() { _complete = true; }

        // [Constraint] overflow uses disjoint sequence windows: each full pass retains the smallest capacity keys
        //   strictly above its prior lower bound. The maximum retained key only decreases during a pass, so a newly
        //   admitted key's first occurrence has never been skipped earlier in that pass. Replacements keep that first
        //   position and update its full authenticated latest location/raw disposition. No unseen key is counted.
        internal bool ObserveMetadata(HistoryDecodedRevision decoded, long startOffset, long endOffset, string previousDigest, bool hadTerminal, bool hadClosure)
        {
            return decoded.Delta.Command == null || ObserveCommand(decoded.Delta.Command, decoded.Parts.Command, decoded.Revision,
                startOffset, endOffset, previousDigest, decoded.TailDigest, hadTerminal, hadClosure);
        }

        internal void CloseWindow()
        {
            if (_windowClosed) return;
            _windowClosed = true;
            if (_overflow)
            {
                _allCommands += _count;
                for (int i = 0; i < _count; i++)
                {
                    Slot slot = _slots[i];
                    _allMaximum = Math.Max(_allMaximum, slot.SoftFailures);
                    _allAdmission |= slot.AdmissionMatch; _allEnded |= slot.EndedMatch; _allAuthoredUnknown |= slot.AuthoredUnknown;
                    if (slot.AuthoredMatch)
                    {
                        if (_allAuthored < 2) _allAuthored++;
                        if (_firstAuthored == null || slot.FirstOffset < _firstAuthored.FirstOffset) _firstAuthored = LocationAt(i);
                    }
                }
            }
            CollectPageWindow();
            _windowsComplete = !_windowMore;
        }

        internal void NextWindow()
        {
            long maximum = _slots[0].Sequence;
            for (int i = 1; i < _count; i++) maximum = Math.Max(maximum, _slots[i].Sequence);
            _windowLower = maximum; _count = 0; _positions.Clear(); _windowMore = false; _windowClosed = false;
        }

        internal bool PrepareCommandPage(int maximum, long afterOffset)
        {
            long reservation = 512L * maximum;
            if (reservation > _limits.Read.MaxRetainedBytesPerScan - (RetainedBytes - _pageReservation)) return false;
            _pageReservation = reservation; _pageMaximum = maximum; _pageAfter = afterOffset; _pageEligible = 0;
            _pageLocations = new List<HistoryCommandLocation>();
            return true;
        }
        internal int PageLocationsCount { get { return _pageLocations == null ? 0 : _pageLocations.Count; } }
        internal bool MorePageLocations { get { return _pageLocations != null && _pageEligible > _pageLocations.Count; } }
        internal HistoryCommandLocation PageLocation(int index) { return _pageLocations[index]; }
        internal void CollectCompletePage() { CollectPageWindow(); }
        internal void RestartWindowsForPage()
        {
            _windowLower = null; _count = 0; _positions.Clear(); _windowMore = false; _windowClosed = false; _windowsComplete = false;
            _allCommands = 0; _allMaximum = 0; _allAuthored = 0; _allAdmission = false; _allEnded = false; _allAuthoredUnknown = false; _firstAuthored = null;
        }

        private void CollectPageWindow()
        {
            if (_pageLocations == null) return;
            for (int i = 0; i < _count; i++)
            {
                if (_slots[i].FirstOffset <= _pageAfter) continue;
                _pageEligible++;
                int at = _pageLocations.Count;
                if (at == _pageMaximum)
                {
                    if (_slots[i].FirstOffset >= _pageLocations[at - 1].FirstOffset) continue;
                    at--;
                }
                else _pageLocations.Add(LocationAt(i));
                HistoryCommandLocation location = LocationAt(i);
                while (at > 0 && _pageLocations[at - 1].FirstOffset > location.FirstOffset)
                { _pageLocations[at] = _pageLocations[at - 1]; at--; }
                _pageLocations[at] = location;
            }
        }

        // [Constraint] the first encountered current authored-ID match is the old writer's Admit candidate. Public
        //   authored-ID selection separately refuses an ambiguous semantic key; it does not borrow this writer rule.
        internal long? FirstAuthoredSequence(string authoredId)
        {
            if (_overflow) return _firstAuthored == null ? (long?)null : _firstAuthored.Sequence;
            for (int i = 0; i < _count; i++) if (_slots[i].AuthoredMatch) return _slots[i].Sequence;
            return null;
        }
        internal int AuthoredMatches
        {
            get { if (_overflow) return _allAuthored; int matches = 0; for (int i = 0; i < _count; i++) if (_slots[i].AuthoredMatch) matches++; return matches; }
        }
        internal HistoryCommandLocation FirstAuthoredLocation
        {
            get { if (_overflow) return _firstAuthored; for (int i = 0; i < _count; i++) if (_slots[i].AuthoredMatch) return LocationAt(i); return null; }
        }

        internal HistoryCommandLocation LocationAt(int index)
        {
            Slot slot = _slots[index];
            return new HistoryCommandLocation(slot.Sequence, slot.FirstOffset, slot.Revision, slot.StartOffset, slot.EndOffset,
                slot.PreviousDigest, slot.TailDigest, slot.HadTerminal, slot.HadClosure);
        }

        internal HistoryCommandLocation LocationOf(long sequence)
        { int index; return _positions.TryGetValue(sequence, out index) ? LocationAt(index) : null; }

        internal CommandsView Commands()
        {
            int maximum = 0;
            bool admission = false;
            for (int i = 0; i < _count; i++)
            {
                maximum = Math.Max(maximum, _slots[i].SoftFailures);
                admission |= _slots[i].AdmissionMatch;
            }
            return new CommandsView(_binding.ExecutionId, _revision, CommandTableComplete, _overflow ? _allCommands : _count, _highWater,
                HistoryRevision.CommandBound, _closure != null, _overflow ? _allMaximum : maximum, _candidate,
                _probe == null ? null : _probe.AdmissionId, _overflow ? _allAdmission : admission);
        }

        internal EndingView Ending()
        {
            return new EndingView(_binding.ExecutionId, _revision, _highWater, _complete, _firstIdentity, _lastCleanup,
                _deadline, _probe == null ? null : _probe.Participant, _participant, _terminal, _closure);
        }

        internal CommandDisposition DispositionAt(int index)
        {
            Slot slot = _slots[index];
            return new CommandDisposition(slot.Sequence, slot.Classification, slot.Stage, slot.ResultKind, slot.SoftFailures, slot.Uncertainty);
        }

        internal CommandOutcome ResolvedCommand()
        {
            CommandReference reference = _probe == null || _probe.Command == null ? null : _probe.Command.Reference;
            return _candidate != null && SameReference(_candidate.Admission.Reference, reference) ? HistoryRevision.Outcome(_candidate) : null;
        }

        internal ObservedSession EndedSession()
        {
            if (_overflow) return _allEnded ? _matchingEndedSession : null;
            for (int i = 0; i < _count; i++) if (_slots[i].EndedMatch) return _matchingEndedSession;
            return null;
        }

        // [Constraint] second-pass exact loading selects one known sequence, not an invented full reference. The
        //   caller still validates the whole requested prefix and the rule compares the candidate's actual key.
        internal void SelectCandidate(long? sequence)
        { _candidateSequence = sequence; _candidate = null; _candidateBytes = 0; }

        internal bool ObserveCandidate(HistoryDecodedRevision decoded)
        {
            CommandFact fact = decoded.Delta.Command;
            if (fact == null || fact.Admission == null || fact.Admission.Reference == null || !_candidateSequence.HasValue
                || fact.Admission.Reference.Sequence != _candidateSequence.Value) return true;
            if (decoded.Parts.Command > _limits.Read.MaxRetainedBytesPerScan - (RetainedBytes - _candidateBytes)) return false;
            _candidate = fact; _candidateBytes = decoded.Parts.Command;
            return true;
        }

        private bool ObserveCommand(CommandFact fact, long bytes, long revision, long startOffset, long endOffset, string previousDigest, string tailDigest, bool hadTerminal, bool hadClosure)
        {
            if (fact.Admission == null || fact.Admission.Reference == null) { _keyless = true; return true; }
            if (!ObserveCandidate(new HistoryDecodedRevision(HistoryFrameStatus.Valid, _binding, _revision, null,
                new HistoryDelta(null, fact, 0, null, null, null), 0, bytes, bytes, new HistoryRetainedParts(0, 0, bytes, 0, 0, 0)))) return false;
            long sequence = fact.Admission.Reference.Sequence;
            if (_windowLower.HasValue && sequence <= _windowLower.Value) return true;
            int at;
            if (!_positions.TryGetValue(sequence, out at))
            {
                if (_count == _slots.Length)
                {
                    _overflow = true; _windowMore = true;
                    at = 0;
                    for (int i = 1; i < _count; i++) if (_slots[i].Sequence > _slots[at].Sequence) at = i;
                    if (sequence > _slots[at].Sequence) return true;
                    _positions.Remove(_slots[at].Sequence);
                }
                else at = _count++;
                _positions.Add(sequence, at);
                if (_slots[at] == null) _slots[at] = new Slot();
                _slots[at].Sequence = sequence; _slots[at].FirstOffset = startOffset;
            }
            Slot slot = _slots[at];
            slot.Revision = revision; slot.StartOffset = startOffset; slot.EndOffset = endOffset;
            slot.PreviousDigest = previousDigest; slot.TailDigest = tailDigest;
            slot.HadTerminal = hadTerminal; slot.HadClosure = hadClosure;
            slot.Classification = fact.Admission.Classification; slot.Stage = fact.Stage;
            slot.ResultKind = fact.Result == null ? (ObjectiveResultKind?)null : fact.Result.Kind;
            slot.Uncertainty = fact.Uncertainty; slot.SoftFailures = fact.SoftFailureCount;
            ExecutionReadSelection command = _probe == null ? null : _probe.Command;
            slot.AuthoredMatch = command != null && command.Kind == ExecutionReadKind.CommandAuthoredId
                && fact.Admission.Meaning != null && string.Equals(fact.Admission.Meaning.AuthoredId, command.Identity);
            slot.AuthoredUnknown = fact.Admission.Meaning == null || fact.Admission.Meaning.AuthoredId == null;
            slot.AdmissionMatch = _probe != null && string.Equals(fact.Admission.Reference.AdmissionId, _probe.AdmissionId);
            ObservedSession ended = HistoryRevision.Outcome(fact).EndedSession;
            slot.EndedMatch = _probe != null && SameSession(ended, _probe.Session) && ended != null;
            if (slot.EndedMatch)
            {
                if (bytes > _limits.Read.MaxRetainedBytesPerScan - (RetainedBytes - _sessionBytes)) return false;
                _matchingEndedSession = ended; _sessionBytes = bytes;
            }
            return true;
        }

        private bool ObserveLifecycle(LifecycleFact fact, long bytes)
        {
            _lifecycleCount++;
            _factKeyless |= fact.Identity == null;
            if (fact.Kind == LifecycleFactKind.Cleanup)
            {
                _lastCleanup = fact.Effect;
                if (fact.Revision >= _latestCleanupRevision) { _latestCleanup = fact.Effect; _latestCleanupRevision = fact.Revision; }
            }
            _deadline |= fact.Kind == LifecycleFactKind.Deadline;
            _delivery |= fact.Kind == LifecycleFactKind.TerminalDelivery && (fact.Delivery == TerminalDeliveryStanding.Delivered || fact.Delivery == TerminalDeliveryStanding.Undeliverable);
            if (_probe != null && _probe.LifecycleIdentityRequested && fact.Kind == LifecycleFactKind.Participant && SameProcess(fact.Participant, _probe.Participant)) _participant = true;
            if (_probe == null || !_probe.LifecycleIdentityRequested || !string.Equals(fact.Identity, _probe.FactIdentity)) return true;
            bool needFirst = _probe.Command == null || _probe.Command.Kind != ExecutionReadKind.LifecycleIdentity;
            long additional = bytes - _lastBytes + (_firstIdentity == null && needFirst ? bytes : 0);
            if (additional > _limits.Read.MaxRetainedBytesPerScan - RetainedBytes) return false;
            if (_firstIdentity == null && needFirst) { _firstIdentity = fact; _firstBytes = bytes; }
            _lastIdentity = fact; _lastBytes = bytes;
            return true;
        }

        private static bool SameReference(CommandReference a, CommandReference b)
        { return a != null && b != null && string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence; }
        private static bool SameSession(ObservedSession a, ObservedSession b)
        { return a == null || b == null ? a == null && b == null : string.Equals(a.SessionId, b.SessionId) && a.Occurrence == b.Occurrence; }
        private static bool SameProcess(ParticipantIdentity a, ParticipantIdentity b)
        { return a == null || b == null ? a == null && b == null : a.Pid == b.Pid && a.StartTime.UtcTicks == b.StartTime.UtcTicks && string.Equals(a.Role, b.Role); }

        private sealed class Slot
        {
            internal long Sequence, FirstOffset, StartOffset, EndOffset, Revision;
            internal string PreviousDigest, TailDigest;
            internal bool HadTerminal, HadClosure, AuthoredMatch, AuthoredUnknown, AdmissionMatch, EndedMatch;
            internal EffectiveClassification Classification;
            internal CommandStage Stage;
            internal ObjectiveResultKind? ResultKind;
            internal int SoftFailures;
            internal UncertaintyKind Uncertainty;
        }
    }
}
