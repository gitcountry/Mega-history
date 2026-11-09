//◆ Owns Media Foundation encoding, source reads and painting on one native thread.
//◆ Best-known arts: thread affinity; single native resource owner.
//◇ Minimal sufficiency: one attempt thread and scratch owner; no media pipeline framework.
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
    //◆ Owner thread protocol (IEncoder's native owner thread): every Media Foundation call of this
    //◆  instance runs on one dedicated MTA thread, started while preparing the first native call; MFStartup precedes
    //◆  this owner's first native object on whichever course needs it first - an opening or a verification alike,
    //◆  since a fresh owner may only ever verify - and MFShutdown runs there at retirement for whatever this owner
    //◆  actually started. One call acts at a time. A caller waits on its own cut, elapsed first: if the cut or token
    //◆  ended before submission nothing is submitted (Expired); if it lapses while the call acts, or the call's reply
    //◆  comes after it, the caller gets Unfinished and the acting call is never cancelled.
    //◆ Admission inside admitted work (CONVENTIONS Admission): an already admitted storage read may finish
    //◆  late, and owned cleanup always runs, but NO further native or filesystem submission is made once that same
    //◆  original cut or token has ended. A slice, a frame read, an image decode, an opening and a verification each
    //◆  recheck before their next submission and then stop, leaving one elapsed-first answer after their cleanup. An
    //◆  opening does not run to its end past its own cut: its partial sink is released and no session goes live. A
    //◆  single DoFinalize stays one already admitted call that completes, because a container stopped midway is not
    //◆  a container. Stopping is never loss: a slice keeps its written intervals, a verification keeps its held
    //◆  bytes, digest, container facts and counted samples, and a later fresh cut resumes from exactly there.
    //◆ Every operation retains its owner state: session keys fold only execution spelling; a verification's
    //◆  key is its whole admitted target tuple, so the same path under another binding, job, attempt, location or
    //◆  requested count neither borrows its pending work nor receives its completed answer.
    //◆  An opening keeps its exact Work/result and partial owner through late waits; an admitted matching return
    //◆  consumes only clean fact delivery. Partial cleanup failure stays owned and observable as an escaped failure.
    //◆  Another key is Busy while work/session is held. Retirement or uncertain cleanup closes new native admission;
    //◆  observing an already retained failure admits no native work. Caller storage operations remain separate.
    //◆ Presentation: one MP4 sample per EncodeTimeline interval, in order, submitted with its exact time
    //◆  and duration (100 ns, the persisted unit) on a contiguous timeline from zero (the container then quantizes as
    //◆  EncodeTimeline.Compare states); each sample shows the image or card and the bands FrameDisclosure decides,
    //◆  painted into the sample buffer here. No text, no fabricated image.
    //◆ Scratch: a locator must be a full path strictly under the scratch root; anything else is refused
    //◆  before a native call. Only the given locator's file is ever written or removed; the sink writes the MPEG-4
    //◆  container there directly, and an abandoned or failed partial file stays for RemoveScratch.
    internal sealed class MediaFoundationEncoder : IEncoder
    {
        private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(50);
        //◆ Bounded materialization: an output is hashed one mebibyte at a time and a frame file is read
        //◆  through a 64 KiB window, so neither a whole video nor a frame history is ever held.
        private const int ChunkBytes = 1024 * 1024;
        private const int ReadBytes = 64 * 1024;
        //◆ The metadata body this owner will materialize: one mebibyte plus 64 bytes per counted sample.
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
        private string _decodePath = null;
        private FileStream _decodeFile;
        private SHA256Managed _decodeHash;
        private IMFSourceReader _decodeReader;
        private IMFMediaType _decodeType;
        private IMFSample _decodeSample;
        private Exception _decodePrimary = null;
        //◆ The one file operation this owner actually had in flight, named immediately before it and
        //◆  cleared the moment it completes. Null therefore means no file operation was outstanding, so an
        //◆  answer can name the operation that did not complete without ever naming one that had finished.
        private string _decodeIo = null;
        private bool _decodeReleaseBatchDone, _decodeSampleReleaseFailed;
        private readonly List<Exception> _decodeCleanup = new List<Exception>(5);
        //◆ One verification's retained progress, owned beside the handles holding its bytes: its admitted
        //◆  target tuple, length/digest once established, parsed container facts, samples counted and whether
        //◆  the reader reached its end. A cut-stopped verification resumes from exactly here on a later cut
        //◆  instead of rehashing/recounting, and since the held handle is never released meanwhile, the
        //◆  resumed bytes are the same bytes; progress belongs to its tuple alone and is never handed to another.
        private string _decodeKey;
        private long _decodeLength = -1;
        private ContentBinding _decodeBinding;
        //◆ This owner's own metadata scan progress: the top-level box offset reached, the header bytes
        //◆  already read for the box being examined, and the body already allocated with the bytes already read
        //◆  into it at its own file offset. A paused walk resumes from exactly here.
        private readonly byte[] _decodeHeader = new byte[16];
        private long _decodeScanAt;
        private int _decodeHeaderFilled;
        private byte[] _decodeBody;
        private long _decodeBodyAt;
        private int _decodeBodyFilled;
        private Mp4Track _decodeTrack;
        private int _decodeCounted;
        private bool _decodeEnded;
        //◆ How far this verification's reader configuration actually got: each completed native
        //◆  submission advances it, so a stop at any one of those boundaries resumes from exactly there.
        private const int ReaderReady = 8;
        private int _decodeReaderStage;

        private bool DecodeResourcesOwned
        {
            get { return _decodeCleanup.Count != 0 || _decodeFile != null || _decodeHash != null || _decodeReader != null || _decodeType != null || _decodeSample != null; }
        }

        //◆ Selected frame references remain rooted in the job's execution source; no catalog capability is received.
        internal MediaFoundationEncoder(StorageRoot sourceRoot, string scratchRoot, IJpegFramingRules jpeg, TimeProvider time)
        {
            _scratchRoot = scratchRoot;
            _sourceRoot = sourceRoot;
            _jpeg = jpeg;
            _time = time;
        }

        //◆ One opening Work retains its exact owner/result until an admitted delivery. Waiters recheck
        //◆  that reference after every wait; a consumed/replaced Work is Busy, never a new implicit opening. A
        //◆  partial owner's escaped failure stays observable without admitting work or replaying cleanup.
        //◆ Nothing native is submitted until the job is established as this owner's own: the configured
        //◆  source root, any window command's execution, contained frame and scratch paths, and frozen
        //◆  representation limits are decided before opening, where the
        //◆  original cut takes precedence over the refusal. The order, timing and disclosures come from the pure
        //◆  timeline, so an unrepresentable job is refused here instead of acquiring a substitute policy.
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
                while (true)
                {
                    Work opening = _opening;
                    //◆ A late Begin of the same key joins that exact retained opening, with its own
                    //◆  result and partial owner; it never starts a second native opening for it. An opening is
                    //◆  the ONLY retained work a Begin may ever join.
                    if (opening != null && opening.Key == key) { work = opening; break; }
                    if (_tornDown || _retiring || opening != null)
                        return new EncodeOutcome(Before(cut, cancellation, EncodeStatus.Busy), full, null, null, null);
                    //◆ An exact retry of a LIVE session is served by that very session, decided here on the
                    //◆  caller with its own cut first. It submits nothing: opening a second native sink for a
                    //◆  session this owner already holds would acquire a second writer over the one file that
                    //◆  session is writing, and would leave a second session object owning nothing. Another job
                    //◆  stays Busy until this one actually releases.
                    if (_live != null)
                    {
                        if (_live.Key != key)
                            return new EncodeOutcome(Before(cut, cancellation, EncodeStatus.Busy), full, null, null, null);
                        if (!Admitted(cut, cancellation))
                            return new EncodeOutcome(EncodeStatus.Expired, full, null, null, null);
                        session = _live;
                        return new EncodeOutcome(EncodeStatus.Started, _live.Path, null, null, null);
                    }
                    //◆ A completed answer that no admitted delivery has taken yet reserves this owner
                    //◆  against a NEW opening, whatever job it belongs to. A shared job key is not the same
                    //◆  operation: an undelivered terminal answer of this very key has already released its
                    //◆  session, so admitting an opening over it would create a second writer at that job's own
                    //◆  scratch locator and truncate the bytes its retained answer is about, before its caller
                    //◆  ever receives that answer. The reservation ends at the admitted delivery of that answer
                    //◆  or at an actual full-owner retirement, never at a Begin.
                    if (_late != null || DecodeResourcesOwned)
                        return new EncodeOutcome(Before(cut, cancellation, EncodeStatus.Busy), full, null, null, null);
                    Work held = _acting != null ? _acting : _queued;
                    if (held != null)
                    {
                        //◆ This key's own acting call is waited out; another key is Busy at once.
                        if (held.Key != key || !WaitTurn(cut, cancellation))
                            return new EncodeOutcome(Before(cut, cancellation, EncodeStatus.Busy), full, null, null, null);
                        continue;
                    }
                    if (!Admitted(cut, cancellation))
                        return new EncodeOutcome(EncodeStatus.Expired, full, null, null, null);
                    var owner = new SinkWriterSession(this, job, key, timeline);
                    //◆ The opening carries this caller's own original cut and token, so every native
                    //◆  submission inside it is admitted against the same cut that admitted the opening itself.
                    work = new Work(key, job, full, () => owner.Open(cut, cancellation), NativeStep.Opening, 0, owner);
                    try { EnsureThread(); }
                    catch (Exception failure)
                    {
                        return new EncodeOutcome(EncodeStatus.StartupFailed, full, Short(failure.Message), null, null);
                    }
                    _opening = work;
                    _openingOwner = owner;
                    _queued = work;
                    Monitor.PulseAll(_gate);
                    break;
                }
            }
            return AwaitOpening(work, key, cut, cancellation, out session);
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

        //◆ This status projection keeps only this completed opening's immutable facts. A final admitted
        //◆  return consumes the exact Work under the gate; no later After can turn that delivery into Unfinished.
        private static EncodeOutcome OpeningAnswer(EncodeStatus status, string path, EncodeOutcome fact)
        {
            return new EncodeOutcome(status, path, fact == null ? null : fact.Failure,
                fact == null ? null : fact.NativeCall, fact == null ? (int?)null : fact.NativeHResult);
        }

        //◆ Caller thread: the target's own scope is established before any file is touched, then the one
        //◆  held read runs on the owner thread. A body that stopped at the cut, or a reply later than it, is
        //◆  Unfinished here and keeps only the independently established binding; nothing else is claimed.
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
            //◆ The hand-over already applied this operation's one final cut classification, so a fact
            //◆  delivered here is reported exactly as it was established and is never downgraded a second time.
            if (result == null)
                return new DecodeBackOutcome(Refusal(refused), 0, null, default(ImmutableArray<DecodedSample>), 0);
            return (DecodeBackOutcome)result;
        }

        //◆ What this owner can actually establish, and nothing more: the configured source root is the
        //◆  target's own root, the execution is an admitted contained name, the activation, merged job and attempt
        //◆  are named, and the resolved file lies strictly inside this owner's configured scope. A Scratch
        //◆  locator is absolute and must be strictly under the configured scratch root; a PublishedOutput locator
        //◆  is execution-relative, as its producer declares, and is resolved only under the configured source root
        //◆  and that execution's own lowercased folder. Absolute, drive-relative, rooted-relative, stream and
        //◆  traversal forms are refused before any path is built, and the process current directory is never used.
        //◆ Scope is all this establishes. Which candidate belongs to the accepted job and attempt is the
        //◆  caller's selection, not an inference available here: two same-shaped videos of one execution are
        //◆  indistinguishable to a reader of bytes. The identity fields fix retained custody, never authorship.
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

        //◆ A refusal that submitted nothing, or a lapsed wait, is reported as itself; a failed owner
        //◆  thread leaves the file unread, mapped here to Unavailable.
        private static DecodeBackStatus Refusal(EncodeStatus refused)
        {
            if (refused == EncodeStatus.Expired) return DecodeBackStatus.Expired;
            if (refused == EncodeStatus.Unfinished) return DecodeBackStatus.Unfinished;
            if (refused == EncodeStatus.StartupFailed) return DecodeBackStatus.Unavailable;
            return DecodeBackStatus.Busy;
        }

        //◆ Removed or AlreadyAbsent only when no file remains at the locator afterwards: Removed when this
        //◆  call deleted it, AlreadyAbsent when a not-found answer of a successful query came before any deletion.
        //◆  Remaining while a live session or an acting or queued call may use it, when the cut ended first, or when
        //◆  the cleanup call is not admitted. RemovalUnconfirmed means no native holder was found but disk
        //◆  absence was not established.
        //◆ Scratch removal runs on the caller, separately from native-thread retirement.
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
                return Absent(full) ? CleanupOutcome.Removed : CleanupOutcome.RemovalUnconfirmed;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            {
                return CleanupOutcome.RemovalUnconfirmed;
            }
        }

        //◆ The root must be a full path. Only an established not-found query permits the nonrecursive
        //◆  CreateDirectoryW call; it cannot recreate an ancestor removed between that query and creation. A failed
        //◆  query remains unknown. The following disk sample, never this void call, establishes volume readability.
        //◆ Scratch-root preparation runs on the caller; it submits no Media Foundation work.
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

        //◆ Throws for anything but a not-found answer, so an indeterminate query is never absence.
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

        //◆ Retired is answered only after this owner's dedicated thread has actually ended. Every native
        //◆  call, its callbacks and the platform teardown ran on that one thread, so its end is the single
        //◆  observable completion of all of them; a closing flag, a cancelled caller or a lapsed cut never
        //◆  substitutes for the join, and a thread this call could not join stays Owed with its custody intact.
        public EncoderRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            EncoderRetirement answer = RetireCore(cut, cancellation);
            if (answer.Status != EncoderRetirementStatus.Retired && answer.Status != EncoderRetirementStatus.Failed)
                return answer;
            Thread thread;
            lock (_gate) { thread = _thread; }
            //◆ An owner that never started a thread submitted no native work and needs no join.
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

        //◆ Retired requires successful native-context teardown. One submitted teardown stays owned even
        //◆  after an adverse result: its Work keeps the actual failure and later Retire calls never replay it. The
        //◆  acting job (or none for teardown) is Owed; a cut ended before submission is Expired.
        //◆ Failed teardown ends the owner thread and is delivered only after that thread joins.
        private EncoderRetirement RetireAnswer(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                if (_tornDown) return new EncoderRetirement(EncoderRetirementStatus.Retired, null);
                if (_teardown != null && _teardown.Done && _teardown.Failure != null)
                    return new EncoderRetirement(EncoderRetirementStatus.Failed, null);
                if (_acting != null) return new EncoderRetirement(EncoderRetirementStatus.Owed, _acting.Job ?? (_live == null ? null : _live.Job));
                if (_live != null) return new EncoderRetirement(EncoderRetirementStatus.Owed, _live.Job);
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

        //◆ Submits one body to the owner thread and waits on the caller's cut. Returns the body's result
        //◆  (even when it completed after the cut: the caller then answers Unfinished, never Expired), or null with the
        //◆  refusal: Expired (cut or token ended before submission), Busy (another key acts or is queued, another
        //◆  key's session is live, a DecodeBack names the live session's file, or retirement began, checked again
        //◆  after every wait) or Unfinished (the cut lapsed while the body acts).
        private object Run(string key, EncodeJob job, string path, MonotonicCut cut, CancellationToken cancellation,
            Func<object> body, NativeStep step, int argument, SinkWriterSession sourceSession, out EncodeStatus refused)
        {
            refused = EncodeStatus.Started;
            Work work = null;
            lock (_gate)
            {
                while (true)
                {
                    //◆ A retained reply belongs to this exact operation - same key, step, argument and
                    //◆  session - and is rechecked here after EVERY wake, so a waiter of this operation finds a
                    //◆  reply published while it slept instead of submitting the same work again.
                    if (Retained(key, step, argument, sourceSession))
                        return Deliver(_late, sourceSession, cut, cancellation, out refused);
                    if (work != null) break;
                    //◆ A completed answer that NO admitted delivery has taken yet keeps this owner
                    //◆  reserved. An unrelated operation is refused rather than admitted over it, so it cannot
                    //◆  replace that answer and force its owner to repeat completed work. The reservation ends
                    //◆  at the admitted delivery above, or at actual retirement.
                    if (_late != null)
                    { refused = Before(cut, cancellation, EncodeStatus.Busy); return null; }
                    if (_tornDown || _retiring || (_opening != null && _opening.Key != key))
                    { refused = Before(cut, cancellation, EncodeStatus.Busy); return null; }
                    //◆ A live session of another key holds this owner. A verification is refused for
                    //◆  the very file a live session writes, which it alone may read back, AND while a paused
                    //◆  verification of another tuple still holds its own file, digest and counted samples:
                    //◆  those belong to that tuple and no other caller may release, reset or inherit them.
                    bool occupied = step == NativeStep.Decode
                        ? (_live != null && string.Equals(_live.Path, path, StringComparison.OrdinalIgnoreCase))
                            || (DecodeResourcesOwned && _decodeKey != key)
                        : _live != null && _live.Key != key;
                    if (occupied) { refused = Before(cut, cancellation, EncodeStatus.Busy); return null; }
                    Work held = _acting != null ? _acting : _queued;
                    if (held != null)
                    {
                        if (held.Key != key || !WaitTurn(cut, cancellation))
                        { refused = Before(cut, cancellation, EncodeStatus.Busy); return null; }
                        continue;
                    }
                    if (!Admitted(cut, cancellation)) { refused = EncodeStatus.Expired; return null; }
                    work = new Work(key, job, path, body, step, argument, sourceSession);
                    try { EnsureThread(); }
                    catch (Exception) { refused = EncodeStatus.StartupFailed; return null; }
                    _queued = work;
                    Monitor.PulseAll(_gate);
                    break;
                }
                while (!work.Done)
                {
                    bool waiting = WaitTurn(cut, cancellation);
                    if (!waiting && !work.Done)
                    {
                        //◆ The body is never cancelled: it keeps acting, and whatever it establishes
                        //◆  stays owned for this exact operation until an admitted delivery takes it.
                        refused = EncodeStatus.Unfinished;
                        return null;
                    }
                }
                return Deliver(work, sourceSession, cut, cancellation, out refused);
            }
        }

        //◆ Called under the gate: whether a retained reply is this exact operation's own.
        private bool Retained(string key, NativeStep step, int argument, SinkWriterSession sourceSession)
        {
            return _late != null && _late.Key == key && _late.Step == step && _late.Argument == argument
                && ReferenceEquals(_late.Session, sourceSession)
                && (_late.Failure != null || _late.Result != null);
        }

        //◆ Called under the gate: the ONE place a completed body's answer is handed over, used both by the
        //◆  original waiter and by any later call of that exact operation, and the ONE final cut classification
        //◆  of the operation. A fact or failure is consumed only when this caller's own cut still admits
        //◆  delivering it; otherwise it stays owned, untouched, so nothing is erased because a projection was
        //◆  late and no completed work is ever repeated. A body that established nothing stopped at its own cut:
        //◆  its real progress is in this owner's own state, so its Work is released and carries no answer.
        private object Deliver(Work work, SinkWriterSession sourceSession, MonotonicCut cut,
            CancellationToken cancellation, out EncodeStatus refused)
        {
            refused = EncodeStatus.Started;
            if (work.Failure != null)
            {
                if (!Admitted(cut, cancellation)) { refused = EncodeStatus.Unfinished; return null; }
                //◆ A failure whose owner still holds resources stays observable: observing it once
                //◆  cannot clear retained uncertainty. One whose owner holds nothing is consumed here.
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

        //◆ Called under the gate: this exact Work no longer reserves the owner.
        private void Release(Work work)
        {
            if (ReferenceEquals(_late, work)) _late = null;
        }

        //◆ Called holding the gate: one bounded wait for a change; false once the caller's cut or token
        //◆  ended.
        private bool WaitTurn(MonotonicCut cut, CancellationToken cancellation)
        {
            TimeSpan remaining = cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp));
            if (remaining <= TimeSpan.Zero || cancellation.IsCancellationRequested) return false;
            Monitor.Wait(_gate, remaining < Poll ? MonotonicCut.ArmInterval(remaining) : Poll);
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) == CutEnd.None;
        }

        //◆ Called under the gate, before publishing work. The sole starter configures a local candidate;
        //◆  failure before Start cannot leave a reservation. A failed Start drops only a positively unstarted thread;
        //◆  ambiguous ownership is retained and closes admission. No IsAlive snapshot proves absence or completion.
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
                    //◆ A completed body that established something - a fact or a failure - stays OWNED
                    //◆  here until an admitted delivery consumes it, whether or not its original waiter is
                    //◆  still present. Done, the retained reply and the cleared acting slot are published in
                    //◆  this one lock, so there is no instant in which that answer is named by neither, and
                    //◆  therefore no window in which a duplicate can be enqueued or an unrelated operation
                    //◆  admitted over it. A body that stopped at its own cut established nothing and is not
                    //◆  retained: its real progress is in this owner's own state.
                    if (work.Step != NativeStep.Opening && work.Step != NativeStep.Retire
                        && (result != null || failure != null)) _late = work;
                    Monitor.PulseAll(_gate);
                    result = null; failure = null; work = null;
                    if (_tornDown || (_teardown != null && _teardown.Done && _teardown.Failure != null)) return;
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

        //◆ An answer decided before anything was submitted: Expired once the cut or token ended.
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

        //◆ Platform restrictions only, no product ceiling: NV12 (4:2:0) needs even dimensions, and the one
        //◆  BGRA frame buffer of width x height x 4 bytes must fit a .NET array (at most int.MaxValue bytes). The
        //◆  frozen capture terms must be positive.
        //◆ A missing specification or missing capture terms is an absent frozen input, answered by the
        //◆  caller's declared elapsed-first refusal; neither is ever dereferenced to decide it.
        private static bool Encodable(VideoSpecification specification, CaptureTerms capture)
        {
            if (specification == null) return false;
            if (capture == null || capture.MaxJpegBytes < 1 || capture.FrameWidth < 1 || capture.FrameHeight < 1) return false;
            return specification.Width >= 2 && specification.Height >= 2 && specification.Width % 2 == 0 && specification.Height % 2 == 0 && (long)specification.Width * specification.Height * 4 <= int.MaxValue && specification.FramesPerSecond >= 1 && specification.TargetBitsPerSecond >= 1;
        }

        //◆ Native custody distinguishes exact root, activation, merged job and attempt, with unambiguous framing.
        //◆ Only the execution spelling folds, so the same merged job identity on another execution, another
        //◆  activation or another attempt is another key and never borrows this one's held custody.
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

        //◆ A verification's custody is the whole admitted target: this owner's root, the folded execution,
        //◆  the exact activation, merged job and attempt, the location, the resolved path and the requested count.
        //◆  The same path under any other tuple is another verification and can neither borrow this one's pending
        //◆  work nor be handed its completed answer. The leading segment keeps it distinct from a session key.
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

        //◆ Length before content, so no part's own separators can spell another part's boundary.
        private static void Framed(StringBuilder text, string part)
        {
            text.Append((part == null ? -1 : part.Length).ToString(CultureInfo.InvariantCulture))
                .Append(':').Append(part).Append('|');
        }

        //◆ The caller selects the accepted windows. A window with a command must name this job's execution.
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

        //◆ Only an ordinary contained name may become a folder of the source root, so a separator, a
        //◆  drive or a relative segment in an execution identity is refused before any path is built.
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

        //◆ A frame item names a file inside its own execution's folder: ordinary segment characters and
        //◆  separators only, never rooted, never a drive and never a current or upward segment.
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

        //◆ A full path strictly inside `root`: the root itself, a sibling whose name merely starts with
        //◆  it and any escaping segment are all outside.
        private static bool Within(string root, string locator)
        {
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(locator) || !Path.IsPathRooted(root)) return false;
            string prefix = Path.GetFullPath(root).TrimEnd('\\', '/') + "\\";
            string full = Path.GetFullPath(locator);
            return full.Length > prefix.Length && full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        //◆ A reported cause stays a bounded observation, never an unbounded provider text.
        private static string Short(string reason)
        {
            const int Maximum = 256;
            return reason == null || reason.Length <= Maximum ? reason : reason.Substring(0, Maximum);
        }

        //◆ Container facts are read from the file's own boxes (mdhd timescale, stts, ctts, elst), never
        //◆  assumed; frames are counted by actually decoding with the Media Foundation source reader. Nothing is
        //◆  materialized beyond a bound: the whole file is hashed in 1 MiB chunks (the binding is its length and
        //◆  SHA-256), only the top-level 'moov' box is read, and only when it is at most 1 MiB plus 64 bytes per
        //◆  counted sample; at most min(expectedFrames + 1, file length) samples are expanded or decoded, since every
        //◆  sample occupies at least one byte (status meanings: IEncoder.DecodeBackStatus). Actual partial cleanup
        //◆  stays owned; a body stopped by the cut is Expired here (the caller reports it Unfinished).
        //◆ Owner thread. Only the exact admitted tuple resumes its own retained progress. A paused
        //◆  verification's held bytes, digest, container facts and counted samples belong to that tuple alone:
        //◆  another tuple is refused admission before it reaches here and can never release or reset them, so
        //◆  the held-byte guarantee survives every other caller. Such a pause ends only when its own tuple
        //◆  resumes it to an answer or actual retirement tears this owner down.
        //◆ A body that stopped at its own cut produces NO fact and keeps its handles; every established
        //◆  answer and every failure gives them up here, before a caller may remove the file, and a failed
        //◆  release escapes with the primary rather than folding into an answer.
        private DecodeBackOutcome Decode(string key, string full, int expectedFrames, MonotonicCut cut, CancellationToken cancellation)
        {
            //◆ An already retained cleanup uncertainty is re-reported and admits no new native read.
            if (_decodeCleanup.Count != 0) throw new AggregateException("decode cleanup remains unestablished", _decodeCleanup);
            //◆ Admission should already have refused another tuple while a pause is held; this guard
            //◆  answers Busy rather than taking that pause's resources even if one ever arrives here.
            if (DecodeResourcesOwned && _decodeKey != key) return DecodeObservation(DecodeBackStatus.Busy, null);
            if (!DecodeResourcesOwned)
            {
                lock (_gate) { _decodePath = full; }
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

        //◆ Owner thread: the one named file is held open for reading with write and delete denied from
        //◆  its first hashed byte through its parsed boxes and its natively counted samples, so the bound bytes,
        //◆  the container facts and the decoded samples are one held content and never a replaced file.
        //◆ The file's own boxes are the only positive container contradiction this owner draws; a native
        //◆  reader, materialization or resource failure stays unavailability with its exact call and HRESULT, so
        //◆  no provider code is interpreted as a verdict about the content.
        //◆ That exactness covers this owner's OWN file access too, which is not a native call. Holding the
        //◆  file with write and delete denied is the guarantee, and its price is that this owner's own open can
        //◆  itself be refused while another writer holds the file. When a managed file operation is the one
        //◆  that did not complete, the answer names THAT operation and carries that exception's own HResult,
        //◆  said to be managed file I/O: a sharing refusal is reported as what it is, this file being
        //◆  unavailable to this reader right now, and never dressed as a Media Foundation call or as a Win32
        //◆  reason this owner never observed. Such a refusal establishes no content fact, so it carries no
        //◆  binding and no count, and it retains nothing: the next fresh cut may read the same file healthily.
        //◆ Each stage is entered only while the same original cut and token still admit it, and each
        //◆  completed stage is retained. A stop therefore produces NO answer at all - a null, not a verdict -
        //◆  because a pause is not a fact about the content; the real progress behind it stays in this owner's
        //◆  fields and the caller's next fresh cut carries it on. The digest resumes from the held stream's own
        //◆  position with the same incremental hash, so the bytes a later cut finishes are the bytes an earlier
        //◆  cut began, and the metadata walk is re-entered only within its own bounded ceiling.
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
                    //◆ The open, and each read, may themselves have finished late, so every further
                    //◆  read is preceded by a check; the digest already accumulated is kept.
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
            //◆ Every sample occupies at least one byte, so the held file's own length bounds the
            //◆  expansion as tightly as the requested count plus the one sample that would already be excess.
            long bounded = expectedFrames < 0 ? 1 : (long)expectedFrames + 1;
            if (bounded > _decodeLength) bounded = _decodeLength;
            int limit = (int)bounded;
            if (_decodeTrack == null)
            {
                if (!Admitted(cut, cancellation)) return null;
                //◆ This owner's own box offset, part-read header and part-read body carry across every
                //◆  pause, so a stopped walk resumes where it stopped instead of re-reading its prefix.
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
                //◆ The container facts are established, so the materialized body is given up here
                //◆  rather than held for the rest of the verification.
                _decodeBody = null;
            }
            if (!Admitted(cut, cancellation)) return null;
            int counted = CountDecoded(full, limit, cut, cancellation);
            if (counted < 0) return null;
            //◆ An actually counted zero is observed, never synthesized: the reader accepted the
            //◆  container and produced no sample, which contradicts a complete video.
            if (counted == 0) return DecodeObservation(DecodeBackStatus.Undecodable, _decodeBinding);
            return new DecodeBackOutcome(counted > expectedFrames ? DecodeBackStatus.ExcessSamples : DecodeBackStatus.Decoded,
                counted, _decodeBinding, _decodeTrack.Samples, _decodeTrack.TimescaleHz);
        }

        //◆ A native counting failure is no synthetic count or content verdict. The actual owner retains
        //◆  each acquired reader/type/sample until release returns; primary and cleanup uncertainty stay separate.
        //◆ This owner's own platform context precedes its own first native object, on the very course that
        //◆  needs it: a fresh owner that only verifies an already published output never went through an opening,
        //◆  so no other component's ambient startup may stand in for this one's lifetime. MFStartup is idempotent
        //◆  for this owner and the retirement teardown shuts down whatever this owner actually started.
        //◆ Every one of this reader's submissions - the platform startup, the reader, each stream
        //◆  selection, the media type and each of its setters, and the current-type call - is preceded by a check
        //◆  against the same original cut and token, with no exception for a setter on an owned object. Each one
        //◆  that actually completed advances the retained stage, so a stop at any boundary resumes from exactly
        //◆  there: nothing already submitted is submitted twice and no configured object is used unconfigured.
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
                //◆ The reader's own established end is retained, so a resumed verification neither
                //◆  submits a further read past it nor mistakes the stop for unfinished counting.
                if ((flags & Native.EndOfStream) != 0) _decodeEnded = true;
            }
            return _decodeCounted;
        }

        //◆ One answer carries one named cause, and only a cause this owner actually observed. A failed
        //◆  native call names that call and its own HRESULT. A managed file operation that was in flight and
        //◆  did not complete names THAT operation and carries that exception's own HResult, said to be managed
        //◆  file I/O so no reader can mistake it for a provider call. An answer that rests on no failure at
        //◆  all - a bounded metadata walk, an undecodable container, an actually counted zero - names nothing,
        //◆  because nothing failed; a null call and a null HResult are that absence, never an unknown.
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

        //◆ Independent references are attempted in this batch even after another fails. A failed release
        //◆  remains reachable and is never replayed; neither normal Unavailable nor Retired can hide that uncertainty.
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

        //◆ A completed reply is retained for its exact operation - key, step, argument and session - and is
        //◆  never borrowed as another type. Its ownership lasts through the admitted delivery that consumes it,
        //◆  not merely until the native body ended, so no waiter or unrelated operation can erase it. Body is
        //◆  severed only after actual return, so no cached closure keeps a session graph alive.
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
        }

        //◆ Native writer, decoder and drawing resources stay on their owner thread through actual release.
        //◆ Read selected frame paths only, scoped under the execution root, with exact accepted length and digest.
        //◆ Check MaxJpegBytes and header dimensions before decoding; definite malformed bytes fail the session.
        //◆ Storage/resource uncertainty or a lapsed read never certifies output or proves irrecoverable work.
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
            //◆ One release attempt per acquisition: an unknown physical release is never replayed.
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

            //◆ Caller thread: the slice is submitted to the owner thread and awaited on the caller's own
            //◆  cut. A refusal reports this session's already established cumulative progress and claims nothing
            //◆  new; a reply later than the cut is Unfinished, whose effect this session's next call finds in its
            //◆  own state, because FramesWritten counts from the session's start and not from this slice.
            public EncodeSlice EncodeFor(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation)
            {
                EncodeStatus refused;
                object result = _owner.Run(Key, Job, Path, cut, cancellation,
                    () => Slice(slice, cut, cancellation), NativeStep.Slice, 0, this, out refused);
                //◆ The hand-over applied this operation's one final cut classification, so a delivered
                //◆  slice is reported exactly as it was established.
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

            //◆ Caller thread: finalizing and abandoning are the same submitted ending, told apart by the
            //◆  owner thread's own Close, so neither runs the other's effect twice. A refusal carries only the
            //◆  cause this session already established, never a new status, and a late reply is Unfinished: the
            //◆  same key's next ending finds the exact retained result and partial owner.
            private EncodeOutcome End(MonotonicCut cut, CancellationToken cancellation, bool finalize)
            {
                EncodeStatus refused;
                object result = _owner.Run(Key, Job, Path, cut, cancellation, () => Close(finalize),
                    finalize ? NativeStep.Finalize : NativeStep.Abandon, finalize ? 1 : 0, this, out refused);
                if (result == null)
                {
                    EncodeOutcome retained = _ended != null ? _ended
                        : (_finalizeObserved != null ? _finalizeObserved : _operationFault);
                    return new EncodeOutcome(refused, Path, retained == null ? null : retained.Failure,
                        retained == null ? null : retained.NativeCall,
                        retained == null ? (int?)null : retained.NativeHResult);
                }
                //◆ The hand-over applied this operation's one final cut classification. A Finalized or
                //◆  Abandoned fact established after an earlier caller's cut is retained there and delivered to
                //◆  the next admitted ending of this exact session, never erased and never run twice.
                return (EncodeOutcome)result;
            }

            //◆ Owner thread: a live session of this key answers Started without a second sink; another
            //◆  key's live session answers Busy. Otherwise creates the scratch directory and the sink writer (software
            //◆  transforms only, throttling off) with H.264 baseline output and NV12 input at the job's size, frame
            //◆  rate and bit rate.
            //◆ Admission law (CONVENTIONS Admission): EVERY native or filesystem submission of this
            //◆  opening is preceded by a check against the SAME original cut and token the caller stamped, with
            //◆  no exception for a setter on an already created attribute store or media type: bounded
            //◆  own-object preparation is still native work. Once either has ended nothing further is
            //◆  submitted; only this opening's owned cleanup runs, and one elapsed-first answer follows it. An
            //◆  opening does NOT run to its end past its own cut.
            internal object Open(MonotonicCut cut, CancellationToken cancellation)
            {
                lock (_owner._gate)
                {
                    if (_owner._live != null) return new EncodeOutcome(_owner._live.Key == Key ? EncodeStatus.Started : EncodeStatus.Busy, _owner._live.Path, null, null, null);
                }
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
                    //◆ MF_E_INVALIDMEDIATYPE at this INITIAL call rejects the frozen representation.
                    //◆  No streaming/dynamic change has begun; other failures remain startup uncertainty.
                    initialInputRejected = inputResult == unchecked((int)0xc00d36b4);
                    Native.Check(inputResult, "SetInputMediaType");
                    Admit(cut, cancellation);
                    Native.Check(_writer.BeginWriting(), "BeginWriting");
                    //◆ BeginWriting may itself have finished late, and the drawing surface is a new
                    //◆  external object of its own, so the same original cut is checked again before it. The
                    //◆  two managed staging buffers follow it as ordinary allocations of this opening.
                    Admit(cut, cancellation);
                    _surface = new Bitmap(video.Width, video.Height, PixelFormat.Format32bppArgb);
                    _pixels = new byte[video.Width * video.Height * 4];
                    _planes = new byte[video.Width * video.Height * 3 / 2];
                }
                catch (CutStopped stopped)
                {
                    //◆ Nothing further was submitted. The partial opening is released below and this
                    //◆  opening's one elapsed-first answer follows that cleanup: the session is not live, so the
                    //◆  same key's next call starts a fresh opening rather than inheriting a half-built sink.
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
                lock (_owner._gate)
                {
                    _owner._live = this;
                }
                return new EncodeOutcome(EncodeStatus.Started, Path, null, null, null);
            }

            //◆ Owner thread: writes intervals in order until the slice's time on the received clock is
            //◆  spent, every interval is written, or the cut or token ends (checked before each sample's reads and
            //◆  write; an acting native call is never interrupted). FramesWritten is cumulative, so a lost reply loses
            //◆  nothing.
            private object Slice(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation)
            {
                if (_ended != null) return new EncodeSlice(_ended.Status, _written, _written == _timeline.Length);
                if (_finalizeObserved != null)
                {
                    Release();
                    _ended = _finalizeObserved;
                    return new EncodeSlice(_ended.Status, _written, true);
                }
                if (_operationFault != null) return new EncodeSlice(Latched(), _written, false);
                long began = _owner._time.GetTimestamp();
                VideoSpecification video = Job.Specification;
                while (_written < _timeline.Length && _owner._time.GetElapsedTime(began) < slice && _owner.Admitted(cut, cancellation))
                {
                    TimelineInterval interval = _timeline[_written];
                    string failure;
                    Composed composed = Compose(interval, _pixels, cut, cancellation, out failure);
                    if (composed == Composed.Transient) break;
                    if (composed == Composed.Failed) return Fail(failure);
                    //◆ The unlatched refusal of this one frame read stays Unavailable, because this session
                    //◆  may still get past it; a refusal it latched says it cannot.
                    if (composed == Composed.Unavailable)
                        return new EncodeSlice(_operationFault == null ? EncodeStatus.Unavailable : Latched(),
                            _written, false);
                    if (!_owner.Admitted(cut, cancellation)) break;
                    bool written;
                    try
                    {
                        ToNv12(_pixels, _planes, video.Width, video.Height);
                        //◆ The conversion is bounded managed work but not instantaneous, and the sample
                        //◆  write is a new native submission, so WriteSample rechecks this same original cut
                        //◆  before each of its own calls and reports whether the writer actually took it.
                        written = WriteSample(_planes, _presented, interval.End - interval.Start, cut, cancellation);
                    }
                    catch (Exception thrown)
                    {
                        if (_operationFault == null) ObserveUnavailable(thrown);
                        ThrowCleanup(thrown);
                        return new EncodeSlice(Latched(), _written, false);
                    }
                    //◆ An interval the writer did not take is not written: this slice stops with its
                    //◆  exact cumulative progress and a later cut writes that interval.
                    if (!written) break;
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

            //◆ What an ALREADY established session fault reports to a later caller, and nothing more. A
            //◆  positive contradiction of the accepted frames stays the exact Failed it established; every
            //◆  other cause says only that THIS session cannot resume, which Slice and Close make true of it
            //◆  for good. No media verdict, no ending and no terminal is claimed here.
            private EncodeStatus Latched()
            {
                return _operationFault.Status == EncodeStatus.Failed
                    ? EncodeStatus.Failed : EncodeStatus.Unresumable;
            }

            //◆ That same established fault as this session's answer to an ending it cannot perform, carrying
            //◆  the cause the session itself established and inventing none.
            private EncodeOutcome LatchedEnding()
            {
                return new EncodeOutcome(Latched(), Path, _operationFault.Failure, _operationFault.NativeCall,
                    _operationFault.NativeHResult);
            }

            //◆ A fault or completed Finalize observation is not a clean ending. Release must positively
            //◆  return before Failed/Finalized/Abandoned is cached. Effects and ambiguous releases are never replayed.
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
                if (_operationFault != null) return LatchedEnding();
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
                    return LatchedEnding();
                }
                Release();
                return _ended = _finalizeObserved;
            }

            //◆ Attempt independent cleanup once, preserving dependent lock/surface and image/stream
            //◆  ownership on uncertainty. No clean ending or retired context bypasses retained references.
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

            //◆ Converts packed BGRA pixels (4 bytes each, alpha ignored) into NV12 planes in the same row order,
            //◆  BT.601 studio range, each chroma sample the mean of its 2 x 2 pixel block.
            //◇ NV12 is converted here, not left to the sink writer: its inserted RGB32-to-NV12 processor re-times
            //◇  variable-duration samples to uniform durations (C4 evidence enc-532b878/controls/ctl-enc-5); with NV12
            //◇  input nothing sits between the submitted samples and the H.264 encoder.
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

            //◆ Every submission of this sample is preceded by a check against the same original cut and
            //◆  token; the buffer's own unlock is owned cleanup of an already admitted lock and still runs. A stop
            //◆  before the writer accepted the sample returns false, having submitted nothing onward, so the
            //◆  interval stays unwritten and a later cut writes it from the owner's own cumulative state. Once
            //◆  the writer HAS accepted it, this returns true and the interval counts.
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
                    //◆ Nothing was submitted onward and no fault is recorded: this is a stop, not a
                    //◆  provider failure, so the session keeps its exact cumulative progress.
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

            //◆ Each drawing release is attempted exactly once per acquisition. A release whose physical
            //◆  effect is unknown keeps its reference, is never retried by a later pass over the same resources, and
            //◆  stays visible through HasResources until retirement observes it.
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

            //◆ Fills `pixels` (the managed top-down BGRA staging buffer, later converted into the native
            //◆  NV12 sample) for one interval with the image or card and the bands FrameDisclosure decides from
            //◆  Job.Windows AND this attempt's own frozen Job.Losses; it decides none of them itself.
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

            //◆ The one presentation layout FrameDisclosure's policy states: image-selection uncertainty
            //◆  directly below the Missing band, the held frame as an amber perimeter, Missing on the top edge
            //◆  and the boundary band on the bottom edge, each one band thick (height/40, at least 2). This
            //◆  ordinary layout is used, byte for byte, wherever its own disclosures survive it, which includes
            //◆  every ordinary product and lower-profile size.
            //◆ The ordinary layout is admitted only when it leaves every applicable disclosure its own rows
            //◆  AND some of the image or card still visible, in both directions: a two-row frame whose Missing
            //◆  band would fill it, or a narrow frame whose own amber border would cover every column, is not
            //◆  admitted to it merely because the bands happen to fit.
            //◆ Where it is not admitted, the same meanings are placed on this surface's own NV12 cell grid:
            //◆  markers become partial-width patches aligned to 2 x 2 pixels, so two differently named colours
            //◆  never share one chroma sample; Held keeps its perimeter meaning by taking the two extreme cells
            //◆  of the grid, opposite outer ends, rather than a reserved column on every row or an interior
            //◆  stripe; Missing and selection take disjoint cells from the near end; the boundary takes a cell
            //◆  from the far end, against the bottom; and at least one cell of the image or card is reserved
            //◆  unpainted. The COMPLETE placement is decided before a pixel is painted, so no marker is ever
            //◆  partially painted and then silently dropped.
            //◆ Only a configuration this surface genuinely cannot represent is refused, with its actual
            //◆  reason as a count of this frame's own chroma cells against its own applicable markers plus one
            //◆  image cell. Height alone never decides that, and no painter convenience ever does.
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
                //◆ The ordinary layout is admitted only when it leaves BOTH every applicable disclosure on
                //◆  its own rows AND some of the image or card still visible. Its bands are disjoint when the
                //◆  stacked ones and the bottom one fit the height; content survives when the rows the bands and
                //◆  the amber frame take do not reach across the frame, and the columns the amber frame takes do
                //◆  not reach across its width either. Width is part of that, because a narrow frame's own border
                //◆  can cover every column. At the product and lower ordinary profiles all of this holds, so
                //◆  their output is unchanged.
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
                //◆ This surface's own chroma cells, counted as cells and nothing else. Each applicable
                //◆  disclosure takes ONE cell, except Held, which keeps its perimeter meaning by taking the two
                //◆  extreme cells of the grid - opposite outer ends - and never a reserved column on every row,
                //◆  which would be a helper's choice rather than this surface's capacity.
                int columns = width / 2, rows = height / 2;
                int cells = columns * rows;
                int amber = held ? (cells >= 2 ? 2 : 1) : 0;
                int markers = amber + (missing ? 1 : 0) + (selection ? 1 : 0) + (boundary ? 1 : 0);
                //◆ The complete placement is decided HERE, before a pixel is painted, and it reserves one
                //◆  cell of the image or card as well as every applicable marker. Only a surface whose own cells
                //◆  cannot hold both is refused, with that actual count as the reason.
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
                //◆ The boundary is taken from the far end, so it lands against the bottom of the grid.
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

            //◆ The accepted frame, decoded by GDI+ and drawn aspect-preserved and centred on black at the
            //◆  video size.
            //◆ The borrowed bytes are decoded exactly once, by this drawing itself: no second whole-image
            //◆  pass qualifies them and the decoded image never outlives its own interval.
            //◆ An opaque provider refusal of bytes whose framing was accepted proves nothing about the
            //◆  accepted work, so it is retained as this session's Unavailable cause instead of failing it.
            //◇ GDI+ reports some images it cannot decode as OutOfMemoryException, so that is a decode
            //◇  answer here; the materialized buffers are already bounded by the frozen capture terms above.
            private Composed FrameImage(FrameReference frame, byte[] pixels, int width, int height, MonotonicCut cut, CancellationToken cancellation, out string failure)
            {
                byte[] bytes;
                Composed read = ReadFrame(frame, cut, cancellation, out bytes, out failure);
                if (read != Composed.Done) return read;
                //◆ The read above is an admitted storage call that may have finished late. Decoding and
                //◆  painting are a NEW external effect, so the same original cut and token are rechecked before it;
                //◆  nothing further is submitted once either ended, and this interval is simply not yet written.
                if (!_owner.Admitted(cut, cancellation)) return Composed.Transient;
                Exception primary = null;
                bool stopped = false;
                try
                {
                    //◆ Fresh resources, so each gets its own single release attempt. A retained failed
                    //◆  release cannot reach here: ThrowCleanup below escapes before another interval begins.
                    _frameUnlockAttempted = false;
                    _frameGraphicsReleaseAttempted = false;
                    _frameImageReleaseAttempted = false;
                    _frameStreamReleaseAttempted = false;
                    _frameStream = new MemoryStream(bytes, 0, bytes.Length, false, false);
                    _frameImage = Image.FromStream(_frameStream, false, false);
                    //◆ The decode above may itself have finished late. Creating the drawing surface,
                    //◆  drawing and locking the bits are each a NEW external submission, so the same original
                    //◆  cut and token are rechecked before each of them.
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
                    //◆ Creating the drawing surface, each property it carries into the device context
                    //◆  and the clear are each their own external operation, so each is preceded by a check
                    //◆  against the same original cut and token.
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
                    //◆ The decode and its stream are given up before the painted surface is read, so
                    //◆  one interval's image never overlaps the next one's.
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
                    //◆ A stop, not a provider failure: no fault is recorded and this interval is
                    //◆  simply not yet painted, so a later cut composes it again from the start.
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

            //◆ The job's own accepted bytes: the exact bound length and digest of the file inside this
            //◆  execution's own folder, read whole under that bound, then admitted by the one framing rule before
            //◆  anything decodes it. Definite contradictions - a foreign or escaping name, an established absence,
            //◆  a length or digest that is not the accepted binding, a refused representation - fail the session.
            //◆  Sharing or temporary storage uncertainty only defers this slice and certifies nothing.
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
                            //◆ The open already admitted may itself have finished late, and so may each
                            //◆  read, so EVERY read of this frame - the first one included - is preceded by a
                            //◆  check against the same original cut and token. A frame left part-read writes no
                            //◆  interval and is simply read again on a later cut, because real progress is kept
                            //◆  per written interval and nothing of this frame was submitted onward.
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

            //◆ Only this job's own execution folder under the owned source root: the joined name must
            //◆  stay strictly inside it, so no foreign or escaping reference reaches another execution's bytes.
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

            //◆ Each setter on this owned media type is a native submission like any other, so each is
            //◆  preceded by a check against the same original cut and token; a stop leaves the partly prepared
            //◆  type to this opening's own cleanup and submits nothing further.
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

            //◆ The ordinary full-width band, as one clipped rectangle of this surface.
            private static void Band(byte[] pixels, int width, int height, int top, int bottom, byte r, byte g, byte b)
            {
                Patch(pixels, width, height, 0, top, width, bottom, r, g, b);
            }

            //◆ One 2 x 2 chroma cell of this surface, so a named colour occupies a whole NV12 chroma
            //◆  sample and never shares one with a differently named colour.
            private static void Cell(byte[] pixels, int width, int height, int column, int row, byte r, byte g, byte b)
            {
                Patch(pixels, width, height, column * 2, row * 2, column * 2 + 2, row * 2 + 2, r, g, b);
            }

            //◆ The one rectangle painter, clipped to the admitted surface, so no size this component
            //◆  admits can index past its own frame buffer.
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

            //◆ Called before every native or filesystem submission of this session's bodies: once the
            //◆  caller's own cut or token has ended, nothing further is submitted and the body unwinds into its
            //◆  own owned cleanup, which is still allowed to finish.
            private void Admit(MonotonicCut cut, CancellationToken cancellation)
            {
                if (!_owner.Admitted(cut, cancellation)) throw new CutStopped();
            }

            //◆ This body's own unwind signal, never a provider fault: it carries no native call and no
            //◆  HRESULT, so no cause is invented for a submission that was deliberately not made.
            private sealed class CutStopped : Exception
            {
                internal CutStopped() : base("this call stopped at its own cut before admitting further work") { }
            }
        }

        //◆ The MPEG-4 boxes of the only admitted video track ('hdlr' vide): the media timescale from 'mdhd', sample
        //◆  durations from 'stts', composition offsets from 'ctts' and the first edit's media time from 'elst'. Each
        //◆  sample's presentation is its decode time plus its offset minus that media time. At most `limit` samples are
        //◆  expanded. Null when the boxes are absent, truncated or inconsistent.
        private sealed class Mp4Track
        {
            private Mp4Track(long timescaleHz, ImmutableArray<DecodedSample> samples) { TimescaleHz = timescaleHz; Samples = samples; }
            internal long TimescaleHz { get; }
            internal ImmutableArray<DecodedSample> Samples { get; }

            //◆ The first top-level 'moov' body, walking headers by seeking. A positive absent/truncated
            //◆  or inconsistent box yields null; limited separately marks an unmaterialized over-ceiling body.
            //◆ This walk reads the held file, so `admitted` is consulted before each seek and before EVERY
            //◆  read including the first, because the previous seek, read or allocation may itself have
            //◆  exhausted the cut. `stopped` then distinguishes "the caller's cut ended" from a positive
            //◆  contradiction, so a pause is never read as a verdict about the container.
            //◆ The scan's progress is the VERIFICATION OWNER'S own state, passed in and advanced here: the
            //◆  box offset reached, the header bytes already read for the box being examined, and the body
            //◆  already allocated with the bytes already read into it at its own file offset. A paused walk
            //◆  therefore resumes from exactly where it stopped instead of re-reading its prefix on every cut.
            internal static byte[] Moov(FileStream stream, long length, long ceiling, Func<bool> admitted,
                byte[] header, ref long at, ref int headerFilled,
                ref byte[] body, ref long bodyAt, ref int bodyFilled, out bool limited, out bool stopped)
            {
                limited = false;
                stopped = false;
                //◆ A body an earlier cut already allocated and partly read is finished from where it
                //◆  stopped, at its own retained file offset, never re-read from zero.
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
                        //◆ The extended size continues the SAME retained header buffer, so a stop
                        //◆  between its two halves resumes at the byte it reached.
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
                    //◆ This box is finished with, so the owner's own offset advances and the next box
                    //◆  starts its own header: a later cut continues from here and not from the file's start.
                    at += size;
                    headerFilled = 0;
                }
                return null;
            }

            //◆ Every read is a submission, the FIRST one included, because the seek or the previous read
            //◆  may itself have finished late. The bytes already read stay in the caller's own retained buffer
            //◆  and its own retained count, so a stop is reported as itself and costs no re-read.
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

            //◆ The sole video entry must describe the same H.264 profile the writer requests.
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

            //◆ the first child box of `type` within [from, to): its body start (after the 8- or 16-byte
            //◆  header; a full box's version and flags stay in the body) and end.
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

        //◆ Media Foundation declarations: vtable slots in the SDK's declaration order (mfobjects.h, mfreadwrite.h);
        //◆  slots this owner never calls are never invoked.
        //◇ Those slots are declared only to keep that order; their placeholder signatures are not the SDK's.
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

        //◆ Media Foundation interfaces of this one component (vtable order as in Native's note).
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
