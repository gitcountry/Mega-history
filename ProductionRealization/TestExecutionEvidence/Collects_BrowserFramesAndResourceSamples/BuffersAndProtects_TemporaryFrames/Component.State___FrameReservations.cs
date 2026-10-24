// ◆ Byte reservations, protection standing (Open, Windowed, ended) and ring order (disk I/O happens outside it).
using System;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    internal sealed class FrameReservations
    {
        internal bool TryReserve(long bytes) { throw new NotImplementedException(); }
        internal void ReleaseAfterEstablishedDeletion(long bytes) { throw new NotImplementedException(); }
        internal ProtectionStatus Standing(long protectionIdentity) { throw new NotImplementedException(); }
        internal int CoveringProtections(string frameId) { throw new NotImplementedException(); }
        internal void ReadStarted(string frameId) { throw new NotImplementedException(); }
        internal void ReadEnded(string frameId) { throw new NotImplementedException(); }
    }
}
