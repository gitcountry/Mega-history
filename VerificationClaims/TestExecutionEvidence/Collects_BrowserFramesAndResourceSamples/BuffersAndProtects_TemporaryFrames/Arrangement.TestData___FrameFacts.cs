// ◆ Closed values for this unit's cases: offers, sample times, scopes, terms, grants, commands and windows.
using System;
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Ticks are persisted units (100 ns) of the one composed clock: cases place samples relative to the
    //   test clock's own reading, as the composition's single TimeProvider would.
    internal static class FrameFacts
    {
        internal const string Domain = "host-clock-a";
        internal const string OtherDomain = "host-clock-b";
        internal const string Execution = "exec-frames";
        internal const string StorageIdentity = "storage-root";
        internal const long Second = TimeSpan.TicksPerSecond;

        // [Constraint] the declared temporary directory key of Binding(execution), computed here from the declared
        //   tuple with the shared digest, not by the subject's own helper.
        internal static string Key(string execution = Execution, string activation = "activation-1", string root = StorageIdentity)
        {
            return ValueDigest.Of(ImmutableArray.Create("temporary-frames", root, execution.ToUpperInvariant(), activation));
        }

        internal static ObservationTime Point(long tick, string domain = Domain)
        {
            return new ObservationTime(domain, true, tick, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, new TimeSpan(1));
        }

        // [Constraint] a FrameOffer.Source tuple: image provenance (known or not, possibly older) and the local sample
        //   receipt, plus a UTC that must survive unchanged.
        internal static ObservationTime Source(long sampleTick, bool imageKnown, long imageTick, string domain = Domain)
        {
            var utc = new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero);
            return new ObservationTime(domain, imageKnown, imageTick, sampleTick, Disposition.Observed, utc, utc.AddMilliseconds(5), TimeShape.Point, new TimeSpan(1));
        }

        internal static byte[] Jpeg(int seed, int length = 16)
        {
            var bytes = new byte[length];
            bytes[0] = 0xFF;
            bytes[1] = 0xD8;
            for (int i = 2; i < length - 2; i++) bytes[i] = (byte)(seed * 31 + i);
            bytes[length - 2] = 0xFF;
            bytes[length - 1] = 0xD9;
            return bytes;
        }

        internal static FrameOffer Offer(long sequence, ObservationTime source, int seed, bool held = false, SessionRef session = null, string execution = Execution, int length = 16)
        {
            return new FrameOffer(held ? FrameOfferKind.HeldFrame : FrameOfferKind.Frame, execution, session, ImmutableArray.Create(Jpeg(seed, length)), 64, 48, source, sequence);
        }

        internal static FrameOffer Fresh(long sequence, long sampleTick, int seed = 0, string domain = Domain)
        {
            return Offer(sequence, Source(sampleTick, true, sampleTick, domain), seed == 0 ? (int)sequence : seed);
        }

        internal static CaptureTerms Terms(long byteBound = 1000000, int maxFrames = 1000, int maxWindows = 8, long reserve = 0, int perWindow = 400)
        {
            return new CaptureTerms(TimeSpan.FromMilliseconds(500), 64, 48, 80, 100000, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), perWindow, maxWindows, maxFrames, byteBound, reserve, TimeSpan.FromSeconds(1), 64);
        }

        internal static ExecutionBinding Binding(string execution = Execution)
        {
            return new ExecutionBinding(new StorageRoot(StorageIdentity), execution, "activation-1");
        }

        internal static WriterGrant Grant(string execution = Execution, GrantPurpose purpose = GrantPurpose.Live, string fence = "fence-1")
        {
            return new WriterGrant(Binding(execution), "holder-1", 3, fence, purpose);
        }

        internal static WriterGrant GrantFor(string root, string execution, string activation)
        {
            return new WriterGrant(new ExecutionBinding(new StorageRoot(root), execution, activation), "holder-1", 3, "fence-1", GrantPurpose.Live);
        }

        internal static CaptureScope Scope(CaptureTerms terms = null, string execution = Execution)
        {
            return new CaptureScope(Binding(execution), terms ?? Terms(), Grant(execution));
        }

        internal static CommandReference Command(long sequence, string execution = Execution)
        {
            return new CommandReference(execution, "admission-" + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture), sequence);
        }

        internal static FrameProtectionRequest Request(long sequence, long fromTick, TimeSpan cap, EvidenceRequirement requirement = EvidenceRequirement.Required)
        {
            return new FrameProtectionRequest(Command(sequence), Point(fromTick), cap, requirement);
        }

        internal static FrameWindow Window(string windowId, long fromTick, long toTick, string domain = Domain)
        {
            return new FrameWindow(windowId, Point(fromTick, domain), Point(toTick, domain), false);
        }
    }
}
