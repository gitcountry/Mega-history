//◆ Bounded typed pages of one fixed source prefix; visibility is not a prior durable acknowledgement.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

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
        public ReleaseRead(ReleaseReadStatus status, RecordFault fault, HandoffFact handoff, RecordPrefix commands)
        { Status = status; Fault = fault; Handoff = handoff; Commands = commands; }
        public ReleaseReadStatus Status { get; }
        public RecordFault Fault { get; }
        public HandoffFact Handoff { get; }
        public RecordPrefix Commands { get; }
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
            TailRepair,
            Finalized,
            Publication,
            InputAbsence }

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
            TailRepairFact tailRepair,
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
            TailRepair = tailRepair;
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
        public TailRepairFact TailRepair { get; }
        public FinalizedFact Finalized { get; }
        public PublicationFact Publication { get; }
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
            TailRepairFact tailRepair,
            //◆ Trailing and optional so every existing positional caller, in and out of this owner, keeps
            //◆  compiling unchanged; no adapter or second constructor was added for it.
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
            TailRepair = tailRepair;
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
        public TailRepairFact TailRepair { get; }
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
            bool unsupportedFormat = false)
        {
            Status = status;
            Fault = fault;
            Activation = activation;
            Commands = commands;
            UnsupportedFormat = unsupportedFormat;
        }
        public RecordReadStatus Status { get; }
        public RecordFault Fault { get; }
        public ActivationSnapshot Activation { get; }
        public RecordPrefix Commands { get; }
        //◆ True only when the intact stream head names a recognized Record format family at an unsupported version.
        public bool UnsupportedFormat { get; }
    }
}
