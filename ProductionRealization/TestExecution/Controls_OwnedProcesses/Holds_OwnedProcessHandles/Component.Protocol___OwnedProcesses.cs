// ◆ Sequences owned acquisition and retirement over one memory ledger and the received native host.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] Owns: launch/adoption handles until admission, refusal cleanup or retention; one registry entry then
    //   owns each handle. Acquisition is reserved before a native call, so retirement cannot settle while an
    //   unpublished result may still arrive. Retirement claims each entry exclusively, finishes native use and Release,
    //   then settles its ledger entry. Native calls never run under the State lock. Self is observed through the port,
    //   never admitted and never a termination target.
    // [Constraint] every native-effect admission checks elapsed time before cancellation. A late created process takes
    //   a separate bounded cleanup route, never a late success. A never-owned pin is released without termination.
    //   Failed observations never establish exit, and Owed includes in-flight acquisitions even when their ProcessRef
    //   is not known yet. Each attempt answer is classified after the attempt's last native call has returned (an
    //   unpublished process's cleanup, a never-owned pin's Release): elapsed first, then cancellation, else the reason
    //   established in time. Memory-only ledger steps after it do not resample.
    // [Constraint] Owns: the independent launch too, over the same native host and noninheritance launch: it pins only
    //   to read identity, releases that pin before answering and never enters the registry, so no scope operation can
    //   reach the process. A Created capability with no start identity answers CreatedIdentityUnknown with no Process,
    //   disposition Expired, else Cancelled, else Unknown; it still releases only its temporary pin, exactly once,
    //   before answering, and never retains, terminates or waits for the worker. Its disposition, like an owned
    //   launch's answer, is decided when it answers, after that release: elapsed first, then cancellation.
    // [Constraint] an owned created process whose start identity is unavailable is never admitted or published: elapsed
    //   first, then Cancelled, else Unknown, with no ProcessRef. It takes the same bounded exact-handle cleanup and
    //   otherwise stays retained in its reserved entry, owed by its scope until an observed exit and Release, and
    //   claimable by retirement by handle, never by pid.
    // [Constraint] Excludes: deciding when a run ends or what process loss means.
    internal sealed class OwnedProcesses : IOwnedProcessControl, IOwnedProcessRead, IIndependentLaunch
    {
        private readonly IProcessHost _host;
        private readonly TimeProvider _time;
        private readonly string _independentImage;

        internal OwnedProcesses(IProcessHost host, TimeProvider time) : this(host, time, null) { }
        // [Constraint] the composed form; independentImage null means every independent launch is Refused.
        internal OwnedProcesses(IProcessHost host, TimeProvider time, string independentImage)
        {
            _host = host;
            _time = time;
            _independentImage = independentImage;
        }

        // [Constraint] Refused with InvalidImage when no image is configured, and Refused with Invalid for a missing
        //   request or argument list or a null argument; both before any native call. A lapse or withdrawal found
        //   before Create answers without calling it. The process is created with stdio disabled and the parent's
        //   environment, and its ProcessRef carries no scope.
        public IndependentLaunchResult LaunchIndependent(IndependentLaunchRequest request, CancellationToken cancellation)
        {
            if (_independentImage == null) return Independent(IndependentLaunchDisposition.Refused, IndependentCreation.NotCreated, null, 0, OwnedRefusal.InvalidImage);
            if (request == null || request.Arguments.IsDefault) return Independent(IndependentLaunchDisposition.Refused, IndependentCreation.NotCreated, null, 0, OwnedRefusal.Invalid);
            foreach (string argument in request.Arguments)
            {
                if (argument == null) return Independent(IndependentLaunchDisposition.Refused, IndependentCreation.NotCreated, null, 0, OwnedRefusal.Invalid);
            }
            CutEnd before = Ended(request.Cut, cancellation);
            if (before != CutEnd.None) return Independent(Disposition(before, IndependentLaunchDisposition.Expired), IndependentCreation.NotCreated, null, 0, OwnedRefusal.None);
            var spec = new NativeLaunchSpec(_independentImage, request.Arguments, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled);
            NativeLaunchOutcome outcome = _host.Create(spec, request.Cut, cancellation);
            if (outcome == null || (outcome.Status == NativeLaunchStatus.Created && outcome.Process == null))
                return Independent(Disposition(Ended(request.Cut, cancellation), IndependentLaunchDisposition.Unknown), IndependentCreation.Unknown, null, 0, OwnedRefusal.None);
            if (outcome.Status == NativeLaunchStatus.Failed)
                return Independent(Disposition(Ended(request.Cut, cancellation), IndependentLaunchDisposition.Failed), IndependentCreation.NotCreated, null, outcome.Win32Error, OwnedRefusal.None);
            if (outcome.Status != NativeLaunchStatus.Created)
            {
                IndependentLaunchDisposition stopped = outcome.Status == NativeLaunchStatus.Cancelled ? IndependentLaunchDisposition.Cancelled : IndependentLaunchDisposition.Expired;
                return Independent(Disposition(Ended(request.Cut, cancellation), stopped), IndependentCreation.NotCreated, null, 0, OwnedRefusal.None);
            }
            PinnedProcess created = outcome.Process;
            int pid = created.Pid;
            DateTimeOffset? started = created.StartTime;
            _host.Release(created);
            CutEnd end = Ended(request.Cut, cancellation);
            if (started == null) return Independent(Disposition(end, IndependentLaunchDisposition.Unknown), IndependentCreation.CreatedIdentityUnknown, null, 0, OwnedRefusal.None);
            return Independent(Disposition(end, IndependentLaunchDisposition.Launched), IndependentCreation.Created, new ProcessRef(pid, started.Value, null), 0, OwnedRefusal.None);
        }
        // [Constraint] No unobserved created process is forgotten, including when unpublished cleanup throws. That
        //   cleanup's bound is private to this owner, not a product configuration knob.
        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public OwnedMembers ReadMembers(OwnedScope scope) { throw new NotImplementedException(); }
        // [Constraint] One nonblocking exit observation of the held pin under this request's own cut and token. Only an
        //   explicit StillRunning admits, and Registered only for an admitted exact process; Exited answers
        //   AlreadyExited; Failed, Expired or Cancelled from the port never become adoption.
        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        // [Constraint] Protocol: claim the exact existing pins without closing the scope. For each claim, ObserveExit
        //   once under the caller's original cut; only Exited permits Release. Finish every claim even on
        //   expiry/failure; an unestablished observation/release remains owned and Owed. Released only after all
        //   matching pins returned; NoPin only when none existed. Never Terminate or create a released-process
        //   tombstone. Final answer uses elapsed-first Decide again.
        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }

        private CutEnd Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private static IndependentLaunchDisposition Disposition(CutEnd end, IndependentLaunchDisposition established)
        {
            if (end == CutEnd.Expired) return IndependentLaunchDisposition.Expired;
            return end == CutEnd.Withdrawn ? IndependentLaunchDisposition.Cancelled : established;
        }

        private static IndependentLaunchResult Independent(IndependentLaunchDisposition disposition, IndependentCreation creation, ProcessRef process, int win32Error, OwnedRefusal refusal)
        {
            return new IndependentLaunchResult(disposition, creation, process, win32Error, refusal);
        }
    }
}
