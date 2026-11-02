//◆ Keep the exact one native attempt and session until observed physical retirement.
//◆ Best-known arts: linear resource ownership; explicit state transitions.
//◇ Minimal sufficiency: one actual slot replaces multi-job custody arrays and fictional managed-byte reservations.
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal enum SlotStanding { Free, SameAttempt, OtherAttempt, InCall, Retiring }

    internal sealed class EncodeJobSlot
    {
        internal SlotStanding TryEnter(EncodeJob job, out IEncodeSession session)
        { throw new System.NotImplementedException(); }
        internal void Retain(EncodeJob job, IEncodeSession session)
        { throw new System.NotImplementedException(); }
        internal void ReleaseAfterRetirement(EncodeJob job)
        { throw new System.NotImplementedException(); }
        internal void CloseAdmission()
        { throw new System.NotImplementedException(); }
        internal EncodeJob ReadActive()
        { throw new System.NotImplementedException(); }
    }
}
