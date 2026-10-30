// ◆ Conservative logical charges for this owner's closed input, plan, returned and compose graphs; no allocation/effect.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class EncodeMemoryCharge
    {
        // [Constraint] Logical carrier convention:32-byte base,8-byte references; duplicates may be conservatively
        //   charged per retained edge, not claimed to be physical copies. Saturation means capacity unavailable.
        internal const long FixedOwner = 2048;
        internal const long Custody = 512;
        internal static long Add(long a, long b) { return a < 0 || b < 0 || a > long.MaxValue - b ? long.MaxValue : a + b; }
        internal static long Times(long a, long b) { return a < 0 || b < 0 || a != 0 && b > long.MaxValue / a ? long.MaxValue : a * b; }
        internal static long Text(string value) { return value == null ? 0 : Add(32, Times(2, value.Length)); }
        internal static long Array(long capacity, long elementBytes) { return Add(32, Times(capacity, elementBytes)); }
        internal static long Job(JobRef value)
        { return value == null ? 0 : Add(80, Add(Text(value.ExecutionId), Add(Text(value.JobId), Text(value.TriggerId)))); }
        internal static long Binding(ExecutionBinding value)
        { return value == null ? 0 : Add(96, Add(Text(value.ExecutionId), Add(Text(value.ActivationId), value.Root == null ? 0 : Text(value.Root.Identity)))); }
        private static long Time(ObservationTime value) { return value == null ? 0 : Add(128, Text(value.ClockDomain)); }
        private static long Content(ContentBinding value) { return value == null ? 0 : Add(64, Text(value.Sha256)); }
        private static long Reference(EvidenceReference value)
        { return value == null ? 0 : Add(112, Add(Text(value.ExecutionId), Add(Text(value.ItemId), Add(Text(value.Generation), Text(value.Sha256))))); }
        internal static long Input(EncodeJob value)
        {
            if (value == null) return 0;
            long bytes = Add(512, Add(Binding(value.Binding), Add(Job(value.Job), Text(value.ScratchLocator))));
            if (value.Windows.IsDefault) return bytes;
            bytes = Add(bytes, Array(value.Windows.Length, 8));
            foreach (JobWindow window in value.Windows)
            {
                if (window == null) continue;
                bytes = Add(bytes, Add(128, Add(Text(window.WindowId), Add(Time(window.From), Time(window.To)))));
                if (!window.Frames.IsDefault)
                {
                    bytes = Add(bytes, Array(window.Frames.Length, 8));
                    foreach (JobFrame frame in window.Frames)
                    {
                        if (frame == null) continue;
                        bytes = Add(bytes, Add(64, Reference(frame.Item)));
                        SourceOccurrence occurrence = frame.Occurrence;
                        if (occurrence == null) continue;
                        bytes = Add(bytes, Add(128, Add(Text(occurrence.OccurrenceId), Add(Time(occurrence.Captured), Content(occurrence.Binding)))));
                        if (occurrence.Session != null) bytes = Add(bytes, Add(64, Text(occurrence.Session.SessionId)));
                    }
                }
                if (!window.Missing.IsDefault)
                {
                    bytes = Add(bytes, Array(window.Missing.Length, 8));
                    foreach (EvidenceGap gap in window.Missing)
                        if (gap != null) bytes = Add(bytes, Add(256, Add(Text(gap.GapId), Add(Text(gap.Stage), Add(Text(gap.Diagnostics), Add(Time(gap.From), Time(gap.To)))))));
                }
            }
            return bytes;
        }
        internal static long Settlement(OwedSettlement value)
        {
            if (value == null) return 0;
            long bytes = value.Encode == null ? Add(Binding(value.OriginalBinding), Add(Job(value.Job), Text(value.ScratchLocator))) : Input(value.Encode);
            bytes = Add(bytes, Add(192, Add(Content(value.Binding), Text(value.Reason))));
            return value.Failure == null ? bytes : Add(bytes, Add(96, Add(Text(value.Failure.Reason), Time(value.Failure.Observed))));
        }
        internal static long ReadFloor(ExecutionReadAdmissionLimits history, SourceReadAdmissionLimits inventory)
        { return Add(16384, Add(Times(2, history.MaxRetainedBytesPerScan), Times(2, inventory.MaxStateBytesPerRead))); }
        internal static long KeyPeak(ExecutionBinding binding, JobRef job, string path)
        {
            // Fixed8 framed identity fields, their concatenation/fold and path/hex intermediates, all at source lengths.
            return Add(4096, Times(16, Add(Binding(binding), Add(Job(job), Text(path)))));
        }
        internal static long CallFloor(ExecutionBinding binding, JobRef job, string scratchRoot, long readFloor)
        { return Add(readFloor, KeyPeak(binding, job, scratchRoot)); }
        private static long Events(EncodeJob value)
        {
            if (value == null || value.Windows.IsDefault) return 0;
            long events = Times(2, value.Windows.Length);
            foreach (JobWindow window in value.Windows)
                if (window != null) events = Add(events, Add(window.Frames.IsDefault ? 0 : window.Frames.Length, window.Missing.IsDefault ? 0 : Times(2, window.Missing.Length)));
            return events;
        }
        private static long Plan(EncodeJob value, long events)
        {
            long windows = value == null || value.Windows.IsDefault ? 0 : value.Windows.Length;
            long alternatives = windows;
            if (value != null && !value.Windows.IsDefault)
                foreach (JobWindow window in value.Windows) if (window != null && !window.Frames.IsDefault) alternatives = Add(alternatives, window.Frames.Length);
            long cells = events == 0 ? 0 : events - 1;
            // Two arrangement workspaces, exact+immutable interval/reference arrays, interval objects, contributor
            //   arrays+immutable copies and membership bool arrays. K<=E-1; C<=K*(W+F), including tied alternatives.
            // [Constraint] EncodingAttempt.Decode supplies exactly this represented K to DecodeBack. The borrowed
            //   decode envelope covers that actual owner course, not arbitrarily larger caller-supplied counts.
            return Add(2048, Add(Times(2, Add(Array(events, 8), Array(windows, 1))),
                Add(Times(2, Array(cells, 8)), Add(Times(cells, 160),
                    Add(Times(2, Array(Times(cells, alternatives), 8)), Times(2, Array(cells, 1)))))));
        }
        internal static long Decode(long expectedFrames, long nativeReserve)
        {
            long n = Add(expectedFrames, 1);
            long moov = Add(1L << 20, Times(64, n));
            // Hash chunk+moov overlap; sample objects, List capacity/old-new growth and exact/immutable copies.
            long samples = Add(Times(n, 48), Array(Add(Times(4, n), 4), 8));
            return Add(nativeReserve, Add(16384, Add(1L << 20, Add(moov, samples))));
        }
        internal static long Working(EncodeJob value, long nativeReserve, long readFloor)
        {
            long events = Events(value);
            long compose = 0;
            if (value != null && value.Specification != null)
                compose = Times(11, Times(value.Specification.Width, value.Specification.Height));
            if (value != null && value.Capture != null)
                compose = Add(compose, Add(Times(4, Times(value.Capture.FrameWidth, value.Capture.FrameHeight)), Times(2, value.Capture.MaxJpegBytes)));
            // A closed session can still be on the caller stack during a second Represented/decode. Reserve both
            //   plans and managed compose/returned graphs until that caller's ownership ends, not merely native exit.
            return Add(readFloor, Add(value == null ? 4096 : KeyPeak(value.Binding, value.Job, value.ScratchLocator),
                Add(Times(2, Plan(value, events)), Add(compose, Decode(events == 0 ? 0 : events - 1, nativeReserve)))));
        }
    }
}
