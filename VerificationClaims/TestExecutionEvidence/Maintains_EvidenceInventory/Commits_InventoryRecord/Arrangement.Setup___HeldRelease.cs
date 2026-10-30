// ◆ Ends a held-oplock arrangement on every exit: releases the hold, then drains each activity it may have stalled,
//   keeping the case's own failure and reporting cleanup that could not be established.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_FileOplocks;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] called from the case's finally with the failure it is unwinding (null on the normal path). It closes
    //   and disposes `hold` first, so a stalled open can complete, then waits up to `bound` for each started task (a
    //   null entry is a task never started). A faulted task's exception is observed and reported; a task still running
    //   after the bound is reported as incomplete cleanup, never silently left (the bound shows only that it did not
    //   end in time; the owned-process containment stays the outer backstop). With no cleanup finding it returns, so
    //   the primary failure keeps propagating unchanged; otherwise it throws one AggregateException holding the primary
    //   failure first and then every cleanup finding.
    internal static class HeldRelease
    {
        internal static void End(FileOpenOplock hold, TimeSpan bound, Exception primary, params Task[] started)
        {
            var findings = new List<Exception>();
            try { hold.Close(); }
            catch (Exception e) { findings.Add(e); }
            try { hold.Dispose(); }
            catch (Exception e) { findings.Add(e); }
            JoinTasks(findings, bound, primary, started);
        }

        // [Constraint] the same independent joins, for a test-owned neutral rendezvous which was released by its
        //   case's finally.
        internal static void Join(TimeSpan bound, Exception primary, params Task[] started)
        { JoinTasks(new List<Exception>(), bound, primary, started); }

        private static void JoinTasks(List<Exception> findings, TimeSpan bound, Exception primary, Task[] started)
        {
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
