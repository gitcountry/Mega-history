//◆ Scope: The two append streams, their authenticated prefixes and truthful write or close answers.
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public enum RecordStream { Commands, Evidence }

    public enum FactWriteStatus { Committed, Existing, Conflict, Refused, Uncertain, Unavailable, Expired, Cancelled }

    public enum RecordFault { None,
            Invalid,
            ForeignBinding,
            IncompleteTail,
            Corrupt,
            Busy,
            Closed,
            PrerequisiteMissing,
            Capacity,
            IoFailure,
            Missing,
            Unestablished }

    public enum RecordOpenPurpose { Live, Recovery }

    public enum RecordOpenStatus { Opened, Busy, Refused, Unavailable, Expired, Cancelled }

    public enum RecordReadStatus { Read,
            End,
            NoActivation,
            Absent,
            Incomplete,
            Changed,
            Refused,
            Unavailable,
            Expired,
            Cancelled }

    public sealed class RecordPrefix
    {
        public RecordPrefix(
            ExecutionBinding binding,
            RecordStream stream,
            string sourceId,
            long end,
            long lastSequence,
            string chainDigest)
        {
            Binding = binding;
            Stream = stream;
            SourceId = sourceId;
            End = end;
            LastSequence = lastSequence;
            ChainDigest = chainDigest;
        }
        public ExecutionBinding Binding { get; }
        public RecordStream Stream { get; }
        public string SourceId { get; }
        public long End { get; }
        public long LastSequence { get; }
        public string ChainDigest { get; }
    }

    public sealed class FactWriteAnswer
    {
        public FactWriteAnswer(
            FactWriteStatus status,
            RecordFault fault,
            RecordPrefix prefix,
            TerminalSnapshot terminal = null)
        {
            Status = status;
            Fault = fault;
            Prefix = prefix;
            Terminal = terminal;
        }
        public FactWriteStatus Status { get; }
        public RecordFault Fault { get; }
        public RecordPrefix Prefix { get; }
        //◆ BoundInference:
        //◆   From:       Terminal on a Committed or Existing lifecycle write, live or recovered.
        //◆   Warrants:   The course's first latched terminal, durable at this answer and possibly proposed by an
        //◆               earlier write rather than this one. Null there means none is latched.
        //◆   LeavesOpen: The latch behind any other answer or write kind. Those carry none.
        public TerminalSnapshot Terminal { get; }
    }

    public sealed class RecordOpenAnswer
    {
        public RecordOpenAnswer(
            RecordOpenStatus status,
            RecordFault fault,
            ActivationSnapshot activation,
            RecordPrefix commands,
            RecordPrefix evidence,
            bool unsupportedFormat = false)
        {
            Status = status;
            Fault = fault;
            Activation = activation;
            Commands = commands;
            Evidence = evidence;
            UnsupportedFormat = unsupportedFormat;
        }
        public RecordOpenStatus Status { get; }
        public RecordFault Fault { get; }
        public ActivationSnapshot Activation { get; }
        public RecordPrefix Commands { get; }
        public RecordPrefix Evidence { get; }
        //◆ BoundInference:
        //◆   From:       UnsupportedFormat on Open.
        //◆   Warrants:   The authenticated head names this record family at a version this build does not support.
        //◆               The refusal reads no row, appends nothing, rewrites nothing and releases the acquired
        //◆               exclusion. It is not damage to an otherwise supported frame.
        public bool UnsupportedFormat { get; }
    }

    public sealed class RecordCloseAnswer
    {
        public RecordCloseAnswer(
            bool commandsClosed,
            bool evidenceClosed,
            RecordFault fault)
        {
            CommandsClosed = commandsClosed;
            EvidenceClosed = evidenceClosed;
            Fault = fault;
        }
        public bool CommandsClosed { get; }
        public bool EvidenceClosed { get; }
        public RecordFault Fault { get; }
    }

    public sealed class RecordingClosure
    {
        public RecordingClosure(
            string identity,
            TerminalBasis terminal,
            ObservationTime observed)
        {
            Identity = identity;
            Terminal = terminal;
            Observed = observed;
        }
        public string Identity { get; }
        public TerminalBasis Terminal { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class HandoffFact
    {
        public HandoffFact(
            string identity,
            TerminalBasis terminal,
            ObservedEffect foregroundCleanup,
            TerminalDeliveryStanding delivery,
            CaptureClosure capture,
            RecordPrefix evidence,
            RecordFault evidenceFault,
            ParticipantIdentity host,
            ObservationTime observed)
        {
            Identity = identity;
            Terminal = terminal;
            ForegroundCleanup = foregroundCleanup;
            Delivery = delivery;
            Capture = capture;
            Evidence = evidence;
            EvidenceFault = evidenceFault;
            Host = host;
            Observed = observed;
        }
        public string Identity { get; }
        public TerminalBasis Terminal { get; }
        public ObservedEffect ForegroundCleanup { get; }
        public TerminalDeliveryStanding Delivery { get; }
        public CaptureClosure Capture { get; }
        public RecordPrefix Evidence { get; }
        public RecordFault EvidenceFault { get; }
        public ParticipantIdentity Host { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class FinalizedFact
    {
        public FinalizedFact(
            string identity,
            TerminalBasis terminal,
            RecordPrefix evidence,
            EvidenceCompleteness completeness,
            ObservedEffect remainingCleanup,
            ObservationTime observed)
        {
            Identity = identity;
            Terminal = terminal;
            Evidence = evidence;
            Completeness = completeness;
            RemainingCleanup = remainingCleanup;
            Observed = observed;
        }
        public string Identity { get; }
        public TerminalBasis Terminal { get; }
        public RecordPrefix Evidence { get; }
        public EvidenceCompleteness Completeness { get; }
        public ObservedEffect RemainingCleanup { get; }
        public ObservationTime Observed { get; }
    }

    public enum PublicationScope { Local, Configured }
    public enum PublicationStanding { Verified, Pending, Failed, Unknown }

    public sealed class PublicationFact
    {
        public PublicationFact(
            string identity,
            RecordPrefix commands,
            RecordPrefix evidence,
            PublicationScope scope,
            string destination,
            PublicationStanding standing,
            string reason,
            ObservationTime observed)
        {
            Identity = identity;
            Commands = commands;
            Evidence = evidence;
            Scope = scope;
            Destination = destination;
            Standing = standing;
            Reason = reason;
            Observed = observed;
        }
        public string Identity { get; }
        public RecordPrefix Commands { get; }
        public RecordPrefix Evidence { get; }
        public PublicationScope Scope { get; }
        public string Destination { get; }
        public PublicationStanding Standing { get; }
        public string Reason { get; }
        public ObservationTime Observed { get; }
    }
}
