//◆ Scope: Carries observed source and writer-exclusion standings, typed rows and pages, and reader-close answers.
using System.Collections.Immutable;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public enum ReaderCloseStatus { Retired, Owed, Expired, Cancelled }

    public sealed class ReaderCloseAnswer
    {
        public ReaderCloseAnswer(
            ReaderCloseStatus status,
            RecordFault fault)
        {
            Status = status;
            Fault = fault;
        }
        public ReaderCloseStatus Status { get; }
        public RecordFault Fault { get; }
    }

    public enum ReleaseReadStatus { WriterExcluded, Busy, Unavailable, Refused, Expired, Cancelled }

    public sealed class ReleaseRead
    {
        public ReleaseRead(ReleaseReadStatus status, RecordFault fault, HandoffFact handoff, RecordPrefix commands,
            TerminalSnapshot acceptedTerminal = null)
        { Status = status; Fault = fault; Handoff = handoff; Commands = commands; AcceptedTerminal = acceptedTerminal; }
        public ReleaseReadStatus Status { get; }
        public RecordFault Fault { get; }
        public HandoffFact Handoff { get; }
        public RecordPrefix Commands { get; }
        //◆ BoundInference:
        //◆   From:       AcceptedTerminal on WriterExcluded.
        //◆   Warrants:   The first terminal proposal in that exclusive Commands extent, the one the first-terminal
        //◆               rule latches, read apart from any handoff. Null there means the extent holds none.
        //◆   LeavesOpen: Every other status, which carries none.
        public TerminalSnapshot AcceptedTerminal { get; }
    }

    public sealed class SourceRead
    {
        public SourceRead(RecordReadStatus status, RecordFault fault, RecordPrefix commands, RecordPrefix evidence,
            FinalizedFact finalized, RecordPrefix finalizedCommands, ReaderCloseAnswer close = null)
        { Status = status; Fault = fault; Commands = commands; Evidence = evidence;
          Finalized = finalized; FinalizedCommands = finalizedCommands; Close = close; }
        public RecordReadStatus Status { get; }
        public RecordFault Fault { get; }
        public RecordPrefix Commands { get; }
        public RecordPrefix Evidence { get; }
        public FinalizedFact Finalized { get; }
        public RecordPrefix FinalizedCommands { get; }
        public ReaderCloseAnswer Close { get; }
    }

    public enum CommandFactKind { Activation,
            Admission,
            Issuance,
            Result,
            Uncertainty,
            Lifecycle,
            RecordingClosed,
            Handoff,
            //◆ Invariant:    The reserved format slot remains empty so later kinds keep their codes.
            TailRepair,
            Finalized,
            Publication }

    public sealed class RecordedCommand
    {
        public RecordedCommand(
            long sequence,
            CommandFactKind kind,
            ActivationSnapshot activation,
            CommandFact command,
            LifecycleFact lifecycle,
            TerminalSnapshot terminal,
            RecordingClosure recordingClosed,
            HandoffFact handoff,
            FinalizedFact finalized,
            PublicationFact publication,
            InputAbsence inputAbsence)
        {
            Sequence = sequence;
            Kind = kind;
            Activation = activation;
            Command = command;
            Lifecycle = lifecycle;
            Terminal = terminal;
            RecordingClosed = recordingClosed;
            Handoff = handoff;
            Finalized = finalized;
            Publication = publication;
            InputAbsence = inputAbsence;
        }
        public long Sequence { get; }
        public CommandFactKind Kind { get; }
        public ActivationSnapshot Activation { get; }
        public CommandFact Command { get; }
        public LifecycleFact Lifecycle { get; }
        public TerminalSnapshot Terminal { get; }
        public RecordingClosure RecordingClosed { get; }
        public HandoffFact Handoff { get; }
        public FinalizedFact Finalized { get; }
        public PublicationFact Publication { get; }
        //◆ Invariant:    Always null. An input absence is an Evidence fact, written and read as
        //◆               EvidenceFactKind.InputAbsence; no Commands row kind carries one.
        public InputAbsence InputAbsence { get; }
    }

    public sealed class RecordedEvidence
    {
        public RecordedEvidence(
            long sequence,
            EvidenceFactKind kind,
            CaptureClosure captureClosed,
            WindowFact window,
            StillFact still,
            ResourceSample resourceSample,
            GapFact gap,
            VideoJob job,
            JobProgress jobProgress,
            QualifiedArtifact artifact,
            InputAbsence inputAbsence,
            UnassignedDiagnostics sessionDiagnostics = null)
        {
            Sequence = sequence;
            Kind = kind;
            CaptureClosed = captureClosed;
            Window = window;
            Still = still;
            ResourceSample = resourceSample;
            Gap = gap;
            Job = job;
            JobProgress = jobProgress;
            Artifact = artifact;
            InputAbsence = inputAbsence;
            SessionDiagnostics = sessionDiagnostics;
        }
        public long Sequence { get; }
        public EvidenceFactKind Kind { get; }
        public CaptureClosure CaptureClosed { get; }
        public WindowFact Window { get; }
        public StillFact Still { get; }
        public ResourceSample ResourceSample { get; }
        public GapFact Gap { get; }
        public VideoJob Job { get; }
        public JobProgress JobProgress { get; }
        public QualifiedArtifact Artifact { get; }
        public InputAbsence InputAbsence { get; }
        public UnassignedDiagnostics SessionDiagnostics { get; }
    }

    public sealed class CommandPage
    {
        public CommandPage(
            RecordReadStatus status,
            RecordFault fault,
            RecordPrefix prefix,
            long nextSequence,
            ImmutableArray<RecordedCommand> facts)
        {
            Status = status;
            Fault = fault;
            Prefix = prefix;
            NextSequence = nextSequence;
            Facts = facts;
        }
        public RecordReadStatus Status { get; }
        public RecordFault Fault { get; }
        public RecordPrefix Prefix { get; }
        public long NextSequence { get; }
        public ImmutableArray<RecordedCommand> Facts { get; }
    }

    public sealed class EvidencePage
    {
        public EvidencePage(
            RecordReadStatus status,
            RecordFault fault,
            RecordPrefix prefix,
            long nextSequence,
            ImmutableArray<RecordedEvidence> facts)
        {
            Status = status;
            Fault = fault;
            Prefix = prefix;
            NextSequence = nextSequence;
            Facts = facts;
        }
        public RecordReadStatus Status { get; }
        public RecordFault Fault { get; }
        public RecordPrefix Prefix { get; }
        public long NextSequence { get; }
        public ImmutableArray<RecordedEvidence> Facts { get; }
    }

    public sealed class ActivationRead
    {
        public ActivationRead(
            RecordReadStatus status,
            RecordFault fault,
            ActivationSnapshot activation,
            RecordPrefix commands,
            bool unsupportedFormat = false,
            TerminalSnapshot acceptedTerminal = null)
        {
            Status = status;
            Fault = fault;
            Activation = activation;
            Commands = commands;
            UnsupportedFormat = unsupportedFormat;
            AcceptedTerminal = acceptedTerminal;
        }
        public RecordReadStatus Status { get; }
        public RecordFault Fault { get; }
        public ActivationSnapshot Activation { get; }
        public RecordPrefix Commands { get; }
        //◆ BoundInference:
        //◆   From:       UnsupportedFormat.
        //◆   Warrants:   The intact head names a recognized Record family at an unsupported version.
        public bool UnsupportedFormat { get; }
        //◆ BoundInference:
        //◆   From:       AcceptedTerminal on Read.
        //◆   Warrants:   The first terminal proposal in the authenticated Commands extent, the one the first-terminal
        //◆               rule latches, read apart from any handoff. Null there means the extent holds none.
        //◆   LeavesOpen: Every other status, which carries none.
        public TerminalSnapshot AcceptedTerminal { get; }
    }
}
