//◆ Compose recovery over independent record courses and narrow native and pure capabilities.
//◆ Best-known arts: composition root; interface segregation; ownership-driven cleanup.
//◇ Minimal sufficiency: one stalled native owner stays retained while another independent execution may progress.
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
namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    public static class UnitFactory
    {
        public static IRecovery Create(StorageRoot root,
            IRecordCourseFactory courses,
            IRecordRead read,
            IExecutionOutcomeRules outcomes,
            IWindowUnion union,
            ITemporaryFrameCleanup cleanup,
            IVideoProcessing video,
            IVideoRetirement videoRetirement,
            IRepresentationQualification qualifier, IQualificationRetirement qualificationRetirement,
            IEvidenceCompleteness completeness, IOwnedProcessControl processes, IOwnedProcessRead processRead,
            IHostObservation observation, string publicationDestination, TimeProvider time)
        {
            return new ExecutionRecovery(root, courses, read, outcomes, union, cleanup, video, videoRetirement,
                qualifier, qualificationRetirement, completeness, processes, processRead, observation,
                new WorkFiles(root, time), new RecoveryCustody(), publicationDestination, time);
        }
    }
}
