//◆ Scope: Owns Media Foundation encoding and verification, held media resources, scratch cleanup and body priority.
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
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Invariant:    One dedicated MTA thread owns this instance's Media Foundation calls. MFStartup precedes the first
    //◆               native object, including for a verification-only owner. Retirement shuts down the context on its
    //◆               owner thread.
    //◆ Invariant:    A body other than retirement lowers the process to Below-Normal only from a class read as exactly
    //◆               Normal, and only after the thread that submitted it, never a pool thread, read Normal and was
    //◆               raised to Highest. The owner asks the class's restore to Normal and then that thread's return to
    //◆               Normal before publishing the body's answer. PriorityBracket decides each step. A failed raise
    //◆               changes nothing, and a failed lowering asks the thread's return at once; a failed restore or
    //◆               return stays owed, asked again before the next body and at retirement, and a failed restore keeps
    //◆               the thread raised and can leave the process lowered while idle. Retirement answers Failed while
    //◆               either stays owed. No media answer changes. One encoder per process is assumed.
    //◆ Duty:
    //◆   Actor:      The native owner.
    //◆   Do:         Check the original cut and token before each new submission, including native preparation and
    //◆               storage reads. Owned cleanup and an already submitted finalization finish on that same budget
    //◆               without a further submission.
    //◆ Invariant:    An opening that stops cleans up its partial sink before admitting a live session. A stopped slice
    //◆               preserves written intervals, and a stopped verification preserves its held file and established
    //◆               progress for its exact retry.
    //◆ Invariant:    Write one sample per interval and repeat the last disclosed picture if the final interval
    //◆               reserves a closing sample. The MP4 keeps the same contiguous represented duration.
    //◆               FrameDisclosure controls the image or card and bands, without text or invented imagery.
    //◆ Invariant:    Scratch creation and removal affect only the supplied locator strictly under the configured
    //◆               scratch root. The sink writes there directly. An abandoned or failed partial file is left for
    //◆               RemoveScratch.
    internal sealed class MediaFoundationEncoder : IEncoder
    {
        private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(50);
        private const int ChunkBytes = 1024 * 1024;
        private const int ReadBytes = 64 * 1024;
        private const long MetadataFloor = 1024 * 1024;
        private const int MetadataPerSample = 64;
        private readonly string _scratchRoot;
        private readonly StorageRoot _sourceRoot;
        private readonly TimeProvider _time;
        private readonly IJpegFramingRules _jpeg;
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
        //◆ Invariant:    Only the owner thread uses them. The handle names the raised submitting thread until its
        //◆               return succeeds.
        private readonly PriorityBracket _bracket = new PriorityBracket();
        private IntPtr _raisedThread;
        private string _decodePath = null;
        private FileStream _decodeFile;
        private SHA256Managed _decodeHash;
        private IMFSourceReader _decodeReader;
        private IMFMediaType _decodeType;
        private IMFSample _decodeSample;
        private Exception _decodePrimary = null;
        //◆ Invariant:    A managed file-operation name is set just before its submission and cleared only after it
        //◆               completes, so a failure can name the actual outstanding operation.
        private string _decodeIo = null;
        private bool _decodeReleaseBatchDone, _decodeSampleReleaseFailed;
        private readonly List<Exception> _decodeCleanup = new List<Exception>(5);
        //◆ Invariant:    The held verification tuple owns its file handles, length, digest, container facts, counted
        //◆               samples and end observation across a pause. Only that tuple can resume those facts.
        private string _decodeKey;
        private long _decodeLength = -1;
        private ContentBinding _decodeBinding;
        private readonly byte[] _decodeHeader = new byte[16];
        private long _decodeScanAt;
        private int _decodeHeaderFilled;
        private byte[] _decodeBody;
        private long _decodeBodyAt;
        private int _decodeBodyFilled;
        private Mp4Track _decodeTrack;
        private int _decodeCounted;
        private bool _decodeEnded;
        private const int ReaderReady = 8;
        private int _decodeReaderStage;

        private bool DecodeResourcesOwned
        {
            get { return _decodeCleanup.Count != 0 || _decodeFile != null || _decodeHash != null || _decodeReader != null || _decodeType != null || _decodeSample != null; }
        }

        internal MediaFoundationEncoder(StorageRoot sourceRoot, string scratchRoot, IJpegFramingRules jpeg, TimeProvider time)
        {
            _scratchRoot = scratchRoot;
            _sourceRoot = sourceRoot;
            _jpeg = jpeg;
            _time = time;
        }

        //◆ Invariant:    An opening reserves its exact work and partial owner until clean admitted delivery. Another
        //◆               key is Busy. A consumed or replaced Work cannot trigger a new opening, and a retained cleanup
        //◆               fault remains observable.
        //◆ Precondition: Use the configured source root, command execution, contained frame and scratch names,
        //◆               frozen limits, and a representable frame buffer and timeline. Begin checks these before
        //◆               native submission. The original cut takes precedence over refusal.
        public EncodeOutcome Begin(EncodeJob job, MonotonicCut cut, CancellationToken cancellation, out IEncodeSession session)
        {
            session = null;
            if (!Bound(job) || _sourceRoot == null || string.IsNullOrEmpty(_sourceRoot.Identity)
                || !Path.IsPathRooted(_sourceRoot.Identity)
                || !string.Equals(job.Binding.Root.Identity, _sourceRoot.Identity, StringComparison.OrdinalIgnoreCase)
                || !UnderRoot(job.ScratchLocator) || !Encodable(job.Specification, job.Capture))
                return new EncodeOutcome(Before(cut, cancellation, EncodeStatus.Failed),
                    job == null ? null : job.ScratchLocator,
                    "this is not an encodable job of the owned source root and scratch", null, null);
            string full = Path.GetFullPath(job.ScratchLocator);
            ImmutableArray<TimelineInterval> timeline = EncodeTimeline.Represented(job.Windows);
            if (timeline.IsDefaultOrEmpty)
                return new EncodeOutcome(Before(cut, cancellation, EncodeStatus.Failed), full,
                    "the job's accepted windows represent no encodable interval", null, null);
            string key = Key(job);
            Work work;
            lock (_gate)
            {
                Work opening = _opening;
                if (opening != null && opening.Key == key) work = opening;
                else
                {
                    if (_tornDown || _retiring || opening != null)
                        return new EncodeOutcome(Before(cut, cancellation, EncodeStatus.Busy), full, null, null, null);
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Return the same live session on an exact retry without submitting a new opening.
                    //◇   Because:    A second writer could truncate the file the original session owns.
                    SinkWriterSession live = _live;
                    if (live != null)
                    {
                        if (live.Key != key)
                            return new EncodeOutcome(Before(cut, cancellation, EncodeStatus.Busy), full, null, null, null);
                        if (!Admitted(cut, cancellation))
                            return new EncodeOutcome(EncodeStatus.Expired, full, null, null, null);
                        session = live;
                        return new EncodeOutcome(EncodeStatus.Started, live.Path, null, null, null);
                    }
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Reserve an undelivered answer even against a new Begin for the same key.
                    //◇   Because:    An undelivered terminal answer can describe bytes already released by its session.
                    //◇               Another opening could truncate those bytes before delivery.
                    if (_late != null || DecodeResourcesOwned)
                        return new EncodeOutcome(Before(cut, cancellation, EncodeStatus.Busy), full, null, null, null);
                    if (_acting != null || _queued != null)
                        return new EncodeOutcome(Before(cut, cancellation, EncodeStatus.Busy), full, null, null, null);
                    if (!Admitted(cut, cancellation))
                        return new EncodeOutcome(EncodeStatus.Expired, full, null, null, null);
                    var owner = new SinkWriterSession(this, job, key, timeline);
                    work = new Work(key, job, full, () => owner.Open(cut, cancellation), NativeStep.Opening, 0, owner);
                    try { EnsureThread(); }
                    catch (Exception failure)
                    {
                        return new EncodeOutcome(EncodeStatus.StartupFailed, full, Short(failure.Message), null, null);
                    }
                    _opening = work;
                    _openingOwner = owner;
                    work.Submitter = Submitter();
                    _queued = work;
                    Monitor.PulseAll(_gate);
                }
            }
            return AwaitOpening(work, key, cut, cancellation, out session);
        }

        private EncodeOutcome AwaitOpening(Work work, string key, MonotonicCut cut, CancellationToken cancellation, out IEncodeSession session)
        {
            session = null;
            lock (_gate)
            {
                if (!ReferenceEquals(_opening, work) || work.Key != key)
                    return OpeningAnswer(Before(cut, cancellation, EncodeStatus.Busy), work.Path, null);
                if (!work.Done) return OpeningAnswer(EncodeStatus.Unfinished, work.Path, null);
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
                    SinkWriterSession live = _live;
                    session = live != null && live.Key == key ? live : null;
                    if (session == null) result = OpeningAnswer(EncodeStatus.StartupFailed, work.Path, null);
                }
                _opening = null; _openingOwner = null; work.Result = null;
                return result;
            }
        }

        private static EncodeOutcome OpeningAnswer(EncodeStatus status, string path, EncodeOutcome fact)
        {
            return new EncodeOutcome(status, path, fact == null ? null : fact.Failure,
                fact == null ? null : fact.NativeCall, fact == null ? (int?)null : fact.NativeHResult);
        }

        //◆ BoundInference:
        //◆   From:       A decode that stops at its own cut or whose delivery misses that cut.
        //◆   Warrants:   Unfinished without a binding or other content verdict on the answer. Any established binding
        //◆               stays with the exact internal verification.
        public DecodeBackOutcome DecodeBack(VideoDecodeTarget target, int expectedFrames, MonotonicCut cut, CancellationToken cancellation)
        {
            string full = Scoped(target);
            if (full == null)
                return new DecodeBackOutcome(Admitted(cut, cancellation) ? DecodeBackStatus.Unavailable : DecodeBackStatus.Expired,
                    0, null, default(ImmutableArray<DecodedSample>), 0);
            string key = DecodeKey(target, full, expectedFrames);
            EncodeStatus refused;
            object result = Run(key, null, full, cut, cancellation,
                () => Decode(key, full, expectedFrames, cut, cancellation), NativeStep.Decode, expectedFrames, null, out refused);
            if (result == null)
                return new DecodeBackOutcome(Refusal(refused), 0, null, default(ImmutableArray<DecodedSample>), 0);
            return (DecodeBackOutcome)result;
        }

        private string Scoped(VideoDecodeTarget target)
        {
            if (target == null || target.Binding == null || target.Binding.Root == null
                || _sourceRoot == null || string.IsNullOrEmpty(_sourceRoot.Identity)
                || !Path.IsPathRooted(_sourceRoot.Identity)
                || !string.Equals(target.Binding.Root.Identity, _sourceRoot.Identity, StringComparison.OrdinalIgnoreCase)
                || !Contained(target.Binding.ExecutionId) || string.IsNullOrEmpty(target.Binding.ActivationId)
                || string.IsNullOrEmpty(target.JobId) || string.IsNullOrEmpty(target.AttemptId)
                || string.IsNullOrEmpty(target.Locator))
                return null;
            try
            {
                if (target.Location == VideoFileLocation.Scratch)
                    return Path.IsPathRooted(target.Locator) && UnderRoot(target.Locator)
                        ? Path.GetFullPath(target.Locator) : null;
                if (!Relative(target.Locator)) return null;
                string folder = Path.Combine(_sourceRoot.Identity, target.Binding.ExecutionId.ToLowerInvariant());
                string resolved = Path.GetFullPath(Path.Combine(folder, target.Locator));
                return Within(folder, resolved) ? resolved : null;
            }
            catch (Exception failure) when (failure is ArgumentException || failure is NotSupportedException
                || failure is PathTooLongException || failure is System.Security.SecurityException)
            {
                return null;
            }
        }

        private static DecodeBackStatus Refusal(EncodeStatus refused)
        {
            if (refused == EncodeStatus.Expired) return DecodeBackStatus.Expired;
            if (refused == EncodeStatus.Unfinished) return DecodeBackStatus.Unfinished;
            if (refused == EncodeStatus.StartupFailed) return DecodeBackStatus.Unavailable;
            return DecodeBackStatus.Busy;
        }

        //◆ BoundInference:
        //◆   From:       Removed or AlreadyAbsent from scratch cleanup.
        //◆   Warrants:   The file is absent at the scoped locator. Removed establishes absence after a delete
        //◆               request. AlreadyAbsent establishes absence before any delete request.
        //◆ BoundInference:
        //◆   From:       Remaining or RemovalUnconfirmed.
        //◆   Warrants:   Remaining means held native work or refusal prevents removal. RemovalUnconfirmed means no
        //◆               native holder was found and absence was not established.
        //◆ Invariant:    Scratch removal runs on the caller, separately from native-thread retirement.
        public CleanupOutcome RemoveScratch(string scratchLocator, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!UnderRoot(scratchLocator) || !Admitted(cut, cancellation)) return CleanupOutcome.Remaining;
            string full = Path.GetFullPath(scratchLocator);
            lock (_gate)
            {
                SinkWriterSession live = _live;
                if (live != null && string.Equals(live.Path, full, StringComparison.OrdinalIgnoreCase)) return CleanupOutcome.Remaining;
                if (_acting != null && string.Equals(_acting.Path, full, StringComparison.OrdinalIgnoreCase)) return CleanupOutcome.Remaining;
                if (_queued != null && string.Equals(_queued.Path, full, StringComparison.OrdinalIgnoreCase)) return CleanupOutcome.Remaining;
                if (_openingOwner != null && string.Equals(_openingOwner.Path, full, StringComparison.OrdinalIgnoreCase) && _openingOwner.HasResources) return CleanupOutcome.Remaining;
                if (DecodeResourcesOwned && string.Equals(_decodePath, full, StringComparison.OrdinalIgnoreCase)) return CleanupOutcome.Remaining;
            }
            try
            {
                if (Absent(full)) return CleanupOutcome.AlreadyAbsent;
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Re-check admission here, not only before the attributes probe above.
                //◇   Because:    The probe and the delete are separate submissions; a probe admitted before the cut
                //◇               ended must not itself authorize a delete submitted after it ended.
                if (!Admitted(cut, cancellation)) return CleanupOutcome.Remaining;
                File.Delete(full);
                return Absent(full) ? CleanupOutcome.Removed : CleanupOutcome.RemovalUnconfirmed;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                return CleanupOutcome.RemovalUnconfirmed;
            }
        }

        //◆ Duty:
        //◆   Actor:      The scratch-root preparer.
        //◆   Do:         Require a full path and an established not-found observation before the nonrecursive
        //◆               CreateDirectoryW. A failed probe stays unknown.
        //◆ BoundInference:
        //◆   From:       PrepareScratchRoot returns.
        //◆   Warrants:   The caller-side preparation ended without Media Foundation work.
        //◆   LeavesOpen: Whether the volume is readable. The following disk sample must establish that.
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

        //◆ BoundInference:
        //◆   From:       Absent succeeds.
        //◆   Warrants:   File or directory not found. Other query failures escape.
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
            EncoderRetirement answer = RetireCore(cut, cancellation);
            if (answer.Status != EncoderRetirementStatus.Retired && answer.Status != EncoderRetirementStatus.Failed)
                return answer;
            Thread thread;
            lock (_gate) { thread = _thread; }
            if (thread == null) return answer;
            while (!thread.Join(TimeSpan.Zero))
            {
                TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
                if (remaining <= TimeSpan.Zero || cancellation.IsCancellationRequested)
                    return new EncoderRetirement(EncoderRetirementStatus.Owed, null);
                thread.Join(MonotonicCut.ArmInterval(remaining < Poll ? remaining : Poll));
            }
            lock (_gate) { if (ReferenceEquals(_thread, thread)) _thread = null; }
            return answer;
        }

        private EncoderRetirement RetireCore(MonotonicCut cut, CancellationToken cancellation)
        {
            Work teardown;
            lock (_gate)
            {
                _retiring = true;
                if (_tornDown || (_thread == null && _teardown == null))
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

        //◆ Invariant:    One submitted teardown owns its result, including failure, without replay. Deliver Failed only
        //◆               after the owner thread joins. Retired additionally requires successful teardown.
        private EncoderRetirement RetireAnswer(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                if (_tornDown) return new EncoderRetirement(EncoderRetirementStatus.Retired, null);
                if (_teardown != null && _teardown.Done && _teardown.Failure != null)
                    return new EncoderRetirement(EncoderRetirementStatus.Failed, null);
                SinkWriterSession live = _live;
                if (_acting != null) return new EncoderRetirement(EncoderRetirementStatus.Owed, _acting.Job ?? (live == null ? null : live.Job));
                if (live != null) return new EncoderRetirement(EncoderRetirementStatus.Owed, live.Job);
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
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Check the bracket after MFShutdown, not before the first native teardown step.
            //◇   Because:    An owing bracket must not keep sessions, decode handles and the platform context held.
            //◇               The one submitted teardown is never replayed, so no step runs twice.
            if (_bracket.Owed)
                throw new InvalidOperationException("the encoder's process class or submitting thread is not put back");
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

        //◆ Scope:        Submit one native body to the owner, or collect its retained answer, and return at once.
        //◆ BoundInference:
        //◆   From:       Unfinished.
        //◆   Warrants:   A body submitted for the same key has not delivered. It may still act, or retain its
        //◆               delivery for the exact call asked again.
        private object Run(string key, EncodeJob job, string path, MonotonicCut cut, CancellationToken cancellation,
            Func<object> body, NativeStep step, int argument, SinkWriterSession sourceSession, out EncodeStatus refused)
        {
            refused = EncodeStatus.Started;
            lock (_gate)
            {
                if (Retained(key, step, argument, sourceSession))
                    return Deliver(_late, sourceSession, cut, cancellation, out refused);
                Work held = _acting != null ? _acting : _queued;
                if (held != null && held.Key == key) { refused = EncodeStatus.Unfinished; return null; }
                if (_late != null || held != null)
                { refused = Before(cut, cancellation, EncodeStatus.Busy); return null; }
                if (_tornDown || _retiring || (_opening != null && _opening.Key != key))
                { refused = Before(cut, cancellation, EncodeStatus.Busy); return null; }
                //◆ Invariant:    A live session bars decode of the file it writes. A paused verification's held
                //◆               file, digest and counted samples exclude every other decode tuple.
                SinkWriterSession live = _live;
                bool occupied = step == NativeStep.Decode
                    ? (live != null && string.Equals(live.Path, path, StringComparison.OrdinalIgnoreCase))
                        || (DecodeResourcesOwned && _decodeKey != key)
                    : live != null && live.Key != key;
                if (occupied) { refused = Before(cut, cancellation, EncodeStatus.Busy); return null; }
                if (!Admitted(cut, cancellation)) { refused = EncodeStatus.Expired; return null; }
                try { EnsureThread(); }
                catch (Exception) { refused = EncodeStatus.StartupFailed; return null; }
                _queued = new Work(key, job, path, body, step, argument, sourceSession);
                _queued.Submitter = Submitter();
                Monitor.PulseAll(_gate);
                refused = EncodeStatus.Unfinished;
                return null;
            }
        }

        private bool Retained(string key, NativeStep step, int argument, SinkWriterSession sourceSession)
        {
            return _late != null && _late.Key == key && _late.Step == step && _late.Argument == argument
                && ReferenceEquals(_late.Session, sourceSession)
                && (_late.Failure != null || _late.Result != null);
        }

        //◆ Precondition: The caller holds the native gate.
        //◆ Invariant:    Deliver is the single final cut classification for an admitted native body. An in-budget
        //◆               waiter takes its exact fact or failure. A late delivery keeps it owned. If the body paused
        //◆               without establishing an answer, release Work and keep resumable progress with the owner.
        private object Deliver(Work work, SinkWriterSession sourceSession, MonotonicCut cut,
            CancellationToken cancellation, out EncodeStatus refused)
        {
            refused = EncodeStatus.Started;
            if (work.Failure != null)
            {
                if (!Admitted(cut, cancellation)) { refused = EncodeStatus.Unfinished; return null; }
                //◆ Invariant:    Observing a failure consumes it only after its resources are released. A failure with
                //◆               retained custody stays observable.
                if (sourceSession == null ? !DecodeResourcesOwned : !sourceSession.HasResources) Release(work);
                throw new InvalidOperationException("the encoder's native call established no result", work.Failure);
            }
            if (work.Result == null)
            {
                Release(work);
                refused = EncodeStatus.Unfinished;
                return null;
            }
            if (!Admitted(cut, cancellation)) { refused = EncodeStatus.Unfinished; return null; }
            object result = work.Result;
            work.Result = null;
            Release(work);
            return result;
        }

        private void Release(Work work)
        {
            if (ReferenceEquals(_late, work)) _late = null;
        }

        private bool WaitTurn(MonotonicCut cut, CancellationToken cancellation)
        {
            TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
            if (remaining <= TimeSpan.Zero || cancellation.IsCancellationRequested) return false;
            Monitor.Wait(_gate, remaining < Poll ? MonotonicCut.ArmInterval(remaining) : Poll);
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) == CutEnd.None;
        }

        //◆ Precondition: The native gate is held before publishing work.
        //◆ Invariant:    A failed Start drops only a positively unstarted thread. Ambiguous ownership closes admission
        //◆               and remains retained. IsAlive cannot prove absence or completion.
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
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Lower the process class, not the owner thread's priority.
                //◇   Because:    Media Foundation encodes on its own threads inside the body window, where a thread
                //◇               priority would not reach them.
                Bracket(_bracket.Settle());
                if (work.Step != NativeStep.Retire) Enter(work);
                try { result = work.Body(); }
                catch (Exception thrown) { failure = thrown; }
                finally { Bracket(_bracket.Settle()); }
                lock (_gate)
                {
                    work.Body = null;
                    work.Result = result; work.Failure = failure;
                    if (failure != null && ReferenceEquals(_opening, work) && _openingOwner.HasResources) _retiring = true;
                    if (failure != null && (DecodeResourcesOwned || (_live != null && _live.CleanupUncertain))) _retiring = true;
                    work.Done = true; _acting = null;
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Publish Done and the retained result and clear the acting slot under one gate.
                    //◇   Because:    A gap with neither the acting work nor its exact completed answer would admit a
                    //◇               duplicate or unrelated operation.
                    if (work.Step != NativeStep.Opening && work.Step != NativeStep.Retire
                        && (result != null || failure != null)) _late = work;
                    Monitor.PulseAll(_gate);
                    result = null; failure = null; work = null;
                    if (_tornDown || (_teardown != null && _teardown.Done && _teardown.Failure != null)) return;
                }
            }
        }
        //◆ Precondition: The owner thread, before a body other than retirement. The handle is closed here unless it
        //◆               names the thread this call raised.
        //◇ CiteReliedOnFact:
        //◇   Source:     Windows scheduling priorities.
        //◇   Fact:       A thread at Highest in a Below-Normal process has base priority 8, the base of a Normal
        //◇               thread in a Normal process.
        private void Enter(Work work)
        {
            IntPtr thread = work.Submitter;
            work.Submitter = IntPtr.Zero;
            bool normal = thread != IntPtr.Zero && Native.GetThreadPriority(thread) == Native.ThreadNormal;
            if (_bracket.Enter(Native.GetPriorityClass(Native.GetCurrentProcess()) == Native.NormalPriorityClass,
                normal) == PriorityStep.RaiseThread)
            {
                bool raised = Native.SetThreadPriority(thread, Native.ThreadHighest);
                if (raised) { _raisedThread = thread; thread = IntPtr.Zero; }
                Bracket(_bracket.Raised(raised));
            }
            if (thread != IntPtr.Zero) Native.CloseHandle(thread);
        }

        private void Bracket(PriorityStep step)
        {
            IntPtr self = Native.GetCurrentProcess();
            while (step == PriorityStep.LowerClass || step == PriorityStep.RestoreClass
                || step == PriorityStep.ReturnThread)
            {
                if (step == PriorityStep.LowerClass)
                    step = _bracket.Lowered(Native.SetPriorityClass(self, Native.BelowNormalPriorityClass));
                else if (step == PriorityStep.RestoreClass)
                    step = _bracket.Restored(Native.SetPriorityClass(self, Native.NormalPriorityClass));
                else
                {
                    bool returned = Native.SetThreadPriority(_raisedThread, Native.ThreadNormal);
                    if (returned) { Native.CloseHandle(_raisedThread); _raisedThread = IntPtr.Zero; }
                    step = _bracket.Returned(returned);
                }
            }
        }

        //◆ Invariant:    Only the submitting thread opens this handle, on itself, so it names that exact thread. A
        //◆               pool thread is never named, and a failed open names none. Begin and Run open it only after
        //◆               the owner thread exists, into an empty queue, while admission is open, so the owner takes
        //◆               every opened handle into Enter. A retirement Work carries none.
        //◇ CiteReliedOnFact:
        //◇   Source:     RuntimeHostComposition.CreateWorker and RunWorker.
        //◇   Fact:       The only production composition submits from the worker's main thread, which itself
        //◇               retires the encoder, so a submitter does not end while its return is owed.
        private static IntPtr Submitter()
        {
            if (Thread.CurrentThread.IsThreadPoolThread) return IntPtr.Zero;
            return Native.OpenThread(Native.ThreadQuerySetLimited, false, Native.GetCurrentThreadId());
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

        private EncodeStatus Before(MonotonicCut cut, CancellationToken cancellation, EncodeStatus established)
        {
            return Admitted(cut, cancellation) ? established : EncodeStatus.Expired;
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

        //◆ Precondition: The frozen NV12 dimensions must be positive and even, and the BGRA buffer of width x height x
        //◆               4 bytes must fit a .NET array of at most int.MaxValue bytes. Capture terms must be present and
        //◆               positive. Missing specification or terms are refused elapsed-first before native opening.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare the width by height product against int.MaxValue divided by four, never the product
        //◇               times four.
        //◇   Because:    Both admissible dimensions reach int.MaxValue, so their product times four overflows signed
        //◇               64-bit arithmetic and the wrapped negative value passes the bound. Two int.MaxValue-1
        //◇               dimensions did reach SetInputMediaType that way. The divided form stays exact, because the
        //◇               product times four is the only multiple of four being bounded.
        private static bool Encodable(VideoSpecification specification, CaptureTerms capture)
        {
            if (specification == null) return false;
            if (capture == null || capture.MaxJpegBytes < 1 || capture.FrameWidth < 1 || capture.FrameHeight < 1) return false;
            return specification.Width >= 2 && specification.Height >= 2 && specification.Width % 2 == 0 && specification.Height % 2 == 0 && (long)specification.Width * specification.Height <= int.MaxValue / 4 && specification.FramesPerSecond >= 1 && specification.TargetBitsPerSecond >= 1;
        }

        //◆ Invariant:    A session key frames the exact root, activation, merged job and attempt. Only execution
        //◆               spelling folds.
        private static string Key(EncodeJob job)
        {
            var text = new StringBuilder(128);
            Framed(text, job.Binding.Root.Identity);
            Framed(text, job.Binding.ExecutionId.ToLowerInvariant());
            Framed(text, job.Binding.ActivationId);
            Framed(text, job.Job.JobId);
            Framed(text, job.AttemptId);
            return text.ToString();
        }

        //◆ Invariant:    A verification key is separate from a session key and includes the entire admitted target and
        //◆               expected count.
        private static string DecodeKey(VideoDecodeTarget target, string resolved, int expectedFrames)
        {
            var text = new StringBuilder(resolved.Length + 160);
            Framed(text, "decode");
            Framed(text, target.Binding.Root.Identity);
            Framed(text, target.Binding.ExecutionId.ToLowerInvariant());
            Framed(text, target.Binding.ActivationId);
            Framed(text, target.JobId);
            Framed(text, target.AttemptId);
            Framed(text, target.Location == VideoFileLocation.Scratch ? "scratch" : "published");
            Framed(text, resolved.ToLowerInvariant());
            Framed(text, expectedFrames.ToString(CultureInfo.InvariantCulture));
            return text.ToString();
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Frame key parts by length before content.
        //◇   Because:    A part's own separators cannot spell another part boundary.
        private static void Framed(StringBuilder text, string part)
        {
            text.Append((part == null ? -1 : part.Length).ToString(CultureInfo.InvariantCulture))
                .Append(':').Append(part).Append('|');
        }

        //◆ Precondition: Use the caller's accepted windows. A window with a command must name this job's execution.
        private static bool Bound(EncodeJob job)
        {
            if (job == null || job.Binding == null || job.Binding.Root == null || job.Job == null
                || string.IsNullOrEmpty(job.Binding.Root.Identity) || !Contained(job.Binding.ExecutionId)
                || string.IsNullOrEmpty(job.Binding.ActivationId) || string.IsNullOrEmpty(job.Job.JobId)
                || string.IsNullOrEmpty(job.AttemptId) || job.Windows.IsDefaultOrEmpty)
                return false;
            for (int w = 0; w < job.Windows.Length; w++)
            {
                WindowFact window = job.Windows[w];
                if (window == null || string.IsNullOrEmpty(window.WindowId) || window.Frames.IsDefault
                    || (window.Command != null
                        && !string.Equals(window.Command.ExecutionId, job.Binding.ExecutionId, StringComparison.OrdinalIgnoreCase)))
                    return false;
                for (int f = 0; f < window.Frames.Length; f++)
                {
                    FrameReference frame = window.Frames[f];
                    if (frame == null || frame.Content == null || !Relative(frame.RelativePath)) return false;
                }
            }
            return true;
        }

        private static bool Contained(string executionId)
        {
            if (string.IsNullOrEmpty(executionId) || executionId.Length > 128) return false;
            for (int i = 0; i < executionId.Length; i++)
            {
                char unit = executionId[i];
                if (!((unit >= '0' && unit <= '9') || (unit >= 'a' && unit <= 'z')
                    || (unit >= 'A' && unit <= 'Z') || unit == '-' || unit == '_')) return false;
            }
            return true;
        }

        private static bool Relative(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath) || relativePath.Length > 200
                || relativePath.IndexOf(':') >= 0) return false;
            string[] segments = relativePath.Split('/', '\\');
            for (int s = 0; s < segments.Length; s++)
            {
                string segment = segments[s];
                if (segment.Length == 0 || segment == "." || segment == "..") return false;
                for (int i = 0; i < segment.Length; i++)
                {
                    char unit = segment[i];
                    if (!((unit >= '0' && unit <= '9') || (unit >= 'a' && unit <= 'z')
                        || (unit >= 'A' && unit <= 'Z') || unit == '-' || unit == '_' || unit == '.')) return false;
                }
            }
            return true;
        }

        private static bool Within(string root, string locator)
        {
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(locator) || !Path.IsPathRooted(root)) return false;
            string prefix = Path.GetFullPath(root).TrimEnd('\\', '/') + "\\";
            string full = Path.GetFullPath(locator);
            return full.Length > prefix.Length && full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        private static string Short(string reason)
        {
            const int Maximum = 256;
            return reason == null || reason.Length <= Maximum ? reason : reason.Substring(0, Maximum);
        }

        //◆ Invariant:    The native reader counts actual decoded samples. Container timing comes from the held file's
        //◆               boxes. Hash incrementally and materialize only moov within one MiB plus 64 bytes per bounded
        //◆               sample. Expand or count at most the lesser of expectedFrames plus one and held file length.
        //◆ Invariant:    A pause keeps held decode resources and progress until the exact tuple resumes or actual
        //◆               retirement tears down the owner. Completed facts and settled failures release their resources
        //◆               first. An unestablished release escapes with its primary and remains held.
        private DecodeBackOutcome Decode(string key, string full, int expectedFrames, MonotonicCut cut, CancellationToken cancellation)
        {
            if (_decodeCleanup.Count != 0) throw new AggregateException("decode cleanup remains unestablished", _decodeCleanup);
            if (DecodeResourcesOwned && _decodeKey != key) return DecodeObservation(DecodeBackStatus.Busy, null);
            if (!DecodeResourcesOwned)
            {
                Volatile.Write(ref _decodePath, full);
                _decodeKey = key;
                _decodeLength = -1;
                _decodeBinding = null;
                _decodeScanAt = 0;
                _decodeHeaderFilled = 0;
                _decodeBody = null;
                _decodeBodyAt = 0;
                _decodeBodyFilled = 0;
                _decodeTrack = null;
                _decodeCounted = 0;
                _decodeEnded = false;
                _decodeReaderStage = 0;
                _decodeReleaseBatchDone = false;
                _decodeSampleReleaseFailed = false;
            }
            _decodePrimary = null;
            _decodeIo = null;
            DecodeBackOutcome answer = null;
            try { answer = Decoded(full, expectedFrames, cut, cancellation); }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException
                || failure is ExternalException || failure is NotSupportedException || failure is ArgumentException
                || failure is InvalidOperationException)
            {
                _decodePrimary = failure;
            }
            if (answer == null && _decodePrimary == null) return null;
            ReleaseDecodeResources();
            return answer != null ? answer : DecodeObservation(DecodeBackStatus.Unavailable, _decodeBinding);
        }

        //◆ Invariant:    One read handle denies write and delete from the first hashed byte through container parsing
        //◆               and native counting. The retained digest, box scan and reader resume on those held bytes.
        //◆ BoundInference:
        //◆   From:       A contradiction from the file's own boxes.
        //◆   Warrants:   A content verdict. Native or managed read, materialization and resource failures instead
        //◆               report Unavailable with the observed cause.
        //◆ BoundInference:
        //◆   From:       A refused open under a competing writer.
        //◆   Warrants:   Managed file I/O unavailability with the actual operation and HResult. No binding, count or
        //◆               retained read follows.
        private DecodeBackOutcome Decoded(string full, int expectedFrames, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!Admitted(cut, cancellation)) return null;
            if (_decodeFile == null)
            {
                _decodeIo = "open the named file for reading";
                _decodeFile = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, ChunkBytes, FileOptions.SequentialScan);
                _decodeIo = "read the held file's length";
                _decodeLength = _decodeFile.Length;
                _decodeIo = null;
            }
            if (_decodeBinding == null)
            {
                if (_decodeHash == null) _decodeHash = new SHA256Managed();
                var chunk = new byte[ChunkBytes];
                while (true)
                {
                    if (!Admitted(cut, cancellation)) return null;
                    _decodeIo = "read the held file for its digest";
                    int read = _decodeFile.Read(chunk, 0, chunk.Length);
                    _decodeIo = null;
                    if (read == 0) break;
                    _decodeHash.TransformBlock(chunk, 0, read, null, 0);
                }
                _decodeHash.TransformFinalBlock(chunk, 0, 0);
                _decodeBinding = new ContentBinding(_decodeLength, HexText.Of(_decodeHash.Hash));
            }
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Bound sample expansion by the held file length as well as the requested count plus one.
            //◇   Because:    Every valid sample occupies at least one byte.
            long bounded = expectedFrames < 0 ? 1 : (long)expectedFrames + 1;
            if (bounded > _decodeLength) bounded = _decodeLength;
            int limit = (int)bounded;
            if (_decodeTrack == null)
            {
                if (!Admitted(cut, cancellation)) return null;
                bool limited, stopped;
                _decodeIo = "read the held file's metadata boxes";
                byte[] moov = Mp4Track.Moov(_decodeFile, _decodeLength, MetadataFloor + (long)MetadataPerSample * limit,
                    () => Admitted(cut, cancellation), _decodeHeader, ref _decodeScanAt, ref _decodeHeaderFilled,
                    ref _decodeBody, ref _decodeBodyAt, ref _decodeBodyFilled, out limited, out stopped);
                _decodeIo = null;
                if (stopped) return null;
                if (limited) return DecodeObservation(DecodeBackStatus.Unavailable, _decodeBinding);
                _decodeTrack = moov == null ? null : Mp4Track.Read(moov, limit);
                if (_decodeTrack == null) return DecodeObservation(DecodeBackStatus.Undecodable, _decodeBinding);
                _decodeBody = null;
            }
            if (!Admitted(cut, cancellation)) return null;
            int counted = CountDecoded(full, limit, cut, cancellation);
            if (counted < 0) return null;
            if (counted == 0) return DecodeObservation(DecodeBackStatus.Undecodable, _decodeBinding);
            return new DecodeBackOutcome(counted > expectedFrames ? DecodeBackStatus.ExcessSamples : DecodeBackStatus.Decoded,
                counted, _decodeBinding, _decodeTrack.Samples, _decodeTrack.TimescaleHz);
        }

        //◆ Invariant:    Verification can start this instance's own platform context without a prior encode. Each
        //◆               completed reader-configuration step is retained so a pause resumes without repeating a native
        //◆               submission.
        //◆ Invariant:    The owner retains each reader, type and sample until release returns. Counting failure
        //◆               establishes no synthetic count or content verdict.
        private int CountDecoded(string path, int limit, MonotonicCut cut, CancellationToken cancellation)
        {
            if (_decodeReaderStage < ReaderReady)
            {
                if (!Admitted(cut, cancellation)) return -1;
                if (_decodeReaderStage < 1) { StartContext(); _decodeReaderStage = 1; if (!Admitted(cut, cancellation)) return -1; }
                if (_decodeReaderStage < 2)
                {
                    Native.Check(Native.MFCreateSourceReaderFromURL(path, null, out _decodeReader), "MFCreateSourceReaderFromURL");
                    _decodeReaderStage = 2;
                    if (!Admitted(cut, cancellation)) return -1;
                }
                if (_decodeReaderStage < 3)
                {
                    Native.Check(_decodeReader.SetStreamSelection(Native.AllStreams, false), "SetStreamSelection(all)");
                    _decodeReaderStage = 3;
                    if (!Admitted(cut, cancellation)) return -1;
                }
                if (_decodeReaderStage < 4)
                {
                    Native.Check(_decodeReader.SetStreamSelection(Native.FirstVideoStream, true), "SetStreamSelection(video)");
                    _decodeReaderStage = 4;
                    if (!Admitted(cut, cancellation)) return -1;
                }
                if (_decodeReaderStage < 5)
                {
                    Native.Check(Native.MFCreateMediaType(out _decodeType), "MFCreateMediaType");
                    _decodeReaderStage = 5;
                    if (!Admitted(cut, cancellation)) return -1;
                }
                Guid major = Native.MediaTypeVideo, subtype = Native.FormatNv12;
                Guid majorKey = Native.MtMajorType, subtypeKey = Native.MtSubtype;
                if (_decodeReaderStage < 6)
                {
                    Native.Check(_decodeType.SetGUID(ref majorKey, ref major), "SetGUID(major)");
                    _decodeReaderStage = 6;
                    if (!Admitted(cut, cancellation)) return -1;
                }
                if (_decodeReaderStage < 7)
                {
                    Native.Check(_decodeType.SetGUID(ref subtypeKey, ref subtype), "SetGUID(subtype)");
                    _decodeReaderStage = 7;
                    if (!Admitted(cut, cancellation)) return -1;
                }
                Native.Check(_decodeReader.SetCurrentMediaType(Native.FirstVideoStream, IntPtr.Zero, _decodeType), "SetCurrentMediaType");
                _decodeReaderStage = ReaderReady;
            }
            while (_decodeCounted < limit && !_decodeEnded)
            {
                if (!Admitted(cut, cancellation)) return -1;
                uint actual, flags;
                long timestamp;
                Native.Check(_decodeReader.ReadSample(Native.FirstVideoStream, 0, out actual, out flags, out timestamp, out _decodeSample), "ReadSample");
                if (_decodeSample != null)
                {
                    _decodeCounted++;
                    try { Marshal.ReleaseComObject(_decodeSample); _decodeSample = null; }
                    catch (Exception failure)
                    {
                        _decodeSampleReleaseFailed = true;
                        _decodeCleanup.Add(failure);
                        throw;
                    }
                }
                if ((flags & Native.StreamError) != 0) throw new InvalidOperationException("source reader reported a stream error");
                if ((flags & Native.EndOfStream) != 0) _decodeEnded = true;
            }
            return _decodeCounted;
        }

        private DecodeBackOutcome DecodeObservation(DecodeBackStatus status, ContentBinding binding)
        {
            var native = _decodePrimary as NativeCallFailure;
            string call = native == null ? null : native.Call;
            int? hresult = native == null ? (int?)null : native.ErrorCode;
            if (native == null && _decodePrimary != null && _decodeIo != null)
            {
                call = "managed file I/O: " + _decodeIo;
                hresult = _decodePrimary.HResult;
            }
            return new DecodeBackOutcome(status, 0, binding, default(ImmutableArray<DecodedSample>), 0, call, hresult);
        }

        //◆ Duty:
        //◆   Actor:      The decode owner.
        //◆   Do:         Attempt each independent release once. Retain a failed release and report its uncertainty
        //◆               rather than returning ordinary Unavailable or Retired.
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
        private enum NativeStep { Opening, Slice, Finalize, Abandon, Decode, Retire }

        //◆ Invariant:    The exact key, step, argument and session own a completed reply until admitted delivery. A
        //◆               work body retains its closure through actual return only.
        private sealed class Work
        {
            internal Work(string key, EncodeJob job, string path, Func<object> body, NativeStep step, int argument, SinkWriterSession session)
            { Key = key; Job = job; Path = path; Body = body; Step = step; Argument = argument; Session = session; }
            internal readonly string Key;
            internal readonly EncodeJob Job;
            internal readonly string Path;
            internal readonly NativeStep Step;
            internal readonly int Argument;
            internal readonly SinkWriterSession Session;
            internal Func<object> Body;
            internal object Result;
            internal Exception Failure;
            internal bool Done;
            internal IntPtr Submitter;
        }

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
            private readonly long _closingSampleDuration;
            private bool _closingSamplePending;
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
            //◆ Invariant:    Each acquisition permits one release attempt. An uncertain physical release remains held
            //◆               without replay.
            private bool _frameUnlockAttempted, _frameGraphicsReleaseAttempted, _frameImageReleaseAttempted, _frameStreamReleaseAttempted;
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
                _closingSampleDuration = EncodeTimeline.ClosingSampleDuration(timeline, job.Specification.FramesPerSecond);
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

            //◆ BoundInference:
            //◆   From:       A slice answer.
            //◆   Warrants:   FramesWritten is cumulative for the session. A refusal carries only already established
            //◆               progress. Late delivery leaves its effects with the exact session.
            public EncodeSlice EncodeFor(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation)
            {
                EncodeStatus refused;
                object result = _owner.Run(Key, Job, Path, cut, cancellation,
                    () => Slice(slice, cut, cancellation), NativeStep.Slice, 0, this, out refused);
                if (result == null) return new EncodeSlice(refused, _written, false);
                return (EncodeSlice)result;
            }

            public EncodeOutcome Finalize(MonotonicCut cut, CancellationToken cancellation)
            {
                return End(cut, cancellation, true);
            }

            public EncodeOutcome Abandon(MonotonicCut cut, CancellationToken cancellation)
            {
                return End(cut, cancellation, false);
            }

            //◆ Invariant:    Finalize and Abandon share one submitted ending. The owner's Close decides its effect and
            //◆               the same session owns any late answer.
            private EncodeOutcome End(MonotonicCut cut, CancellationToken cancellation, bool finalize)
            {
                EncodeStatus refused;
                object result = _owner.Run(Key, Job, Path, cut, cancellation, () => Close(finalize, cut, cancellation),
                    finalize ? NativeStep.Finalize : NativeStep.Abandon, finalize ? 1 : 0, this, out refused);
                if (result == null)
                {
                    EncodeOutcome retained = _ended != null ? _ended
                        : (_finalizeObserved != null ? _finalizeObserved : _operationFault);
                    return new EncodeOutcome(refused, Path, retained == null ? null : retained.Failure,
                        retained == null ? null : retained.NativeCall,
                        retained == null ? (int?)null : retained.NativeHResult);
                }
                return (EncodeOutcome)result;
            }

            //◆ Invariant:    Only the native owner opens the scratch MPEG-4 sink. It uses software transforms with
            //◆               throttling disabled, Baseline AVC output and NV12 input at the job's frozen dimensions,
            //◆               rate and bitrate.
            //◆ Duty:
            //◆   Actor:      The opening owner.
            //◆   Do:         Check the original cut before each new submission, including setters on owned objects.
            //◆               After a stop, finish partial cleanup and report the elapsed-first result without making
            //◆               the session live.
            internal object Open(MonotonicCut cut, CancellationToken cancellation)
            {
                SinkWriterSession live = _owner._live;
                if (live != null)
                    return new EncodeOutcome(live.Key == Key ? EncodeStatus.Started : EncodeStatus.Busy, live.Path, null, null, null);
                Exception primary = null;
                bool initialInputRejected = false;
                try
                {
                    Admit(cut, cancellation);
                    _owner.StartContext();
                    Admit(cut, cancellation);
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
                    Admit(cut, cancellation);
                    Native.Check(Native.MFCreateAttributes(out _openingAttributes, 3), "MFCreateAttributes");
                    Guid container = Native.TranscodeContainerType, mpeg4 = Native.ContainerMpeg4, hardware = Native.ReadWriteEnableHardwareTransforms, throttling = Native.SinkWriterDisableThrottling;
                    Admit(cut, cancellation);
                    Native.Check(_openingAttributes.SetGUID(ref container, ref mpeg4), "SetGUID(container)");
                    Admit(cut, cancellation);
                    Native.Check(_openingAttributes.SetUINT32(ref hardware, 0), "SetUINT32(hardware)");
                    Admit(cut, cancellation);
                    Native.Check(_openingAttributes.SetUINT32(ref throttling, 1), "SetUINT32(throttling)");
                    Admit(cut, cancellation);
                    Native.Check(Native.MFCreateSinkWriterFromURL(Path, IntPtr.Zero, _openingAttributes, out _writer), "MFCreateSinkWriterFromURL");
                    VideoSpecification video = Job.Specification;
                    VideoType(Native.FormatH264, video, ref _openingOutput, cut, cancellation);
                    Guid bitrate = Native.MtAvgBitrate, profile = Native.MtMpeg2Profile;
                    Admit(cut, cancellation);
                    Native.Check(_openingOutput.SetUINT32(ref bitrate, video.TargetBitsPerSecond), "SetUINT32(bitrate)");
                    Admit(cut, cancellation);
                    Native.Check(_openingOutput.SetUINT32(ref profile, Native.H264ProfileBase), "SetUINT32(profile)");
                    Admit(cut, cancellation);
                    Native.Check(_writer.AddStream(_openingOutput, out _stream), "AddStream");
                    VideoType(Native.FormatNv12, video, ref _openingInput, cut, cancellation);
                    Guid stride = Native.MtDefaultStride;
                    Admit(cut, cancellation);
                    Native.Check(_openingInput.SetUINT32(ref stride, video.Width), "SetUINT32(stride)");
                    Admit(cut, cancellation);
                    int inputResult = _writer.SetInputMediaType(_stream, _openingInput, null);
                    //◆ BoundInference:
                    //◆   From:       MF_E_INVALIDMEDIATYPE from initial SetInputMediaType.
                    //◆   Warrants:   The initial frozen representation was rejected before streaming. Other startup
                    //◆               failures remain uncertainty.
                    initialInputRejected = inputResult == unchecked((int)0xc00d36b4);
                    Native.Check(inputResult, "SetInputMediaType");
                    Admit(cut, cancellation);
                    Native.Check(_writer.BeginWriting(), "BeginWriting");
                    Admit(cut, cancellation);
                    _surface = new Bitmap(video.Width, video.Height, PixelFormat.Format32bppArgb);
                    _pixels = new byte[video.Width * video.Height * 4];
                    _planes = new byte[video.Width * video.Height * 3 / 2];
                }
                catch (CutStopped stopped)
                {
                    primary = stopped;
                    _primaryOpening = new EncodeOutcome(EncodeStatus.Unfinished, Path,
                        "the opening stopped at its own cut before admitting further native work", null, null);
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
                Volatile.Write(ref _owner._live, this);
                return new EncodeOutcome(EncodeStatus.Started, Path, null, null, null);
            }

            //◆ Invariant:    A slice writes successive samples until its bound or the original cut or token ends.
            //◆               A pending closing sample keeps the last interval's composed planes across slices.
            private object Slice(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation)
            {
                if (_ended != null)
                    return new EncodeSlice(_ended.Status, _written, _written == _timeline.Length, _ended.Failure);
                if (_finalizeObserved != null)
                {
                    Release();
                    _ended = _finalizeObserved;
                    return new EncodeSlice(_ended.Status, _written, true, _ended.Failure);
                }
                if (_operationFault != null)
                    return new EncodeSlice(Latched(), _written, false, _operationFault.Failure);
                long began = _owner._time.GetTimestamp();
                VideoSpecification video = Job.Specification;
                while (_written < _timeline.Length && _owner._time.GetElapsedTime(began) < slice && _owner.Admitted(cut, cancellation))
                {
                    TimelineInterval interval = _timeline[_written];
                    if (!_closingSamplePending)
                    {
                        string failure;
                        Composed composed = Compose(interval, _pixels, cut, cancellation, out failure);
                        if (composed == Composed.Transient) break;
                        if (composed == Composed.Failed) return Fail(failure);
                        if (composed == Composed.Unavailable)
                            return new EncodeSlice(_operationFault == null ? EncodeStatus.Unavailable : Latched(),
                                _written, false, _operationFault == null ? null : _operationFault.Failure);
                    }
                    if (!_owner.Admitted(cut, cancellation)) break;
                    long closing = _written == _timeline.Length - 1 ? _closingSampleDuration : 0;
                    long duration = _closingSamplePending ? closing : interval.End - interval.Start - closing;
                    try
                    {
                        if (!_closingSamplePending) ToNv12(_pixels, _planes, video.Width, video.Height);
                        if (!WriteSample(_planes, _presented, duration, cut, cancellation)) break;
                    }
                    catch (Exception thrown)
                    {
                        if (_operationFault == null) ObserveUnavailable(thrown);
                        ThrowCleanup(thrown);
                        return new EncodeSlice(Latched(), _written, false, _operationFault.Failure);
                    }
                    _presented += duration;
                    if (_closingSamplePending || closing == 0)
                    {
                        _closingSamplePending = false;
                        _written++;
                    }
                    else _closingSamplePending = true;
                }
                return new EncodeSlice(EncodeStatus.Started, _written, _written == _timeline.Length);
            }

            private EncodeSlice Fail(string reason)
            {
                _operationFault = new EncodeOutcome(EncodeStatus.Failed, Path, Bounded(reason), null, null);
                Release();
                _ended = _operationFault;
                return new EncodeSlice(EncodeStatus.Failed, _written, false, _ended.Failure);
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

            //◆ BoundInference:
            //◆   From:       The already latched session fault.
            //◆   Warrants:   Failed for a positive accepted-frame contradiction. Otherwise Unresumable for this
            //◆               session, whose ending stays owed.
            private EncodeStatus Latched()
            {
                return _operationFault.Status == EncodeStatus.Failed
                    ? EncodeStatus.Failed : EncodeStatus.Unresumable;
            }

            private EncodeOutcome LatchedEnding()
            {
                return new EncodeOutcome(Latched(), Path, _operationFault.Failure, _operationFault.NativeCall,
                    _operationFault.NativeHResult);
            }

            //◆ Invariant:    Release must establish cleanup before a clean Failed, Finalized or Abandoned can be
            //◆               cached. Native effects and uncertain releases cannot be replayed.
            private object Close(bool finalize, MonotonicCut cut, CancellationToken cancellation)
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
                if (_operationFault != null) return LatchedEnding();
                if (_written < _timeline.Length)
                {
                    _operationFault = new EncodeOutcome(EncodeStatus.Failed, Path, "finalize before every interval was written", null, null);
                    Release();
                    return _ended = _operationFault;
                }
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Return no result when admission ends.
                //◇   Because:    The live session remains available for an exact retry.
                if (!_owner.Admitted(cut, cancellation)) return null;
                try
                {
                    Native.Check(_writer.DoFinalize(), "Finalize");
                    _finalizeObserved = new EncodeOutcome(EncodeStatus.Finalized, Path, null, null, null);
                }
                catch (Exception failure)
                {
                    ObserveUnavailable(failure);
                    return LatchedEnding();
                }
                Release();
                return _ended = _finalizeObserved;
            }

            //◆ Duty:
            //◆   Actor:      The session owner.
            //◆   Do:         Attempt independent cleanup once and retain dependent lock/surface and image/stream
            //◆               custody when release is uncertain.
            internal void Release()
            {
                if (_cleanupFailure != null) throw _cleanupFailure;
                ReleaseFrameLock();
                ReleaseFrameDrawing();
                ReleaseSample();
                ReleaseOpeningTypes();
                ReleasePersistent();
                ThrowCleanup(_operationPrimary, true);
                if (_owner._live == this) Volatile.Write(ref _owner._live, null);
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

            //◆ Invariant:    Convert packed BGRA, ignoring alpha, to same-row-order BT.601 studio-range NV12. Chroma
            //◆               averages each 2 x 2 pixel block.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Submit NV12 directly to the sink.
            //◇   Because:    The inserted RGB32-to-NV12 processor retimes variable-duration samples. The C4 control at
            //◇               enc-532b878/controls/ctl-enc-5 observed that change.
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

            //◆ Invariant:    A sample counts only once the writer accepts it. A stopped submission keeps the interval
            //◆               unwritten for retry. Unlocking an acquired sample buffer remains owned cleanup.
            private bool WriteSample(byte[] pixels, long time, long duration, MonotonicCut cut, CancellationToken cancellation)
            {
                Exception primary = null;
                bool accepted = false;
                try
                {
                    Admit(cut, cancellation);
                    Native.Check(Native.MFCreateMemoryBuffer(pixels.Length, out _buffer), "MFCreateMemoryBuffer");
                    IntPtr data;
                    int max, current;
                    Admit(cut, cancellation);
                    Native.Check(_buffer.Lock(out data, out max, out current), "Lock");
                    _bufferLocked = true;
                    Marshal.Copy(pixels, 0, data, pixels.Length);
                    _bufferUnlockAttempted = true;
                    Native.Check(_buffer.Unlock(), "Unlock");
                    _bufferLocked = false;
                    _bufferUnlockAttempted = false;
                    Admit(cut, cancellation);
                    Native.Check(_buffer.SetCurrentLength(pixels.Length), "SetCurrentLength");
                    Admit(cut, cancellation);
                    Native.Check(Native.MFCreateSample(out _sample), "MFCreateSample");
                    Admit(cut, cancellation);
                    Native.Check(_sample.AddBuffer(_buffer), "AddBuffer");
                    Admit(cut, cancellation);
                    Native.Check(_sample.SetSampleTime(time), "SetSampleTime");
                    Admit(cut, cancellation);
                    Native.Check(_sample.SetSampleDuration(duration), "SetSampleDuration");
                    Admit(cut, cancellation);
                    Native.Check(_writer.WriteSample(_stream, _sample), "WriteSample");
                    accepted = true;
                }
                catch (CutStopped)
                {
                }
                catch (Exception failure)
                {
                    primary = failure;
                    ObserveUnavailable(failure);
                }
                ReleaseSample();
                ThrowCleanup(primary);
                if (primary != null) throw primary;
                return accepted;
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
                if (_frameLock == null || _frameUnlockAttempted) return;
                _frameUnlockAttempted = true;
                try { _surface.UnlockBits(_frameLock); _frameLock = null; }
                catch (Exception failure) { _cleanupFailures.Add(failure); }
            }

            private void ReleaseFrameDrawing()
            {
                if (_frameGraphics != null && !_frameGraphicsReleaseAttempted)
                {
                    _frameGraphicsReleaseAttempted = true;
                    try { _frameGraphics.Dispose(); _frameGraphics = null; }
                    catch (Exception failure) { _cleanupFailures.Add(failure); }
                }
                if (_frameImage != null && !_frameImageReleaseAttempted)
                {
                    _frameImageReleaseAttempted = true;
                    try { _frameImage.Dispose(); _frameImage = null; }
                    catch (Exception failure) { _cleanupFailures.Add(failure); }
                }
                if (_frameImage == null && _frameStream != null && !_frameStreamReleaseAttempted)
                {
                    _frameStreamReleaseAttempted = true;
                    try { _frameStream.Dispose(); _frameStream = null; }
                    catch (Exception failure) { _cleanupFailures.Add(failure); }
                }
            }
            private enum Composed { Done, Transient, Failed, Unavailable }

            //◆ Invariant:    Compose paints the FrameDisclosure decision for the held job's windows and its frozen
            //◆               attempt-level losses.
            private Composed Compose(TimelineInterval interval, byte[] pixels, MonotonicCut cut, CancellationToken cancellation, out string failure)
            {
                failure = null;
                VideoSpecification video = Job.Specification;
                int width = video.Width, height = video.Height;
                WindowFact window = Job.Windows[interval.Window];
                Disclosures shown = FrameDisclosure.For(interval, Job.Windows, Job.Losses, _firstOf[_written]);
                if (shown.Card == DisclosureCard.Between) Fill(pixels, width, height, 0x14);
                else if (shown.Card == DisclosureCard.Gap) Card(pixels, width, height);
                else
                {
                    Composed read = FrameImage(window.Frames[interval.Frame], pixels, width, height, cut, cancellation, out failure);
                    if (read != Composed.Done) return read;
                }
                return Markers(shown, pixels, width, height, out failure);
            }

            //◆ Invariant:    The ordinary layout uses a held amber perimeter, Missing at the top, selection uncertainty
            //◆               just below it and boundary at the bottom. Bands use height/40 with a minimum of 2, and
            //◆               apply only if each mark and some content remain visible across both dimensions.
            //◆ Invariant:    The fallback assigns disjoint 2 x 2 NV12 cells. Held uses opposite outer cells, Missing
            //◆               and selection use near-end cells, and boundary uses a far-end cell. Preserve at least one
            //◆               unpainted content cell. Decide the whole placement before painting, and refuse only if the
            //◆               required cells exceed the actual surface.
            private Composed Markers(Disclosures shown, byte[] pixels, int width, int height, out string failure)
            {
                failure = null;
                bool missing = shown.MissingBand;
                bool selection = shown.UnestablishedSelection;
                bool held = shown.HeldBorder;
                bool boundary = shown.Boundary != DisclosureBoundary.None;
                if (!missing && !selection && !held && !boundary) return Composed.Done;
                byte boundaryRed = shown.Boundary == DisclosureBoundary.Unestablished ? (byte)0xE0 : (byte)0x20;
                byte boundaryGreen = shown.Boundary == DisclosureBoundary.Unestablished ? (byte)0x20 : (byte)0x60;
                int thick = Math.Max(2, height / 40);
                int frame = Math.Max(2, Math.Min(width, height) / 50);
                int stacked = selection ? 2 * thick : (missing ? thick : 0);
                int rowsTaken = Math.Max(stacked, held ? frame : 0) + Math.Max(boundary ? thick : 0, held ? frame : 0);
                int columnsTaken = held ? 2 * frame : 0;
                if (stacked + (boundary ? thick : 0) <= height && rowsTaken < height && columnsTaken < width)
                {
                    if (selection) Band(pixels, width, height, thick, 2 * thick, 0x20, 0xD0, 0xD0);
                    if (held) Border(pixels, width, height, 0xFF, 0xB0, 0x00);
                    if (missing) Band(pixels, width, height, 0, thick, 0xE0, 0x20, 0x20);
                    if (boundary) Band(pixels, width, height, height - thick, height, boundaryRed, boundaryGreen, 0xE0);
                    return Composed.Done;
                }
                int columns = width / 2, rows = height / 2;
                int cells = columns * rows;
                int amber = held ? (cells >= 2 ? 2 : 1) : 0;
                int markers = amber + (missing ? 1 : 0) + (selection ? 1 : 0) + (boundary ? 1 : 0);
                if (cells < markers + 1)
                {
                    failure = "this frame's " + columns.ToString(CultureInfo.InvariantCulture) + " x "
                        + rows.ToString(CultureInfo.InvariantCulture) + " chroma cells cannot carry its "
                        + markers.ToString(CultureInfo.InvariantCulture)
                        + " applicable disclosure markers and any of its own image";
                    return Composed.Failed;
                }
                int head = 0, tail = cells - 1;
                int amberHead = held ? head++ : -1;
                int amberTail = held && amber == 2 ? tail-- : -1;
                int missingAt = missing ? head++ : -1;
                int selectionAt = selection ? head++ : -1;
                int boundaryAt = boundary ? tail-- : -1;
                if (amberHead >= 0) Cell(pixels, width, height, amberHead % columns, amberHead / columns, 0xFF, 0xB0, 0x00);
                if (amberTail >= 0) Cell(pixels, width, height, amberTail % columns, amberTail / columns, 0xFF, 0xB0, 0x00);
                if (missing) Cell(pixels, width, height, missingAt % columns, missingAt / columns, 0xE0, 0x20, 0x20);
                if (selection) Cell(pixels, width, height, selectionAt % columns, selectionAt / columns, 0x20, 0xD0, 0xD0);
                if (boundary) Cell(pixels, width, height, boundaryAt % columns, boundaryAt / columns, boundaryRed, boundaryGreen, 0xE0);
                return Composed.Done;
            }

            private static void Fill(byte[] pixels, int width, int height, byte shade)
            {
                for (int at = 0; at < width * height * 4; at += 4) Paint(pixels, at, shade, shade, shade);
            }

            //◆ Invariant:    Decode the accepted bytes once for drawing. Draw the image aspect-preserved and centered
            //◆               on black, and release it within its interval.
            //◆ BoundInference:
            //◆   From:       Opaque provider refusal after accepted framing.
            //◆   Warrants:   An unresumable session until its actual ending.
            //◆   LeavesOpen: Whether the accepted bytes contradict the required representation.
            //◇ CiteReliedOnFact:
            //◇   Source:     GDI+ image decoding.
            //◇   Fact:       The provider can use OutOfMemoryException for unreadable images even with input
            //◇               materialization bounded by the frozen capture terms.
            private Composed FrameImage(FrameReference frame, byte[] pixels, int width, int height, MonotonicCut cut, CancellationToken cancellation, out string failure)
            {
                byte[] bytes;
                Composed read = ReadFrame(frame, cut, cancellation, out bytes, out failure);
                if (read != Composed.Done) return read;
                if (!_owner.Admitted(cut, cancellation)) return Composed.Transient;
                Exception primary = null;
                bool stopped = false;
                try
                {
                    _frameUnlockAttempted = false;
                    _frameGraphicsReleaseAttempted = false;
                    _frameImageReleaseAttempted = false;
                    _frameStreamReleaseAttempted = false;
                    _frameStream = new MemoryStream(bytes, 0, bytes.Length, false, false);
                    _frameImage = Image.FromStream(_frameStream, false, false);
                    Admit(cut, cancellation);
                    int sourceWidth = _frameImage.Width, sourceHeight = _frameImage.Height;
                    if (sourceWidth < 1 || sourceHeight < 1)
                        throw new InvalidOperationException("the decoded frame has no positive extent");
                    int drawnWidth = width, drawnHeight = (int)((long)width * sourceHeight / sourceWidth);
                    if (drawnHeight > height)
                    {
                        drawnHeight = height;
                        drawnWidth = (int)((long)height * sourceWidth / sourceHeight);
                    }
                    if (drawnWidth < 1) drawnWidth = 1;
                    if (drawnHeight < 1) drawnHeight = 1;
                    Admit(cut, cancellation);
                    _frameGraphics = Graphics.FromImage(_surface);
                    Admit(cut, cancellation);
                    _frameGraphics.CompositingMode = CompositingMode.SourceCopy;
                    Admit(cut, cancellation);
                    _frameGraphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    Admit(cut, cancellation);
                    _frameGraphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    Admit(cut, cancellation);
                    _frameGraphics.Clear(Color.Black);
                    Admit(cut, cancellation);
                    _frameGraphics.DrawImage(_frameImage, new Rectangle((width - drawnWidth) / 2,
                        (height - drawnHeight) / 2, drawnWidth, drawnHeight));
                    ReleaseFrameDrawing();
                    Admit(cut, cancellation);
                    _frameLock = _surface.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly,
                        PixelFormat.Format32bppArgb);
                    int row = width * 4;
                    if (_frameLock.Stride < row)
                        throw new InvalidOperationException("the locked frame surface exposes no whole BGRA rows");
                    for (int y = 0; y < height; y++)
                        Marshal.Copy(new IntPtr(_frameLock.Scan0.ToInt64() + (long)y * _frameLock.Stride),
                            pixels, y * row, row);
                }
                catch (CutStopped)
                {
                    stopped = true;
                }
                catch (Exception thrown) when (thrown is ExternalException || thrown is ArgumentException
                    || thrown is InvalidOperationException || thrown is OutOfMemoryException)
                {
                    primary = thrown;
                }
                ReleaseFrameLock();
                ReleaseFrameDrawing();
                if (primary == null)
                {
                    ThrowCleanup(null);
                    return stopped ? Composed.Transient : Composed.Done;
                }
                if (_operationFault == null) ObserveUnavailable(primary);
                ThrowCleanup(primary);
                return Composed.Unavailable;
            }

            //◆ Invariant:    Read only the selected path inside the execution folder. Check the whole accepted length
            //◆               and digest and the one received framing rule before image decode.
            //◆ BoundInference:
            //◆   From:       An established absence, foreign or escaping name, binding contradiction or representation
            //◆               refusal.
            //◆   Warrants:   Session failure for definite contradiction.
            //◆ BoundInference:
            //◆   From:       Sharing or temporary storage uncertainty.
            //◆   Warrants:   This slice defers without certifying the candidate.
            private Composed ReadFrame(FrameReference item, MonotonicCut cut, CancellationToken cancellation, out byte[] bytes, out string failure)
            {
                bytes = null;
                failure = null;
                CaptureTerms capture = Job.Capture;
                ContentBinding content = item == null ? null : item.Content;
                if (content == null || content.Length < 1 || content.Length > capture.MaxJpegBytes
                    || string.IsNullOrEmpty(content.Sha256))
                {
                    failure = "the selected frame's content binding is not an accepted bounded capture payload";
                    return Composed.Failed;
                }
                string path = FramePath(item);
                if (path == null)
                {
                    failure = "the selected frame does not name a file inside its own execution's folder";
                    return Composed.Failed;
                }
                if (!_owner.Admitted(cut, cancellation)) return Composed.Transient;
                var buffer = new byte[content.Length];
                try
                {
                    using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                        ReadBytes, FileOptions.SequentialScan))
                    {
                        int filled = 0;
                        while (filled < buffer.Length)
                        {
                            //◆ Invariant:    A stopped partial frame read leaves the represented interval unwritten. A
                            //◆               later cut starts that frame read again from the last completed interval.
                            if (!_owner.Admitted(cut, cancellation)) return Composed.Transient;
                            int read = file.Read(buffer, filled, buffer.Length - filled);
                            if (read == 0)
                            {
                                failure = "the frame file ends before its accepted bound length";
                                return Composed.Failed;
                            }
                            filled += read;
                        }
                        if (!_owner.Admitted(cut, cancellation)) return Composed.Transient;
                        if (file.ReadByte() != -1)
                        {
                            failure = "the frame file holds more bytes than its accepted binding";
                            return Composed.Failed;
                        }
                    }
                }
                catch (Exception thrown) when (thrown is FileNotFoundException || thrown is DirectoryNotFoundException)
                {
                    failure = "the selected frame's own file is established absent";
                    return Composed.Failed;
                }
                catch (Exception thrown) when (thrown is IOException || thrown is UnauthorizedAccessException)
                {
                    return Composed.Unavailable;
                }
                string digest;
                using (var hash = new SHA256Managed()) digest = HexText.Of(hash.ComputeHash(buffer));
                if (!string.Equals(digest, content.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    failure = "the frame file's own bytes are not its accepted content binding";
                    return Composed.Failed;
                }
                IJpegFramingRules rules = _owner._jpeg;
                JpegFrameCheck check = rules == null ? null
                    : rules.Inspect(buffer, new RepresentationBounds(capture.MaxJpegBytes, capture.FrameWidth, capture.FrameHeight));
                if (check == null)
                {
                    failure = "no framing rule admitted the selected frame's representation";
                    return Composed.Failed;
                }
                if (check.Refusal != QualificationRefusal.None)
                {
                    failure = "the frame's bytes are refused as a capture representation: " + check.Refusal;
                    return Composed.Failed;
                }
                bytes = buffer;
                return Composed.Done;
            }

            private string FramePath(FrameReference item)
            {
                try
                {
                    string folder = System.IO.Path.Combine(_owner._sourceRoot.Identity,
                        Job.Binding.ExecutionId.ToLowerInvariant());
                    string full = System.IO.Path.GetFullPath(System.IO.Path.Combine(folder, item.RelativePath));
                    return Within(folder, full) ? full : null;
                }
                catch (Exception failure) when (failure is ArgumentException || failure is NotSupportedException
                    || failure is PathTooLongException || failure is System.Security.SecurityException)
                {
                    return null;
                }
            }

            private void VideoType(Guid subtype, VideoSpecification video, ref IMFMediaType type,
                MonotonicCut cut, CancellationToken cancellation)
            {
                Admit(cut, cancellation);
                Native.Check(Native.MFCreateMediaType(out type), "MFCreateMediaType");
                Guid majorKey = Native.MtMajorType, subtypeKey = Native.MtSubtype, major = Native.MediaTypeVideo, interlace = Native.MtInterlaceMode, size = Native.MtFrameSize, rate = Native.MtFrameRate, aspect = Native.MtPixelAspectRatio;
                Admit(cut, cancellation);
                Native.Check(type.SetGUID(ref majorKey, ref major), "SetGUID(major)");
                Admit(cut, cancellation);
                Native.Check(type.SetGUID(ref subtypeKey, ref subtype), "SetGUID(subtype)");
                Admit(cut, cancellation);
                Native.Check(type.SetUINT32(ref interlace, Native.InterlaceProgressive), "SetUINT32(interlace)");
                Admit(cut, cancellation);
                Native.Check(type.SetUINT64(ref size, ((long)video.Width << 32) | (uint)video.Height), "SetUINT64(size)");
                Admit(cut, cancellation);
                Native.Check(type.SetUINT64(ref rate, ((long)video.FramesPerSecond << 32) | 1u), "SetUINT64(rate)");
                Admit(cut, cancellation);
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

            private static void Band(byte[] pixels, int width, int height, int top, int bottom, byte r, byte g, byte b)
            {
                Patch(pixels, width, height, 0, top, width, bottom, r, g, b);
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Align colored cells to 2 x 2 pixels.
            //◇   Because:    Each marker then occupies a whole NV12 chroma sample without mixing with another marker.
            private static void Cell(byte[] pixels, int width, int height, int column, int row, byte r, byte g, byte b)
            {
                Patch(pixels, width, height, column * 2, row * 2, column * 2 + 2, row * 2 + 2, r, g, b);
            }

            private static void Patch(byte[] pixels, int width, int height, int fromX, int fromY, int toX, int toY,
                byte r, byte g, byte b)
            {
                int x0 = fromX < 0 ? 0 : fromX, x1 = toX > width ? width : toX;
                int y0 = fromY < 0 ? 0 : fromY, y1 = toY > height ? height : toY;
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++) Paint(pixels, (y * width + x) * 4, r, g, b);
            }

            private static void Paint(byte[] pixels, int at, byte r, byte g, byte b)
            {
                pixels[at] = b;
                pixels[at + 1] = g;
                pixels[at + 2] = r;
                pixels[at + 3] = 0xFF;
            }

            private void Admit(MonotonicCut cut, CancellationToken cancellation)
            {
                if (!_owner.Admitted(cut, cancellation)) throw new CutStopped();
            }

            //◆ BoundInference:
            //◆   From:       The private cut-stop signal.
            //◆   Warrants:   The next submission was withheld. This signal reports no provider call, failure or
            //◆               HRESULT.
            private sealed class CutStopped : Exception
            {
                internal CutStopped() : base("this call stopped at its own cut before admitting further work") { }
            }
        }

        //◆ Invariant:    The sole admitted video track supplies timescale from mdhd, durations from stts, offsets from
        //◆               ctts and the first edit's media time from elst. Presentation is decode time plus offset minus
        //◆               media time. Expand at most limit samples.
        //◆ BoundInference:
        //◆   From:       Absent, truncated or inconsistent required track boxes.
        //◆   Warrants:   No admitted track.
        private sealed class Mp4Track
        {
            private Mp4Track(long timescaleHz, ImmutableArray<DecodedSample> samples) { TimescaleHz = timescaleHz; Samples = samples; }
            internal long TimescaleHz { get; }
            internal ImmutableArray<DecodedSample> Samples { get; }

            //◆ Invariant:    The metadata scan retains the top-level offset, partial header and allocated partial moov
            //◆               body, resuming those bytes after a stop. It checks the cut before each seek and read.
            //◆ BoundInference:
            //◆   From:       The first top-level moov scan result.
            //◆   Warrants:   A positive absent, truncated or inconsistent box yields null. A limit refusal leaves the
            //◆               body unmaterialized. A cut stop establishes no container verdict.
            internal static byte[] Moov(FileStream stream, long length, long ceiling, Func<bool> admitted,
                byte[] header, ref long at, ref int headerFilled,
                ref byte[] body, ref long bodyAt, ref int bodyFilled, out bool limited, out bool stopped)
            {
                limited = false;
                stopped = false;
                if (body != null)
                {
                    if (!admitted()) { stopped = true; return null; }
                    stream.Position = bodyAt + bodyFilled;
                    return Fill(stream, body, body.Length, admitted, ref stopped, ref bodyFilled) ? body : null;
                }
                while (at + 8 <= length)
                {
                    if (headerFilled < 8)
                    {
                        if (!admitted()) { stopped = true; return null; }
                        stream.Position = at + headerFilled;
                        if (!Fill(stream, header, 8, admitted, ref stopped, ref headerFilled)) return null;
                    }
                    long size = U32(header, 0);
                    string type = Ascii(header, 4);
                    int headerLength = 8;
                    if (size == 1)
                    {
                        if (at + 16 > length) return null;
                        if (headerFilled < 16)
                        {
                            if (!admitted()) { stopped = true; return null; }
                            stream.Position = at + headerFilled;
                            if (!Fill(stream, header, 16, admitted, ref stopped, ref headerFilled)) return null;
                        }
                        size = (long)((ulong)U32(header, 8) << 32 | (ulong)U32(header, 12));
                        headerLength = 16;
                    }
                    else if (size == 0) size = length - at;
                    if (size < headerLength || size > length - at) return null;
                    if (type == "moov")
                    {
                        long bodyLength = size - headerLength;
                        if (bodyLength > ceiling || bodyLength > int.MaxValue) { limited = true; return null; }
                        body = new byte[bodyLength];
                        bodyAt = at + headerLength;
                        bodyFilled = 0;
                        if (!admitted()) { stopped = true; return null; }
                        stream.Position = bodyAt;
                        return Fill(stream, body, (int)bodyLength, admitted, ref stopped, ref bodyFilled) ? body : null;
                    }
                    at += size;
                    headerFilled = 0;
                }
                return null;
            }

            private static bool Fill(FileStream stream, byte[] buffer, int count, Func<bool> admitted,
                ref bool stopped, ref int filled)
            {
                while (filled < count)
                {
                    if (!admitted()) { stopped = true; return false; }
                    int read = stream.Read(buffer, filled, count - filled);
                    if (read == 0) return false;
                    filled += read;
                }
                return true;
            }

            internal static Mp4Track Read(byte[] moov, int limit)
            {
                Mp4Track track = null;
                int at = 0;
                while (at < moov.Length)
                {
                    int body, end;
                    string type;
                    if (!Box(moov, at, moov.Length, out type, out body, out end)) return null;
                    if (type == "trak")
                    {
                        if (track != null) return null;
                        track = Track(moov, body, end, limit);
                        if (track == null) return null;
                    }
                    at = end;
                }
                return track;
            }

            private static Mp4Track Track(byte[] file, int trak, int trakEnd, int limit)
            {
                int mdia, mdiaEnd, hdlr, hdlrEnd, mdhd, mdhdEnd, minf, minfEnd, stbl, stblEnd, stts, sttsEnd;
                if (!Find(file, trak, trakEnd, "mdia", out mdia, out mdiaEnd)) return null;
                if (!Find(file, mdia, mdiaEnd, "hdlr", out hdlr, out hdlrEnd) || hdlrEnd - hdlr < 12 || Ascii(file, hdlr + 8) != "vide") return null;
                if (!Find(file, mdia, mdiaEnd, "mdhd", out mdhd, out mdhdEnd)) return null;
                if (mdhdEnd <= mdhd) return null;
                long timescale;
                if (file[mdhd] == 1) { if (mdhdEnd - mdhd < 24) return null; timescale = U32(file, mdhd + 20); }
                else { if (mdhdEnd - mdhd < 16) return null; timescale = U32(file, mdhd + 12); }
                if (timescale <= 0) return null;
                if (!Find(file, mdia, mdiaEnd, "minf", out minf, out minfEnd) || !Find(file, minf, minfEnd, "stbl", out stbl, out stblEnd)) return null;
                if (!BaselineDescription(file, stbl, stblEnd)) return null;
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

            //◆ Invariant:    The sole video entry must declare the same H.264 profile the writer requests.
            private static bool BaselineDescription(byte[] file, int stbl, int stblEnd)
            {
                const int VisualSampleHeaderBytes = 78;
                int description, descriptionEnd, entry, entryEnd, config, configEnd;
                string type;
                return Find(file, stbl, stblEnd, "stsd", out description, out descriptionEnd)
                    && descriptionEnd - description >= 8 && U32(file, description + 4) == 1
                    && Box(file, description + 8, descriptionEnd, out type, out entry, out entryEnd)
                    && type == "avc1" && entryEnd == descriptionEnd
                    && entryEnd - entry >= VisualSampleHeaderBytes
                    && Find(file, entry + VisualSampleHeaderBytes, entryEnd, "avcC", out config, out configEnd)
                    && configEnd - config >= 2 && file[config] == 1 && file[config + 1] == Native.H264ProfileBase;
            }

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

        private sealed class NativeCallFailure : COMException
        {
            internal NativeCallFailure(string call, int hresult) : base(call + " failed", hresult) { Call = call; }
            internal string Call { get; }
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Media Foundation SDK declarations in mfobjects.h and mfreadwrite.h.
        //◇   Fact:       Keep SDK vtable slot order. Uncalled placeholder signatures reserve their slots and are never
        //◇               invoked.
        private static class Native
        {
            internal const int MfVersion = 0x00020070;
            internal const int H264ProfileBase = 66;
            internal const int InterlaceProgressive = 2;
            internal const uint FirstVideoStream = 0xFFFFFFFC;
            internal const uint AllStreams = 0xFFFFFFFE;
            internal const uint StreamError = 0x1;
            internal const uint EndOfStream = 0x2;
            internal const uint NormalPriorityClass = 0x0020;
            internal const uint BelowNormalPriorityClass = 0x4000;
            internal const uint ThreadQuerySetLimited = 0x0C00;
            internal const int ThreadNormal = 0;
            internal const int ThreadHighest = 2;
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

            [DllImport("kernel32.dll", ExactSpelling = true)]
            internal static extern IntPtr GetCurrentProcess();

            [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
            internal static extern uint GetPriorityClass(IntPtr process);

            [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool SetPriorityClass(IntPtr process, uint priorityClass);

            [DllImport("kernel32.dll", ExactSpelling = true)]
            internal static extern uint GetCurrentThreadId();

            [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
            internal static extern IntPtr OpenThread(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint id);

            [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
            internal static extern int GetThreadPriority(IntPtr thread);

            [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool SetThreadPriority(IntPtr thread, int priority);

            [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool CloseHandle(IntPtr handle);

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
