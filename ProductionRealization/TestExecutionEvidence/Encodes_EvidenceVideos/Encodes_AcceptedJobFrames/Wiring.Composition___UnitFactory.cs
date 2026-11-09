//◆ Scope:        Compose native encoding with its admission and exact one-attempt custody.
//◆ Best-known arts: composition root; least authority; explicit resource lifetime.
//◇ Minimal sufficiency: no read catalogs, record writes, grant objects or speculative memory profile enter the encoder.
using System;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    public static class UnitFactory
    {
        //◆ Invariant:    One attempt owner serves processing and retirement so both act on the exact same native
        //◆               encoder and slot.
        public static void Create(StorageRoot sourceRoot, IEncodingAdmission admission, IHostObservation observation,
            string scratchRoot, IJpegFramingRules jpeg, TimeProvider time, out IVideoProcessing processing,
            out IVideoRetirement retirement)
        {
            var attempt = new EncodingAttempt(new MediaFoundationEncoder(sourceRoot, scratchRoot, jpeg, time),
                admission, observation, new EncodeJobSlot(), time);
            processing = attempt;
            retirement = attempt;
        }
    }
}
