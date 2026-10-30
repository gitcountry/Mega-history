// ◆ Explicit logical charged capacity of one encoder owner; native reserve is a deployment assumption to measure.
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    // [Constraint] Mandatory positive finite values, validated by the owner before effects. This is neither a CLR/OS
    //   heap cap nor proof of opaque provider storage. Current scarcity never declares accepted footage irrecoverable.
    public sealed class EncoderMemoryProfile
    {
        public EncoderMemoryProfile(long maxChargedBytesTotal, long nativeReserveBytesPerSession)
        { MaxChargedBytesTotal = maxChargedBytesTotal; NativeReserveBytesPerSession = nativeReserveBytesPerSession; }
        public long MaxChargedBytesTotal { get; }
        public long NativeReserveBytesPerSession { get; }
    }
}
