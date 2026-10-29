// ◆ Literal frame, loss-report, cutoff and binding values for the screencast unit cases, in one local clock domain.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames
{
    // [Constraint] Every tick has precision one unit, so two points are ordered only when more than two units apart
    //   (ObservedOrder); 1000 and 1001 are deliberately unordered.
    internal static class FrameSamples
    {
        internal const string Domain = "frames-domain";
        internal const string Execution = "execution-1";
        internal const string Activation = "activation-1";
        internal static readonly DateTimeOffset ImageUtc = new DateTimeOffset(2026, 10, 25, 9, 0, 0, TimeSpan.Zero);
        internal static readonly SessionRef Session = new SessionRef(Execution, "session-1", 1);

        internal static FrameBounds Bounds() { return new FrameBounds(64, 640, 480, TimeSpan.FromMilliseconds(100), 60); }

        internal static ExecutionBinding Binding() { return Binding("root-1", Execution, Activation); }

        internal static ExecutionBinding Binding(string root, string executionId, string activationId) { return new ExecutionBinding(new StorageRoot(root), executionId, activationId); }

        // [Constraint] a sampled frame: receipt is the local sample point; the image's own production time is a known
        //   tick with an observed UTC, or unknown when imageTick is null.
        internal static ObservationTime Sampled(long receiptTick, long? imageTick)
        {
            bool known = imageTick.HasValue;
            return new ObservationTime(Domain, known, known ? imageTick.Value : 0, receiptTick, known ? Disposition.Observed : Disposition.Unavailable,
                ImageUtc, ImageUtc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal static ObservationTime Point(long tick)
        {
            return new ObservationTime(Domain, true, tick, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal static FrameEvent Frame(long receiptTick) { return Frame(Execution, FrameEventKind.Frame, receiptTick, null, 10, 100, 100); }

        internal static FrameEvent Frame(string executionId, long receiptTick) { return Frame(executionId, FrameEventKind.Frame, receiptTick, null, 10, 100, 100); }

        internal static FrameEvent Held(long receiptTick, long imageTick) { return Frame(Execution, FrameEventKind.HeldFrame, receiptTick, imageTick, 10, 100, 100); }

        internal static FrameEvent Frame(string executionId, FrameEventKind kind, long receiptTick, long? imageTick, int bytes, int width, int height)
        {
            return Frame(executionId, kind, Sampled(receiptTick, imageTick), bytes, width, height);
        }

        internal static FrameEvent Frame(string executionId, FrameEventKind kind, ObservationTime source, int bytes, int width, int height)
        {
            ImmutableArray<byte> jpeg = bytes < 0 ? default(ImmutableArray<byte>) : ImmutableArray.Create(new byte[bytes]);
            return new FrameEvent(kind, executionId, Session, jpeg, width, height, source, null, null);
        }

        internal static FrameEvent Degradation(FrameLoss loss, long notifiedTick, string stage) { return Degradation(Execution, loss, notifiedTick, stage); }

        internal static FrameEvent Degradation(string executionId, FrameLoss loss, long notifiedTick, string stage)
        {
            return new FrameEvent(FrameEventKind.Degradation, executionId, Session, default(ImmutableArray<byte>), 0, 0, Point(notifiedTick), stage, loss);
        }

        // [Constraint] a provider report of `count` lost frames whose complete source extent is first..last.
        internal static FrameLoss Reported(long count, long first, long last)
        {
            return new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, count, true, 1, 0, count, true,
                Point(first), Point(last), null, null, 0);
        }

        // [Constraint] a report with a partially known extent: sources given but SourceComplete false.
        internal static FrameLoss PartlyReported(long count, long first, long last)
        {
            return new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, count, true, 1, 0, 1, false,
                Point(first), Point(last), null, null, 0);
        }

        // [Constraint] a report with no count and no source.
        internal static FrameLoss Countless()
        {
            return new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, 0, false, 1, 1, 0, false,
                null, null, null, null, 0);
        }

        internal static StartFramesRequest Start(TimeProvider clock) { return Start(clock, Binding(), Bounds()); }

        internal static StartFramesRequest Start(TimeProvider clock, ExecutionBinding binding, FrameBounds bounds)
        {
            return new StartFramesRequest(binding, bounds, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30)));
        }

        internal static RetireFramesRequest Retire(long cutoffTick) { return new RetireFramesRequest(Binding(), Point(cutoffTick)); }

        // [Constraint] every field of a summary as one comparable line, for equality across retries.
        internal static string Describe(FrameLoss loss)
        {
            var text = new StringBuilder();
            text.Append(loss.Stage).Append('|').Append(loss.Group).Append('|').Append((int)loss.Reasons).Append('|')
                .Append(loss.KnownCount.ToString(CultureInfo.InvariantCulture)).Append('|').Append(loss.CountComplete).Append('|')
                .Append(loss.Reports.ToString(CultureInfo.InvariantCulture)).Append('|').Append(loss.UnknownCountReports.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(loss.KnownSourceCount.ToString(CultureInfo.InvariantCulture)).Append('|').Append(loss.SourceComplete).Append('|')
                .Append(Tick(loss.FirstSource)).Append('|').Append(Tick(loss.LastSource)).Append('|')
                .Append(Tick(loss.FirstReceipt)).Append('|').Append(Tick(loss.LastReceipt)).Append('|')
                .Append(loss.OmittedStageBytes.ToString(CultureInfo.InvariantCulture));
            return text.ToString();
        }

        internal static string Describe(ImmutableArray<FrameLoss> losses)
        {
            if (losses.IsDefault) return "default";
            var text = new StringBuilder();
            foreach (FrameLoss loss in losses) text.Append(Describe(loss)).Append(';');
            return text.ToString();
        }

        private static string Tick(ObservationTime time)
        {
            return time == null ? "-" : time.SourceTick.ToString(CultureInfo.InvariantCulture) + "/" + time.ReceiptTick.ToString(CultureInfo.InvariantCulture);
        }
    }
}
