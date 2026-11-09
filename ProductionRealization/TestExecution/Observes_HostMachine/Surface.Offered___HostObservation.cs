//◆ Scope:        Exposes exact host observations with unavailable values kept explicit.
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
        //◆   Do:         Report each exact identity under the original cut, elapsed first. Preserve source time and
        //◆               receipt separately.
        //◆ Meaning:
        //◆   From:       NotPresent.
        //◆   Warrants:   The exact identity is absent now.
        //◆   Excludes:   An exit, death, exit code, occurrence or cause.
        //◆ Invariant:    Unreadable identity is Unknown. Unreadable code or time never erases an established exit.
        //◆ Duty:
        //◆   Actor:      Caller.
        //◆   Do:         Require an observed exit for loss attribution. Never infer death from a disconnect or
        //◆               resource-read failure.
        ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation);

        //◆ SampleMachine [REQ-016]
        //◆ Duty:
        //◆   Actor:      HostObservation.
        //◆   Do:         Report one sample under the original cut, elapsed first. Keep unreadable fields Unavailable,
        //◆               including I/O.
        //◆ Invariant:    Machine and owned-process CPU shares use one interval since Previous. An invalid interval is
        //◆               Unavailable.
        //◇ Assumption:
        //◇   Source:     Windows GetSystemTimes.
        //◇   Fact:       Whole-machine CPU requires one known active processor group. Otherwise both shares are
        //◇               Unavailable.
        //◇ Assumption:
        //◇   Source:     A32.
        //◇   Fact:       The free-disk storage query can return late. The final answer remains elapsed first.
        MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation);

        //◆ ReadClock [REQ-025]
        //◆ Meaning:
        //◆   From:       A clock reading.
        //◆   Warrants:   One raw timestamp and persisted receipt, precision, domain and UTC bracket from the same read.
        //◆   Excludes:   Continuous monitoring between reads or replacement timestamps/domains.
        //◆ Invariant:    A backwards bracket makes UTC Unavailable while the read’s other facts remain.
        //◆ Duty:
        //◆   When:       ReadClock returns null.
        //◆   Actor:      Caller.
        //◆   Do:         Keep the known facts and unestablished/refused/owed disposition. Issue no new effect or
        //◆               replacement cut.
        ClockReading ReadClock();
    }
}
