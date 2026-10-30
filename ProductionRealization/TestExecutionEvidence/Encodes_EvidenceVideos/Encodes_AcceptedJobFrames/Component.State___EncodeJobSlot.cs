// ◆ Exact-job custody and finite charged ownership through protocol calls, settlement and actual native holds.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal enum SlotClaim { Free, SameJob, Settle, InCall, OtherJob, Retiring, Capacity }

    // [Constraint] One bounded custody list, including calls finishing after a logical handoff. A native hold or
    //   outer caller still owns its charge after a cut/session/cursor ends. Read headroom covers previous+incoming
    //   R/S from the SAME producer-limit objects; S's actual producer transfer proof remains a receiving obligation.
    //   State calls no effect. Native gate may briefly enter this gate; no inverse lock/effect call is permitted.
    internal sealed class EncodeJobSlot
    {
        private readonly object _gate = new object();
        private readonly EncoderMemoryProfile _profile;
        private readonly ExecutionReadAdmissionLimits _history;
        private readonly SourceReadAdmissionLimits _inventory;
        private readonly string _scratchRoot;
        private readonly long _fixed, _readFloor;
        private Custody[] _custody = new Custody[0];
        private int _count;
        private Custody _held;
        private bool _retiring;
        private MachineSample _previous;
        private long _attempts, _preparationSerial;
        private NativeStanding _preparing, _sessionMemory, _decodeMemory;

        internal EncodeJobSlot(EncoderMemoryProfile profile, ExecutionReadAdmissionLimits history,
            SourceReadAdmissionLimits inventory, string scratchRoot)
        {
            if (profile == null || profile.MaxChargedBytesTotal <= 0 || profile.NativeReserveBytesPerSession <= 0 ||
                history == null || history.MaxScans <= 0 || history.MaxRetainedBytesPerScan <= 0 ||
                history.MaxRetainedBytesTotal < history.MaxRetainedBytesPerScan || history.MaxEncodedRevisionBytes <= 0 ||
                history.MaxDecodedRevisionBytes <= 0 || history.ScanLifetime <= TimeSpan.Zero || inventory == null ||
                inventory.MaxReads <= 0 || inventory.MaxStateBytesPerRead <= 0 || inventory.MaxStateBytesTotal < inventory.MaxStateBytesPerRead ||
                inventory.MaxDecodedRowBytes < history.MaxRetainedBytesPerScan || inventory.MaxDecodedRowBytes > inventory.MaxStateBytesPerRead || inventory.Lifetime <= TimeSpan.Zero)
                throw new ArgumentException("finite matched encoder and producer read limits are required");
            _profile = profile; _history = history; _inventory = inventory; _scratchRoot = scratchRoot;
            _readFloor = EncodeMemoryCharge.ReadFloor(history, inventory);
            // [Constraint] the opaque owner-context reserve is held from construction; no session, cut or Retired
            //   observation frees it. It is a deployment assumption, not measured provider bytes or a physical heap
            //   certificate.
            _fixed = EncodeMemoryCharge.Add(EncodeMemoryCharge.FixedOwner,
                EncodeMemoryCharge.Add(EncodeMemoryCharge.Text(scratchRoot), profile.NativeReserveBytesPerSession));
            long minimum = EncodeMemoryCharge.Add(_fixed, EncodeMemoryCharge.Add(_readFloor,
                EncodeMemoryCharge.Add(EncodeMemoryCharge.Custody, EncodeMemoryCharge.Array(4, 8))));
            if (minimum >= profile.MaxChargedBytesTotal) throw new ArgumentException("encoder capacity cannot admit its minimum read/control course");
        }
        internal EncoderMemoryProfile Profile { get { return _profile; } }
        internal ExecutionReadAdmissionLimits HistoryLimits { get { return _history; } }
        internal SourceReadAdmissionLimits InventoryLimits { get { return _inventory; } }
        internal long ChargedBytes { get { lock (_gate) return Total(); } }
        internal int RetainedJobs { get { lock (_gate) return _count; } }
        internal bool SessionMemoryHeld { get { lock (_gate) return _sessionMemory != null; } }
        internal bool NativeMemoryHeld { get { lock (_gate) return _preparing != null || _sessionMemory != null || _decodeMemory != null; } }

        internal SlotClaim Enter(JobRef job, ExecutionBinding binding, out OwedSettlement owed)
        {
            lock (_gate)
            {
                owed = null;
                if (_retiring) return SlotClaim.Retiring;
                Custody entry = Find(job);
                if (entry != null)
                {
                    if (entry.InCall || entry.Closing) return SlotClaim.InCall;
                    if (entry.Owed != null) { entry.InCall = true; owed = entry.Owed; return SlotClaim.Settle; }
                    if (ReferenceEquals(entry, _held)) { entry.InCall = true; return SlotClaim.SameJob; }
                    return SlotClaim.InCall;
                }
                if (_held != null) return SlotClaim.OtherJob;
                long retained = EncodeMemoryCharge.Add(EncodeMemoryCharge.Binding(binding), EncodeMemoryCharge.Job(job));
                long working = EncodeMemoryCharge.CallFloor(binding, job, _scratchRoot, _readFloor);
                long addition = EncodeMemoryCharge.Add(EncodeMemoryCharge.Custody, EncodeMemoryCharge.Add(retained, working));
                // [Constraint] old and new backing arrays overlap while growing; retained owned array capacity remains
                //   charged after removal.
                if (_count == _custody.Length)
                {
                    long next = _custody.Length == 0 ? 4 : 2L * _custody.Length;
                    if (next > int.MaxValue) return SlotClaim.Capacity;
                    addition = EncodeMemoryCharge.Add(addition, EncodeMemoryCharge.Array(next, 8));
                }
                if (!Fits(addition)) return SlotClaim.Capacity;
                entry = new Custody { Job = job, InCall = true, Retained = retained, Working = working };
                if (_count == _custody.Length)
                {
                    int next = _custody.Length == 0 ? 4 : _custody.Length * 2;
                    var expanded = new Custody[next];
                    for (int i = 0; i < _count; i++) expanded[i] = _custody[i];
                    _custody = expanded;
                }
                _custody[_count++] = entry; _held = entry;
                return SlotClaim.Free;
            }
        }
        // [Constraint] Lower-level State challenge seam; production asks Enter with its actual binding.
        internal SlotClaim Claim(JobRef job)
        {
            OwedSettlement ignored;
            lock (_gate)
            {
                Custody entry = Find(job);
                if (_retiring) return SlotClaim.Retiring;
                if (entry != null && entry.Owed != null) return SlotClaim.InCall;
                return Enter(job, null, out ignored);
            }
        }
        internal bool Prepare(JobRef job, EncodeJob encode)
        {
            long retained = EncodeMemoryCharge.Add(EncodeMemoryCharge.Input(encode), 4096);
            long working = EncodeMemoryCharge.Working(encode, 0, _readFloor);
            lock (_gate)
            {
                Custody entry = Find(job);
                if (entry == null || !entry.InCall || !ReferenceEquals(entry, _held)) return false;
                working = Math.Max(entry.Working, working);
                long old = EncodeMemoryCharge.Add(entry.Retained, entry.Working);
                long replacement = EncodeMemoryCharge.Add(retained, working);
                if (replacement == long.MaxValue || replacement > _profile.MaxChargedBytesTotal - (Total() - old)) return false;
                entry.Retained = retained; entry.Working = working; entry.Prepared = true;
                return true;
            }
        }
        internal void Hold(JobRef job, ExclusionAnswer exclusion, EncodeJob encode, IEncodeSession session)
        {
            lock (_gate)
            {
                if (_held == null || !Same(_held.Job, job)) return;
                if (encode != null && !_held.Prepared) throw new ArgumentException("encode inputs must be admitted before Processing/holding");
                _held.Exclusion = exclusion; _held.Encode = encode; _held.Session = session;
            }
        }
        internal IEncodeSession HeldSession(JobRef job) { lock (_gate) return Held(job) ? _held.Session : null; }
        internal EncodeJob HeldEncode(JobRef job) { lock (_gate) return Held(job) ? _held.Encode : null; }
        internal ExclusionAnswer HeldExclusion(JobRef job) { lock (_gate) return Held(job) ? _held.Exclusion : null; }
        internal AttemptOpening HeldOpening(JobRef job) { lock (_gate) return Held(job) ? _held.Opening : null; }
        internal EncodeStatus? LastAnswer(JobRef job) { lock (_gate) return Held(job) ? _held.Answer : (EncodeStatus?)null; }
        internal PendingReason AbandonReason(JobRef job) { lock (_gate) return Held(job) ? _held.Abandoning : PendingReason.None; }
        internal ContentBinding HeldCandidate(JobRef job) { lock (_gate) return Held(job) ? _held.Candidate : null; }
        internal void Opened(JobRef job, AttemptOpening opening) { lock (_gate) { if (Held(job)) _held.Opening = opening; } }
        internal void Note(JobRef job, EncodeStatus answer) { lock (_gate) { if (Held(job)) _held.Answer = answer; } }
        internal void Abandoning(JobRef job, PendingReason reason) { lock (_gate) { if (Held(job)) _held.Abandoning = reason; } }
        internal void ObserveCandidate(JobRef job, ContentBinding binding)
        { lock (_gate) { if (Held(job) && _held.Candidate == null) _held.Candidate = binding; } }
        // [Constraint] Keep InCall/charge through the actual outer finally, including after Owe/Settled/Release.
        internal void Release(JobRef job)
        {
            lock (_gate)
            {
                if (!Held(job)) return;
                _held.Closing = true; _held = null;
            }
        }
        internal void EndCall(JobRef job)
        {
            lock (_gate)
            {
                Custody entry = Find(job);
                if (entry == null) return;
                entry.InCall = false;
                ApplyEnd(entry);
            }
        }
        internal void Retire() { lock (_gate) _retiring = true; }
        internal MachineSample Previous() { lock (_gate) return _previous; }
        internal void Sampled(MachineSample sample) { lock (_gate) { if (sample != null) _previous = sample; } }
        internal long NextAttempt() { lock (_gate) return ++_attempts; }
        internal void Owe(OwedSettlement owed)
        {
            lock (_gate)
            {
                Custody entry = Find(owed.Job);
                if (entry == null) throw new ArgumentException("settlement has no admitted custody");
                entry.Owed = owed; DeferSize(entry, owed);
            }
        }
        internal void Settled(JobRef job)
        {
            lock (_gate)
            {
                Custody entry = Find(job);
                if (entry == null) return;
                entry.Closing = true;
                if (ReferenceEquals(_held, entry)) _held = null;
                ApplyEnd(entry);
            }
        }
        internal ExclusionAnswer Hand(JobRef job, OwedSettlement owed)
        {
            lock (_gate)
            {
                Custody entry = Find(job);
                if (entry == null) throw new ArgumentException("handoff has no admitted custody");
                ExclusionAnswer exclusion = entry.Exclusion;
                if (ReferenceEquals(_held, entry)) _held = null;
                entry.Encode = null; entry.Session = null; entry.Exclusion = null; entry.Opening = null;
                entry.Answer = null; entry.Candidate = null; entry.Owed = owed;
                DeferSize(entry, owed);
                return exclusion;
            }
        }
        // [Constraint] Re-decode only; terminal compact phases never reclaim a native slot.
        internal bool Reclaim(JobRef job, ExclusionAnswer exclusion)
        {
            lock (_gate)
            {
                if (_held != null) return false;
                Custody entry = Find(job);
                if (entry == null || entry.Owed == null || entry.Owed.Encode == null) return false;
                _held = entry; entry.Encode = entry.Owed.Encode; entry.Candidate = entry.Owed.Binding;
                entry.Owed = null; entry.Exclusion = exclusion; entry.Answer = EncodeStatus.Finalized;
                entry.PendingSize = false;
                return true;
            }
        }
        internal long PrepareEncoder(EncodeJob encode)
        { return PrepareNative(encode, encode == null ? null : encode.ScratchLocator, EncodeMemoryCharge.Working(encode, 0, _readFloor)); }
        internal long PrepareDecode(string path, int expectedFrames)
        { return PrepareNative(null, path, EncodeMemoryCharge.Add(_readFloor, EncodeMemoryCharge.Add(EncodeMemoryCharge.KeyPeak(null, null, path), EncodeMemoryCharge.Decode(expectedFrames, 0)))); }
        private long PrepareNative(EncodeJob encode, string path, long working)
        {
            lock (_gate)
            {
                if (_retiring || _preparing != null || _preparationSerial == long.MaxValue || working == long.MaxValue) return 0;
                Custody borrowed = null;
                for (int at = 0; at < _count; at++)
                {
                    Custody entry = _custody[at];
                    if (encode != null ? ReferenceEquals(entry.Encode, encode) || entry.Owed != null && ReferenceEquals(entry.Owed.Encode, encode)
                        : string.Equals(path, entry.Encode == null ? entry.Owed == null ? null : entry.Owed.ScratchLocator : entry.Encode.ScratchLocator, StringComparison.OrdinalIgnoreCase))
                    { borrowed = entry; break; }
                }
                if (borrowed != null && working > borrowed.Working) return 0;
                long bytes = borrowed == null ? EncodeMemoryCharge.Add(128, EncodeMemoryCharge.Add(EncodeMemoryCharge.Input(encode), working)) : 0;
                if (!Fits(bytes)) return 0;
                long id = ++_preparationSerial;
                _preparing = new NativeStanding { Id = id, Borrowed = borrowed, Bytes = bytes, Encode = encode, Path = path };
                if (borrowed != null) borrowed.NativeHolds++;
                return id;
            }
        }
        internal bool AdmitSession(long preparation)
        {
            lock (_gate)
            {
                if (_preparing == null || _preparing.Id != preparation || _sessionMemory != null) return false;
                _sessionMemory = _preparing; _preparing = null; return true;
            }
        }
        internal bool AdmitDecode(long preparation)
        {
            lock (_gate)
            {
                if (_preparing == null || _preparing.Id != preparation || _decodeMemory != null) return false;
                _decodeMemory = _preparing; _preparing = null; return true;
            }
        }
        internal void EndPreparation(long preparation)
        { lock (_gate) { if (_preparing != null && _preparing.Id == preparation) { NativeStanding ended = _preparing; _preparing = null; EndNative(ended); } } }
        internal void SessionReleased()
        { lock (_gate) { NativeStanding ended = _sessionMemory; _sessionMemory = null; EndNative(ended); } }
        internal void DecodeReleased()
        { lock (_gate) { NativeStanding ended = _decodeMemory; _decodeMemory = null; EndNative(ended); } }
        private void EndNative(NativeStanding ended)
        {
            if (ended == null || ended.Borrowed == null) return;
            ended.Borrowed.NativeHolds--; ApplyEnd(ended.Borrowed);
        }
        private void DeferSize(Custody entry, OwedSettlement owed)
        {
            entry.PendingRetained = EncodeMemoryCharge.Settlement(owed);
            entry.PendingWorking = owed.Encode == null ? EncodeMemoryCharge.Add(_readFloor,
                EncodeMemoryCharge.KeyPeak(owed.OriginalBinding, owed.Job, owed.ScratchLocator)) : entry.Working;
            entry.PendingSize = true;
        }
        private void ApplyEnd(Custody entry)
        {
            if (entry.InCall || entry.NativeHolds != 0) return;
            if (entry.Closing) { if (ReferenceEquals(_held, entry)) _held = null; Remove(entry); return; }
            if (entry.PendingSize)
            { entry.Retained = entry.PendingRetained; entry.Working = entry.PendingWorking; entry.PendingSize = false; }
        }
        private void Remove(Custody entry)
        {
            for (int i = 0; i < _count; i++)
            {
                if (!ReferenceEquals(_custody[i], entry)) continue;
                for (int j = i + 1; j < _count; j++) _custody[j - 1] = _custody[j];
                _custody[--_count] = null;
                return;
            }
        }
        private bool Held(JobRef job) { return _held != null && Same(_held.Job, job); }
        private Custody Find(JobRef job)
        { for (int i = 0; i < _count; i++) if (Same(_custody[i].Job, job)) return _custody[i]; return null; }
        private bool Fits(long addition) { return addition != long.MaxValue && addition <= _profile.MaxChargedBytesTotal - Total(); }
        private long Total()
        {
            long bytes = EncodeMemoryCharge.Add(_fixed, EncodeMemoryCharge.Array(_custody.Length, 8));
            for (int i = 0; i < _count; i++) bytes = EncodeMemoryCharge.Add(bytes,
                EncodeMemoryCharge.Add(EncodeMemoryCharge.Custody, EncodeMemoryCharge.Add(_custody[i].Retained, _custody[i].Working)));
            if (_preparing != null) bytes = EncodeMemoryCharge.Add(bytes, _preparing.Bytes);
            if (_sessionMemory != null) bytes = EncodeMemoryCharge.Add(bytes, _sessionMemory.Bytes);
            if (_decodeMemory != null) bytes = EncodeMemoryCharge.Add(bytes, _decodeMemory.Bytes);
            return bytes;
        }
        private sealed class Custody
        {
            internal JobRef Job;
            internal bool InCall, Prepared, Closing, PendingSize;
            internal int NativeHolds;
            internal long Retained, Working, PendingRetained, PendingWorking;
            internal EncodeJob Encode;
            internal IEncodeSession Session;
            internal ExclusionAnswer Exclusion;
            internal AttemptOpening Opening;
            internal EncodeStatus? Answer;
            internal PendingReason Abandoning;
            internal ContentBinding Candidate;
            internal OwedSettlement Owed;
        }
        private sealed class NativeStanding
        {
            internal long Id, Bytes;
            internal Custody Borrowed;
            internal EncodeJob Encode;
            internal string Path;
        }
        private static bool Same(JobRef a, JobRef b)
        {
            return a != null && b != null && string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(a.JobId, b.JobId) && string.Equals(a.TriggerId, b.TriggerId) && a.AcceptedRevision == b.AcceptedRevision;
        }
    }
}
