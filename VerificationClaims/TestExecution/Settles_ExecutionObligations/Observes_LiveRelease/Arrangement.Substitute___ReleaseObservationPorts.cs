//◆ Scope: Scripts the two read-only ports this observer receives, in one ordered call log.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Observes_LiveRelease
{
    //◆ Scope:
    //◆   Covers:     Script the observer's permitted reads with an ordered log. Fail on any other read, write or clock
    //◆               call.
    //◆   Excludes:   Actual Record bytes, file exclusion, digest, process and clock observations. The case is
    //◆               responsible for coherent scripted values.
    //◆ Invariant:    The double returns the accepted bound handoff only with WriterExcluded, matching the origin
    //◆               probe's readability rule. The scripted accepted terminal rides the activation read and the
    //◆               WriterExcluded reread, as the Record names it on both.
    internal sealed class ScriptedReleasePorts : IRecordRead, IHostObservation
    {
        internal ScriptedReleasePorts()
        {
            ReleaseStatus = ReleaseReadStatus.Busy;
            ActivationStatus = RecordReadStatus.NoActivation;
            HostStatus = ReadingStatus.Found;
            Standings = ImmutableArray<ProcessStanding>.Empty;
        }

        internal List<string> Calls { get; } = new List<string>();
        internal List<StorageRoot> ReadRoots { get; } = new List<StorageRoot>();
        internal List<RecordPrefix> RereadExtents { get; } = new List<RecordPrefix>();
        internal List<ExecutionBinding> RereadBindings { get; } = new List<ExecutionBinding>();
        internal List<ObserveProcessesRequest> HostRequests { get; } = new List<ObserveProcessesRequest>();
        internal List<MonotonicCut> Cuts { get; } = new List<MonotonicCut>();
        internal List<CancellationToken> Tokens { get; } = new List<CancellationToken>();

        internal RecordPrefix SourceCommands { get; set; }
        internal ReleaseReadStatus ReleaseStatus { get; set; }
        internal HandoffFact BoundHandoff { get; set; }
        internal RecordPrefix MovedExtent { get; set; }
        internal RecordReadStatus ActivationStatus { get; set; }
        internal RecordFault ActivationFault { get; set; }
        internal ActivationSnapshot Activation { get; set; }
        internal TerminalSnapshot AcceptedTerminal { get; set; }
        internal ReadingStatus HostStatus { get; set; }
        internal ImmutableArray<ProcessStanding> Standings { get; set; }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the known Commands prefix beside an expired combined read.
        //◇   Because:    The separate Evidence read can consume the remaining cut after Commands was verified.
        public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Record("sources", cut, cancellation);
            ReadRoots.Add(readRoot);
            return new SourceRead(RecordReadStatus.Expired, RecordFault.None, SourceCommands, null, null, null);
        }

        public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Record("activation", cut, cancellation);
            ReadRoots.Add(readRoot);
            return new ActivationRead(ActivationStatus, ActivationFault, Activation, SourceCommands,
                acceptedTerminal: AcceptedTerminal);
        }

        //◆ Invariant:    Match the origin probe's fault pairing: WriterExcluded without a bound handoff gives
        //◆               PrerequisiteMissing, moved or copied extent gives ForeignBinding, and Busy carries Busy.
        public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Record("release", cut, cancellation);
            RereadBindings.Add(binding);
            RereadExtents.Add(commands);
            if (ReleaseStatus == ReleaseReadStatus.WriterExcluded)
                return new ReleaseRead(ReleaseReadStatus.WriterExcluded,
                    BoundHandoff == null ? RecordFault.PrerequisiteMissing : RecordFault.None, BoundHandoff,
                    commands, AcceptedTerminal);
            if (ReleaseStatus == ReleaseReadStatus.Refused)
                return new ReleaseRead(ReleaseReadStatus.Refused, RecordFault.ForeignBinding, null, MovedExtent);
            return new ReleaseRead(ReleaseStatus,
                ReleaseStatus == ReleaseReadStatus.Busy ? RecordFault.Busy : RecordFault.Unestablished, null, null);
        }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
            CancellationToken cancellation)
        {
            Record("host", request == null ? default(MonotonicCut) : request.Cut, cancellation);
            HostRequests.Add(request);
            return HostStatus == ReadingStatus.Found
                ? new ObserveProcessesResult(ReadingStatus.Found, Standings)
                : new ObserveProcessesResult(HostStatus, ImmutableArray<ProcessStanding>.Empty);
        }

        public string ExecutionFolderKey(string executionId)
        {
            throw new InvalidOperationException("the release observer addresses its exact activation, never a key");
        }

        public ActivationRead DiscoverFirstActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotSupportedException("this arrangement does not dispatch recovery"); }

        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        {
            throw new InvalidOperationException("the release observer addresses its exact activation, never a scan");
        }

        public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix,
            out ICommandFactReader reader, MonotonicCut cut, CancellationToken cancellation)
        {
            throw new InvalidOperationException("the release observer reads no Commands history");
        }

        public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix,
            out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close, MonotonicCut cut, CancellationToken cancellation)
        {
            fault = RecordFault.None;
            close = null;
            throw new InvalidOperationException("live release needs Commands, never Evidence or background video");
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("resource sampling belongs to the capture owner");
        }

        public ClockReading ReadClock()
        {
            throw new InvalidOperationException("release is observed from port answers, never from a clock reading");
        }

        private void Record(string call, MonotonicCut cut, CancellationToken cancellation)
        {
            Calls.Add(call);
            Cuts.Add(cut);
            Tokens.Add(cancellation);
        }
    }
}
