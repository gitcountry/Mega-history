// ◆ One settled history revision as readers see it.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public sealed class ExecutionSnapshot
    {
        public ExecutionSnapshot(ActivationSnapshot activation, long revision, ImmutableArray<CommandFact> commands, ImmutableArray<LifecycleFact> events, TerminalSnapshot terminal, CommandRecordingClosure recordingClosure)
        { Activation = activation; Revision = revision; Commands = commands; Events = events; Terminal = terminal; RecordingClosure = recordingClosure; }
        public ActivationSnapshot Activation { get; }
        public long Revision { get; }
        public ImmutableArray<CommandFact> Commands { get; }
        public ImmutableArray<LifecycleFact> Events { get; }
        public TerminalSnapshot Terminal { get; }
        // [Constraint] null while command recording is open.
        public CommandRecordingClosure RecordingClosure { get; }
    }

    public sealed class ReadExecutionRequest
    {
        public ReadExecutionRequest(ExecutionBinding binding, long expectedRevision, string expectedTerminalIdentity, MonotonicCut cut) { Binding = binding; ExpectedRevision = expectedRevision; ExpectedTerminalIdentity = expectedTerminalIdentity; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public long ExpectedRevision { get; }
        public string ExpectedTerminalIdentity { get; }
        public MonotonicCut Cut { get; }
    }

    public enum ReadExecutionStatus { Found, Absent, Changing, Unavailable, Refused, Expired, Cancelled }
    public enum ReadUnavailableReason { None, Storage, ExpectedRecordMissing }

    public sealed class ReadExecutionResult
    {
        public ReadExecutionResult(ReadExecutionStatus status, ExecutionSnapshot snapshot, ReadUnavailableReason unavailable, RefusalExplanation refusal) { Status = status; Snapshot = snapshot; Unavailable = unavailable; Refusal = refusal; }
        public ReadExecutionStatus Status { get; }
        public ExecutionSnapshot Snapshot { get; }
        public ReadUnavailableReason Unavailable { get; }
        public RefusalExplanation Refusal { get; }
    }
}
