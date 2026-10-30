// ◆ Ends a held arrangement (a file oplock or a test-owned gate) on every exit: releases the hold, then drains each
//   activity it may have stalled, keeping the case's own failure and reporting cleanup that could not be established.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_FileOplocks;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] called from the case's finally with the failure it is unwinding (null on the normal path). It
    //   releases the hold first (an oplock is closed and disposed, a gate is set), so a stalled activity can complete,
    //   then waits up to `bound` for each started task (a null entry is a task never started). A faulted task's
    //   exception is observed and reported; a task still running after the bound is reported as incomplete cleanup,
    //   never silently left (the bound shows only that it did not end in time; the owned-process containment stays the
    //   outer backstop). With no cleanup finding it returns, so the primary failure keeps propagating unchanged;
    //   otherwise it throws one AggregateException holding the primary failure first and then every cleanup finding.
    internal static class HeldRelease
    {
        internal static void End(FileOpenOplock hold, TimeSpan bound, Exception primary, params Task[] started)
        { End(new Action[] { hold.Close, hold.Dispose }, bound, primary, started); }

        internal static void End(ManualResetEventSlim hold, TimeSpan bound, Exception primary, params Task[] started)
        { End(new Action[] { hold.Set }, bound, primary, started); }

        private static void End(Action[] release, TimeSpan bound, Exception primary, Task[] started)
        {
            var findings = new List<Exception>();
            foreach (Action step in release)
            {
                try { step(); }
                catch (Exception e) { findings.Add(e); }
            }
            foreach (Task task in started)
            {
                if (task == null) continue;
                bool ended;
                try { ended = task.Wait(bound); }
                catch (AggregateException e) { findings.Add(e); continue; }
                if (!ended) findings.Add(new InvalidOperationException("cleanup incomplete: a started activity is still running after " + bound.TotalSeconds + " s"));
            }
            if (findings.Count == 0) return;
            if (primary != null) findings.Insert(0, primary);
            throw new AggregateException("the held arrangement ended with unestablished cleanup", findings);
        }
    }
}
