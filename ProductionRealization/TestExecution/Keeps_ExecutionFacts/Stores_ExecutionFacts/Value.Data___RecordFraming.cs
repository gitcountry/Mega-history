//◆ Scope: Private frame extents, authentication outcomes and decoded payload answers of the two record streams.
using System.Collections.Immutable;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    //◆ BoundInference:
    //◆   From:       Frame, End, Incomplete and Corrupt.
    //◆   Warrants:   Frame is complete and authenticated. End has no remaining bytes. Incomplete is short of the frame
    //◆               extent. Corrupt fails framing or authentication.
    //◆               A corrupt frame grants no repair authority.
    internal enum FrameScanOutcome { Frame, End, Incomplete, Corrupt }

    //◆ Invariant:    Format belongs to the authenticated head of each stream. New streams write V8. V7 through V3 read
    //◆               and extend only in their stated shape, without re-encoding accepted bytes or their chain.
    //◆ Invariant:    V3 gaps carry no origin. V4 adds origin. V5 adds single observation, attribute name and the
    //◆               associated codes. V6 adds conditional probe texts and the probe, selector-count and replacement
    //◆               codes. V7 adds the length-framed expected pattern vector. V8 adds the disabled-state code, the
    //◆               key element text of a table row, an activation's declared-request presence byte and the
    //◆               status-check intent code.
    //◆ Invariant:    A field or code beyond the stated layout is damage. V6 and earlier carry no pattern vector and
    //◆               read as all-literal. Unknown versions are refused.
    internal enum RecordFormat { V3, V4, V5, V6, V7, V8 }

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
        //◆ Invariant:    Frame alone establishes both the chain digest and payload identity.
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

    //◆ BoundInference:
    //◆   From:       A valid decoded head.
    //◆   Warrants:   It states its own binding. The caller compares it to the requested binding.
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
        internal RecordFormat Format { get; }
        internal RecordStream Stream { get; }
        internal string RootIdentity { get; }
        internal string ExecutionId { get; }
        internal string ActivationId { get; }
        internal bool UnsupportedFormat { get; }
    }

    //◆ BoundInference:
    //◆   From:       A valid Commands preamble.
    //◆   Warrants:   It identifies the row kind, key and proposed terminal without decoding the rest of the body.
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

    //◆ Invariant:    A forward walk decodes activation, handoff and finalized facts and keeps locators for other rows.
    //◆               FinalizedCommands is the post-finalized extent with no operational tail. No passed finalized row
    //◆               leaves that extent null. AcceptedTerminal is the first row-stated terminal, the one the
    //◆               first-terminal rule latches.
    internal sealed class ScanFacts
    {
        internal ScanFacts(RecordFormat format, ActivationSnapshot activation, HandoffFact handoff,
            FinalizedFact finalized, RecordPrefix finalizedCommands, TerminalSnapshot acceptedTerminal)
        {
            Format = format;
            Activation = activation;
            Handoff = handoff;
            Finalized = finalized;
            FinalizedCommands = finalizedCommands;
            AcceptedTerminal = acceptedTerminal;
        }
        internal RecordFormat Format { get; }
        internal ActivationSnapshot Activation { get; }
        internal HandoffFact Handoff { get; }
        internal FinalizedFact Finalized { get; }
        internal RecordPrefix FinalizedCommands { get; }
        internal TerminalSnapshot AcceptedTerminal { get; }
    }

    internal sealed class RecordedCommandDecode
    {
        internal RecordedCommandDecode(bool valid, RecordedCommand fact)
        { Valid = valid; Fact = fact; }
        internal bool Valid { get; }
        internal RecordedCommand Fact { get; }
    }

    //◆ BoundInference:
    //◆   From:       A valid Evidence preamble.
    //◆   Warrants:   It establishes a supported family and row key.
    //◆               It is never a head frame, a Commands payload or a proposed terminal.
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
