//◆ Scope: Own an isolated frame root, its pools and held write, and confirm their end before cleanup.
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
    //◆ Scope:
    //◆   Covers:     Case-owned temporary root, fresh execution, frame pool and real system clock.
    //◆   Excludes:   Shared filesystem state or scripted elapsed time.
    internal sealed class FramePoolArrangement
    {
        private const string ClockDomain = "clock-domain-mi31";
        private const string FramesFolder = "frames";
        //◆ BoundInference:
        //◆   From:       The native join budget.
        //◆   Warrants:   It bounds observation only. An unjoined thread remains unconfirmed.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Set the declared span ceiling to a literal hundred seconds.
        //◇   Because:    The case independently combines ten seconds of lead-in and ninety seconds of active
        //◇               protection.
        internal long ProtectionCeilingTicks { get { return TimeSpan.FromSeconds(100).Ticks; } }

        internal ActivationSnapshot Activation(int maxExecutionFrames, long evidenceByteBound,
            int maxFramesPerWindow, long maxJpegBytes)
        {
            return Activation(maxExecutionFrames, evidenceByteBound, maxFramesPerWindow, maxJpegBytes, 50);
        }

        internal ActivationSnapshot Activation(int maxExecutionFrames, long evidenceByteBound,
            int maxFramesPerWindow, long maxJpegBytes, int maxWindows, long requiredReserveBytes = 0L,
            TimeSpan failureTail = default)
        {
            var obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional,
                    TriggerClass.BlockingFailure));
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current, obligations,
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, maxJpegBytes,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), maxFramesPerWindow, maxWindows,
                    maxExecutionFrames, evidenceByteBound, requiredReserveBytes, TimeSpan.FromSeconds(5), 64,
                    failureTail),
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

        internal void Pool(IJpegFramingRules jpeg, out IFrameSink sink, out IFrameProtection protection,
            out IWindowFrames windows, out IFramePoolRetirement retirement)
        {
            UnitFactory.Create(Root, Clock, jpeg, out sink, out protection, out windows, out retirement);
            _retirements.Add(retirement);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Separate SourceTick and ReceiptTick in each observation.
        //◇   Because:    The case can distinguish image provenance from the local sample point used to select it.
        internal FrameOffer Frame(long sequence, long sourceTick, long receiptTick, int byteCount)
        {
            return Offered(FrameOfferKind.Frame, sequence, sourceTick, receiptTick, byteCount, ClockDomain);
        }

        //◆ Scope:        A separate held occurrence of an older image.
        internal FrameOffer Held(long sequence, long sourceTick, long receiptTick, int byteCount)
        {
            return Offered(FrameOfferKind.HeldFrame, sequence, sourceTick, receiptTick, byteCount, ClockDomain);
        }

        //◆ Scope:        One frame whose clock coordinates cannot be compared with the execution's windows.
        internal FrameOffer ForeignDomain(long sequence, long receiptTick, int byteCount)
        {
            return Offered(FrameOfferKind.Frame, sequence, receiptTick, receiptTick, byteCount,
                "clock-domain-other");
        }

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

        //◆ Scope:        An observed point with known source and receipt time and an observed UTC bracket.
        internal ObservationTime Sample(long sourceTick, long receiptTick)
        {
            return new ObservationTime(ClockDomain, true, sourceTick, receiptTick, Disposition.Observed,
                Moment(11), Moment(12), TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        //◆ Scope:        A derived coordinate with no source occurrence or UTC claim.
        internal ObservationTime Derived(long receiptTick)
        {
            return new ObservationTime(ClockDomain, false, 0L, receiptTick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        internal MonotonicCut Cut()
        {
            return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromMinutes(2));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a zero-bound cut for lapsed admission.
        //◇   Because:    The cut is positively ended without waiting for host time.
        internal MonotonicCut Lapsed()
        {
            return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.Zero);
        }

        internal string FramesPath
        {
            get { return Path.Combine(RootPath, ExecutionId.ToLowerInvariant(), FramesFolder); }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Independently form the expected twelve-digit frame path.
        //◇   Because:    Cases confirm the observed path before placing a native obstruction, so naming drift cannot
        //◇               make the obstacle irrelevant.
        internal string FramePath(long sequence)
        {
            return Path.Combine(FramesPath,
                "frame-" + sequence.ToString("D12", CultureInfo.InvariantCulture) + ".jpg");
        }

        //◆ Scope:
        //◆   Covers:     A real directory at the next frame's file path to fail the operating-system open.
        //◆   Excludes:   A scripted file refusal or a broken execution folder.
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

        internal FrameReference ForeignFrame()
        {
            return new FrameReference("frame-foreign", FramesFolder + "/frame-foreign.jpg",
                new ContentBinding(40L, "0"), new ObservedSession("session-1", 2), Sample(1L, 1L), Derived(1L),
                FrameRepresentation.Observed, 99L);
        }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Take a real oplock on the next frame path, start the owned offering thread, and always release
        //◆               and join before removing inputs.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Create a placeholder for the hold.
        //◇   Because:    The oplock attaches to the file the frame write will replace.
        internal void HoldFrameWrite(IFrameSink sink, FrameOffer offer)
        {
            string path = FramePath(offer.Sequence);
            File.WriteAllBytes(path, new byte[] { 1 });
            _hold = FileOpenOplock.Open(path);
            _heldAnswer = SinkAnswer.Closed;
            _writer = new Thread(delegate () { _heldAnswer = sink.Offer(offer); });
            //◆ Scope:
            //◆   Covers:     The background flag is a host-exit fallback under the outer owned Job.
            //◆   Excludes:   A join or resource cleanup.
            _writer.IsBackground = true;
            _writer.Start();
        }

        //◆ BoundInference:
        //◆   From:       The native conflicting open reached the oplock.
        //◆   Warrants:   The frame write is genuinely in flight.
        internal bool AwaitHeldOpen(TimeSpan timeout)
        {
            return _hold != null && _hold.WaitBreak(timeout);
        }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Release the hold idempotently and join the actual writer. Keep its reference and inputs
        //◆               whenever end is unconfirmed.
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

        //◆ Precondition:
        //◆   Requires:   Read the held write answer only after the join publishes it.
        //◆   By:         The case.
        internal SinkAnswer HeldAnswer { get { return _heldAnswer; } }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Preserve the primary failure, its stack and retained input path. Report cleanup failure beside
        //◆               it.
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

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Join the writer, observe every pool's actual end, then consider removing inputs. Retain inputs
        //◆               on case failure or unsettled custody and report their path.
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
