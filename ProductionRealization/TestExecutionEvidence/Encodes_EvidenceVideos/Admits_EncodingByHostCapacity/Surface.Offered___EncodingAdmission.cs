//◆ Scope: Decide measured CPU and disk admission and own the exact encoder exclusion.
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
        //◆ Precondition:
        //◆   Requires:   A fresh machine sample on the scratch volume at the slice boundary, using EncodingAttempt's
        //◆               last established machine sample as Previous. CpuPercent measures the busy share of that actual
        //◆               interval.
        //◆   By:         EncodingAttempt.
        //◆ Invariant:    Decide considers unknown input first, then insufficient free disk, then the CPU threshold for
        //◆               the current phase. These observations carry no additional threshold, sampling window or
        //◆               pending expiry.
        //◆ BoundInference:
        //◆   From:       A missing sample or terms, negative byte ceiling, unobserved CPU or free disk, CPU outside 0
        //◆               through 100 or NaN, or negative free bytes.
        //◆   Warrants:   Defer with Unknown.
        //◆ BoundInference:
        //◆   From:       Observed free disk below the maximum output bytes, after the unknown check.
        //◆   Warrants:   Defer with Disk.
        //◆ BoundInference:
        //◆   From:       An idle attempt with enough known disk capacity.
        //◆   Warrants:   Start with None strictly below StartBelowCpuPercent, otherwise Defer with Cpu. An idle attempt
        //◆               cannot Pause.
        //◆ BoundInference:
        //◆   From:       A running attempt with enough known disk capacity.
        //◆   Warrants:   Continue with None below PauseAtCpuPercent. At or above it, Pause with Cpu.
        AdmissionDecision Decide(MachineSample sample, AdmissionTerms terms, long maxOutputBytes, bool running);
        //◆ BoundInference:
        //◆   From:       Acquire returns Held.
        //◆   Warrants:   The fresh answer alone can release this exact hold.
        //◆ BoundInference:
        //◆   From:       The scope is already held by an open handle in this or another process.
        //◆   Warrants:   Busy, with no granted hold.
        //◆ BoundInference:
        //◆   From:       A cut lapse, withdrawal, invalid scope or directory, or native fault.
        //◆   Warrants:   Expired on lapse or Unavailable otherwise, elapsed first. The refusal grants no hold.
        ExclusionAnswer Acquire(string scope, MonotonicCut cut, CancellationToken cancellation);
        //◆ Duty:
        //◆   When:       Before releasing a granted hold.
        //◆   Actor:      EncodingAttempt.
        //◆   Do:         Observe the end of the native work before releasing its exact exclusion hold. Cancellation or
        //◆               method return alone does not establish an ending.
        //◆ BoundInference:
        //◆   From:       Release receives the exact Held answer this port issued.
        //◆   Warrants:   The hold ends once. A stale, repeated, non-Held or foreign answer cannot end a hold.
        void Release(ExclusionAnswer held);
    }

}
