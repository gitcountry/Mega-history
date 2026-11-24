//◆ Scope: Private frame extents, authentication outcomes and decoded payload answers of the two record streams.
using System.Collections.Immutable;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord
{
    //◆ BoundInference:
    //◆   From:       Frame, End, Incomplete and Corrupt.
    //◆   Warrants:   Frame is complete and authenticated. End has no remaining bytes. Incomplete is short of the frame
    //◆               extent. Corrupt fails framing or authentication.
    //◆               A corrupt frame grants no repair authority.
    internal enum FrameScanOutcome { Frame, End, Incomplete, Corrupt }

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

    //◆ BoundInference:
    //◆   From:       A built frame.
    //◆   Warrants:   Its bytes are the complete frame to append and its chain digest continues the stream's chain.
    //◆   LeavesOpen: The payload's own canonical identity, which the appending owner takes from
    //◆               RecordFraming.PayloadDigest where it keys a row or a source.
    internal sealed class BuiltFrame
    {
        internal BuiltFrame(ImmutableArray<byte> bytes, string chainDigest)
        { Bytes = bytes; ChainDigest = chainDigest; }
        internal ImmutableArray<byte> Bytes { get; }
        internal string ChainDigest { get; }
    }

    //◆ BoundInference:
    //◆   From:       A valid decoded head.
    //◆   Warrants:   It states the supported format and its own binding. The caller compares the binding to the
    //◆               requested one.
    //◆   LeavesOpen: UnsupportedFormat, which distinguishes a recognized Record family at an unsupported version
    //◆               from bytes that are not a head at all.
    internal sealed class StreamHeadDecode
    {
        internal StreamHeadDecode(bool valid, RecordStream stream, string rootIdentity,
            string executionId, string activationId, bool unsupportedFormat = false)
        {
            Valid = valid;
            Stream = stream;
            RootIdentity = rootIdentity;
            ExecutionId = executionId;
            ActivationId = activationId;
            UnsupportedFormat = unsupportedFormat;
        }
        internal bool Valid { get; }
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
        internal ScanFacts(ActivationSnapshot activation, HandoffFact handoff,
            FinalizedFact finalized, RecordPrefix finalizedCommands, TerminalSnapshot acceptedTerminal)
        {
            Activation = activation;
            Handoff = handoff;
            Finalized = finalized;
            FinalizedCommands = finalizedCommands;
            AcceptedTerminal = acceptedTerminal;
        }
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
