//◆ Drain this process's owed background work under its own frozen idle terms, then stop.
//◆ Best-known arts: caller-owned pacing; explicit idle decision.
//◇ Minimal sufficiency: one bounded loop over the existing dispatcher replaces a resident worker service.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Settles_ExecutionObligations;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IWorkerCourse
    {
        //◆ Drain [REQ-017, REQ-028]: repeated bounded RunDispatch passes, each under one fresh cut of this
        //◆  root's configured pass budget, paced by this owner between passes. It returns only on one of the
        //◆  WorkerDrain standings; it never waits inside a pass, never idles out while anything it reached is
        //◆  still pending, while an observation was untrusted or while it holds the queued place, and never
        //◆  retires the dispatcher, whose Run place this loop deliberately keeps across its own passes.
        //◆ Unavailable also answers a complete trustworthy traversal whose unsettled work is ALL durably
        //◆  blocked: no pass of this launch advances it, so this attempt ends honestly instead of idling out
        //◆  as Drained over work still owed. It abandons and reclassifies nothing.
        //◆ Precondition on the caller: this is the only paced caller of that dispatcher in this process, and
        //◆  the idle bound it was given is this launch's own frozen value, never a configured setting.
        WorkerDrain Drain();
    }
}
