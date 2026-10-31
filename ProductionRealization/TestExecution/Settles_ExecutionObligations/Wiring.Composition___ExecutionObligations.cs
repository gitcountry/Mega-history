//◆ Compose foreground release/launch separately from actual background recovery and dispatch.
//◆ Best-known arts: composition root; least authority; independent execution and native lifetimes.
//◇ Minimal sufficiency: no catalog, grant, epoch, fake retained-graph quota or extra orchestration layer is configured.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionReview.Serves_ReviewReads;
namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public sealed class WorkerOptions
    {
        public WorkerOptions(
            StorageRoot root,
            string exclusionDirectory,
            TimeSpan launchBudget,
            int folderPageItems,
            TimeSpan idleBound,
            string publicationDestination,
            TimeProvider time)
        {
            Root = root;
            ExclusionDirectory = exclusionDirectory;
            LaunchBudget = launchBudget;
            FolderPageItems = folderPageItems;
            IdleBound = idleBound;
            PublicationDestination = publicationDestination;
            Time = time;
        }
        public StorageRoot Root { get; }
        public string ExclusionDirectory { get; }
        public TimeSpan LaunchBudget { get; }
        public int FolderPageItems { get; }
        public TimeSpan IdleBound { get; }
        public string PublicationDestination { get; }
        public TimeProvider Time { get; }
    }
    public sealed class LiveObligationsOffer
    {
        public LiveObligationsOffer(ILiveHandoff handoff, IWorkKick kick, IKickRetirement kickRetirement)
        { Handoff = handoff; Kick = kick; KickRetirement = kickRetirement; }
        public ILiveHandoff Handoff { get; }
        public IWorkKick Kick { get; }
        public IKickRetirement KickRetirement { get; }
    }
    public sealed class WorkerObligationsOffer
    {
        public WorkerObligationsOffer(IRecovery recovery, IWorkDispatch dispatch)
        { Recovery = recovery; Dispatch = dispatch; }
        public IRecovery Recovery { get; }
        public IWorkDispatch Dispatch { get; }
    }
    public static class ExecutionObligationsBox
    {
        public static LiveObligationsOffer CreateLive(WorkerOptions options, IRecordRead read,
            IHostObservation observation, IIndependentLaunch launch)
        { throw new System.NotImplementedException(); }
        public static WorkerObligationsOffer CreateWorker(WorkerOptions options, IRecordCourseFactory courses,
            IRecordRead read, IExecutionOutcomeRules outcomes, IWindowUnion union, ITemporaryFrameCleanup cleanup,
            IVideoProcessing video, IVideoRetirement videoRetirement, IRepresentationQualification qualifier,
            IQualificationRetirement qualificationRetirement, IEvidenceCompleteness completeness,
            IOwnedProcessControl processes, IOwnedProcessRead processRead, IHostObservation observation)
        { throw new System.NotImplementedException(); }
    }
}
