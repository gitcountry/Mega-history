//◆ Prioritize required pending windows and stills with short state-only admission decisions.
//◆ Best-known arts: bounded backpressure; explicit priority; short critical sections.
//◇ Minimal sufficiency: no sample queue, Record I/O or collaborator call occurs under this State owner.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal sealed class CapturePending
    {
        //◆ Every read/write of the representation below happens inside this one monitor; nothing inside it
        //◆  calls a surface, reads a clock or submits record/native work, so a held append never blocks the
        //◆  next command's own capture decision.
        private readonly object _gate = new object();
        private readonly List<string> _boundarySubmissions = new List<string>();
        //◆ This capture's accepted windows supply the closure's WindowIds. MaxWindows bounds membership.
        private readonly List<WindowFact> _windows = new List<WindowFact>();
        private readonly List<string> _stillIds = new List<string>();
        private readonly List<string> _gapIds = new List<string>();
        //◆ The observed loss of each window or still settled as not appended, kept until its own gap append
        //◆  lands. Retirement appends it, or skips it once that item landed after all, and never waits on it.
        private readonly List<GapFact> _pendingGaps = new List<GapFact>();
        private GapFact _gapDisclosure;
        private string _disclosedGapIdentity;
        //◆ Unsettled appends, unknown or (a command's window or still only) refused Busy, with the ORIGINAL cut
        //◆  each was submitted under, index-aligned. A retry resubmits that same immutable value under that same
        //◆  cut; nothing is re-identified, re-stamped or dropped while unknown, and a command item's own standing
        //◆  protection keeps its frames, while a boundary window holds no protection of its own.
        private readonly List<WindowFact> _owedWindows = new List<WindowFact>();
        private readonly List<MonotonicCut> _owedWindowCuts = new List<MonotonicCut>();
        private readonly List<StillFact> _owedStills = new List<StillFact>();
        private readonly List<MonotonicCut> _owedStillCuts = new List<MonotonicCut>();
        //◆ Index-aligned with those: per owed item, its submissions not known to have written nothing. Zero means
        //◆  each was refused before writing; an unanswered, Uncertain, landed or thrown one is never subtracted.
        private readonly List<int> _owedWindowUnknowns = new List<int>();
        private readonly List<int> _owedStillUnknowns = new List<int>();
        //◆ One active protected extent per authored command, index-aligned: the rule's own ProtectionSpec, kept
        //◆  so this command's ending measures the extent it actually protected and never a recomputed one.
        private readonly List<string> _protectionKeys = new List<string>();
        private readonly List<ProtectionSpec> _protectionSpecs = new List<ProtectionSpec>();
        //◆ The commands whose extent one caller is ending now: its own boundary while that runs, or one settle.
        //◆  Only that caller ends the extent, so two callers never both end one.
        private readonly List<string> _endingKeys = new List<string>();
        //◆ The single frozen uncertain sample and its original cut: one value, never a batch or second queue.
        private ResourceSample _uncertainSample;
        private MonotonicCut _uncertainSampleCut;
        private bool _sampleHeld;
        //◆ The closure this capture froze: a retry appends this identical value, so the same identity, cutoff,
        //◆  mark and membership reach the record however often retirement is asked.
        private CaptureClosure _closure;
        private ActivationSnapshot _activation;
        private CaptureTerms _terms;
        private MonotonicCut _executionCut;
        private ObservationTime _sourceCutoff;
        private int _owedBound;
        private bool _started;
        private bool _framesStarted;
        private bool _stopRequested;
        private bool _retired;
        //◆ Set only once a retirement actually established everything it owes: sources joined, membership
        //◆  frozen, and the closure appended, with no append still unsettled.
        //◆  _retired is raised far earlier, as soon as the sources joined, so it never means this.
        private bool _completed;

        //◆ Binds this owner to exactly one capture, its frozen capture terms and the execution's own cut. A
        //◆  second begin, or one after retirement, answers false: this owner is never re-begun or adopted.
        internal bool Begin(ActivationSnapshot activation, MonotonicCut executionCut)
        {
            lock (_gate)
            {
                if (_started || _retired) return false;
                _started = true;
                _activation = activation;
                _executionCut = executionCut;
                _terms = FrozenTerms(activation);
                int bound = _terms == null ? 0 : _terms.MaxOwedRecords;
                _owedBound = bound < 1 ? 1 : bound;
                return true;
            }
        }

        internal bool Started { get { lock (_gate) { return _started; } } }

        internal bool Retired { get { lock (_gate) { return _retired; } } }

        internal ActivationSnapshot Activation { get { lock (_gate) { return _activation; } } }

        //◆ The frozen capture terms, or null when this activation's resolution froze none. Null is unknown or
        //◆  deliberately absent coverage, never an invented default bound or cadence.
        internal CaptureTerms Terms { get { lock (_gate) { return _terms; } } }

        internal MonotonicCut ExecutionCut { get { lock (_gate) { return _executionCut; } } }

        internal void MarkFramesStarted() { lock (_gate) { _framesStarted = true; } }

        internal bool FramesStarted { get { lock (_gate) { return _framesStarted; } } }

        internal bool StopRequested { get { lock (_gate) { return _stopRequested; } } }

        //◆ Latches this capture's source cutoff and answers the latched value: the FIRST cutoff holds, so a
        //◆  later stop or retirement request can never move the boundary the sources were already given.
        internal ObservationTime LatchStop(ObservationTime sourceCutoff)
        {
            lock (_gate)
            {
                if (!_stopRequested)
                {
                    _stopRequested = true;
                    _sourceCutoff = sourceCutoff;
                }
                return _sourceCutoff;
            }
        }

        internal ObservationTime SourceCutoff { get { lock (_gate) { return _sourceCutoff; } } }

        internal bool TryMarkRetired()
        {
            lock (_gate)
            {
                if (_boundarySubmissions.Count != 0) return false;
                _retired = true;
                return true;
            }
        }

        //◆ The first submitter claims its identity before borrowing; retries claim only the exact owed value.
        internal bool ClaimBoundarySubmission(string windowId, WindowFact retry)
        {
            lock (_gate)
            {
                int at = IndexOfOwedWindow(windowId);
                if (retry == null ? _retired : at < 0 || !ReferenceEquals(_owedWindows[at], retry))
                    return false;
                if (_boundarySubmissions.Contains(windowId)) return false;
                _boundarySubmissions.Add(windowId);
                return true;
            }
        }

        internal void ReleaseBoundarySubmission(string windowId)
        {
            lock (_gate) { _boundarySubmissions.Remove(windowId); }
        }

        internal bool Completed { get { lock (_gate) { return _completed; } } }

        internal void MarkCompleted() { lock (_gate) { _completed = true; } }

        //◆ Closes future start admission for a capture that never began, in the one step that observes that:
        //◆  Begin and this decision take the same gate, and Begin raises _started before it reaches any source,
        //◆  so a capture seen unstarted here can never afterwards publish one. False means this capture did
        //◆  start and owns the ordinary retirement course instead.
        internal bool CloseUnusedAdmission()
        {
            lock (_gate)
            {
                if (_started) return false;
                _retired = true;
                return true;
            }
        }

        //◆ Holds this command's protected extent before the pool is asked to protect it, so a second extent for
        //◆  one command is refused here and the first keeps its coordinates. False means one already stands.
        internal bool RetainProtection(string key, ProtectionSpec protection)
        {
            lock (_gate)
            {
                if (IndexOfProtection(key) >= 0) return false;
                _protectionKeys.Add(key);
                _protectionSpecs.Add(protection);
                return true;
            }
        }

        //◆ The extent this command actually protected, or null when none stands.
        internal ProtectionSpec ProtectionOf(string key)
        {
            lock (_gate)
            {
                int at = IndexOfProtection(key);
                return at < 0 ? null : _protectionSpecs[at];
            }
        }

        //◆ A passive copy of exactly the extents this owner holds right now, in hold order: what an
        //◆  execution-level boundary may draw physical context from. It is a read of the same retained
        //◆  protections commands already own, so no second collection tracks them and the frozen MaxWindows
        //◆  the pool enforces bounds this copy too. Empty is an actual answer of none.
        internal ImmutableArray<ProtectionSpec> HeldProtections()
        {
            lock (_gate)
            {
                if (_protectionSpecs.Count == 0) return ImmutableArray<ProtectionSpec>.Empty;
                return ImmutableArray.Create(_protectionSpecs.ToArray());
            }
        }

        //◆ Forgets a positively ended extent. An extent left standing for an unknown append is deliberately
        //◆  kept, because its window may still be promised from this same retained coordinate.
        internal void DropProtection(string key)
        {
            lock (_gate)
            {
                int at = IndexOfProtection(key);
                if (at < 0) return;
                _protectionKeys.RemoveAt(at);
                _protectionSpecs.RemoveAt(at);
            }
        }

        //◆ Claims this command's extent for its own boundary. False means another caller is ending it right now.
        internal bool ClaimEnding(string key)
        {
            lock (_gate)
            {
                if (_endingKeys.Contains(key)) return false;
                _endingKeys.Add(key);
                return true;
            }
        }

        //◆ Claims a standing extent for its settle, in the same step that finds no caller holding it and no
        //◆  owed window or still of that command unsettled. False claims nothing, so its caller ends nothing.
        internal bool ClaimSettle(string key, CommandReference command)
        {
            lock (_gate)
            {
                if (_endingKeys.Contains(key) || IndexOfProtection(key) < 0 || OwesCommand(command)) return false;
                _endingKeys.Add(key);
                return true;
            }
        }

        internal void ReleaseEnding(string key)
        {
            lock (_gate) { _endingKeys.Remove(key); }
        }

        //◆ One accepted window joins this capture's membership once; a repeated identity is not a second
        //◆  member, so a retried append cannot duplicate a window in the closure.
        internal void RetainWindow(WindowFact window)
        {
            lock (_gate)
            {
                if (window == null || IndexOfWindow(window.WindowId) >= 0) return;
                _windows.Add(window);
            }
        }

        //◆ True once this capture accepted that window into its membership, which is what makes an accepted
        //◆  window's own identity answerable WITHOUT rebuilding it: the accepted value, its promised frames and
        //◆  its place in the closure are already established, so nothing may recompute or resubmit under it.
        //◇ RetainWindow deduplicates this same accepted collection.
        internal bool HasWindow(string windowId)
        {
            lock (_gate) { return IndexOfWindow(windowId) >= 0; }
        }

        internal void RetainStill(StillFact still)
        {
            lock (_gate)
            {
                if (still == null || IndexOfStill(still.StillId) >= 0) return;
                _stillIds.Add(still.StillId);
            }
        }

        internal void RetainGap(GapFact gap)
        {
            lock (_gate)
            {
                if (gap == null || IndexOfGap(gap.Identity) >= 0) return;
                _gapIds.Add(gap.Identity);
                int pending = IndexOfPendingGap(gap.Identity);
                if (pending >= 0) _pendingGaps.RemoveAt(pending);
            }
        }

        //◆ Keep and return the first gap payload for this identity until its append is established.
        internal GapFact PendGap(GapFact gap)
        {
            lock (_gate)
            {
                if (gap == null || IndexOfGap(gap.Identity) >= 0 || IndexOfGap(GapDisclosureIdentity(gap.Identity)) >= 0)
                    return null;
                int pending = IndexOfPendingGap(gap.Identity);
                if (pending >= 0) return _pendingGaps[pending];
                _pendingGaps.Add(gap);
                return gap;
            }
        }

        //◆ Reserved prefix for a Capture gap-write disclosure, distinct from source and member gap IDs.
        internal static string GapDisclosureIdentity(string original) { return "capture-gap-disclosure:" + original; }

        internal GapFact GapDisclosure { get { lock (_gate) { return _gapDisclosure; } } }

        internal void KeepGapDisclosure(string original, GapFact disclosure)
        {
            lock (_gate)
            {
                _disclosedGapIdentity = original;
                _gapDisclosure = disclosure;
            }
        }

        //◆ Once the disclosure lands, closure names it in place of the rejected gap.
        internal void AcceptGapDisclosure()
        {
            lock (_gate)
            {
                _gapIds.Add(_gapDisclosure.Identity);
                int pending = IndexOfPendingGap(_disclosedGapIdentity);
                if (pending >= 0) _pendingGaps.RemoveAt(pending);
                _gapDisclosure = null;
                _disclosedGapIdentity = null;
            }
        }

        internal ImmutableArray<GapFact> PendingGaps()
        {
            lock (_gate)
            {
                if (_pendingGaps.Count == 0) return ImmutableArray<GapFact>.Empty;
                return ImmutableArray.Create(_pendingGaps.ToArray());
            }
        }

        //◆ True while any owed window or still of this exact command is unsettled, so its protected extent is
        //◆  not ended while another unknown append of the same command still needs those frames borrowable.
        internal bool OwesCommand(CommandReference command)
        {
            lock (_gate)
            {
                for (int i = 0; i < _owedWindows.Count; i++)
                    if (SameCommand(_owedWindows[i].Command, command)) return true;
                for (int i = 0; i < _owedStills.Count; i++)
                    if (SameCommand(_owedStills[i].Command, command)) return true;
                return false;
            }
        }

        //◆ Admits one new sample for append only while this capture runs and a slot remains in the frozen owed
        //◆  bound. Required owed windows and stills hold their slots, so the optional sample is declined rather
        //◆  than taking custody they already have, and nothing already owed is dropped to make room.
        //◇ The bound is at least one slot: O75 makes the resource series a required per-run obligation of every
        //◇ run, so its single frozen uncertain value is not optional capacity the shared bound may remove.
        internal bool MayAdmitSample()
        {
            lock (_gate)
            {
                if (!_started || _retired) return false;
                int owed = _owedWindows.Count + _owedStills.Count + (_sampleHeld ? 1 : 0);
                return owed < _owedBound;
            }
        }

        //◆ Freezes the one original uncertain sample with its original cut. An already frozen value is kept:
        //◆  the first unknown append stays the exact value and cut every retry resubmits.
        internal bool FreezeUncertainSample(ResourceSample sample, MonotonicCut originalCut)
        {
            lock (_gate)
            {
                if (_sampleHeld || sample == null) return false;
                _sampleHeld = true;
                _uncertainSample = sample;
                _uncertainSampleCut = originalCut;
                return true;
            }
        }

        internal bool PeekUncertainSample(out ResourceSample sample, out MonotonicCut originalCut)
        {
            lock (_gate)
            {
                sample = _uncertainSample;
                originalCut = _uncertainSampleCut;
                return _sampleHeld;
            }
        }

        internal void SettleUncertainSample()
        {
            lock (_gate)
            {
                _sampleHeld = false;
                _uncertainSample = null;
                _uncertainSampleCut = default(MonotonicCut);
            }
        }

        //◆ Owes one unknown window append within the frozen bound. False means no slot is free, so this owner
        //◆  claims no custody it cannot keep and the caller's answer stays the truthful unknown.
        internal bool OweWindow(WindowFact window, MonotonicCut originalCut)
        {
            lock (_gate)
            {
                if (window == null || IndexOfOwedWindow(window.WindowId) >= 0) return false;
                if (!HasOwedSlot()) return false;
                _owedWindows.Add(window);
                _owedWindowCuts.Add(originalCut);
                _owedWindowUnknowns.Add(1);
                return true;
            }
        }

        //◆ The owed window at `skip` unsettled records, with its own original cut. A record keeps its place
        //◆  until it settles, so retries stay ordered and no owed record is skipped or overwritten.
        internal bool PeekOwedWindow(int skip, out WindowFact window, out MonotonicCut originalCut)
        {
            lock (_gate)
            {
                window = null;
                originalCut = default(MonotonicCut);
                if (skip < 0 || skip >= _owedWindows.Count) return false;
                window = _owedWindows[skip];
                originalCut = _owedWindowCuts[skip];
                return true;
            }
        }

        internal void SettleOwedWindow(string windowId)
        {
            lock (_gate)
            {
                int at = IndexOfOwedWindow(windowId);
                if (at < 0) return;
                _owedWindows.RemoveAt(at);
                _owedWindowCuts.RemoveAt(at);
                _owedWindowUnknowns.RemoveAt(at);
            }
        }

        //◆ Counts one more submission of an owed window before it reaches the record, and an answer that it was
        //◆  refused before writing after it; the original submission is counted when the window is owed.
        //◇ An item another flush settled meanwhile has no index, so a late answer to it changes nothing.
        internal void CountOwedWindowSubmission(string windowId)
        {
            lock (_gate)
            {
                int at = IndexOfOwedWindow(windowId);
                if (at >= 0) _owedWindowUnknowns[at] = _owedWindowUnknowns[at] + 1;
            }
        }

        internal void CountOwedWindowUnwritten(string windowId)
        {
            lock (_gate)
            {
                int at = IndexOfOwedWindow(windowId);
                if (at >= 0) _owedWindowUnknowns[at] = _owedWindowUnknowns[at] - 1;
            }
        }

        //◆ Settles an owed window only while each of its submissions was refused before writing, and says if it did.
        //◆  The caller decides that its original cut has elapsed; this owner reads no clock.
        internal bool SettleUnwrittenWindow(string windowId)
        {
            lock (_gate)
            {
                int at = IndexOfOwedWindow(windowId);
                if (at < 0 || _owedWindowUnknowns[at] != 0) return false;
                _owedWindows.RemoveAt(at);
                _owedWindowCuts.RemoveAt(at);
                _owedWindowUnknowns.RemoveAt(at);
                return true;
            }
        }

        internal bool OweStill(StillFact still, MonotonicCut originalCut)
        {
            lock (_gate)
            {
                if (still == null || IndexOfOwedStill(still.StillId) >= 0) return false;
                if (!HasOwedSlot()) return false;
                _owedStills.Add(still);
                _owedStillCuts.Add(originalCut);
                _owedStillUnknowns.Add(1);
                return true;
            }
        }

        internal bool PeekOwedStill(int skip, out StillFact still, out MonotonicCut originalCut)
        {
            lock (_gate)
            {
                still = null;
                originalCut = default(MonotonicCut);
                if (skip < 0 || skip >= _owedStills.Count) return false;
                still = _owedStills[skip];
                originalCut = _owedStillCuts[skip];
                return true;
            }
        }

        internal void SettleOwedStill(string stillId)
        {
            lock (_gate)
            {
                int at = IndexOfOwedStill(stillId);
                if (at < 0) return;
                _owedStills.RemoveAt(at);
                _owedStillCuts.RemoveAt(at);
                _owedStillUnknowns.RemoveAt(at);
            }
        }

        internal void CountOwedStillSubmission(string stillId)
        {
            lock (_gate)
            {
                int at = IndexOfOwedStill(stillId);
                if (at >= 0) _owedStillUnknowns[at] = _owedStillUnknowns[at] + 1;
            }
        }

        internal void CountOwedStillUnwritten(string stillId)
        {
            lock (_gate)
            {
                int at = IndexOfOwedStill(stillId);
                if (at >= 0) _owedStillUnknowns[at] = _owedStillUnknowns[at] - 1;
            }
        }

        internal bool SettleUnwrittenStill(string stillId)
        {
            lock (_gate)
            {
                int at = IndexOfOwedStill(stillId);
                if (at < 0 || _owedStillUnknowns[at] != 0) return false;
                _owedStills.RemoveAt(at);
                _owedStillCuts.RemoveAt(at);
                _owedStillUnknowns.RemoveAt(at);
                return true;
            }
        }

        internal int OwedCount
        {
            get
            {
                lock (_gate)
                {
                    return _owedWindows.Count + _owedStills.Count + (_sampleHeld ? 1 : 0);
                }
            }
        }

        //◆ Keeps the closure this capture froze, so every later retirement attempt appends the same value.
        internal void RetainClosure(CaptureClosure closure)
        {
            lock (_gate)
            {
                if (_closure == null) _closure = closure;
            }
        }

        internal CaptureClosure Closure { get { lock (_gate) { return _closure; } } }

        //◆ This capture's accepted windows, in append order: Empty when none was accepted, never a default
        //◆  (missing) array, so membership checks distinguish a known empty set.
        internal ImmutableArray<WindowFact> Windows()
        {
            lock (_gate)
            {
                if (_windows.Count == 0) return ImmutableArray<WindowFact>.Empty;
                return ImmutableArray.Create(_windows.ToArray());
            }
        }

        internal ImmutableArray<string> WindowIds()
        {
            lock (_gate)
            {
                if (_windows.Count == 0) return ImmutableArray<string>.Empty;
                var ids = new string[_windows.Count];
                for (int i = 0; i < _windows.Count; i++) ids[i] = _windows[i].WindowId;
                return ImmutableArray.Create(ids);
            }
        }

        internal ImmutableArray<string> StillIds()
        {
            lock (_gate)
            {
                if (_stillIds.Count == 0) return ImmutableArray<string>.Empty;
                return ImmutableArray.Create(_stillIds.ToArray());
            }
        }

        internal ImmutableArray<string> GapIds()
        {
            lock (_gate)
            {
                if (_gapIds.Count == 0) return ImmutableArray<string>.Empty;
                return ImmutableArray.Create(_gapIds.ToArray());
            }
        }

        private bool HasOwedSlot()
        {
            return _owedWindows.Count + _owedStills.Count + (_sampleHeld ? 1 : 0) < _owedBound;
        }

        //◆ The frozen capture terms of a Resolved resolution only. Any other kind carries none, and this owner
        //◆  never substitutes a term the activation did not actually freeze.
        private static CaptureTerms FrozenTerms(ActivationSnapshot activation)
        {
            if (activation == null || activation.Policy == null) return null;
            if (activation.Policy.Kind != FrozenPolicyKind.Resolved || activation.Policy.Terms == null) return null;
            return activation.Policy.Terms.Capture;
        }

        private static bool SameCommand(CommandReference left, CommandReference right)
        {
            if (left == null || right == null) return false;
            return left.ExecutionId == right.ExecutionId && left.AdmissionId == right.AdmissionId;
        }

        private int IndexOfStill(string stillId)
        {
            for (int i = 0; i < _stillIds.Count; i++) if (_stillIds[i] == stillId) return i;
            return -1;
        }

        private int IndexOfGap(string identity)
        {
            for (int i = 0; i < _gapIds.Count; i++) if (_gapIds[i] == identity) return i;
            return -1;
        }

        private int IndexOfPendingGap(string identity)
        {
            for (int i = 0; i < _pendingGaps.Count; i++) if (_pendingGaps[i].Identity == identity) return i;
            return -1;
        }

        private int IndexOfProtection(string key)
        {
            for (int i = 0; i < _protectionKeys.Count; i++) if (_protectionKeys[i] == key) return i;
            return -1;
        }

        private int IndexOfWindow(string windowId)
        {
            for (int i = 0; i < _windows.Count; i++) if (_windows[i].WindowId == windowId) return i;
            return -1;
        }

        private int IndexOfOwedWindow(string windowId)
        {
            for (int i = 0; i < _owedWindows.Count; i++) if (_owedWindows[i].WindowId == windowId) return i;
            return -1;
        }

        private int IndexOfOwedStill(string stillId)
        {
            for (int i = 0; i < _owedStills.Count; i++) if (_owedStills[i].StillId == stillId) return i;
            return -1;
        }
    }
}
