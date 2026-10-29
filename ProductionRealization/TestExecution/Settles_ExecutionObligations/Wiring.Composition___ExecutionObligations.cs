// ◆ Box Settles_ExecutionObligations. Owns settling an execution's obligations after its terminal: the live release
//   conditions and the runner gate's settlement read, later-writer reconciliation, the caller-side kick with its own
//   retirement, and dispatch of owed work. Hides the reconciliation order and the two-lock dispatch protocol.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    // [Constraint] Changes for release or recovery rules or dispatch mechanics. Writes only through the records'
    //   owners; never encodes; does not decide when the live host releases (Controls_LiveExecution). Construction is
    //   inert.
    public sealed class ExecutionObligationsOptions
    {
        // [Constraint] The data root reaches dispatch through RunDispatchRequest and the worker launch terms, not
        //   through construction.
        public ExecutionObligationsOptions(WorkerLaunchTerms worker, string dispatchExclusionDirectory, TimeProvider time, ExecutionReadPageBudget readPageBudget, ExecutionReadWorkBudget readWorkBudget, SourceReadPageBudget inventoryPageBudget, SourceReadWorkBudget inventoryWorkBudget, PublicationReadWorkBudget publicationWorkBudget, int dispatchWindowItems, int activeBindingCapacity)
        { Worker = worker; DispatchExclusionDirectory = dispatchExclusionDirectory; Time = time; ReadPageBudget = readPageBudget; ReadWorkBudget = readWorkBudget; InventoryPageBudget = inventoryPageBudget; InventoryWorkBudget = inventoryWorkBudget; PublicationWorkBudget = publicationWorkBudget; DispatchWindowItems = dispatchWindowItems; ActiveBindingCapacity = activeBindingCapacity; }
        public WorkerLaunchTerms Worker { get; }
        public string DispatchExclusionDirectory { get; }
        public TimeProvider Time { get; }
        public ExecutionReadPageBudget ReadPageBudget { get; }
        public ExecutionReadWorkBudget ReadWorkBudget { get; }
        public SourceReadPageBudget InventoryPageBudget { get; }
        public SourceReadWorkBudget InventoryWorkBudget { get; }
        public PublicationReadWorkBudget PublicationWorkBudget { get; }
        // [Constraint] mandatory positive finite number of catalog items retained in one dispatcher window; no
        //   membership limit and no default shipping profile.
        public int DispatchWindowItems { get; }
        // [Constraint] mandatory positive finite capacity over this recovery owner's union of retained grant/scope,
        //   job continuation and frozen process-finding bindings, admitted before acquisition or new effects.
        public int ActiveBindingCapacity { get; }
    }

    // [Constraint] Kick goes to the live control and the operator entry; KickRetirement only to the entry that called
    //   the root; Dispatch only to the shared worker entry.
    public sealed class ExecutionObligationsOffer
    {
        public ExecutionObligationsOffer(ILiveHandoff handoff, IRecovery recovery, IWorkKick kick, IKickRetirement kickRetirement, IWorkDispatch dispatch) { Handoff = handoff; Recovery = recovery; Kick = kick; KickRetirement = kickRetirement; Dispatch = dispatch; }
        public ILiveHandoff Handoff { get; }
        public IRecovery Recovery { get; }
        public IWorkKick Kick { get; }
        public IKickRetirement KickRetirement { get; }
        public IWorkDispatch Dispatch { get; }
    }

    public static class ExecutionObligationsBox
    {
        public static ExecutionObligationsOffer Create(ExecutionObligationsOptions options, ExecutionRecordOffer record, SingleExecutionWriterOffer writer, EvidenceInventoryOffer evidence, IVideoProcessing video, SealedReviewBundlesOffer publication, ITemporaryFrameCleanup temporaryFrames, IOwnedProcessControl processes, IIndependentLaunch independentLaunch, Mega.TestExecution.Observes_HostMachine.IHostObservation observation)
        {
            TimeProvider time = options.Time;
            ILiveHandoff handoff = Binds_LiveHandoff.UnitFactory.Create(record.Read, writer.Read, evidence.Finalization, evidence.Read, observation, time, options.ReadPageBudget, options.ReadWorkBudget, options.InventoryPageBudget, options.InventoryWorkBudget);
            IRecovery reconcile = Reconciles_ExecutionsAsLaterWriter.UnitFactory.Create(
                writer.Authority, record.Recovery, record.Read,
                evidence.Intake, evidence.Jobs, evidence.Finalization, evidence.Read, video, publication.Publish, temporaryFrames, processes, observation, time, options.ReadPageBudget, options.ReadWorkBudget, options.InventoryPageBudget, options.InventoryWorkBudget, options.ActiveBindingCapacity);
            Dispatches_OwedWork.UnitFactory.Create(
                reconcile, record.Invocations, evidence.Read, publication.Read, independentLaunch,
                options.DispatchExclusionDirectory, options.Worker, time, options.InventoryPageBudget, options.InventoryWorkBudget, options.PublicationWorkBudget, options.DispatchWindowItems, out IWorkKick kick, out IKickRetirement kickRetirement, out IWorkDispatch dispatch);
            return new ExecutionObligationsOffer(handoff, reconcile, kick, kickRetirement, dispatch);
        }
    }
}
