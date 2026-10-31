//◆ Decide measured CPU and disk admission and own the exact encoder exclusion.
//◆ Best-known arts: measured resource admission; explicit native exclusion; pause distinct from completion.
//◇ Minimal sufficiency: one actual encoder slot and frozen output-byte cap replace queue or memory-estimate platforms.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    public interface IEncodingAdmission
    {
        //◆ Precondition: `sample` is a fresh SampleMachine result EncodingAttempt took on the scratch
        //◆  volume at a slice boundary, with the attempt's own previous sample as Previous; its CpuPercent is the
        //◆  machine's busy share over that actual interval. An Unavailable CPU or disk field defers (ResourcesUnknown),
        //◆  never starts.
        //◆ Decide answers, in this order, with no other threshold, sampling window or pending expiry:
        //◆  - a missing sample or terms, a negative maxOutputBytes, or a CPU or free-disk field not Observed or out of
        //◆    range (CPU outside 0..100 or NaN, negative bytes): Defer(ResourcesUnknown);
        //◆  - FreeDiskBytes below maxOutputBytes: Defer(DiskInsufficient);
        //◆  - not running: Start(None) only when CPU is strictly below StartBelowCpuPercent, otherwise Defer(CpuBusy),
        //◆    including at or above PauseAtCpuPercent: a job that has not started is never told to Pause;
        //◆  - running: Continue(None) below PauseAtCpuPercent, Pause(Paused) at or above it.
        AdmissionDecision Decide(MachineSample sample, AdmissionTerms terms, long maxOutputBytes, bool running);
        //◆ Acquire answers Held with a fresh answer that alone can release this hold, Busy while any
        //◆  handle in this or another process holds the scope, Expired or Unavailable (withdrawn, invalid scope or
        //◆  directory, a native fault) elapsed-first; only a Held answer holds anything.
        //◆ Precondition: EncodingAttempt releases a held exclusion only after the EncodeJobSlot has joined
        //◆  native finalization, never on cancellation or method return alone.
        ExclusionAnswer Acquire(string scope, MonotonicCut cut, CancellationToken cancellation);
        //◆ Release ends exactly the hold `held` granted, once; a stale, repeated, non-Held or foreign
        //◆  answer releases nothing, so it can never end a later hold of the same scope.
        void Release(ExclusionAnswer held);
    }

}
