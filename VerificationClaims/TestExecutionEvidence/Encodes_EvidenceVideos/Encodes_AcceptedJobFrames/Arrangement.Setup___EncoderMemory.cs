// ◆ Fresh explicit TEST memory/read profiles for this Unit's finite fixtures; not deployment defaults or heap proof.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class EncoderMemorySetup
    {
        internal static EncoderMemoryProfile Profile() { return new EncoderMemoryProfile(256L * 1024 * 1024, 32L * 1024 * 1024); }
        internal static ExecutionReadAdmissionLimits History()
        { return new ExecutionReadAdmissionLimits(8, 128 * 1024, 1024 * 1024, 128 * 1024, 128 * 1024, TimeSpan.FromMinutes(5)); }
        internal static SourceReadAdmissionLimits Inventory()
        { return new SourceReadAdmissionLimits(8, 256 * 1024, 2 * 1024 * 1024, 128 * 1024, TimeSpan.FromMinutes(5)); }
        internal static EncodeJobSlot Custody(string root) { return new EncodeJobSlot(Profile(), History(), Inventory(), root); }
        internal static MediaFoundationEncoder Encoder(string root, IEvidenceRead evidence, TimeProvider time)
        {
            EncodeJobSlot custody = Custody(root);
            return new MediaFoundationEncoder(root, evidence, time, custody.Profile, custody);
        }
    }
}
