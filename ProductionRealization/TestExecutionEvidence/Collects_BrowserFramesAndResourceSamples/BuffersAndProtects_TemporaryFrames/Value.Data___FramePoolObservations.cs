// ◆ The pool's constant-size observations: its Begin reading, a fixed loss or eviction envelope and a stored
//   frame's index.
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Begin's own TimeProvider reading in persisted units (ObservedDuration) with its precision. Domain is
    //   null until a valid offer of this execution names its producing clock (RuntimeHostComposition gives Capture and
    //   the frame producer one TimeProvider, and FrameOffer.Source binds its domain to that producing clock).
    //   Contradicted: a later valid offer named another domain, or a sample point observed Before this reading; the
    //   mapping is then never established again.
    internal sealed class BeginReading
    {
        internal BeginReading(long units, long precisionUnits, string domain, bool contradicted) { Units = units; PrecisionUnits = precisionUnits; Domain = domain; Contradicted = contradicted; }
        internal long Units { get; }
        internal long PrecisionUnits { get; }
        internal string Domain { get; }
        internal bool Contradicted { get; }
    }

    // [Constraint] One fixed fold of lost or evicted frames, never a list: saturating counts, the least and greatest
    //   represented sample point of the comparable contributions in the first contribution's domain, the receipt
    //   bracket of when the buffer observed them, and the greatest folded Sequence. SourceComplete stays true only
    //   while every contribution had a comparable sample point in that one domain.
    internal sealed class LossEnvelope
    {
        internal LossEnvelope(long count, bool countComplete, long reports, FrameLossReason reasons, long knownSourceCount, bool sourceComplete,
            ObservationTime firstSource, ObservationTime lastSource, ObservationTime firstReceipt, ObservationTime lastReceipt, long greatestSequence)
        { Count = count; CountComplete = countComplete; Reports = reports; Reasons = reasons; KnownSourceCount = knownSourceCount; SourceComplete = sourceComplete;
          FirstSource = firstSource; LastSource = lastSource; FirstReceipt = firstReceipt; LastReceipt = lastReceipt; GreatestSequence = greatestSequence; }
        internal long Count { get; }
        internal bool CountComplete { get; }
        internal long Reports { get; }
        internal FrameLossReason Reasons { get; }
        internal long KnownSourceCount { get; }
        internal bool SourceComplete { get; }
        internal ObservationTime FirstSource { get; }
        internal ObservationTime LastSource { get; }
        internal ObservationTime FirstReceipt { get; }
        internal ObservationTime LastReceipt { get; }
        internal long GreatestSequence { get; }
    }

    // [Constraint] a stored frame's index entry: everything a BufferedFrame carries except its bytes, which stay on the
    //   temporary disk until a read.
    internal sealed class StoredFrame
    {
        internal StoredFrame(string frameId, ObservedSession session, ContentBinding binding, ObservationTime source, bool held, long sequence) { FrameId = frameId; Session = session; Binding = binding; Source = source; Held = held; Sequence = sequence; }
        internal string FrameId { get; }
        internal ObservedSession Session { get; }
        internal ContentBinding Binding { get; }
        internal ObservationTime Source { get; }
        internal bool Held { get; }
        internal long Sequence { get; }
    }
}
