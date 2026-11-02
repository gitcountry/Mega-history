//◆ Exposes exact host observations with unavailable values kept explicit.
//◆ Best-known arts: explicit uncertainty; observation-policy separation.
//◇ Minimal sufficiency: read-only facts; no automation or guessed failure policy.
using System.Threading;

namespace Mega.TestExecution.Observes_HostMachine
{
    public interface IHostObservation
    {
        //◆ ObserveProcesses [REQ-015, REQ-025]: Report each requested exact process as Alive, Exited,
        //◆  NotPresent or Unknown, retaining the independently established exit code/source time with their
        //◆  dispositions and the separate finding time. Unreadable identity is Unknown; unreadable code/time never
        //◆  erases an established exit. NotPresent states only that no process holds the requested exact identity now,
        //◆  with no exit code and no occurrence; it is never an exit, a death or a cause, and a caller that needs an
        //◆  observed exit may not read it as one. Never infer death from a disconnect or a failed resource read, or
        //◆  occurrence time from a finding. Answer under the original cut/token, elapsed first.
        ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation);

        //◆ SampleMachine [REQ-016]: Return one bounded machine and own-process sample whose unreadable
        //◆  fields, including each own process's cumulative I/O bytes, are Unavailable; machine CPU and each own
        //◆  process's share of the machine cover the one interval since the caller's Previous sample, Unavailable when
        //◆  there is no valid interval; never wait beyond the cut, except that the free-disk query on the storage
        //◆  volume is a storage call that can return late (A32); the final status is still decided elapsed-first.
        //◆  Machine CPU is read only on a host with exactly one active processor group, where the Windows processor
        //◆  times cover the whole machine. With several groups or an unreadable group count, machine CPU and each own
        //◆  process's share are Unavailable (never zero load): this reader supplies no whole-machine CPU there.
        MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation);

        //◆ ReadClock [REQ-025]: Return one reading: its raw process-local timestamp and its persisted
        //◆  observation (UTC bracket with its disposition, the receipt tick in persisted units, precision and the clock
        //◆  domain), both from that one read. UTC alone is Unavailable when a backward or discontinuous step is
        //◆  detected within the read; the tick, domain and timestamp stay usable. It is no continuous clock monitor: a
        //◆  step between two reads is the caller's comparison of their ticks and UTC. It answers null only when no raw
        //◆  reading was established; a returned ClockReading always has that reading's actual raw Timestamp, even when
        //◆  its persisted domain or UTC is unestablished (domain absence never means the timestamp is missing). A
        //◆  caller given null manufactures no 0, domain, replacement endpoint reading or fresh effect budget: it keeps
        //◆  its unestablished, refused or owed course and the facts it actually knows, and issues no new effect.
        ClockReading ReadClock();
    }
}
