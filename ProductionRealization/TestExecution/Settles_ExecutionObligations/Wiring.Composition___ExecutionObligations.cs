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
            int folderPageItems,
            string publicationDestination,
            TimeProvider time)
        {
            Root = root;
            ExclusionDirectory = exclusionDirectory;
            FolderPageItems = folderPageItems;
            PublicationDestination = publicationDestination;
            Time = time;
        }
        public StorageRoot Root { get; }
        public string ExclusionDirectory { get; }
        public int FolderPageItems { get; }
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
        public WorkerObligationsOffer(IRecovery recovery, IWorkDispatch dispatch,
            IWorkDispatchRetirement dispatchRetirement)
        { Recovery = recovery; Dispatch = dispatch; DispatchRetirement = dispatchRetirement; }
        public IRecovery Recovery { get; }
        public IWorkDispatch Dispatch { get; }
        //◆ The dispatcher's own native exclusion retirement, separate from Recovery's course retirement: a
        //◆  process root that reaches the dispatcher must retire both, or its Run and Waiter handles outlive it.
        public IWorkDispatchRetirement DispatchRetirement { get; }
    }
    public static class ExecutionObligationsBox
    {
        //◆ The foreground offer: a read-only release observer and the one kick with its retirement. No recovery,
        //◆  dispatch, media or publication owner is constructed or reachable from here. Reads exactly the two
        //◆  inputs the kick needs, received directly rather than through WorkerOptions, which carries fields
        //◆  this offer has no use for.
        public static LiveObligationsOffer CreateLive(TimeSpan launchBudget, TimeProvider time, IRecordRead read,
            IHostObservation observation, IIndependentLaunch launch)
        {
            IWorkKick kick;
            IKickRetirement kickRetirement;
            Dispatches_OwedWork.UnitFactory.CreateKick(launch, launchBudget, time, out kick,
                out kickRetirement);
            return new LiveObligationsOffer(Observes_LiveRelease.UnitFactory.Create(read, observation), kick,
                kickRetirement);
        }
        //◆ The background offer: the real later-writer recovery and the real bounded dispatcher, over the
        //◆  same received root/time/bounds this box was given. Neither owner's native work starts here.
        public static WorkerObligationsOffer CreateWorker(WorkerOptions options, IRecordCourseFactory courses,
            IRecordRead read, IExecutionOutcomeRules outcomes, IWindowUnion union, ITemporaryFrameCleanup cleanup,
            IVideoProcessing video, IVideoRetirement videoRetirement, IRepresentationQualification qualifier,
            IQualificationRetirement qualificationRetirement, IEvidenceCompleteness completeness,
            IOwnedProcessRead processRead, IHostObservation observation)
        {
            IRecovery recovery = Reconciles_ExecutionsAsLaterWriter.UnitFactory.Create(options.Root, courses, read,
                outcomes, union, cleanup, video, videoRetirement, qualifier, qualificationRetirement, completeness,
                processRead, observation, options.PublicationDestination, options.Time);
            IWorkDispatch dispatch;
            IWorkDispatchRetirement dispatchRetirement;
            Dispatches_OwedWork.UnitFactory.CreateDispatch(options.Root, recovery, read,
                options.ExclusionDirectory, options.FolderPageItems, options.Time,
                out dispatch, out dispatchRetirement);
            return new WorkerObligationsOffer(recovery, dispatch, dispatchRetirement);
        }
    }
}
