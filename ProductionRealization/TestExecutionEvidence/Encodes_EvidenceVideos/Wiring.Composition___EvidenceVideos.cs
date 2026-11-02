//◆ Compose native selected-frame encoding and physical retirement without evidence-record authority.
//◆ Best-known arts: composition root; capability segregation; owned asynchronous lifetime.
//◇ Minimal sufficiency: scratch and exclusion paths plus the real clock replace history/catalog budgets and estimates.
using System;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public sealed class EvidenceVideosOptions
    {
        public EvidenceVideosOptions(StorageRoot sourceRoot, string scratchRoot, string exclusionDirectory, TimeProvider time)
        { SourceRoot = sourceRoot; ScratchRoot = scratchRoot; ExclusionDirectory = exclusionDirectory; Time = time; }
        public StorageRoot SourceRoot { get; }
        public string ScratchRoot { get; }
        public string ExclusionDirectory { get; }
        public TimeProvider Time { get; }
    }
    public sealed class EvidenceVideosOffer
    {
        public EvidenceVideosOffer(IVideoProcessing processing, IVideoRetirement retirement)
        { Processing = processing; Retirement = retirement; }
        public IVideoProcessing Processing { get; }
        public IVideoRetirement Retirement { get; }
    }
    public static class EvidenceVideosBox
    {
        //◆ One admission unit and one attempt unit, each already its own owner's factory; this adds no
        //◆  wrapper, policy or settings of its own, only the wiring their existing constructors already require.
        public static EvidenceVideosOffer Create(EvidenceVideosOptions options, IHostObservation observation,
            IJpegFramingRules jpeg)
        {
            IEncodingAdmission admission = Admits_EncodingByHostCapacity.UnitFactory.Create(
                options.ExclusionDirectory, options.Time);
            IVideoProcessing processing;
            IVideoRetirement retirement;
            Encodes_AcceptedJobFrames.UnitFactory.Create(options.SourceRoot, admission, observation,
                options.ScratchRoot, jpeg, options.Time, out processing, out retirement);
            return new EvidenceVideosOffer(processing, retirement);
        }
    }
}
