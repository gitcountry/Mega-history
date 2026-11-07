//◆ Private frame extents, authentication outcomes and decoded payload answers of the two record streams.
using System.Collections.Immutable;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    //◆ Frame: one complete authenticated frame. End: no bytes remain. Incomplete: fewer bytes than the frame the
    //◆  head declares, so an append did not finish. Corrupt: the declared bytes are all present but their framing or
    //◆  chain digest does not hold, which is committed damage and never a repairable tail.
    internal enum FrameScanOutcome { Frame, End, Incomplete, Corrupt }

    //◆ The canonical compatibility rule of the five frame formats this cut establishes, each stated in its own
    //◆  stream's authenticated head. V7 is written for every new stream. V6, V5, V4 and V3 are read, and
    //◆  appended to in their own shape, so an existing stream's bytes and digest chain are never re-encoded.
    //◆  Only the gap family differs between V3 and V4, so a V3 gap retains no origin; V5 adds the command
    //◆  meaning's own single-observation rule and the read selection's own attribute name, and the wider codes
    //◆  those admit; V6 adds that selection's two probe texts, present only where its own kind is a text probe,
    //◆  and the probe, selector-count and replacing codes, which add no field; V7 adds the command meaning's own
    //◆  pattern vector, which marks by position which of a row's expected values were authored as patterns and
    //◆  is the one field that states its own length, because a recorded meaning holds nothing to derive it from.
    //◆ No older layout can hold the fields or the codes of a newer one -- a V5 stream's own kind bound stops at
    //◆  ChildElementCount, so a counted or probing row there is damage, and a V6 or earlier row carries no
    //◆  vector at all and therefore reads back all-literal from its own bytes -- and any other stated version
    //◆  establishes no format and is refused.
    //◇ Per stream, not per record, and internal: the two streams of one execution may differ, the shape decides how
    //◇ the rows it precedes are decoded, and no consumer outside this unit has any use for the number.
    internal enum RecordFormat { V3, V4, V5, V6, V7 }

    internal sealed class FrameHeadScan
    {
        internal FrameHeadScan(FrameScanOutcome outcome, int payloadLength, long sequence)
        { Outcome = outcome; PayloadLength = payloadLength; Sequence = sequence; }
        internal FrameScanOutcome Outcome { get; }
        internal int PayloadLength { get; }
        internal long Sequence { get; }
    }

    internal sealed class FrameScan
    {
        internal FrameScan(FrameScanOutcome outcome, long sequence, string chainDigest, string payloadDigest,
            ImmutableArray<byte> payload)
        {
            Outcome = outcome;
            Sequence = sequence;
            ChainDigest = chainDigest;
            PayloadDigest = payloadDigest;
            Payload = payload;
        }
        internal FrameScanOutcome Outcome { get; }
        internal long Sequence { get; }
        //◆ The chain through this frame and this frame's own payload identity; both null unless Outcome is Frame.
        internal string ChainDigest { get; }
        internal string PayloadDigest { get; }
        internal ImmutableArray<byte> Payload { get; }
    }

    internal sealed class BuiltFrame
    {
        internal BuiltFrame(ImmutableArray<byte> bytes, string chainDigest, string payloadDigest)
        { Bytes = bytes; ChainDigest = chainDigest; PayloadDigest = payloadDigest; }
        internal ImmutableArray<byte> Bytes { get; }
        internal string ChainDigest { get; }
        internal string PayloadDigest { get; }
    }

    //◆ The binding a stream's own first frame states. Valid is false for any payload this format does not establish;
    //◆  the caller compares the stated identity against the binding it asked for.
    internal sealed class StreamHeadDecode
    {
        internal StreamHeadDecode(bool valid, RecordFormat format, RecordStream stream, string rootIdentity,
            string executionId, string activationId, bool unsupportedFormat = false)
        {
            Valid = valid;
            Format = format;
            Stream = stream;
            RootIdentity = rootIdentity;
            ExecutionId = executionId;
            ActivationId = activationId;
            UnsupportedFormat = unsupportedFormat;
        }
        internal bool Valid { get; }
        //◆ The format this head states, meaningful only when Valid.
        internal RecordFormat Format { get; }
        internal RecordStream Stream { get; }
        internal string RootIdentity { get; }
        internal string ExecutionId { get; }
        internal string ActivationId { get; }
        internal bool UnsupportedFormat { get; }
    }

    //◆ What a row's fixed preamble states, read without decoding its body: its kind, the identity it is keyed by and
    //◆  the terminal it proposed. Valid is false for any payload this format does not establish.
    internal sealed class RowIdentityDecode
    {
        internal RowIdentityDecode(bool valid, CommandFactKind kind, string identity, TerminalSnapshot terminal)
        {
            Valid = valid;
            Kind = kind;
            Identity = identity;
            Terminal = terminal;
        }
        internal bool Valid { get; }
        internal CommandFactKind Kind { get; }
        internal string Identity { get; }
        internal TerminalSnapshot Terminal { get; }
    }

    //◆ The facts one forward pass decoded in full because an answer needs their bodies: the execution's activation,
    //◆  its bound handoff and its finalized fact. Every other row contributes its locator only, so a replay never
    //◆  materialises a result.
    //◆ FinalizedCommands is that walk's own extent immediately after the finalized frame, built while passing it.
    //◆  It is how a reader learns the stable finalized boundary without a second pass and without the operational
    //◆  Publication tail that may follow it; null whenever no finalized row was passed.
    //◆ Format is what this walk's own head frame stated, or what a new stream's appended head was written with. It
    //◆  is how a writer and a locator read learn their stream's shape without a second scan or a public field.
    internal sealed class ScanFacts
    {
        internal ScanFacts(RecordFormat format, ActivationSnapshot activation, HandoffFact handoff,
            FinalizedFact finalized, RecordPrefix finalizedCommands)
        {
            Format = format;
            Activation = activation;
            Handoff = handoff;
            Finalized = finalized;
            FinalizedCommands = finalizedCommands;
        }
        internal RecordFormat Format { get; }
        internal ActivationSnapshot Activation { get; }
        internal HandoffFact Handoff { get; }
        internal FinalizedFact Finalized { get; }
        internal RecordPrefix FinalizedCommands { get; }
    }

    internal sealed class RecordedCommandDecode
    {
        internal RecordedCommandDecode(bool valid, RecordedCommand fact)
        { Valid = valid; Fact = fact; }
        internal bool Valid { get; }
        internal RecordedCommand Fact { get; }
    }

    //◆ What an Evidence row's own preamble states: its family and the identity it is keyed by. Valid is false for a
    //◆  head frame, for a Commands payload and for an Evidence family this cut does not write, so a replay keys
    //◆  nothing it cannot decode. Evidence rows propose no terminal, so none is read here.
    internal sealed class EvidenceRowDecode
    {
        internal EvidenceRowDecode(bool valid, EvidenceFactKind kind, string identity)
        { Valid = valid; Kind = kind; Identity = identity; }
        internal bool Valid { get; }
        internal EvidenceFactKind Kind { get; }
        internal string Identity { get; }
    }

    internal sealed class RecordedEvidenceDecode
    {
        internal RecordedEvidenceDecode(bool valid, RecordedEvidence fact)
        { Valid = valid; Fact = fact; }
        internal bool Valid { get; }
        internal RecordedEvidence Fact { get; }
    }
}
