//◆ Owns one isolated frame root, the pools and the held native write on it, and their confirmed end and removal.
//◆ Best-known arts: per-case resource isolation; join before release; retain inputs on unconfirmed custody.
//◇ Minimal sufficiency: one owned base directory and plain value builders replace a shared fixture or donor.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_FileOplocks;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    //◆ Each instance owns a private base directory beneath the process temporary root and a fresh execution
    //◆  identity, so concurrent cases share no directory, file, pool or execution. Its clock is the real system
    //◆  clock: these cases bound operations by their own cut values, not by a scripted reading.
    internal sealed class FramePoolArrangement
    {
        private const string ClockDomain = "clock-domain-mi31";
        private const string FramesFolder = "frames";
        //◆ The join bound of the one held native write this arrangement owns. It bounds the observation, not
        //◆  the work: an unjoined thread is reported, never reported as ended.
        private static readonly TimeSpan HeldJoinBound = TimeSpan.FromSeconds(60);
        private readonly string _base;
        private readonly List<IFramePoolRetirement> _retirements = new List<IFramePoolRetirement>();
        private FileOpenOplock _hold;
        private Thread _writer;
        private SinkAnswer _heldAnswer;

        internal FramePoolArrangement(string caseName)
        {
            _base = Path.Combine(Path.GetTempPath(), "mi31-frame-pool", caseName + "-" + Token());
            RootPath = Path.Combine(_base, "evidence");
            Directory.CreateDirectory(RootPath);
            Root = new StorageRoot(RootPath);
            ExecutionId = "exec-" + Token();
            Binding = new ExecutionBinding(Root, ExecutionId, "activation-" + Token());
        }

        internal string RootPath { get; }
        internal StorageRoot Root { get; }
        internal string ExecutionId { get; }
        internal ExecutionBinding Binding { get; }
        internal TimeProvider Clock { get { return TimeProvider.System; } }
        internal string Domain { get { return ClockDomain; } }

        //◆ The frozen ceiling a protected span may not exceed: the lead-in plus the active maximum these terms
        //◆  carry, ten plus ninety seconds, stated here as the hundred seconds a case expects independently.
        internal long ProtectionCeilingTicks { get { return TimeSpan.FromSeconds(100).Ticks; } }

        internal ActivationSnapshot Activation(int maxExecutionFrames, long evidenceByteBound,
            int maxFramesPerWindow, long maxJpegBytes)
        {
            return Activation(maxExecutionFrames, evidenceByteBound, maxFramesPerWindow, maxJpegBytes, 50);
        }

        //◆ This case's own frozen capture bounds; every other policy term is an ordinary valid value, so a case
        //◆  states only the bound it exercises.
        internal ActivationSnapshot Activation(int maxExecutionFrames, long evidenceByteBound,
            int maxFramesPerWindow, long maxJpegBytes, int maxWindows, long requiredReserveBytes = 0L)
        {
            var obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional,
                    TriggerClass.BlockingFailure));
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current, obligations,
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, maxJpegBytes,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), maxFramesPerWindow, maxWindows,
                    maxExecutionFrames, evidenceByteBound, requiredReserveBytes, TimeSpan.FromSeconds(5), 64),
                new VideoSpecification(1280, 720, 4, 1200000, 300000000L),
                new AdmissionTerms(55, 85, "mega-video", TimeSpan.FromSeconds(30)));
            return new ActivationSnapshot(Binding, "invocation-1",
                new ExternalReferences("run-7", "SuiteA.PageB", "attempt-2"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, true),
                new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest-1", terms,
                    InvalidSettingsReason.None),
                new DeadlineCoordinates(880000000L, ClockDomain, TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(4120, Moment(11), "runtime-host"),
                new ParticipantIdentity(915, Moment(3), "runner"),
                Sample(12345678L, 12345678L), 1L, "meaning-digest-1");
        }

        //◆ One live pool over this owned root, composed exactly as this unit's own factory composes it, and
        //◆  retained so cleanup can observe its actual custody.
        internal void Pool(IJpegFramingRules jpeg, out IFrameSink sink, out IFrameProtection protection,
            out IWindowFrames windows, out IFramePoolRetirement retirement)
        {
            UnitFactory.Create(Root, Clock, jpeg, out sink, out protection, out windows, out retirement);
            _retirements.Add(retirement);
        }

        //◆ One frame offer whose image provenance and local sample point deliberately differ: SourceTick is the
        //◆  image's own production coordinate with an observed UTC bracket, ReceiptTick the independently
        //◆  observed sampling point. A membership rule reading provenance instead of the sample point selects
        //◆  different frames here.
        internal FrameOffer Frame(long sequence, long sourceTick, long receiptTick, int byteCount)
        {
            return Offered(FrameOfferKind.Frame, sequence, sourceTick, receiptTick, byteCount, ClockDomain);
        }

        //◆ A later sample of an older image: a distinct held occurrence, never a claim that a fresh image was
        //◆  produced at its sampling point.
        internal FrameOffer Held(long sequence, long sourceTick, long receiptTick, int byteCount)
        {
            return Offered(FrameOfferKind.HeldFrame, sequence, sourceTick, receiptTick, byteCount, ClockDomain);
        }

        //◆ A frame stamped in another clock domain, whose ticks are therefore not comparable with this
        //◆  execution's windows.
        internal FrameOffer ForeignDomain(long sequence, long receiptTick, int byteCount)
        {
            return Offered(FrameOfferKind.Frame, sequence, receiptTick, receiptTick, byteCount,
                "clock-domain-other");
        }

        //◆ The exact bytes an offer of this sequence and length carries, so a case can state independently what
        //◆  the rules port and the written file must contain.
        internal byte[] ExpectedBytes(long sequence, int byteCount)
        {
            var bytes = new byte[byteCount];
            for (int i = 0; i < byteCount; i++) bytes[i] = (byte)(sequence * 7L + i);
            return bytes;
        }

        internal CommandReference Command(string admissionId)
        {
            return new CommandReference(ExecutionId, admissionId, 4L);
        }

        internal ProtectionSpec Protection(long fromTick, long capTicks)
        {
            return new ProtectionSpec(Sample(fromTick, fromTick), TimeSpan.FromTicks(capTicks));
        }

        internal WindowDecision Window(long fromTick, long toTick)
        {
            return new WindowDecision(WindowDecisionKind.Window, Derived(fromTick), Derived(toTick), false);
        }

        internal WindowDecision UnestablishedWindow()
        {
            return new WindowDecision(WindowDecisionKind.Unestablished, Derived(0L), Derived(0L), false);
        }

        //◆ An observed sample point: both coordinates known, with a UTC bracket.
        internal ObservationTime Sample(long sourceTick, long receiptTick)
        {
            return new ObservationTime(ClockDomain, true, sourceTick, receiptTick, Disposition.Observed,
                Moment(11), Moment(12), TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        //◆ A derived mathematical coordinate, as a window rule produces: no known source and no UTC claim.
        internal ObservationTime Derived(long receiptTick)
        {
            return new ObservationTime(ClockDomain, false, 0L, receiptTick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        //◆ A live operation cut with ample room; a case needing an ended cut uses Lapsed.
        internal MonotonicCut Cut()
        {
            return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromMinutes(2));
        }

        //◆ A zero bound is lapsed from its first reading, which establishes the elapsed-first boundary
        //◆  positively rather than by waiting on a clock.
        internal MonotonicCut Lapsed()
        {
            return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.Zero);
        }

        internal string FramesPath
        {
            get { return Path.Combine(RootPath, ExecutionId.ToLowerInvariant(), FramesFolder); }
        }

        //◆ Mirrors this unit's own frames/frame-<twelve digit sequence>.jpg naming, so a case can read a
        //◆  written frame or place a real obstruction at the exact path the next write opens. A case relying on
        //◆  it asserts the first written frame's observed name against this same rule, so a changed naming fails
        //◆  that case instead of silently skipping its stimulus.
        internal string FramePath(long sequence)
        {
            return Path.Combine(FramesPath,
                "frame-" + sequence.ToString("D12", CultureInfo.InvariantCulture) + ".jpg");
        }

        //◆ Occupies the exact path this unit's next write of that sequence opens with a directory, so the real
        //◆  open fails at the operating system and that frame reaches no storage. The frames folder beside it
        //◆  stays usable, so one frame's failure is distinguishable from a broken execution.
        //◇ A real filesystem obstruction at a real path, not a controlled port answer.
        internal void BlockFrameWritePath(long sequence)
        {
            Directory.CreateDirectory(FramePath(sequence));
        }

        internal string[] FrameFiles()
        {
            if (!Directory.Exists(FramesPath)) return new string[0];
            string[] files = Directory.GetFiles(FramesPath, "frame-*.jpg");
            Array.Sort(files, StringComparer.Ordinal);
            return files;
        }

        internal int FrameFileCount()
        {
            return FrameFiles().Length;
        }

        internal byte[] FrameBytes(long sequence)
        {
            return File.ReadAllBytes(FramePath(sequence));
        }

        //◆ A frame reference no pool of this arrangement ever retained: the same shape with another identity
        //◆  and path.
        internal FrameReference ForeignFrame()
        {
            return new FrameReference("frame-foreign", FramesFolder + "/frame-foreign.jpg",
                new ContentBinding(40L, "0"), new ObservedSession("session-1", 2), Sample(1L, 1L), Derived(1L),
                FrameRepresentation.Observed, 99L);
        }

        //◆ Places a real oplock hold on the exact path this unit's next write of that offer opens, then starts
        //◆  the one thread that offers it, so a case can observe a genuinely submitted and unreturned native
        //◆  write. This arrangement owns the hold, the thread and its observed end: ReleaseHeldWrite is
        //◆  idempotent and runs in this arrangement's cleanup before any input is removed, whether the case
        //◆  passed, failed or never reached its own release.
        //◇ The placeholder file exists only so the oplock can be taken on that exact path before the write
        //◇ opens it; the write's own creating submission replaces its bytes.
        internal void HoldFrameWrite(IFrameSink sink, FrameOffer offer)
        {
            string path = FramePath(offer.Sequence);
            File.WriteAllBytes(path, new byte[] { 1 });
            _hold = FileOpenOplock.Open(path);
            _heldAnswer = SinkAnswer.Closed;
            _writer = new Thread(delegate () { _heldAnswer = sink.Offer(offer); });
            //◇ A background thread is only a host-exit safety net should a join ever time out. It is neither a
            //◇ join nor owned cleanup; the outer boundary stays this route's owned Job containment.
            _writer.IsBackground = true;
            _writer.Start();
        }

        //◆ True once a real conflicting open has reached the held path, which is the positive sign that a
        //◆  native write is in flight and held. False means none arrived within the timeout.
        internal bool AwaitHeldOpen(TimeSpan timeout)
        {
            return _hold != null && _hold.WaitBreak(timeout);
        }

        //◆ Releases the hold and joins the writing thread, then reports the actual end: null once that thread
        //◆  has truly ended, otherwise why it is unconfirmed. Idempotent, so a case may release explicitly and
        //◆  cleanup may call it again. An unconfirmed join is never reported as ended, keeps its thread
        //◆  reference and never authorizes removing an input.
        internal string ReleaseHeldWrite()
        {
            string released = null;
            if (_hold != null)
            {
                try { _hold.Close(); }
                catch (Exception failure)
                { released = "the native hold was not released cleanly: " + failure.Message; }
                _hold = null;
            }
            if (_writer == null) return released;
            if (!_writer.Join(HeldJoinBound))
                return Combined(released,
                    "the held frame write did not end within its join bound, so its thread may still act");
            _writer = null;
            return released;
        }

        //◆ The answer the held write actually returned. Meaningful only after ReleaseHeldWrite confirmed the
        //◆  join, whose own barrier publishes it.
        internal SinkAnswer HeldAnswer { get { return _heldAnswer; } }

        //◆ Runs one case over this arrangement and then its cleanup, preserving both: the case's primary
        //◆  failure is always reported with any cleanup failure and with the exact path of the inputs this
        //◆  arrangement deliberately retained for diagnosis.
        //◇ A using block, or a cleanup that threw, would replace the case's primary failure and hide the
        //◇ defect the case actually found.
        internal void Run(Action body)
        {
            Exception primary = null;
            try { body(); }
            catch (Exception failure) { primary = failure; }
            string cleanup = Cleanup(primary != null);
            if (primary == null)
            {
                if (cleanup != null) throw new InvalidOperationException(cleanup);
                return;
            }
            throw new AggregateException(Combined(cleanup, RetainedInputs()), primary);
        }

        //◆ Joins this arrangement's own held native write first, then observes every composed pool's actual
        //◆  custody, and only then considers removing the inputs.
        //◆ Nothing is removed while any of that is unconfirmed or while the case itself failed: owed native
        //◆  custody, an unjoined writer or a primary failure all retain the raw frames, and the exact retained
        //◆  path is reported. A pool whose custody is still owed keeps its live reference for a later
        //◆  observation instead of being discarded. What cannot be confirmed is returned, never thrown.
        internal string Cleanup(bool primaryFailed)
        {
            var failures = new List<string>();
            string held = ReleaseHeldWrite();
            if (held != null) failures.Add(held);
            MonotonicCut cut = Cut();
            var owed = new List<IFramePoolRetirement>();
            for (int i = 0; i < _retirements.Count; i++)
            {
                CaptureAnswer ended = _retirements[i].Finish(cut, CancellationToken.None);
                bool confirmed = ended != null && ended.Standing == CaptureStanding.Retired;
                if (confirmed) continue;
                owed.Add(_retirements[i]);
                failures.Add(ended == null ? "pool retirement gave no answer"
                    : "pool retirement not confirmed: " + ended.Standing + "/" + ended.Fault + "/"
                        + ended.Reason);
            }
            _retirements.Clear();
            for (int i = 0; i < owed.Count; i++) _retirements.Add(owed[i]);
            if (failures.Count > 0)
                return "Owned frame-pool cleanup was not confirmed, so " + RetainedInputs() + ": "
                    + string.Join("; ", failures);
            if (primaryFailed) return null;
            int retained = FrameFileCount();
            try { Directory.Delete(_base, true); }
            catch (IOException failure) { return Unremoved(failure.Message, retained); }
            catch (UnauthorizedAccessException failure) { return Unremoved(failure.Message, retained); }
            return null;
        }

        //◆ The exact location a reviewer reads after a failure. Retained data is removed by the run's owner
        //◆  after diagnosis, not by a case that already failed.
        internal string RetainedInputs()
        {
            return "the case inputs are retained for diagnosis at " + _base + " ("
                + FrameFileCount().ToString(CultureInfo.InvariantCulture) + " frame files under " + FramesPath
                + ")";
        }

        private string Unremoved(string message, int retained)
        {
            return "owned root " + _base + " was not removed: " + message + "; "
                + retained.ToString(CultureInfo.InvariantCulture) + " frame files remain under " + FramesPath;
        }

        private static string Combined(string first, string second)
        {
            if (first == null) return second;
            if (second == null) return first;
            return first + "; " + second;
        }

        private FrameOffer Offered(FrameOfferKind kind, long sequence, long sourceTick, long receiptTick,
            int byteCount, string domain)
        {
            return new FrameOffer(kind, ExecutionId, new SessionRef(ExecutionId, "session-1", 2),
                ImmutableArray.Create(ExpectedBytes(sequence, byteCount)), 1280, 720,
                new ObservationTime(domain, true, sourceTick, receiptTick, Disposition.Observed, Moment(11),
                    Moment(12), TimeShape.Point, TimeSpan.FromMilliseconds(1)), sequence);
        }

        private static DateTimeOffset Moment(int hour)
        {
            return new DateTimeOffset(2026, 10, 31, hour, 15, 0, 0, TimeSpan.FromHours(1));
        }

        private static string Token()
        {
            return Guid.NewGuid().ToString("N");
        }
    }
}
