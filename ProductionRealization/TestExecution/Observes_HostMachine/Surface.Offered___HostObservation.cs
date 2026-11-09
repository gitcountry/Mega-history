//◆ Scope: Exposes exact host observations with unavailable values kept explicit.
//◆ Best-known arts: explicit uncertainty; observation-policy separation.
//◇ Minimal sufficiency: read-only facts; no automation or guessed failure policy.
using System.Threading;

namespace Mega.TestExecution.Observes_HostMachine
{
    public interface IHostObservation
    {
        //◆ ObserveProcesses [REQ-015, REQ-025]
        //◆ Duty:
        //◆   Actor:      HostObservation.
        //◆   Do:         Report each exact identity under the original cut and token, elapsed first. Preserve source
        //◆               time and receipt separately.
        //◆ BoundInference:
        //◆   From:       NotPresent.
        //◆   Warrants:   The exact identity is absent now.
        //◆   LeavesOpen: An exit, death, exit code, occurrence or cause.
        //◆ Invariant:    Unreadable identity is Unknown. Unreadable code or time never erases an established exit.
        //◆ Duty:
        //◆   Actor:      Caller.
        //◆   Do:         Require Exited when claiming observed exit. A disconnect or failed resource read gives no
        //◆               death or occurrence.
        ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation);

        //◆ SampleMachine [REQ-016]
        //◆ Duty:
        //◆   Actor:      HostObservation.
        //◆   Do:         Report one sample under the original cut and token, elapsed first. Keep unreadable fields
        //◆               Unavailable, including I/O.
        //◆ Invariant:    Machine and owned-process CPU shares use one interval since Previous. An invalid interval is
        //◆               Unavailable.
        //◇ CiteReliedOnFact:
        //◇   Source:     Windows GetSystemTimes.
        //◇   Fact:       Windows returns only the calling thread’s primary group when multiple groups are active.
        //◆ Invariant:    Machine and process CPU shares are Unavailable unless one active group is established.
        //◇ CiteReliedOnFact:
        //◇   Source:     A32.
        //◇   Fact:       The free-disk storage query can return late. The final answer remains elapsed first.
        MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation);

        //◆ ReadClock [REQ-025]
        //◆ BoundInference:
        //◆   From:       A clock reading.
        //◆   Warrants:   The original raw timestamp and the same reading's persisted receipt, precision, domain
        //◆               and UTC bracket. No timestamp or domain is substituted.
        //◆   LeavesOpen: What the clock did between readings.
        //◆ Invariant:    A backwards bracket makes UTC Unavailable while the read’s other facts remain.
        //◆ BoundInference:
        //◆   From:       Null ReadClock result.
        //◆   Warrants:   No raw reading was established.
        //◆ Duty:
        //◆   When:       ReadClock returns null.
        //◆   Actor:      Caller.
        //◆   Do:         Keep the known facts and unestablished/refused/owed disposition. Issue no new effect or
        //◆               replacement cut.
        ClockReading ReadClock();
    }
}
