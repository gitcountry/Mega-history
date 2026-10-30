// ◆ Media Foundation H.264 sink writing, source reading, GDI+ to NV12, and MPEG-4 timing on one owner thread;
//   owns scratch files, FrameDisclosure painting and frame-read fault mapping. Scratch-root provision and removal
//   run on the caller separately from that thread.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Owner thread protocol (IEncoder's native owner thread): every Media Foundation call of this
    //   instance runs on one dedicated MTA thread, started while preparing the first native call; MFStartup precedes
    //   first native object, MFShutdown there at retirement. One call acts at a time. A caller waits on its own cut,
    //   elapsed first: if the cut or token ended before submission nothing is submitted (Expired); if it lapses while
    //   the call acts, or the call's reply comes after it, the caller gets Unfinished and the call is never cancelled
    //   (a slice or decode stops at its own next check of that cut; an Open or Finalize runs to its end). Every
    //   operation retains its owner state: session keys fold only execution spelling, decode keys use the locator.
    //   An opening keeps its exact Work/result and partial owner through late waits; an admitted matching return
    //   consumes only clean fact delivery. Partial cleanup failure stays owned and observable as an escaped failure.
    //   Another key is Busy while work/session is held. Retirement or uncertain cleanup closes new native admission;
    //   observing an already retained failure admits no native work. Caller storage operations remain separate.
    // [Constraint] Presentation: one MP4 sample per EncodeTimeline interval, in order, submitted with its exact time
    //   and duration (100 ns, the persisted unit) on a contiguous timeline from zero (the container then quantizes as
    //   EncodeTimeline.Compare states); each sample shows the image or card and the bands FrameDisclosure decides,
    //   painted into the sample buffer here. No text, no fabricated image.
    // [Constraint] Scratch: a locator must be a full path strictly under the scratch root; anything else is refused
    //   before a native call. Only the given locator's file is ever written or removed; the sink writes the MPEG-4
    //   container there directly, and an abandoned or failed partial file stays for RemoveScratch.
    internal sealed class MediaFoundationEncoder : IEncoder
    {
        private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(50);
        private readonly string _scratchRoot;
        private readonly IEvidenceRead _evidence;
        private readonly TimeProvider _time;
        private readonly EncodeJobSlot _memory;
        private readonly object _gate = new object();
        private Thread _thread;
        private Work _queued;
        private Work _acting;
        private Work _teardown;
        private Work _late;
        private Work _opening;
        private SinkWriterSession _openingOwner;
        private SinkWriterSession _live;
        private bool _retiring;
        private bool _tornDown;
        private bool _started;
        private string _decodePath;
        private FileStream _decodeFile;
        private SHA256Managed _decodeHash;
        private IMFSourceReader _decodeReader;
        private IMFMediaType _decodeType;
        private IMFSample _decodeSample;
        private Exception _decodePrimary;
        private bool _decodeReleaseBatchDone, _decodeSampleReleaseFailed;
        private readonly List<Exception> _decodeCleanup = new List<Exception>(5);

        private bool DecodeResourcesOwned
        {
            get { return _decodeCleanup.Count != 0 || _decodeFile != null || _decodeHash != null || _decodeReader != null || _decodeType != null || _decodeSample != null; }
        }

        // [Constraint] Frame bytes come through the evidence read this encoder is given; it reads only the references
        //   in the job.
        internal MediaFoundationEncoder(string scratchRoot, IEvidenceRead evidence, TimeProvider time, EncoderMemoryProfile profile, EncodeJobSlot custody)
        {
            if (custody == null || !ReferenceEquals(profile, custody.Profile)) throw new ArgumentException("the same finite encoder profile/custody is required");
            _memory = custody;
            _scratchRoot = scratchRoot;
            _evidence = evidence;
            _time = time;
        }

        // [Constraint] One opening Work retains its exact owner/result until an admitted delivery. Waiters recheck
        //   that reference after every wait; a consumed/replaced Work is Busy, never a new implicit opening. A
        //   partial owner's escaped failure stays observable without admitting work or replaying cleanup.
        public EncodeOutcome Begin(EncodeJob job, MonotonicCut cut, CancellationToken cancellation, out IEncodeSession session)
        {
            session = null;
            if (job == null || job.Job == null || job.Specification == null || !Bound(job) || !Encodable(job.Specification, job.Capture))
                return new EncodeOutcome(Before(cut, cancellation, EncodeStatus.Failed), null, null, null, null);
            long preparation = _memory.PrepareEncoder(job);
            if (preparation == 0) return OpeningAnswer(Before(cut, cancellation, EncodeStatus.Busy), job.ScratchLocator, null);
            try
            {
                if (!UnderRoot(job.ScratchLocator)) return OpeningAnswer(Before(cut, cancellation, EncodeStatus.Failed), null, null);
                string key = Key(job);
                Work opening;
                lock (_gate)
                {
                    while (_opening == null && (_acting != null || _queued != null))
                    {
                        Work other = _acting ?? _queued;
                        if (other.Key != key || _retiring || _tornDown) return OpeningAnswer(Before(cut, cancellation, EncodeStatus.Busy), job.ScratchLocator, null);
                        if (!WaitTurn(cut, cancellation)) return OpeningAnswer(EncodeStatus.Unfinished, job.ScratchLocator, null);
                    }
                    opening = _opening;
                    if (opening == null)
                    {
                        if (_retiring || _tornDown || _late != null) return OpeningAnswer(Before(cut, cancellation, EncodeStatus.Busy), job.ScratchLocator, null);
                        if (!Admitted(cut, cancellation)) return OpeningAnswer(EncodeStatus.Expired, job.ScratchLocator, null);
                        if (_live != null)
                        {
                            if (_live.Key != key) return OpeningAnswer(EncodeStatus.Busy, job.ScratchLocator, null);
                            session = _live;
                            return OpeningAnswer(EncodeStatus.Started, _live.Path, null);
                        }
                    }
                }
                if (opening != null) return AwaitOpening(opening, key, cut, cancellation, out session);
                ImmutableArray<TimelineInterval> timeline = EncodeTimeline.Represented(job.Windows);
                if (timeline.IsDefault) return OpeningAnswer(Before(cut, cancellation, EncodeStatus.Failed), job.ScratchLocator,
                    new EncodeOutcome(EncodeStatus.Failed, job.ScratchLocator, "accepted window times cannot form a representable timeline", null, null));
                if (timeline.Length == 0) return OpeningAnswer(Before(cut, cancellation, EncodeStatus.Failed), job.ScratchLocator,
                    new EncodeOutcome(EncodeStatus.Failed, job.ScratchLocator, "the accepted job has no encodable interval", null, null));
                lock (_gate)
                {
                    if (_retiring || _tornDown || _opening != null || _live != null || _acting != null || _queued != null || _late != null)
                        return OpeningAnswer(Before(cut, cancellation, EncodeStatus.Busy), job.ScratchLocator, null);
                    if (!Admitted(cut, cancellation)) return OpeningAnswer(EncodeStatus.Expired, job.ScratchLocator, null);
                    if (!_memory.AdmitSession(preparation)) return OpeningAnswer(EncodeStatus.Busy, job.ScratchLocator, null);
                    var created = new SinkWriterSession(this, job, key, timeline);
                    opening = new Work(key, job.Job, created.Path, created.Open, NativeStep.Opening, 0, created);
                    _openingOwner = created; _opening = opening;
                    try { EnsureThread(); }
                    catch (Exception failure) { opening.Failure = failure; opening.Done = true; opening.Body = null; throw; }
                    _queued = opening;
                    Monitor.PulseAll(_gate);
                }
                return AwaitOpening(opening, key, cut, cancellation, out session);
            }
            finally { _memory.EndPreparation(preparation); ReleaseMemoryIfClear(); }
        }

        private EncodeOutcome AwaitOpening(Work work, string key, MonotonicCut cut, CancellationToken cancellation, out IEncodeSession session)
        {
            session = null;
            lock (_gate)
            {
                if (!ReferenceEquals(_opening, work) || work.Key != key || _tornDown || (_retiring && !(work.Failure != null && _openingOwner.HasResources)))
                    return OpeningAnswer(Before(cut, cancellation, EncodeStatus.Busy), work.Path, null);
                while (!work.Done)
                {
                    bool waiting = WaitTurn(cut, cancellation);
                    if (!ReferenceEquals(_opening, work)) return OpeningAnswer(Before(cut, cancellation, EncodeStatus.Busy), work.Path, null);
                    if (!waiting && !work.Done) return OpeningAnswer(EncodeStatus.Unfinished, work.Path, null);
                }
                if (!ReferenceEquals(_opening, work) || _tornDown || (_retiring && !(work.Failure != null && _openingOwner.HasResources)))
                    return OpeningAnswer(Before(cut, cancellation, EncodeStatus.Busy), work.Path, null);
                EncodeOutcome result = work.Result as EncodeOutcome;
                if (!Admitted(cut, cancellation)) return OpeningAnswer(EncodeStatus.Unfinished, work.Path, result ?? _openingOwner.PrimaryOpening);
                if (work.Failure != null)
                {
                    if (!_openingOwner.HasResources) { _opening = null; _openingOwner = null; }
                    throw new InvalidOperationException("the encoder's opening call failed", work.Failure);
                }
                if (result.Status == EncodeStatus.Started)
                {
                    session = _live != null && _live.Key == key ? _live : null;
                    if (session == null) result = OpeningAnswer(EncodeStatus.StartupFailed, work.Path, null);
                }
                _opening = null; _openingOwner = null; work.Result = null;
                return result;
            }
        }

        private void ReleaseMemoryIfClear()
        {
            lock (_gate)
            {
                bool sessionWork = _acting != null && _acting.Session != null || _queued != null && _queued.Session != null || _late != null && _late.Session != null;
                if (_live == null && _opening == null && _openingOwner == null && !sessionWork) _memory.SessionReleased();
                bool decodeWork = _acting != null && _acting.Step == NativeStep.Decode || _queued != null && _queued.Step == NativeStep.Decode || _late != null && _late.Step == NativeStep.Decode;
                if (!DecodeResourcesOwned && !decodeWork) _memory.DecodeReleased();
            }
        }

        // [Constraint] This status projection keeps only this completed opening's immutable facts. A final admitted
        //   return consumes the exact Work under the gate; no later After can turn that delivery into Unfinished.
        private static EncodeOutcome OpeningAnswer(EncodeStatus status, string path, EncodeOutcome fact)
        {
            return new EncodeOutcome(status, path, fact == null ? null : fact.Failure,
                fact == null ? null : fact.NativeCall, fact == null ? (int?)null : fact.NativeHResult);
        }

        public DecodeBackOutcome DecodeBack(string scratchLocator, int expectedFrames, MonotonicCut cut, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(scratchLocator) || expectedFrames < 0 || expectedFrames == int.MaxValue)
                return new DecodeBackOutcome(Admitted(cut, cancellation) ? DecodeBackStatus.Unavailable : DecodeBackStatus.Expired, 0, null, default(ImmutableArray<DecodedSample>), 0);
            long preparation = _memory.PrepareDecode(scratchLocator, expectedFrames);
            if (preparation == 0) return new DecodeBackOutcome(Admitted(cut, cancellation) ? DecodeBackStatus.Busy : DecodeBackStatus.Expired, 0, null, default(ImmutableArray<DecodedSample>), 0);
            try
            {
                if (!UnderRoot(scratchLocator)) return new DecodeBackOutcome(Admitted(cut, cancellation) ? DecodeBackStatus.Unavailable : DecodeBackStatus.Expired, 0, null, default(ImmutableArray<DecodedSample>), 0);
                string full = Path.GetFullPath(scratchLocator);
                EncodeStatus refused;
                object result = Run(Length("decode") + Length(full), null, full, cut, cancellation,
                    () => Decode(full, expectedFrames, cut, cancellation), NativeStep.Decode, expectedFrames, null, preparation, out refused);
                if (result == null)
                {
                    DecodeBackStatus status = refused == EncodeStatus.Busy ? DecodeBackStatus.Busy : refused == EncodeStatus.Unfinished ? DecodeBackStatus.Unfinished : DecodeBackStatus.Expired;
                    return new DecodeBackOutcome(status, 0, null, default(ImmutableArray<DecodedSample>), 0);
                }
                var decoded = (DecodeBackOutcome)result;
                if (Admitted(cut, cancellation) && decoded.Status != DecodeBackStatus.Expired) return decoded;
                return new DecodeBackOutcome(DecodeBackStatus.Unfinished, decoded.DecodedFrames, decoded.Binding, decoded.Samples, decoded.TimescaleHz, decoded.NativeCall, decoded.NativeHResult);
            }
            finally { _memory.EndPreparation(preparation); ReleaseMemoryIfClear(); }
        }

        // [Constraint] Removed or AlreadyAbsent only when no file remains at the locator afterwards: Removed when this
        //   call deleted it, AlreadyAbsent when a not-found answer of a successful query came before any deletion.
        //   Remaining while a live session or an acting or queued call may use it, when the cut ended first, or when
        //   the file stays or its absence cannot be established (a denied or failed query never counts as absent).
        public CleanupOutcome RemoveScratch(string scratchLocator, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!UnderRoot(scratchLocator) || !Admitted(cut, cancellation)) return CleanupOutcome.Remaining;
            string full = Path.GetFullPath(scratchLocator);
            lock (_gate)
            {
                if (_live != null && string.Equals(_live.Path, full, StringComparison.OrdinalIgnoreCase)) return CleanupOutcome.Remaining;
                if (_acting != null && string.Equals(_acting.Path, full, StringComparison.OrdinalIgnoreCase)) return CleanupOutcome.Remaining;
                if (_queued != null && string.Equals(_queued.Path, full, StringComparison.OrdinalIgnoreCase)) return CleanupOutcome.Remaining;
                if (_openingOwner != null && string.Equals(_openingOwner.Path, full, StringComparison.OrdinalIgnoreCase) && _openingOwner.HasResources) return CleanupOutcome.Remaining;
                if (DecodeResourcesOwned && string.Equals(_decodePath, full, StringComparison.OrdinalIgnoreCase)) return CleanupOutcome.Remaining;
            }
            try
            {
                if (Absent(full)) return CleanupOutcome.AlreadyAbsent;
                File.Delete(full);
                return Absent(full) ? CleanupOutcome.Removed : CleanupOutcome.Remaining;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                return CleanupOutcome.Remaining;
            }
        }

        // [Constraint] The root must be a full path. Only an established not-found query permits the nonrecursive
        //   CreateDirectoryW call; it cannot recreate an ancestor removed between that query and creation. A failed
        //   query remains unknown. The following disk sample, never this void call, establishes volume readability.
        public void PrepareScratchRoot(MonotonicCut cut, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(_scratchRoot) || !Path.IsPathRooted(_scratchRoot) || !Admitted(cut, cancellation)) return;
            try
            {
                string pathRoot = Path.GetPathRoot(_scratchRoot);
                if (string.IsNullOrEmpty(pathRoot) || pathRoot.Length < 3) return;
                string root = Path.GetFullPath(_scratchRoot);
                if (root.Length > pathRoot.Length) root = root.TrimEnd('\\', '/');
                if (Absent(root) && Admitted(cut, cancellation)) Native.CreateDirectoryW(root, IntPtr.Zero);
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException || failure is ArgumentException || failure is NotSupportedException || failure is System.Security.SecurityException)
            {
                return;
            }
        }

        // [Constraint] Throws for anything but a not-found answer, so an indeterminate query is never absence.
        private static bool Absent(string path)
        {
            try
            {
                File.GetAttributes(path);
                return false;
            }
            catch (Exception failure) when (failure is FileNotFoundException || failure is DirectoryNotFoundException)
            {
                return true;
            }
        }

        public EncoderRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            try { return RetireCore(cut, cancellation); }
            finally { ReleaseMemoryIfClear(); }
        }

        private EncoderRetirement RetireCore(MonotonicCut cut, CancellationToken cancellation)
        {
            Work teardown;
            lock (_gate)
            {
                _retiring = true;
                if (_tornDown || _thread == null)
                {
                    _tornDown = true;
                    return new EncoderRetirement(EncoderRetirementStatus.Retired, null);
                }
            }
            if (cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) != CutEnd.None) return RetireAnswer(cut, cancellation);
            lock (_gate)
            {
                while (_teardown == null && (_acting != null || _queued != null))
                {
                    if (!WaitTurn(cut, cancellation)) return RetireAnswer(cut, cancellation);
                }
                if (_teardown == null)
                {
                    if (!Admitted(cut, cancellation)) return RetireAnswer(cut, cancellation);
                    _teardown = new Work("retire", null, null, TearDown, NativeStep.Retire, 0, null);
                    _queued = _teardown;
                    Monitor.PulseAll(_gate);
                }
                teardown = _teardown;
                while (!teardown.Done)
                {
                    if (!WaitTurn(cut, cancellation)) return RetireAnswer(cut, cancellation);
                }
            }
            return RetireAnswer(cut, cancellation);
        }

        // [Constraint] Retired requires successful native-context teardown. One submitted teardown stays owned even
        //   after an adverse result: its Work keeps the actual failure and later Retire calls never replay it. The
        //   acting job (or none for teardown) is Owed; a cut ended before submission is Expired.
        private EncoderRetirement RetireAnswer(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                if (_tornDown) return new EncoderRetirement(EncoderRetirementStatus.Retired, null);
                if (_acting != null) return new EncoderRetirement(EncoderRetirementStatus.Owed, _acting.Job ?? (_live == null ? null : _live.Job.Job));
                if (_live != null) return new EncoderRetirement(EncoderRetirementStatus.Owed, _live.Job.Job);
                if (_opening != null && (!_opening.Done || _openingOwner.HasResources)) return new EncoderRetirement(EncoderRetirementStatus.Owed, _opening.Job);
                if (_teardown != null) return new EncoderRetirement(EncoderRetirementStatus.Owed, null);
            }
            return new EncoderRetirement(cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) == CutEnd.Expired ? EncoderRetirementStatus.Expired : EncoderRetirementStatus.Owed, null);
        }

        private object TearDown()
        {
            SinkWriterSession live, opening;
            lock (_gate)
            {
                live = _live;
                opening = _openingOwner;
            }
            var failures = new List<Exception>();
            try { if (live != null) live.Release(); }
            catch (Exception failure) { failures.Add(failure); }
            try { if (opening != null && !ReferenceEquals(opening, live)) opening.Release(); }
            catch (Exception failure) { failures.Add(failure); }
            try { ReleaseDecodeResources(); }
            catch (Exception failure) { failures.Add(failure); }
            if (failures.Count != 0) throw new AggregateException("encoder owners retain unresolved cleanup", failures);
            if (_started)
            {
                int shutdown = Native.MFShutdown();
                if (shutdown != 0) throw new COMException("MFShutdown did not establish platform teardown", shutdown);
            }
            lock (_gate)
            {
                _live = null;
                _opening = null;
                _openingOwner = null;
                _late = null;
                _started = false;
                _tornDown = true;
            }
            return EncodeStatus.Abandoned;
        }

        // [Constraint] Submits one body to the owner thread and waits on the caller's cut. Returns the body's result
        //   (even when it completed after the cut: the caller then answers Unfinished, never Expired), or null with the
        //   refusal: Expired (cut or token ended before submission), Busy (another key acts or is queued, another
        //   key's session is live, a DecodeBack names the live session's file, or retirement began, checked again
        //   after every wait) or Unfinished (the cut lapsed while the body acts).
        private object Run(string key, JobRef job, string path, MonotonicCut cut, CancellationToken cancellation,
            Func<object> body, NativeStep step, int argument, SinkWriterSession sourceSession, long preparation, out EncodeStatus refused)
        {
            refused = EncodeStatus.Expired;
            lock (_gate)
            {
                while (true)
                {
                    if (_late != null)
                    {
                        Work late = _late;
                        if (late.Key != key) { refused = EncodeStatus.Busy; return null; }
                        if (!Admitted(cut, cancellation)) return null;
                        if (late.Step == step && late.Argument == argument)
                        {
                            if (late.Failure != null)
                            {
                                if (!DecodeResourcesOwned && (late.Session == null || !late.Session.HasResources)) _late = null;
                                refused = EncodeStatus.Unfinished;
                                throw new InvalidOperationException("the encoder's owner thread call failed", late.Failure);
                            }
                            object delivered = late.Result;
                            _late = null; late.Result = null;
                            return delivered;
                        }
                        // [Constraint] a clean closed session already holds its end; a later Slice may project that
                        //   same end. A decode or a changed expected count is never borrowed as another observation.
                        if (late.Step != NativeStep.Decode && step != NativeStep.Decode && ReferenceEquals(late.Session, sourceSession) && sourceSession.CleanEnded)
                        { _late = null; late.Result = null; }
                        else { refused = EncodeStatus.Busy; return null; }
                    }
                    if (_retiring || _tornDown) { refused = EncodeStatus.Busy; return null; }
                    Work other = _acting ?? _queued;
                    if (other == null) break;
                    if (other.Key != key) { refused = EncodeStatus.Busy; return null; }
                    if (!WaitTurn(cut, cancellation)) { refused = EncodeStatus.Unfinished; return null; }
                }
                bool decoding = step == NativeStep.Decode;
                if (_live != null && (decoding ? string.Equals(_live.Path, path, StringComparison.OrdinalIgnoreCase) : _live.Key != key))
                { refused = EncodeStatus.Busy; return null; }
                if (!Admitted(cut, cancellation)) return null;
                if (decoding ? !_memory.AdmitDecode(preparation) : !_memory.SessionMemoryHeld && !_memory.AdmitSession(preparation))
                { refused = EncodeStatus.Busy; return null; }
                var work = new Work(key, job, path, body, step, argument, sourceSession);
                EnsureThread();
                if (!Admitted(cut, cancellation)) return null;
                _queued = work;
                Monitor.PulseAll(_gate);
                while (!work.Done)
                {
                    if (!WaitTurn(cut, cancellation) && !work.Done)
                    {
                        work.Awaiting = false;
                        refused = EncodeStatus.Unfinished;
                        return null;
                    }
                }
                work.Awaiting = false;
                if (work.Failure != null)
                {
                    if (DecodeResourcesOwned || sourceSession != null && sourceSession.HasResources) _late = work;
                    refused = EncodeStatus.Unfinished;
                    throw new InvalidOperationException("the encoder's owner thread call failed", work.Failure);
                }
                object result = work.Result;
                work.Result = null;
                return result;
            }
        }

        // [Constraint] Called holding the gate: one bounded wait for a change; false once the caller's cut or token
        //   ended.
        private bool WaitTurn(MonotonicCut cut, CancellationToken cancellation)
        {
            TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
            if (remaining <= TimeSpan.Zero || cancellation.IsCancellationRequested) return false;
            Monitor.Wait(_gate, remaining < Poll ? MonotonicCut.ArmInterval(remaining) : Poll);
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) == CutEnd.None;
        }

        // [Constraint] Called under the gate, before publishing work. The sole starter configures a local candidate;
        //   failure before Start cannot leave a reservation. A failed Start drops only a positively unstarted thread;
        //   ambiguous ownership is retained and closes admission. No IsAlive snapshot proves absence or completion.
        private void EnsureThread()
        {
            if (_thread != null) return;
            var candidate = new Thread(OwnerLoop) { IsBackground = true, Name = "mega-media-foundation-encoder" };
            candidate.SetApartmentState(ApartmentState.MTA);
            try { candidate.Start(); }
            catch
            {
                bool unstarted;
                try { unstarted = (candidate.ThreadState & ThreadState.Unstarted) != 0; }
                catch { unstarted = false; }
                if (!unstarted)
                {
                    _thread = candidate;
                    _retiring = true;
                }
                throw;
            }
            _thread = candidate;
        }

        private void OwnerLoop()
        {
            while (true)
            {
                Work work;
                lock (_gate)
                {
                    while (_queued == null) Monitor.Wait(_gate);
                    work = _queued; _queued = null; _acting = work;
                }
                object result = null;
                Exception failure = null;
                try { result = work.Body(); }
                catch (Exception thrown) { failure = thrown; }
                lock (_gate)
                {
                    work.Body = null;
                    work.Result = result; work.Failure = failure;
                    if (failure != null && ReferenceEquals(_opening, work) && _openingOwner.HasResources) _retiring = true;
                    if (failure != null && (DecodeResourcesOwned || (_live != null && _live.CleanupUncertain))) _retiring = true;
                    work.Done = true; _acting = null;
                    if (!work.Awaiting && work.Step != NativeStep.Opening && work.Step != NativeStep.Retire) _late = work;
                    Monitor.PulseAll(_gate);
                    result = null; failure = null; work = null;
                    if (_tornDown) return;
                }
            }
        }
        private void StartContext()
        {
            if (_started) return;
            Native.Check(Native.MFStartup(Native.MfVersion, 0), "MFStartup");
            _started = true;
        }

        private bool Admitted(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) == CutEnd.None;
        }

        // [Constraint] An answer decided before anything was submitted: Expired once the cut or token ended.
        private EncodeStatus Before(MonotonicCut cut, CancellationToken cancellation, EncodeStatus established)
        {
            return Admitted(cut, cancellation) ? established : EncodeStatus.Expired;
        }

        // [Constraint] An answer from a body that ran: a reply later than the cut is Unfinished, whose effect the same
        //   key's next call finds in the owner's state; it is never Expired, which means nothing was submitted.
        private EncodeStatus After(MonotonicCut cut, CancellationToken cancellation, EncodeStatus established)
        {
            return Admitted(cut, cancellation) ? established : EncodeStatus.Unfinished;
        }

        private bool UnderRoot(string locator)
        {
            if (string.IsNullOrEmpty(locator) || string.IsNullOrEmpty(_scratchRoot) || !Path.IsPathRooted(locator) || !Path.IsPathRooted(_scratchRoot)) return false;
            try
            {
                string root = Path.GetFullPath(_scratchRoot).TrimEnd('\\', '/') + "\\";
                string full = Path.GetFullPath(locator);
                return full.Length > root.Length && full.StartsWith(root, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception failure) when (failure is ArgumentException || failure is NotSupportedException || failure is PathTooLongException || failure is System.Security.SecurityException)
            {
                return false;
            }
        }

        // [Constraint] Platform restrictions only, no product ceiling: NV12 (4:2:0) needs even dimensions, and the one
        //   BGRA frame buffer of width x height x 4 bytes must fit a .NET array (at most int.MaxValue bytes). The
        //   frozen capture terms must be positive.
        private static bool Encodable(VideoSpecification specification, CaptureTerms capture)
        {
            if (capture == null || capture.MaxJpegBytes < 1 || capture.FrameWidth < 1 || capture.FrameHeight < 1) return false;
            return specification.Width >= 2 && specification.Height >= 2 && specification.Width % 2 == 0 && specification.Height % 2 == 0 && (long)specification.Width * specification.Height * 4 <= int.MaxValue && specification.FramesPerSecond >= 1 && specification.TargetBitsPerSecond >= 1;
        }

        // [Constraint] A session key folds ASCII case only in the two execution identity fields. Root, activation,
        //   job, trigger and accepted revision remain exact. Every field keeps its own length and null framing;
        //   neither the serialized key nor a stored locator is case-folded.
        private static string Key(EncodeJob job)
        {
            ExecutionBinding binding = job.Binding;
            JobRef reference = job.Job;
            return Length("job") + Length(binding.Root.Identity) + Length(ExecutionKey(binding.ExecutionId)) + Length(binding.ActivationId) + Length(ExecutionKey(reference.ExecutionId)) + Length(reference.JobId) + Length(reference.TriggerId) + Length(reference.AcceptedRevision.ToString(CultureInfo.InvariantCulture));
        }

        private static string ExecutionKey(string identity)
        {
            if (identity == null) return null;
            char[] text = identity.ToCharArray();
            for (int i = 0; i < text.Length; i++)
                if (text[i] >= 'a' && text[i] <= 'z') text[i] = (char)(text[i] - ('a' - 'A'));
            return new string(text);
        }

        private static string Length(string field)
        {
            string text = field ?? "";
            return text.Length.ToString(CultureInfo.InvariantCulture) + ":" + text + (field == null ? "!" : ";");
        }

        // [Constraint] The binding names the job's execution and so does every frame item; nothing is read otherwise.
        private static bool Bound(EncodeJob job)
        {
            ExecutionBinding binding = job.Binding;
            if (binding == null || binding.Root == null || binding.Root.Identity == null || string.IsNullOrEmpty(binding.ExecutionId) || binding.ActivationId == null || job.Job.JobId == null) return false;
            if (!string.Equals(binding.ExecutionId, job.Job.ExecutionId, StringComparison.OrdinalIgnoreCase) || job.Windows.IsDefault) return false;
            foreach (JobWindow window in job.Windows)
            {
                if (window == null || window.Frames.IsDefault) return false;
                foreach (JobFrame frame in window.Frames)
                    if (frame == null || frame.Item == null || !string.Equals(frame.Item.ExecutionId, binding.ExecutionId, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }

        // [Constraint] Container facts are read from the file's own boxes (mdhd timescale, stts, ctts, elst), never
        //   assumed; frames are counted by actually decoding with the Media Foundation source reader. Nothing is
        //   materialized beyond a bound: the whole file is hashed in 1 MiB chunks (the binding is its length and
        //   SHA-256), only the top-level 'moov' box is read, and only when it is at most 1 MiB plus 64 bytes per
        //   counted sample; at most min(expectedFrames + 1, file length) samples are expanded or decoded, since every
        //   sample occupies at least one byte. A read/materialization/provider/resource failure is Unavailable,
        //   never a synthetic zero-frame or Undecodable verdict. Positive supported-container contradictions remain
        //   Undecodable. Actual partial cleanup stays owned; a body stopped by the cut is Expired here (the caller
        //   reports it Unfinished).
        private DecodeBackOutcome Decode(string full, int expectedFrames, MonotonicCut cut, CancellationToken cancellation)
        {
            if (DecodeResourcesOwned) throw new InvalidOperationException("decode cleanup is still owned", _decodePrimary);
            _decodePath = full;
            _decodePrimary = null;
            _decodeReleaseBatchDone = false;
            ContentBinding binding = null;
            byte[] moov = null;
            int limit = 0;
            bool limited = false;
            try
            {
                _decodeFile = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read);
                _decodeHash = new SHA256Managed();
                long length = _decodeFile.Length;
                limit = (int)Math.Min(expectedFrames + 1L, Math.Max(length, 0));
                var chunk = new byte[1 << 20];
                while (true)
                {
                    if (!Admitted(cut, cancellation)) return DecodeObservation(DecodeBackStatus.Expired, binding);
                    int read = _decodeFile.Read(chunk, 0, chunk.Length);
                    if (read == 0) break;
                    _decodeHash.TransformBlock(chunk, 0, read, null, 0);
                }
                _decodeHash.TransformFinalBlock(chunk, 0, 0);
                if (_decodeFile.Length != length) return DecodeObservation(DecodeBackStatus.Unavailable, null);
                binding = new ContentBinding(length, Hex(_decodeHash.Hash));
                moov = Mp4Track.Moov(_decodeFile, length, (1L << 20) + 64L * limit, out limited);
            }
            catch (Exception failure) { _decodePrimary = failure; }
            finally { ReleaseDecodeResources(); }
            if (_decodePrimary != null || limited) return DecodeObservation(DecodeBackStatus.Unavailable, binding);
            Mp4Track track;
            try { track = moov == null ? null : Mp4Track.Read(moov, limit); }
            catch (OutOfMemoryException failure)
            {
                _decodePrimary = failure;
                return DecodeObservation(DecodeBackStatus.Unavailable, binding);
            }
            if (track == null) return DecodeObservation(DecodeBackStatus.Undecodable, binding);
            if (!Admitted(cut, cancellation)) return new DecodeBackOutcome(DecodeBackStatus.Expired, 0, binding, track.Samples, track.TimescaleHz);
            int decoded = 0;
            _decodeReleaseBatchDone = false;
            try
            {
                StartContext();
                decoded = CountDecoded(full, limit, cut, cancellation);
            }
            catch (Exception failure) { if (_decodePrimary == null) _decodePrimary = failure; }
            finally { ReleaseDecodeResources(); }
            if (_decodePrimary != null) return DecodeObservation(DecodeBackStatus.Unavailable, binding);
            if (decoded < 0) return new DecodeBackOutcome(DecodeBackStatus.Expired, 0, binding, track.Samples, track.TimescaleHz);
            if (decoded > expectedFrames || track.Samples.Length > expectedFrames) return new DecodeBackOutcome(DecodeBackStatus.ExcessSamples, decoded, binding, track.Samples, track.TimescaleHz);
            return new DecodeBackOutcome(DecodeBackStatus.Decoded, decoded, binding, track.Samples, track.TimescaleHz);
        }

        // [Constraint] A native counting failure is no synthetic count or content verdict. The actual owner retains
        //   each acquired reader/type/sample until release returns; primary and cleanup uncertainty stay separate.
        private int CountDecoded(string path, int limit, MonotonicCut cut, CancellationToken cancellation)
        {
            Native.Check(Native.MFCreateSourceReaderFromURL(path, null, out _decodeReader), "MFCreateSourceReaderFromURL");
            Native.Check(_decodeReader.SetStreamSelection(Native.AllStreams, false), "SetStreamSelection(all)");
            Native.Check(_decodeReader.SetStreamSelection(Native.FirstVideoStream, true), "SetStreamSelection(video)");
            Native.Check(Native.MFCreateMediaType(out _decodeType), "MFCreateMediaType");
            Guid major = Native.MediaTypeVideo, subtype = Native.FormatNv12;
            Guid majorKey = Native.MtMajorType, subtypeKey = Native.MtSubtype;
            Native.Check(_decodeType.SetGUID(ref majorKey, ref major), "SetGUID(major)");
            Native.Check(_decodeType.SetGUID(ref subtypeKey, ref subtype), "SetGUID(subtype)");
            Native.Check(_decodeReader.SetCurrentMediaType(Native.FirstVideoStream, IntPtr.Zero, _decodeType), "SetCurrentMediaType");
            int count = 0;
            while (count < limit)
            {
                if (!Admitted(cut, cancellation)) return -1;
                uint actual, flags;
                long timestamp;
                Native.Check(_decodeReader.ReadSample(Native.FirstVideoStream, 0, out actual, out flags, out timestamp, out _decodeSample), "ReadSample");
                if (_decodeSample != null)
                {
                    count++;
                    try { Marshal.ReleaseComObject(_decodeSample); _decodeSample = null; }
                    catch (Exception failure)
                    {
                        _decodeSampleReleaseFailed = true;
                        _decodeCleanup.Add(failure);
                        throw;
                    }
                }
                if ((flags & Native.StreamError) != 0) throw new InvalidOperationException("source reader reported a stream error");
                if ((flags & Native.EndOfStream) != 0) break;
            }
            return count;
        }

        private DecodeBackOutcome DecodeObservation(DecodeBackStatus status, ContentBinding binding)
        {
            var native = _decodePrimary as NativeCallFailure;
            return new DecodeBackOutcome(status, 0, binding, default(ImmutableArray<DecodedSample>), 0,
                native == null ? null : native.Call, native == null ? (int?)null : native.ErrorCode);
        }

        // [Constraint] Independent references are attempted in this batch even after another fails. A failed release
        //   remains reachable and is never replayed; neither normal Unavailable nor Retired can hide that uncertainty.
        private void ReleaseDecodeResources()
        {
            if (_decodeReleaseBatchDone && _decodeCleanup.Count != 0) throw new AggregateException("decode cleanup remains unestablished", _decodeCleanup);
            if (!_decodeSampleReleaseFailed) ReleaseDecodedCom(ref _decodeSample);
            ReleaseDecodedCom(ref _decodeType);
            ReleaseDecodedCom(ref _decodeReader);
            if (_decodeHash != null)
            {
                try { _decodeHash.Dispose(); _decodeHash = null; }
                catch (Exception failure) { _decodeCleanup.Add(failure); }
            }
            if (_decodeFile != null)
            {
                try { _decodeFile.Dispose(); _decodeFile = null; }
                catch (Exception failure) { _decodeCleanup.Add(failure); }
            }
            _decodeReleaseBatchDone = true;
            if (_decodeCleanup.Count != 0)
            {
                var cleanup = new AggregateException("decode cleanup is unestablished", _decodeCleanup);
                if (_decodePrimary != null) throw new AggregateException("decode operation and cleanup failed", _decodePrimary, cleanup);
                throw cleanup;
            }
        }

        private void ReleaseDecodedCom<T>(ref T reference) where T : class
        {
            if (reference == null) return;
            try { Marshal.ReleaseComObject(reference); reference = null; }
            catch (Exception failure) { _decodeCleanup.Add(failure); }
        }
        private static string Hex(byte[] digest)
        {
            const string Digits = "0123456789abcdef";
            var text = new StringBuilder(digest.Length * 2);
            for (int i = 0; i < digest.Length; i++) text.Append(Digits[digest[i] >> 4]).Append(Digits[digest[i] & 0xF]);
            return text.ToString();
        }

        private enum NativeStep { Opening, Slice, Finalize, Abandon, Decode, Retire }

        // [Constraint] A late result is retained for its exact operation/argument, not borrowed as another type.
        //   Body is severed only after actual return, so no cached closure keeps a session graph alive; Result persists
        //   through late delivery/cleanup ownership.
        private sealed class Work
        {
            internal Work(string key, JobRef job, string path, Func<object> body, NativeStep step, int argument, SinkWriterSession session)
            { Key = key; Job = job; Path = path; Body = body; Step = step; Argument = argument; Session = session; }
            internal readonly string Key;
            internal readonly JobRef Job;
            internal readonly string Path;
            internal readonly NativeStep Step;
            internal readonly int Argument;
            internal readonly SinkWriterSession Session;
            internal Func<object> Body;
            internal object Result;
            internal Exception Failure;
            internal bool Done;
            internal bool Awaiting = true;
        }

        // [Constraint] One native encode for one exact key. Its sink writer, decoder and drawing surface live and are
        //   released on the owner thread. A frame's reference length is checked against the job's frozen MaxJpegBytes
        //   before its buffer exists; its bytes are read through ReadPayload with the job's binding and checked against
        //   the reference's length and SHA-256; its JPEG header dimensions are checked against the frozen FrameWidth
        //   and FrameHeight before GDI+ decodes it. Definitive input faults (Retired, Missing, Refused, an
        //   expected-data-missing or digest-mismatch Unavailable, a length or digest disagreement, a malformed header
        //   or one over a frozen bound) end the session Failed with a bounded reason; Storage or ReaderCapacity
        //   Unavailable, Expired or Cancelled read ends only the slice, with no progress and the session still open,
        //   so it can never become verified output.
        private sealed class SinkWriterSession : IEncodeSession
        {
            private const int MaximumReason = 256;
            private readonly MediaFoundationEncoder _owner;
            private readonly ImmutableArray<TimelineInterval> _timeline;
            private readonly ImmutableArray<bool> _firstOf;
            private IMFSinkWriter _writer;
            private IMFAttributes _openingAttributes;
            private IMFMediaType _openingOutput, _openingInput;
            private Bitmap _surface;
            private byte[] _pixels;
            private byte[] _planes;
            private uint _stream;
            private int _written;
            private long _presented;
            private EncodeOutcome _ended;
            private EncodeOutcome _operationFault, _finalizeObserved;
            private Exception _operationPrimary;
            private IMFMediaBuffer _buffer;
            private IMFSample _sample;
            private bool _bufferLocked;
            private bool _bufferUnlockAttempted;
            private MemoryStream _frameStream;
            private Image _frameImage;
            private Graphics _frameGraphics;
            private BitmapData _frameLock;
            private EncodeOutcome _primaryOpening;
            private NativeCallFailure _primaryNativeFailure;
            private readonly List<Exception> _cleanupFailures = new List<Exception>(12);
            private Exception _cleanupFailure;

            internal SinkWriterSession(MediaFoundationEncoder owner, EncodeJob job, string key, ImmutableArray<TimelineInterval> timeline)
            {
                _owner = owner;
                Job = job;
                Key = key;
                Path = System.IO.Path.GetFullPath(job.ScratchLocator);
                _timeline = timeline;
                _firstOf = FrameDisclosure.FirstOfWindow(timeline);
            }

            internal EncodeJob Job { get; }
            internal string Key { get; }
            internal string Path { get; }
            internal EncodeOutcome PrimaryOpening
            {
                get
                {
                    if (_primaryOpening != null || _primaryNativeFailure == null) return _primaryOpening;
                    return new EncodeOutcome(EncodeStatus.StartupFailed, Path, _primaryNativeFailure.Message,
                        _primaryNativeFailure.Call, _primaryNativeFailure.ErrorCode);
                }
            }
            internal bool CleanEnded { get { return _ended != null; } }
            internal bool CleanupUncertain { get { return _cleanupFailures.Count != 0; } }
            internal bool HasResources { get { return CleanupUncertain || _writer != null || _surface != null || _openingInput != null || _openingOutput != null || _openingAttributes != null || _sample != null || _buffer != null || _frameImage != null || _frameStream != null || _frameGraphics != null || _frameLock != null; } }

            public EncodeSlice EncodeFor(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation)
            {
                long preparation = _owner._memory.PrepareEncoder(Job);
                if (preparation == 0) return new EncodeSlice(_owner.Before(cut, cancellation, EncodeStatus.Busy), _written, false);
                try
                {
                    EncodeStatus refused;
                    object result = _owner.Run(Key, Job.Job, Path, cut, cancellation, () => Slice(slice, cut, cancellation), NativeStep.Slice, 0, this, preparation, out refused);
                    if (result == null) return new EncodeSlice(refused, _written, false);
                    var done = (EncodeSlice)result;
                    return new EncodeSlice(_owner.After(cut, cancellation, done.Status), done.FramesWritten, done.AllFramesWritten);
                }
                finally { _owner._memory.EndPreparation(preparation); _owner.ReleaseMemoryIfClear(); }
            }

            public EncodeOutcome Finalize(MonotonicCut cut, CancellationToken cancellation)
            {
                return End(cut, cancellation, true);
            }

            public EncodeOutcome Abandon(MonotonicCut cut, CancellationToken cancellation)
            {
                return End(cut, cancellation, false);
            }

            private EncodeOutcome End(MonotonicCut cut, CancellationToken cancellation, bool finalize)
            {
                long preparation = _owner._memory.PrepareEncoder(Job);
                if (preparation == 0) return new EncodeOutcome(_owner.Before(cut, cancellation, EncodeStatus.Busy), Path, null, null, null);
                try
                {
                    EncodeStatus refused;
                    object result = _owner.Run(Key, Job.Job, Path, cut, cancellation, () => Close(finalize),
                        finalize ? NativeStep.Finalize : NativeStep.Abandon, 0, this, preparation, out refused);
                    if (result == null) return new EncodeOutcome(refused, Path, null, null, null);
                    var done = (EncodeOutcome)result;
                    return new EncodeOutcome(_owner.After(cut, cancellation, done.Status), done.ScratchLocator, done.Failure, done.NativeCall, done.NativeHResult);
                }
                finally { _owner._memory.EndPreparation(preparation); _owner.ReleaseMemoryIfClear(); }
            }

            // [Constraint] Owner thread: a live session of this key answers Started without a second sink; another
            //   key's live session answers Busy. Otherwise creates the scratch directory and the sink writer (software
            //   transforms only, throttling off) with H.264 baseline output and NV12 input at the job's size, frame
            //   rate and bit rate.
            internal object Open()
            {
                lock (_owner._gate)
                {
                    if (_owner._live != null) return new EncodeOutcome(_owner._live.Key == Key ? EncodeStatus.Started : EncodeStatus.Busy, _owner._live.Path, null, null, null);
                }
                Exception primary = null;
                bool initialInputRejected = false;
                try
                {
                    _owner.StartContext();
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
                    Native.Check(Native.MFCreateAttributes(out _openingAttributes, 3), "MFCreateAttributes");
                    Guid container = Native.TranscodeContainerType, mpeg4 = Native.ContainerMpeg4, hardware = Native.ReadWriteEnableHardwareTransforms, throttling = Native.SinkWriterDisableThrottling;
                    Native.Check(_openingAttributes.SetGUID(ref container, ref mpeg4), "SetGUID(container)");
                    Native.Check(_openingAttributes.SetUINT32(ref hardware, 0), "SetUINT32(hardware)");
                    Native.Check(_openingAttributes.SetUINT32(ref throttling, 1), "SetUINT32(throttling)");
                    Native.Check(Native.MFCreateSinkWriterFromURL(Path, IntPtr.Zero, _openingAttributes, out _writer), "MFCreateSinkWriterFromURL");
                    VideoSpecification video = Job.Specification;
                    VideoType(Native.FormatH264, video, ref _openingOutput);
                    Guid bitrate = Native.MtAvgBitrate, profile = Native.MtMpeg2Profile;
                    Native.Check(_openingOutput.SetUINT32(ref bitrate, video.TargetBitsPerSecond), "SetUINT32(bitrate)");
                    Native.Check(_openingOutput.SetUINT32(ref profile, Native.H264ProfileBase), "SetUINT32(profile)");
                    Native.Check(_writer.AddStream(_openingOutput, out _stream), "AddStream");
                    VideoType(Native.FormatNv12, video, ref _openingInput);
                    Guid stride = Native.MtDefaultStride;
                    Native.Check(_openingInput.SetUINT32(ref stride, video.Width), "SetUINT32(stride)");
                    int inputResult = _writer.SetInputMediaType(_stream, _openingInput, null);
                    // [Constraint] MF_E_INVALIDMEDIATYPE at this INITIAL call rejects the frozen representation.
                    //   No streaming/dynamic change has begun; other failures remain startup uncertainty.
                    initialInputRejected = inputResult == unchecked((int)0xc00d36b4);
                    Native.Check(inputResult, "SetInputMediaType");
                    Native.Check(_writer.BeginWriting(), "BeginWriting");
                    _surface = new Bitmap(video.Width, video.Height, PixelFormat.Format32bppArgb);
                    _pixels = new byte[video.Width * video.Height * 4];
                    _planes = new byte[video.Width * video.Height * 3 / 2];
                }
                catch (Exception failure)
                {
                    primary = failure;
                    if (failure is IOException || failure is UnauthorizedAccessException || failure is ArgumentException || failure is ExternalException)
                    {
                        _primaryNativeFailure = failure as NativeCallFailure;
                        bool rejected = initialInputRejected && _primaryNativeFailure != null;
                        string reason = rejected ? "the configured encoder rejected the job's frozen representation" : failure.Message;
                        _primaryOpening = new EncodeOutcome(rejected ? EncodeStatus.Failed : EncodeStatus.StartupFailed, Path,
                            reason.Length > MaximumReason ? reason.Substring(0, MaximumReason) : reason,
                            _primaryNativeFailure == null ? null : _primaryNativeFailure.Call,
                            _primaryNativeFailure == null ? (int?)null : _primaryNativeFailure.ErrorCode);
                    }
                }
                ReleaseOpeningTypes();
                if (primary != null || CleanupUncertain)
                {
                    ReleasePersistent();
                    if (CleanupUncertain)
                    {
                        _cleanupFailure = new AggregateException("opening resource cleanup is unestablished", _cleanupFailures);
                        if (primary != null) throw new AggregateException("opening and cleanup failed", primary, _cleanupFailure);
                        throw _cleanupFailure;
                    }
                    if (_primaryOpening == null) throw primary;
                    return _primaryOpening;
                }
                lock (_owner._gate)
                {
                    _owner._live = this;
                }
                return new EncodeOutcome(EncodeStatus.Started, Path, null, null, null);
            }

            // [Constraint] Owner thread: writes intervals in order until the slice's time on the received clock is
            //   spent, every interval is written, or the cut or token ends (checked before each sample's reads and
            //   write; an acting native call is never interrupted). FramesWritten is cumulative, so a lost reply loses
            //   nothing.
            private object Slice(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation)
            {
                if (_ended != null) return new EncodeSlice(_ended.Status, _written, _written == _timeline.Length);
                if (_finalizeObserved != null)
                {
                    Release();
                    _ended = _finalizeObserved;
                    return new EncodeSlice(_ended.Status, _written, true);
                }
                if (_operationFault != null) return new EncodeSlice(_operationFault.Status, _written, false);
                long began = _owner._time.GetTimestamp();
                VideoSpecification video = Job.Specification;
                while (_written < _timeline.Length && _owner._time.GetElapsedTime(began) < slice && _owner.Admitted(cut, cancellation))
                {
                    TimelineInterval interval = _timeline[_written];
                    string failure;
                    Composed composed = Compose(interval, _pixels, cut, cancellation, out failure);
                    if (composed == Composed.Transient) break;
                    if (composed == Composed.Failed) return Fail(failure);
                    if (composed == Composed.Unavailable) return new EncodeSlice(EncodeStatus.Unavailable, _written, false);
                    if (!_owner.Admitted(cut, cancellation)) break;
                    try
                    {
                        ToNv12(_pixels, _planes, video.Width, video.Height);
                        WriteSample(_planes, _presented, interval.End - interval.Start);
                    }
                    catch (Exception thrown)
                    {
                        if (_operationFault == null) ObserveUnavailable(thrown);
                        ThrowCleanup(thrown);
                        return new EncodeSlice(EncodeStatus.Unavailable, _written, false);
                    }
                    _presented += interval.End - interval.Start;
                    _written++;
                }
                return new EncodeSlice(EncodeStatus.Started, _written, _written == _timeline.Length);
            }

            private EncodeSlice Fail(string reason)
            {
                _operationFault = new EncodeOutcome(EncodeStatus.Failed, Path, Bounded(reason), null, null);
                Release();
                _ended = _operationFault;
                return new EncodeSlice(EncodeStatus.Failed, _written, false);
            }

            private static string Bounded(string reason)
            {
                return reason == null || reason.Length <= MaximumReason ? reason : reason.Substring(0, MaximumReason);
            }

            private void ObserveUnavailable(Exception primary)
            {
                _operationPrimary = primary;
                var native = primary as NativeCallFailure;
                _operationFault = new EncodeOutcome(EncodeStatus.Unavailable, Path, Bounded(primary.Message),
                    native == null ? null : native.Call, native == null ? (int?)null : native.ErrorCode);
            }

            // [Constraint] A fault or completed Finalize observation is not a clean ending. Release must positively
            //   return before Failed/Finalized/Abandoned is cached. Effects and ambiguous releases are never replayed.
            private object Close(bool finalize)
            {
                if (_ended != null) return _ended;
                if (_finalizeObserved != null)
                {
                    Release();
                    return _ended = _finalizeObserved;
                }
                if (_operationFault != null && _operationFault.Status == EncodeStatus.Failed)
                {
                    Release();
                    return _ended = _operationFault;
                }
                if (!finalize)
                {
                    Release();
                    return _ended = new EncodeOutcome(EncodeStatus.Abandoned, Path,
                        _operationFault == null ? null : _operationFault.Failure,
                        _operationFault == null ? null : _operationFault.NativeCall,
                        _operationFault == null ? (int?)null : _operationFault.NativeHResult);
                }
                if (_operationFault != null) return _operationFault;
                if (_written < _timeline.Length)
                {
                    _operationFault = new EncodeOutcome(EncodeStatus.Failed, Path, "finalize before every interval was written", null, null);
                    Release();
                    return _ended = _operationFault;
                }
                try
                {
                    Native.Check(_writer.DoFinalize(), "Finalize");
                    _finalizeObserved = new EncodeOutcome(EncodeStatus.Finalized, Path, null, null, null);
                }
                catch (Exception failure)
                {
                    ObserveUnavailable(failure);
                    return _operationFault;
                }
                Release();
                return _ended = _finalizeObserved;
            }

            // [Constraint] Attempt independent cleanup once, preserving dependent lock/surface and image/stream
            //   ownership on uncertainty. No clean ending or retired context bypasses retained references.
            internal void Release()
            {
                if (_cleanupFailure != null) throw _cleanupFailure;
                ReleaseFrameLock();
                ReleaseFrameDrawing();
                ReleaseSample();
                ReleaseOpeningTypes();
                ReleasePersistent();
                ThrowCleanup(_operationPrimary, true);
                lock (_owner._gate)
                {
                    if (_owner._live == this) _owner._live = null;
                }
            }

            private void ThrowCleanup(Exception primary, bool independentAttempted = false)
            {
                if (_cleanupFailures.Count == 0) return;
                if (_cleanupFailure == null)
                {
                    if (_operationFault == null && _finalizeObserved == null) ObserveUnavailable(primary ?? _cleanupFailures[0]);
                    if (!independentAttempted)
                    {
                        ReleaseOpeningTypes();
                        ReleasePersistent();
                    }
                    _cleanupFailure = new AggregateException("session resource cleanup is unestablished", _cleanupFailures);
                }
                if (primary != null) throw new AggregateException("session operation and cleanup failed", primary, _cleanupFailure);
                throw _cleanupFailure;
            }
            private void ReleaseOpeningTypes()
            {
                ReleaseCom(ref _openingInput);
                ReleaseCom(ref _openingOutput);
                ReleaseCom(ref _openingAttributes);
            }

            private void ReleasePersistent()
            {
                ReleaseCom(ref _writer);
                if (_surface != null && _frameGraphics == null && _frameLock == null)
                {
                    try { _surface.Dispose(); _surface = null; }
                    catch (Exception failure) { _cleanupFailures.Add(failure); }
                }
            }

            private void ReleaseCom<T>(ref T reference) where T : class
            {
                if (reference == null) return;
                try { Marshal.ReleaseComObject(reference); reference = null; }
                catch (Exception failure) { _cleanupFailures.Add(failure); }
            }

            // [Workaround] The sink writer's inserted RGB32-to-NV12 video processor re-times variable-duration samples
            //   (retained C4 evidence enc-532b878/controls/ctl-enc-5: with RGB32 input the real-sink case decoded
            //   ExcessSamples, uniform durations); NV12 is produced here (BT.601 studio range) so nothing sits between
            //   the submitted samples and the H.264 encoder.
            private static void ToNv12(byte[] pixels, byte[] planes, int width, int height)
            {
                int chroma = width * height;
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        int at = (y * width + x) * 4;
                        int b = pixels[at], g = pixels[at + 1], r = pixels[at + 2];
                        planes[y * width + x] = (byte)(((66 * r + 129 * g + 25 * b + 128) >> 8) + 16);
                    }
                for (int y = 0; y < height; y += 2)
                    for (int x = 0; x < width; x += 2)
                    {
                        int r = 0, g = 0, b = 0;
                        for (int dy = 0; dy < 2; dy++)
                            for (int dx = 0; dx < 2; dx++)
                            {
                                int at = ((y + dy) * width + x + dx) * 4;
                                b += pixels[at];
                                g += pixels[at + 1];
                                r += pixels[at + 2];
                            }
                        r /= 4;
                        g /= 4;
                        b /= 4;
                        int to = chroma + (y / 2) * width + x;
                        planes[to] = (byte)(((-38 * r - 74 * g + 112 * b + 128) >> 8) + 128);
                        planes[to + 1] = (byte)(((112 * r - 94 * g - 18 * b + 128) >> 8) + 128);
                    }
            }

            private void WriteSample(byte[] pixels, long time, long duration)
            {
                Exception primary = null;
                try
                {
                    Native.Check(Native.MFCreateMemoryBuffer(pixels.Length, out _buffer), "MFCreateMemoryBuffer");
                    IntPtr data;
                    int max, current;
                    Native.Check(_buffer.Lock(out data, out max, out current), "Lock");
                    _bufferLocked = true;
                    Marshal.Copy(pixels, 0, data, pixels.Length);
                    _bufferUnlockAttempted = true;
                    Native.Check(_buffer.Unlock(), "Unlock");
                    _bufferLocked = false;
                    _bufferUnlockAttempted = false;
                    Native.Check(_buffer.SetCurrentLength(pixels.Length), "SetCurrentLength");
                    Native.Check(Native.MFCreateSample(out _sample), "MFCreateSample");
                    Native.Check(_sample.AddBuffer(_buffer), "AddBuffer");
                    Native.Check(_sample.SetSampleTime(time), "SetSampleTime");
                    Native.Check(_sample.SetSampleDuration(duration), "SetSampleDuration");
                    Native.Check(_writer.WriteSample(_stream, _sample), "WriteSample");
                }
                catch (Exception failure)
                {
                    primary = failure;
                    ObserveUnavailable(failure);
                }
                ReleaseSample();
                ThrowCleanup(primary);
                if (primary != null) throw primary;
            }

            private void ReleaseSample()
            {
                if (_bufferLocked && !_bufferUnlockAttempted)
                {
                    _bufferUnlockAttempted = true;
                    try { Native.Check(_buffer.Unlock(), "Unlock"); _bufferLocked = false; _bufferUnlockAttempted = false; }
                    catch (Exception failure) { _cleanupFailures.Add(failure); }
                }
                else if (_bufferLocked && _bufferUnlockAttempted && _cleanupFailures.Count == 0)
                    _cleanupFailures.Add(_operationPrimary ?? new InvalidOperationException("buffer unlock completion is unknown"));
                ReleaseCom(ref _sample);
                if (!_bufferLocked) ReleaseCom(ref _buffer);
            }

            private void ReleaseFrameLock()
            {
                if (_frameLock == null) return;
                try { _surface.UnlockBits(_frameLock); _frameLock = null; }
                catch (Exception failure) { _cleanupFailures.Add(failure); }
            }

            private void ReleaseFrameDrawing()
            {
                if (_frameGraphics != null)
                {
                    try { _frameGraphics.Dispose(); _frameGraphics = null; }
                    catch (Exception failure) { _cleanupFailures.Add(failure); }
                }
                if (_frameImage != null)
                {
                    try { _frameImage.Dispose(); _frameImage = null; }
                    catch (Exception failure) { _cleanupFailures.Add(failure); }
                }
                if (_frameImage == null && _frameStream != null)
                {
                    try { _frameStream.Dispose(); _frameStream = null; }
                    catch (Exception failure) { _cleanupFailures.Add(failure); }
                }
            }
            private enum Composed { Done, Transient, Failed, Unavailable }

            // [Constraint] Fills `pixels` (the managed top-down BGRA staging buffer, later converted into the native
            //   NV12 sample) for one interval with the image or card and the bands FrameDisclosure decides; it decides
            //   none of them itself.
            private Composed Compose(TimelineInterval interval, byte[] pixels, MonotonicCut cut, CancellationToken cancellation, out string failure)
            {
                failure = null;
                VideoSpecification video = Job.Specification;
                int width = video.Width, height = video.Height;
                JobWindow window = Job.Windows[interval.Window];
                Disclosures shown = FrameDisclosure.For(interval, Job.Windows, _firstOf[_written]);
                if (shown.Card == DisclosureCard.Between) Fill(pixels, width, height, 0x14);
                else if (shown.Card == DisclosureCard.Gap) Card(pixels, width, height);
                else
                {
                    Composed read = FrameImage(window.Frames[interval.Frame], pixels, width, height, cut, cancellation, out failure);
                    if (read != Composed.Done) return read;
                }
                // [Constraint] cyan below the Missing band: selected image order is unestablished; timing has its own
                //   band.
                if (shown.UnestablishedSelection) Band(pixels, width, Math.Max(2, height / 40), 2 * Math.Max(2, height / 40), 0x20, 0xD0, 0xD0);
                if (shown.HeldBorder) Border(pixels, width, height, 0xFF, 0xB0, 0x00);
                if (shown.MissingBand) Band(pixels, width, 0, Math.Max(2, height / 40), 0xE0, 0x20, 0x20);
                if (shown.Boundary == DisclosureBoundary.Unestablished) Band(pixels, width, height - Math.Max(2, height / 40), height, 0xE0, 0x20, 0xE0);
                else if (shown.Boundary == DisclosureBoundary.Window) Band(pixels, width, height - Math.Max(2, height / 40), height, 0x20, 0x60, 0xE0);
                return Composed.Done;
            }

            private static void Fill(byte[] pixels, int width, int height, byte shade)
            {
                for (int at = 0; at < width * height * 4; at += 4) Paint(pixels, at, shade, shade, shade);
            }

            // [Constraint] The accepted frame, decoded by GDI+ and drawn aspect-preserved and centred on black at the
            //   video size.
            private Composed FrameImage(JobFrame frame, byte[] pixels, int width, int height, MonotonicCut cut, CancellationToken cancellation, out string failure)
            {
                failure = null;
                byte[] bytes;
                Composed read = ReadFrame(frame.Item, cut, cancellation, out bytes, out failure);
                if (read != Composed.Done) return read;
                JpegSize size = JpegFrameSize.Read(bytes);
                int sourceWidth = size.Width, sourceHeight = size.Height;
                if (!size.Found)
                {
                    failure = "frame " + frame.Item.ItemId + " is not a JPEG with a frame header";
                    return Composed.Failed;
                }
                CaptureTerms capture = Job.Capture;
                if (sourceWidth < 1 || sourceHeight < 1 || sourceWidth > capture.FrameWidth || sourceHeight > capture.FrameHeight)
                {
                    failure = "frame " + frame.Item.ItemId + " dimensions exceed the frozen frame size";
                    return Composed.Failed;
                }
                Composed result = Composed.Done;
                Exception primary = null;
                try
                {
                    _frameStream = new MemoryStream(bytes, false);
                    _frameImage = Image.FromStream(_frameStream, false, true);
                    if (_frameImage.RawFormat.Guid != ImageFormat.Jpeg.Guid || _frameImage.Width != sourceWidth || _frameImage.Height != sourceHeight)
                    {
                        failure = "frame " + frame.Item.ItemId + " did not decode as the JPEG its header describes";
                        _operationFault = new EncodeOutcome(EncodeStatus.Failed, Path, Bounded(failure), null, null);
                        result = Composed.Failed;
                    }
                    else
                    {
                        double scale = Math.Min((double)width / _frameImage.Width, (double)height / _frameImage.Height);
                        int drawnWidth = Math.Max(1, (int)Math.Round(_frameImage.Width * scale));
                        int drawnHeight = Math.Max(1, (int)Math.Round(_frameImage.Height * scale));
                        _frameGraphics = Graphics.FromImage(_surface);
                        _frameGraphics.Clear(Color.Black);
                        _frameGraphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        _frameGraphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        _frameGraphics.DrawImage(_frameImage, new Rectangle((width - drawnWidth) / 2, (height - drawnHeight) / 2, drawnWidth, drawnHeight));
                    }
                }
                catch (Exception thrown)
                {
                    primary = thrown;
                    ObserveUnavailable(thrown);
                    failure = _operationFault.Failure;
                    result = Composed.Unavailable;
                }
                ReleaseFrameDrawing();
                ThrowCleanup(primary);
                if (result != Composed.Done) return result;
                try
                {
                    _frameLock = _surface.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    for (int y = 0; y < height; y++) Marshal.Copy(_frameLock.Scan0 + y * _frameLock.Stride, pixels, y * width * 4, width * 4);
                }
                catch (Exception thrown)
                {
                    primary = thrown;
                    ObserveUnavailable(thrown);
                    failure = _operationFault.Failure;
                    result = Composed.Unavailable;
                }
                ReleaseFrameLock();
                ThrowCleanup(primary);
                return result;
            }
            private Composed ReadFrame(EvidenceReference item, MonotonicCut cut, CancellationToken cancellation, out byte[] bytes, out string failure)
            {
                bytes = null;
                failure = null;
                if (item.Length < 1 || item.Length > Job.Capture.MaxJpegBytes || string.IsNullOrEmpty(item.Sha256))
                {
                    failure = "frame " + item.ItemId + " length exceeds the frozen MaxJpegBytes";
                    return Composed.Failed;
                }
                var content = new byte[item.Length];
                long filled = 0;
                while (filled < content.LongLength)
                {
                    if (!_owner.Admitted(cut, cancellation)) return Composed.Transient;
                    PayloadAnswer answer = _owner._evidence.ReadPayload(new PayloadRequest(Job.Binding, item, filled, content.LongLength - filled, cut), cancellation);
                    if (answer == null) return Composed.Transient;
                    switch (answer.Status)
                    {
                        case PayloadStatus.Bytes:
                            break;
                        case PayloadStatus.Unavailable:
                            if (answer.Unavailable == RetainedDataUnavailableReason.Storage || answer.Unavailable == RetainedDataUnavailableReason.None ||
                                answer.Unavailable == RetainedDataUnavailableReason.ReaderCapacity) return Composed.Transient;
                            failure = "frame " + item.ItemId + " unavailable: " + answer.Unavailable;
                            return Composed.Failed;
                        case PayloadStatus.Expired:
                        case PayloadStatus.Cancelled:
                            return Composed.Transient;
                        default:
                            failure = "frame " + item.ItemId + " read answered " + answer.Status;
                            return Composed.Failed;
                    }
                    if (answer.Bytes.IsDefault || answer.Bytes.Length == 0 || answer.TotalLength != item.Length || answer.Bytes.Length > content.LongLength - filled)
                    {
                        failure = "frame " + item.ItemId + " read disagrees with its reference length";
                        return Composed.Failed;
                    }
                    answer.Bytes.CopyTo(content, (int)filled);
                    filled += answer.Bytes.Length;
                }
                string digest;
                using (var sha = new SHA256Managed())
                    digest = Hex(sha.ComputeHash(content));
                if (!string.Equals(digest, item.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    failure = "frame " + item.ItemId + " bytes disagree with its reference digest";
                    return Composed.Failed;
                }
                bytes = content;
                return Composed.Done;
            }

            private static void VideoType(Guid subtype, VideoSpecification video, ref IMFMediaType type)
            {
                Native.Check(Native.MFCreateMediaType(out type), "MFCreateMediaType");
                Guid majorKey = Native.MtMajorType, subtypeKey = Native.MtSubtype, major = Native.MediaTypeVideo, interlace = Native.MtInterlaceMode, size = Native.MtFrameSize, rate = Native.MtFrameRate, aspect = Native.MtPixelAspectRatio;
                Native.Check(type.SetGUID(ref majorKey, ref major), "SetGUID(major)");
                Native.Check(type.SetGUID(ref subtypeKey, ref subtype), "SetGUID(subtype)");
                Native.Check(type.SetUINT32(ref interlace, Native.InterlaceProgressive), "SetUINT32(interlace)");
                Native.Check(type.SetUINT64(ref size, ((long)video.Width << 32) | (uint)video.Height), "SetUINT64(size)");
                Native.Check(type.SetUINT64(ref rate, ((long)video.FramesPerSecond << 32) | 1u), "SetUINT64(rate)");
                Native.Check(type.SetUINT64(ref aspect, (1L << 32) | 1u), "SetUINT64(aspect)");
            }

            private static void Card(byte[] pixels, int width, int height)
            {
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        byte shade = ((x + y) / 24) % 2 == 0 ? (byte)0x30 : (byte)0x48;
                        Paint(pixels, (y * width + x) * 4, shade, shade, shade);
                    }
            }

            private static void Border(byte[] pixels, int width, int height, byte r, byte g, byte b)
            {
                int thick = Math.Max(2, Math.Min(width, height) / 50);
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                        if (x < thick || y < thick || x >= width - thick || y >= height - thick) Paint(pixels, (y * width + x) * 4, r, g, b);
            }

            private static void Band(byte[] pixels, int width, int top, int bottom, byte r, byte g, byte b)
            {
                for (int y = top; y < bottom; y++)
                    for (int x = 0; x < width; x++) Paint(pixels, (y * width + x) * 4, r, g, b);
            }

            private static void Paint(byte[] pixels, int at, byte r, byte g, byte b)
            {
                pixels[at] = b;
                pixels[at + 1] = g;
                pixels[at + 2] = r;
                pixels[at + 3] = 0xFF;
            }
        }

        // [Constraint] The MPEG-4 boxes of the first video track ('hdlr' vide): the media timescale from 'mdhd', sample
        //   durations from 'stts', composition offsets from 'ctts' and the first edit's media time from 'elst'. Each
        //   sample's presentation is its decode time plus its offset minus that media time. At most `limit` samples are
        //   expanded. Null when the boxes are absent, truncated or inconsistent.
        private sealed class Mp4Track
        {
            private Mp4Track(long timescaleHz, ImmutableArray<DecodedSample> samples) { TimescaleHz = timescaleHz; Samples = samples; }
            internal long TimescaleHz { get; }
            internal ImmutableArray<DecodedSample> Samples { get; }

            // [Constraint] The first top-level 'moov' body, walking headers by seeking. A positive absent/truncated
            //   or inconsistent box yields null; limited separately marks an unmaterialized over-ceiling body.
            internal static byte[] Moov(FileStream stream, long length, long ceiling, out bool limited)
            {
                limited = false;
                var header = new byte[16];
                long at = 0;
                while (at + 8 <= length)
                {
                    stream.Position = at;
                    if (!Fill(stream, header, 8)) return null;
                    long size = U32(header, 0);
                    string type = Ascii(header, 4);
                    int headerLength = 8;
                    if (size == 1)
                    {
                        if (at + 16 > length || !Fill(stream, header, 8, 8)) return null;
                        size = (long)((ulong)U32(header, 8) << 32 | (ulong)U32(header, 12));
                        headerLength = 16;
                    }
                    else if (size == 0) size = length - at;
                    if (size < headerLength || size > length - at) return null;
                    if (type == "moov")
                    {
                        long bodyLength = size - headerLength;
                        if (bodyLength > ceiling || bodyLength > int.MaxValue) { limited = true; return null; }
                        var body = new byte[bodyLength];
                        return Fill(stream, body, (int)bodyLength) ? body : null;
                    }
                    at += size;
                }
                return null;
            }

            private static bool Fill(FileStream stream, byte[] buffer, int count, int offset = 0)
            {
                int filled = 0;
                while (filled < count)
                {
                    int read = stream.Read(buffer, offset + filled, count - filled);
                    if (read == 0) return false;
                    filled += read;
                }
                return true;
            }

            internal static Mp4Track Read(byte[] moov, int limit)
            {
                int at = 0;
                while (at < moov.Length)
                {
                    int body, end;
                    string type;
                    if (!Box(moov, at, moov.Length, out type, out body, out end)) return null;
                    if (type == "trak")
                    {
                        Mp4Track track = Track(moov, body, end, limit);
                        if (track != null) return track;
                    }
                    at = end;
                }
                return null;
            }

            private static Mp4Track Track(byte[] file, int trak, int trakEnd, int limit)
            {
                int mdia, mdiaEnd, hdlr, hdlrEnd, mdhd, mdhdEnd, minf, minfEnd, stbl, stblEnd, stts, sttsEnd;
                if (!Find(file, trak, trakEnd, "mdia", out mdia, out mdiaEnd)) return null;
                if (!Find(file, mdia, mdiaEnd, "hdlr", out hdlr, out hdlrEnd) || hdlrEnd - hdlr < 12 || Ascii(file, hdlr + 8) != "vide") return null;
                if (!Find(file, mdia, mdiaEnd, "mdhd", out mdhd, out mdhdEnd)) return null;
                long timescale;
                if (file[mdhd] == 1) { if (mdhdEnd - mdhd < 24) return null; timescale = U32(file, mdhd + 20); }
                else { if (mdhdEnd - mdhd < 16) return null; timescale = U32(file, mdhd + 12); }
                if (timescale <= 0) return null;
                if (!Find(file, mdia, mdiaEnd, "minf", out minf, out minfEnd) || !Find(file, minf, minfEnd, "stbl", out stbl, out stblEnd)) return null;
                if (!Find(file, stbl, stblEnd, "stts", out stts, out sttsEnd) || sttsEnd - stts < 8) return null;
                long mediaTime = 0;
                int edts, edtsEnd, elst, elstEnd;
                if (Find(file, trak, trakEnd, "edts", out edts, out edtsEnd) && Find(file, edts, edtsEnd, "elst", out elst, out elstEnd) && elstEnd - elst >= 8 && U32(file, elst + 4) >= 1)
                {
                    if (file[elst] == 1) { if (elstEnd - elst < 24) return null; mediaTime = (long)((U32(file, elst + 16) << 32) | U32(file, elst + 20)); }
                    else { if (elstEnd - elst < 16) return null; mediaTime = (int)U32(file, elst + 12); }
                    if (mediaTime < 0) mediaTime = 0;
                }
                long entries = U32(file, stts + 4);
                if (8 + entries * 8 > sttsEnd - stts) return null;
                int ctts, cttsEnd;
                bool hasOffsets = Find(file, stbl, stblEnd, "ctts", out ctts, out cttsEnd) && cttsEnd - ctts >= 8;
                long offsetEntries = hasOffsets ? U32(file, ctts + 4) : 0;
                if (hasOffsets && 8 + offsetEntries * 8 > cttsEnd - ctts) return null;
                var samples = new System.Collections.Generic.List<DecodedSample>();
                int count = 0;
                long decodeTime = 0;
                int offsetEntry = 0;
                long offsetLeft = hasOffsets && offsetEntries > 0 ? U32(file, ctts + 8) : 0;
                for (long e = 0; e < entries && count < limit; e++)
                {
                    long run = U32(file, stts + 8 + (int)e * 8);
                    long delta = U32(file, stts + 12 + (int)e * 8);
                    for (long s = 0; s < run && count < limit; s++)
                    {
                        long offset = 0;
                        if (hasOffsets)
                        {
                            while (offsetLeft == 0 && offsetEntry + 1 < offsetEntries)
                            {
                                offsetEntry++;
                                offsetLeft = U32(file, ctts + 8 + offsetEntry * 8);
                            }
                            if (offsetLeft == 0) return null;
                            offset = file[ctts] == 1 ? (int)U32(file, ctts + 12 + offsetEntry * 8) : U32(file, ctts + 12 + offsetEntry * 8);
                            offsetLeft--;
                        }
                        samples.Add(new DecodedSample(decodeTime + offset - mediaTime, delta));
                        count++;
                        decodeTime += delta;
                    }
                }
                return new Mp4Track(timescale, ImmutableArray.Create(samples.ToArray()));
            }

            // [Constraint] the first child box of `type` within [from, to): its body start (after the 8- or 16-byte
            //   header; a full box's version and flags stay in the body) and end.
            private static bool Find(byte[] file, int from, int to, string type, out int body, out int end)
            {
                int at = from;
                while (at < to)
                {
                    string found;
                    if (!Box(file, at, to, out found, out body, out end)) return false;
                    if (found == type) return true;
                    at = end;
                }
                body = end = 0;
                return false;
            }

            private static bool Box(byte[] file, int at, int limit, out string type, out int body, out int end)
            {
                type = null;
                body = end = 0;
                if (limit - at < 8) return false;
                long size = U32(file, at);
                type = Ascii(file, at + 4);
                int header = 8;
                if (size == 1)
                {
                    if (limit - at < 16) return false;
                    size = (long)((U32(file, at + 8) << 32) | U32(file, at + 12));
                    header = 16;
                }
                else if (size == 0) size = limit - at;
                if (size < header || size > limit - at) return false;
                body = at + header;
                end = (int)(at + size);
                return true;
            }

            private static long U32(byte[] file, int at)
            {
                if (at < 0 || at + 4 > file.Length) return 0;
                return ((long)file[at] << 24) | ((long)file[at + 1] << 16) | ((long)file[at + 2] << 8) | file[at + 3];
            }

            private static string Ascii(byte[] file, int at)
            {
                if (at < 0 || at + 4 > file.Length) return "";
                return new string(new[] { (char)file[at], (char)file[at + 1], (char)file[at + 2], (char)file[at + 3] });
            }
        }

        // [Constraint] Media Foundation declarations: vtable slots in the SDK's declaration order (mfobjects.h,
        //   mfreadwrite.h); slots this owner never calls are declared only to keep the order and are never invoked.
        private sealed class NativeCallFailure : COMException
        {
            internal NativeCallFailure(string call, int hresult) : base(call + " failed", hresult) { Call = call; }
            internal string Call { get; }
        }

        private static class Native
        {
            internal const int MfVersion = 0x00020070;
            internal const int H264ProfileBase = 66;
            internal const int InterlaceProgressive = 2;
            internal const uint FirstVideoStream = 0xFFFFFFFC;
            internal const uint AllStreams = 0xFFFFFFFE;
            internal const uint StreamError = 0x1;
            internal const uint EndOfStream = 0x2;
            internal static readonly Guid MtMajorType = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
            internal static readonly Guid MtSubtype = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
            internal static readonly Guid MtAvgBitrate = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
            internal static readonly Guid MtInterlaceMode = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
            internal static readonly Guid MtFrameSize = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");
            internal static readonly Guid MtFrameRate = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
            internal static readonly Guid MtPixelAspectRatio = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
            internal static readonly Guid MtDefaultStride = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
            internal static readonly Guid MtMpeg2Profile = new Guid("ad76a80b-2d5c-4e0b-b375-64e520137036");
            internal static readonly Guid MediaTypeVideo = new Guid("73646976-0000-0010-8000-00AA00389B71");
            internal static readonly Guid FormatH264 = new Guid("34363248-0000-0010-8000-00AA00389B71");
            internal static readonly Guid FormatRgb32 = new Guid("00000016-0000-0010-8000-00AA00389B71");
            internal static readonly Guid FormatNv12 = new Guid("3231564E-0000-0010-8000-00AA00389B71");
            internal static readonly Guid TranscodeContainerType = new Guid("150ff23f-4abc-478b-ac4f-e1916fba1cca");
            internal static readonly Guid ContainerMpeg4 = new Guid("dc6cd05d-b9d0-40ef-bd35-fa622c1ab28a");
            internal static readonly Guid ReadWriteEnableHardwareTransforms = new Guid("a634a91c-822b-41b9-a494-4de4643612b0");
            internal static readonly Guid SinkWriterDisableThrottling = new Guid("08b845d8-2b74-4afe-9d53-be16d2d5ae4f");

            internal static void Check(int hresult, string call)
            {
                if (hresult < 0) throw new NativeCallFailure(call, hresult);
            }

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool CreateDirectoryW(string path, IntPtr securityAttributes);

            [DllImport("mfplat.dll", ExactSpelling = true)]
            internal static extern int MFStartup(int version, int flags);

            [DllImport("mfplat.dll", ExactSpelling = true)]
            internal static extern int MFShutdown();

            [DllImport("mfplat.dll", ExactSpelling = true)]
            internal static extern int MFCreateAttributes(out IMFAttributes attributes, int initialSize);

            [DllImport("mfplat.dll", ExactSpelling = true)]
            internal static extern int MFCreateMediaType(out IMFMediaType type);

            [DllImport("mfplat.dll", ExactSpelling = true)]
            internal static extern int MFCreateSample(out IMFSample sample);

            [DllImport("mfplat.dll", ExactSpelling = true)]
            internal static extern int MFCreateMemoryBuffer(int maxLength, out IMFMediaBuffer buffer);

            [DllImport("mfreadwrite.dll", ExactSpelling = true)]
            internal static extern int MFCreateSinkWriterFromURL([MarshalAs(UnmanagedType.LPWStr)] string url, IntPtr byteStream, IMFAttributes attributes, out IMFSinkWriter writer);

            [DllImport("mfreadwrite.dll", ExactSpelling = true)]
            internal static extern int MFCreateSourceReaderFromURL([MarshalAs(UnmanagedType.LPWStr)] string url, IMFAttributes attributes, out IMFSourceReader reader);
        }

        // [Constraint] Media Foundation interfaces of this one component (vtable order as in Native's note).
        [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFAttributes
        {
            [PreserveSig] int GetItem(); [PreserveSig] int GetItemType(); [PreserveSig] int CompareItem(); [PreserveSig] int Compare();
            [PreserveSig] int GetUINT32(); [PreserveSig] int GetUINT64(); [PreserveSig] int GetDouble(); [PreserveSig] int GetGUID();
            [PreserveSig] int GetStringLength(); [PreserveSig] int GetString(); [PreserveSig] int GetAllocatedString(); [PreserveSig] int GetBlobSize();
            [PreserveSig] int GetBlob(); [PreserveSig] int GetAllocatedBlob(); [PreserveSig] int GetUnknown(); [PreserveSig] int SetItem();
            [PreserveSig] int DeleteItem(); [PreserveSig] int DeleteAllItems();
            [PreserveSig] int SetUINT32(ref Guid key, int value);
            [PreserveSig] int SetUINT64(ref Guid key, long value);
            [PreserveSig] int SetDouble();
            [PreserveSig] int SetGUID(ref Guid key, ref Guid value);
            [PreserveSig] int SetString(); [PreserveSig] int SetBlob(); [PreserveSig] int SetUnknown(); [PreserveSig] int LockStore();
            [PreserveSig] int UnlockStore(); [PreserveSig] int GetCount(); [PreserveSig] int GetItemByIndex(); [PreserveSig] int CopyAllItems();
        }

        [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFMediaType
        {
            [PreserveSig] int GetItem(); [PreserveSig] int GetItemType(); [PreserveSig] int CompareItem(); [PreserveSig] int Compare();
            [PreserveSig] int GetUINT32(); [PreserveSig] int GetUINT64(); [PreserveSig] int GetDouble(); [PreserveSig] int GetGUID();
            [PreserveSig] int GetStringLength(); [PreserveSig] int GetString(); [PreserveSig] int GetAllocatedString(); [PreserveSig] int GetBlobSize();
            [PreserveSig] int GetBlob(); [PreserveSig] int GetAllocatedBlob(); [PreserveSig] int GetUnknown(); [PreserveSig] int SetItem();
            [PreserveSig] int DeleteItem(); [PreserveSig] int DeleteAllItems();
            [PreserveSig] int SetUINT32(ref Guid key, int value);
            [PreserveSig] int SetUINT64(ref Guid key, long value);
            [PreserveSig] int SetDouble();
            [PreserveSig] int SetGUID(ref Guid key, ref Guid value);
            [PreserveSig] int SetString(); [PreserveSig] int SetBlob(); [PreserveSig] int SetUnknown(); [PreserveSig] int LockStore();
            [PreserveSig] int UnlockStore(); [PreserveSig] int GetCount(); [PreserveSig] int GetItemByIndex(); [PreserveSig] int CopyAllItems();
            [PreserveSig] int GetMajorType(); [PreserveSig] int IsCompressedFormat(); [PreserveSig] int IsEqual(); [PreserveSig] int GetRepresentation();
            [PreserveSig] int FreeRepresentation();
        }

        [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFSample
        {
            [PreserveSig] int GetItem(); [PreserveSig] int GetItemType(); [PreserveSig] int CompareItem(); [PreserveSig] int Compare();
            [PreserveSig] int GetUINT32(); [PreserveSig] int GetUINT64(); [PreserveSig] int GetDouble(); [PreserveSig] int GetGUID();
            [PreserveSig] int GetStringLength(); [PreserveSig] int GetString(); [PreserveSig] int GetAllocatedString(); [PreserveSig] int GetBlobSize();
            [PreserveSig] int GetBlob(); [PreserveSig] int GetAllocatedBlob(); [PreserveSig] int GetUnknown(); [PreserveSig] int SetItem();
            [PreserveSig] int DeleteItem(); [PreserveSig] int DeleteAllItems(); [PreserveSig] int SetUINT32(); [PreserveSig] int SetUINT64();
            [PreserveSig] int SetDouble(); [PreserveSig] int SetGUID(); [PreserveSig] int SetString(); [PreserveSig] int SetBlob();
            [PreserveSig] int SetUnknown(); [PreserveSig] int LockStore(); [PreserveSig] int UnlockStore(); [PreserveSig] int GetCount();
            [PreserveSig] int GetItemByIndex(); [PreserveSig] int CopyAllItems();
            [PreserveSig] int GetSampleFlags(); [PreserveSig] int SetSampleFlags(); [PreserveSig] int GetSampleTime();
            [PreserveSig] int SetSampleTime(long time);
            [PreserveSig] int GetSampleDuration();
            [PreserveSig] int SetSampleDuration(long duration);
            [PreserveSig] int GetBufferCount(); [PreserveSig] int GetBufferByIndex(); [PreserveSig] int ConvertToContiguousBuffer();
            [PreserveSig] int AddBuffer(IMFMediaBuffer buffer);
            [PreserveSig] int RemoveBufferByIndex(); [PreserveSig] int RemoveAllBuffers(); [PreserveSig] int GetTotalLength(); [PreserveSig] int CopyToBuffer();
        }

        [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFMediaBuffer
        {
            [PreserveSig] int Lock(out IntPtr buffer, out int maxLength, out int currentLength);
            [PreserveSig] int Unlock();
            [PreserveSig] int GetCurrentLength();
            [PreserveSig] int SetCurrentLength(int length);
            [PreserveSig] int GetMaxLength();
        }

        [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFSinkWriter
        {
            [PreserveSig] int AddStream(IMFMediaType targetType, out uint streamIndex);
            [PreserveSig] int SetInputMediaType(uint streamIndex, IMFMediaType inputType, IMFAttributes encodingParameters);
            [PreserveSig] int BeginWriting();
            [PreserveSig] int WriteSample(uint streamIndex, IMFSample sample);
            [PreserveSig] int SendStreamTick(); [PreserveSig] int PlaceMarker(); [PreserveSig] int NotifyEndOfSegment(); [PreserveSig] int Flush();
            [PreserveSig] int DoFinalize();
            [PreserveSig] int GetServiceForStream(); [PreserveSig] int GetStatistics();
        }

        [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFSourceReader
        {
            [PreserveSig] int GetStreamSelection();
            [PreserveSig] int SetStreamSelection(uint streamIndex, [MarshalAs(UnmanagedType.Bool)] bool selected);
            [PreserveSig] int GetNativeMediaType(); [PreserveSig] int GetCurrentMediaType();
            [PreserveSig] int SetCurrentMediaType(uint streamIndex, IntPtr reserved, IMFMediaType mediaType);
            [PreserveSig] int SetCurrentPosition();
            [PreserveSig] int ReadSample(uint streamIndex, uint controlFlags, out uint actualStreamIndex, out uint streamFlags, out long timestamp, out IMFSample sample);
            [PreserveSig] int Flush(); [PreserveSig] int GetServiceForStream(); [PreserveSig] int GetPresentationAttribute();
        }
    }
}
