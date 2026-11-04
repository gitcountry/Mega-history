//◆ Scripts the two read-only ports this observer receives, in one ordered call log.
//◆ Best-known arts: recording test double; port answers paired with their producer's own faults.
//◇ Minimal sufficiency: one log and one answer per port; the ordering claim spans both, so they share a double.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Observes_LiveRelease
{
    //◆ Scripted ports, not the real Record or host: no file exclusion, digest, process or clock is established
    //◆ here, so no case below claims native release. The reads this owner may take are answered and recorded in
    //◆ order; every other member of either port throws, so an unexpected read, write or clock call fails loudly.
    //◆ The bound handoff is handed back only with WriterExcluded, as the origin probe does: a handoff accepted in
    //◆ the record is not readable release evidence while a writer still holds the source.
    //◆ The case owns coherence of the values it scripts; this double judges none of them.
    internal sealed class ScriptedReleasePorts : IRecordRead, IHostObservation
    {
        internal ScriptedReleasePorts()
        {
            SourceStatus = RecordReadStatus.Read;
            ReleaseStatus = ReleaseReadStatus.Busy;
            ActivationStatus = RecordReadStatus.NoActivation;
            HostStatus = ReadingStatus.Found;
            Standings = ImmutableArray<ProcessStanding>.Empty;
        }

        //◆ Port calls in the order they arrived: "sources", "host", "release", "activation".
        internal List<string> Calls { get; } = new List<string>();
        internal List<StorageRoot> ReadRoots { get; } = new List<StorageRoot>();
        internal List<RecordPrefix> RereadExtents { get; } = new List<RecordPrefix>();
        internal List<ExecutionBinding> RereadBindings { get; } = new List<ExecutionBinding>();
        internal List<ObserveProcessesRequest> HostRequests { get; } = new List<ObserveProcessesRequest>();
        internal List<MonotonicCut> Cuts { get; } = new List<MonotonicCut>();
        internal List<CancellationToken> Tokens { get; } = new List<CancellationToken>();

        internal RecordReadStatus SourceStatus { get; set; }
        internal RecordFault SourceFault { get; set; }
        internal RecordPrefix SourceCommands { get; set; }
        internal RecordPrefix SourceEvidence { get; set; }
        internal ReleaseReadStatus ReleaseStatus { get; set; }
        //◆ The handoff the origin's Commands actually holds, readable only once the writer is excluded.
        internal HandoffFact BoundHandoff { get; set; }
        //◆ The extent the origin names when it no longer matches the supplied one.
        internal RecordPrefix MovedExtent { get; set; }
        internal RecordReadStatus ActivationStatus { get; set; }
        internal ActivationSnapshot Activation { get; set; }
        internal ReadingStatus HostStatus { get; set; }
        internal ImmutableArray<ProcessStanding> Standings { get; set; }

        public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Record("sources", cut, cancellation);
            ReadRoots.Add(readRoot);
            return new SourceRead(SourceStatus, SourceFault, SourceCommands, SourceEvidence, null, null);
        }

        public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Record("activation", cut, cancellation);
            ReadRoots.Add(readRoot);
            return new ActivationRead(ActivationStatus, RecordFault.None, Activation, SourceCommands);
        }

        //◆ Faults follow the origin probe's own pairing: an excluded writer with no bound handoff is
        //◆ PrerequisiteMissing, a moved or copied extent is a refused ForeignBinding, and Busy carries Busy.
        public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands, MonotonicCut cut,
            CancellationToken cancellation)
        {
            Record("release", cut, cancellation);
            RereadBindings.Add(binding);
            RereadExtents.Add(commands);
            if (ReleaseStatus == ReleaseReadStatus.WriterExcluded)
                return new ReleaseRead(ReleaseReadStatus.WriterExcluded,
                    BoundHandoff == null ? RecordFault.PrerequisiteMissing : RecordFault.None, BoundHandoff,
                    commands);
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
