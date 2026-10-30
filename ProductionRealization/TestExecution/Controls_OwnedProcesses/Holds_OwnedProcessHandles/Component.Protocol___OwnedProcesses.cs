// ◆ Sequences owned acquisition and retirement over one memory ledger and the received native host.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;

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
    //   is not known yet. Each answer to a delivered attempt is classified after its last native call has returned
    //   (an unpublished process's cleanup, a never-owned pin's Release): elapsed first, then cancellation, else the
    //   reason established in time. Memory-only ledger steps after it do not resample.
    // [Constraint] Owns: the independent launch too, over the same native host and noninheritance launch: it pins only
    //   to read identity, releases that pin before answering and never enters the registry, so no scope operation can
    //   reach the process. A Created capability with no start identity answers CreatedIdentityUnknown with no Process,
    //   disposition Expired, else Cancelled, else Unknown; it still releases only its temporary pin, exactly once,
    //   before answering, and never retains, terminates or waits for the worker. Its disposition, like an owned
    //   launch's answer, is decided when it answers, after that release: elapsed first, then cancellation. An answer
    //   given while Create still acts is the exception: a bounded snapshot with creation Unknown, after which the
    //   slot releases any temporary pin.
    // [Constraint] Create, Pin, CreateContained and each membership round run on this box's one acquisition slot,
    //   never on the caller's thread; the caller waits for delivery at most until its cut. A Lapsed, Withdrawn or
    //   Closed handoff answers Expired, Cancelled or Unknown (Unavailable for a registration) as a bounded snapshot
    //   with no process or creation fact; the slot then owns the reservation and settles any late result itself,
    //   never admitting. Only a delivered result is admitted or published, here, after its own passing check. A busy
    //   or closed slot answers Refused AcquisitionBusy or AcquisitionClosed with nothing submitted, the reservation
    //   ended at once.
    // [Constraint] an owned created process whose start identity is unavailable is never admitted or published: elapsed
    //   first, then Cancelled, else Unknown, with no ProcessRef. It takes the same bounded exact-handle cleanup and
    //   otherwise stays retained in its reserved entry, owed by its scope until an observed exit and Release, and
    //   claimable by retirement by handle, never by pid.
    // [Constraint] Excludes: deciding when a run ends or what process loss means.
    // [Constraint] Refused before any native call: Invalid for a malformed request (a missing scope, argument list,
    //   environment or entry; an empty or '='-bearing name or a null value; names equal ignoring case; a pid not above
    //   zero; an expected start time before the FILETIME epoch, which no Windows creation time can be, so no identity
    //   was established; an unknown kind or containment), InvalidImage for an image that is not a full local or UNC
    //   path, Unsupported for the owed InterventionKind.Stop and StdioInheritance.OwnedPipes, RetiredScope for a launch
    //   or registration into a scope whose retirement closed it.
    // [Constraint] Kill is the only intervention. Intervene acts through the claimed entry's retained capability under
    //   the caller's cut and never releases; Retire's stops and releases are the cleanup activity's (IScopeCleanup),
    //   and it and ReleaseExited release a pin only after the port answered Exited for it. ExitObserved carries the
    //   port's observation instant as a UTC point with no clock domain (this box names no producing clock), so it
    //   orders nothing by itself.
    internal sealed class OwnedProcesses : IOwnedProcessControl, IOwnedProcessRead, IIndependentLaunch
    {
        // [Constraint] 1601-01-01T00:00:00Z, the FILETIME epoch, in UtcTicks.
        private const long FileTimeEpochTicks = 504911232000000000;
        private readonly IProcessHost _host;
        private readonly IAcquisitionSlot _slot;
        private readonly IScopeCleanup _cleanup;
        private readonly OwnedProcessRegistry _registry;
        private readonly TimeProvider _time;
        private readonly string _independentImage;

        // [Constraint] the composed form: the slot, the cleanup activity and this Protocol share the one registry;
        //   independentImage null means every independent launch is Refused.
        internal OwnedProcesses(IProcessHost host, IAcquisitionSlot slot, IScopeCleanup cleanup, OwnedProcessRegistry registry, TimeProvider time, string independentImage)
        {
            _host = host;
            _slot = slot;
            _cleanup = cleanup;
            _registry = registry;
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
            if (before != CutEnd.None) return Independent(Decided(before, IndependentLaunchDisposition.Expired), IndependentCreation.NotCreated, null, 0, OwnedRefusal.None);
            var spec = new NativeLaunchSpec(_independentImage, request.Arguments, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled);
            AcquisitionStart start = _slot.BeginIndependent(spec, request.Cut, cancellation);
            if (start.Status != AcquisitionStartStatus.Started) return Independent(IndependentLaunchDisposition.Refused, IndependentCreation.NotCreated, null, 0, Unadmitted(start));
            AcquisitionHandoff handoff = _slot.Await(start.Ticket);
            if (handoff.Status != HandoffStatus.Delivered) return Independent(Decided(Lost(handoff.Status), IndependentLaunchDisposition.Unknown), IndependentCreation.Unknown, null, 0, OwnedRefusal.None);
            if (handoff.Fault != null) throw handoff.Fault;
            NativeLaunchOutcome outcome = handoff.Created;
            if (outcome == null || (outcome.Status == NativeLaunchStatus.Created && outcome.Process == null))
                return Independent(Decided(Ended(request.Cut, cancellation), IndependentLaunchDisposition.Unknown), IndependentCreation.Unknown, null, 0, OwnedRefusal.None);
            if (outcome.Status == NativeLaunchStatus.Failed)
            {
                IndependentLaunchDisposition failed = Decided(Ended(request.Cut, cancellation), IndependentLaunchDisposition.Failed);
                return Independent(failed, IndependentCreation.NotCreated, null, failed == IndependentLaunchDisposition.Failed ? outcome.Win32Error : 0, OwnedRefusal.None);
            }
            if (outcome.Status != NativeLaunchStatus.Created)
            {
                IndependentLaunchDisposition stopped = outcome.Status == NativeLaunchStatus.Cancelled ? IndependentLaunchDisposition.Cancelled : IndependentLaunchDisposition.Expired;
                return Independent(Decided(Ended(request.Cut, cancellation), stopped), IndependentCreation.NotCreated, null, 0, OwnedRefusal.None);
            }
            PinnedProcess created = outcome.Process;
            int pid = created.Pid;
            DateTimeOffset? started = created.StartTime;
            _slot.ReleaseTemporary(created);
            CutEnd end = Ended(request.Cut, cancellation);
            if (started == null) return Independent(Decided(end, IndependentLaunchDisposition.Unknown), IndependentCreation.CreatedIdentityUnknown, null, 0, OwnedRefusal.None);
            return Independent(Decided(end, IndependentLaunchDisposition.Launched), IndependentCreation.Created, new ProcessRef(pid, started.Value, null), 0, OwnedRefusal.None);
        }
        // [Constraint] No unobserved created process is forgotten, including when unpublished cleanup throws. That
        //   cleanup's bound is private to this owner, not a product configuration knob.
        // [Constraint] Order: refusals, the elapsed-first check, the reservation, Create on the slot, its delivery,
        //   then admission of an identified process under a passing check. Anything else delivered (unidentified, late,
        //   withdrawn, or refused by a closed scope) takes the slot's unpublished cleanup and is retained when no exit
        //   was observed; the reservation ends only after that. A delivered port exception is thrown unchanged; the
        //   slot settled its reservation before delivery (IAcquisitionSlot.Await). An undelivered Create is the slot's
        //   to settle: Expired, Cancelled, or Unknown when root retirement closed the slot first. An OwnedJob launch
        //   continues in LaunchContained after the first check, never through Create.
        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation)
        {
            OwnedRefusal refused = LaunchRefusal(request);
            if (refused != OwnedRefusal.None) return new LaunchResult(LaunchStatus.Refused, null, 0, refused);
            CutEnd before = Ended(request.Cut, cancellation);
            if (before != CutEnd.None) return new LaunchResult(Decided(before, LaunchStatus.Expired), null, 0, OwnedRefusal.None);
            if (request.Containment == ProcessContainment.OwnedJob) return LaunchContained(request, cancellation);
            Reservation reservation = _registry.BeginAcquisition(request.Scope);
            if (reservation == null) return new LaunchResult(LaunchStatus.Refused, null, 0, OwnedRefusal.RetiredScope);
            var spec = new NativeLaunchSpec(request.Image, request.Arguments, request.Environment, request.Stdio);
            AcquisitionStart start;
            try
            {
                start = _slot.BeginCreate(reservation, spec, request.Cut, cancellation);
            }
            catch (Exception)
            {
                _registry.EndAcquisition(reservation);
                throw;
            }
            if (start.Status != AcquisitionStartStatus.Started)
            {
                _registry.EndAcquisition(reservation);
                return new LaunchResult(LaunchStatus.Refused, null, 0, Unadmitted(start));
            }
            AcquisitionHandoff handoff = _slot.Await(start.Ticket);
            if (handoff.Status != HandoffStatus.Delivered) return new LaunchResult(Decided(Lost(handoff.Status), LaunchStatus.Unknown), null, 0, OwnedRefusal.None);
            if (handoff.Fault != null) throw handoff.Fault;
            NativeLaunchOutcome outcome = handoff.Created;
            if (outcome == null || outcome.Status != NativeLaunchStatus.Created || outcome.Process == null)
            {
                _registry.EndAcquisition(reservation);
                LaunchStatus notCreated = Decided(Ended(request.Cut, cancellation), NotCreated(outcome));
                return new LaunchResult(notCreated, null, notCreated == LaunchStatus.Failed ? outcome.Win32Error : 0, OwnedRefusal.None);
            }
            PinnedProcess created = outcome.Process;
            CutEnd admission = Ended(request.Cut, cancellation);
            if (admission == CutEnd.None && created.StartTime != null && _registry.TryAdmit(reservation, created))
            {
                _registry.EndAcquisition(reservation);
                return new LaunchResult(LaunchStatus.Launched, Reference(created, request.Scope), 0, OwnedRefusal.None);
            }
            bool closedScope = admission == CutEnd.None && created.StartTime != null;
            bool released = _slot.SettleUnpublished(reservation, created);
            LaunchStatus reason = created.StartTime == null ? LaunchStatus.Unknown : closedScope ? LaunchStatus.Refused : Decided(admission, LaunchStatus.Expired);
            LaunchStatus status = Decided(Ended(request.Cut, cancellation), reason);
            ProcessRef retained = released || created.StartTime == null ? null : Reference(created, request.Scope);
            return new LaunchResult(status, retained, 0, status == LaunchStatus.Refused ? OwnedRefusal.RetiredScope : OwnedRefusal.None);
        }

        // [Constraint] The OwnedJob course, after Launch's refusals and first check: the contained reservation (a
        //   second OwnedJob pending or owned in the scope is Refused Invalid, a closed scope RetiredScope, both with
        //   nothing reserved or created), CreateContained on the slot, its delivery, then admission of an identified
        //   root with its Job under a passing check. Anything else created (unidentified, late, withdrawn, or refused
        //   by a closed scope) takes the slot's unpublished contained cleanup, and whatever it did not release stays
        //   owned by the scope; nothing created settles the reservation with no Job. Never an uncontained creation.
        private LaunchResult LaunchContained(LaunchRequest request, CancellationToken cancellation)
        {
            bool duplicate;
            Reservation reservation = _registry.BeginContainedAcquisition(request.Scope, out duplicate);
            if (reservation == null) return new LaunchResult(LaunchStatus.Refused, null, 0, duplicate ? OwnedRefusal.Invalid : OwnedRefusal.RetiredScope);
            var spec = new NativeLaunchSpec(request.Image, request.Arguments, request.Environment, request.Stdio);
            AcquisitionStart start;
            try
            {
                start = _slot.BeginCreateContained(reservation, spec, request.Cut, cancellation);
            }
            catch (Exception)
            {
                _registry.SettleContained(reservation, null, null);
                throw;
            }
            if (start.Status != AcquisitionStartStatus.Started)
            {
                _registry.SettleContained(reservation, null, null);
                return new LaunchResult(LaunchStatus.Refused, null, 0, Unadmitted(start));
            }
            AcquisitionHandoff handoff = _slot.Await(start.Ticket);
            if (handoff.Status != HandoffStatus.Delivered) return new LaunchResult(Decided(Lost(handoff.Status), LaunchStatus.Unknown), null, 0, OwnedRefusal.None);
            if (handoff.Fault != null) throw handoff.Fault;
            NativeContainedLaunch outcome = handoff.Contained;
            if (outcome == null || outcome.Status != NativeLaunchStatus.Created || outcome.Process == null || outcome.Containment == null)
            {
                _registry.SettleContained(reservation, null, null);
                LaunchStatus notCreated = Decided(Ended(request.Cut, cancellation), NotCreated(outcome));
                return new LaunchResult(notCreated, null, notCreated == LaunchStatus.Failed ? outcome.Win32Error : 0, OwnedRefusal.None);
            }
            PinnedProcess root = outcome.Process;
            CutEnd admission = Ended(request.Cut, cancellation);
            if (admission == CutEnd.None && root.StartTime != null && _registry.TryAdmitContained(reservation, root, outcome.Containment))
            {
                _registry.EndAcquisition(reservation);
                return new LaunchResult(LaunchStatus.Launched, Reference(root, request.Scope), 0, OwnedRefusal.None);
            }
            bool closedScope = admission == CutEnd.None && root.StartTime != null;
            bool released = _slot.SettleUnpublishedContained(reservation, outcome);
            LaunchStatus reason = root.StartTime == null ? LaunchStatus.Unknown : closedScope ? LaunchStatus.Refused : Decided(admission, LaunchStatus.Expired);
            LaunchStatus status = Decided(Ended(request.Cut, cancellation), reason);
            ProcessRef retained = released || root.StartTime == null ? null : Reference(root, request.Scope);
            return new LaunchResult(status, retained, 0, status == LaunchStatus.Refused ? OwnedRefusal.RetiredScope : OwnedRefusal.None);
        }

        // [Constraint] Self comes from the port at each read and carries the read's scope; members from the ledger.
        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            NativeSelf self = _host.ObserveSelf();
            ProcessRef observed = self.Status == NativeSelfStatus.Observed ? new ProcessRef(self.Pid, self.StartTime, scope) : null;
            return new OwnedMembers(observed, _registry.Members(scope));
        }
        // [Constraint] One nonblocking exit observation of the held pin under this request's own cut and token. Only an
        //   explicit StillRunning admits, and Registered only for an admitted exact process; Exited answers
        //   AlreadyExited; Failed, Expired or Cancelled from the port never become adoption.
        // [Constraint] The expected identity (pid plus start time) is a previously established one, so AlreadyExited
        //   also answers that it is no longer running when the delivered Pin found the pid Absent (no process has it)
        //   or pinned it with a different start time (a process now holding a pid holds it for its whole life, so the
        //   expected one ended). That process is never adopted, killed or registered: its temporary pin is released.
        //   No exit time, code or cause is stated, and one absent process says nothing about any other. A Pin refused
        //   for another reason (access denied included), an unread start time or self unobservable stays Unavailable.
        // [Constraint] Order: refusals, the elapsed-first check, the reservation (a closed scope is never pinned), Pin
        //   on the slot, its delivery, then the decision: no capability (AlreadyExited when Absent, else
        //   Unavailable), self unobservable (Unavailable), no start time (Unavailable), a start time other than the
        //   expected one (AlreadyExited), this host process's own identity (Invalid), else the one exit observation.
        //   Every answer is then classified elapsed first, so a finding returned after the cut lapsed or the caller
        //   withdrew answers Expired or Cancelled. A delivered pin that is not admitted is released before the
        //   reservation ends; a Release that throws leaves the reservation owed. An undelivered Pin is the slot's to
        //   release: Expired, Cancelled, or Unavailable when root retirement closed the slot first.
        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidScope(request.Scope) || request.Pid <= 0 || request.ExpectedStartTime.UtcTicks < FileTimeEpochTicks) return new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.Invalid);
            CutEnd before = Ended(request.Cut, cancellation);
            if (before != CutEnd.None) return new RegisterResult(Decided(before, RegisterStatus.Expired), null, OwnedRefusal.None);
            Reservation reservation = _registry.BeginAcquisition(request.Scope);
            if (reservation == null) return new RegisterResult(RegisterStatus.Refused, null, OwnedRefusal.RetiredScope);
            AcquisitionStart start;
            try
            {
                start = _slot.BeginPin(reservation, request.Pid, request.Cut, cancellation);
            }
            catch (Exception)
            {
                _registry.EndAcquisition(reservation);
                throw;
            }
            if (start.Status != AcquisitionStartStatus.Started)
            {
                _registry.EndAcquisition(reservation);
                return new RegisterResult(RegisterStatus.Refused, null, Unadmitted(start));
            }
            AcquisitionHandoff handoff = _slot.Await(start.Ticket);
            if (handoff.Status != HandoffStatus.Delivered) return new RegisterResult(Decided(Lost(handoff.Status), RegisterStatus.Unavailable), null, OwnedRefusal.None);
            if (handoff.Fault != null) throw handoff.Fault;
            PinnedProcess pin = handoff.Pinned != null ? handoff.Pinned.Process : null;
            if (pin == null)
            {
                _registry.EndAcquisition(reservation);
                RegisterStatus unpinned = handoff.Pinned != null && handoff.Pinned.Status == NativePinStatus.Absent ? RegisterStatus.AlreadyExited : RegisterStatus.Unavailable;
                return new RegisterResult(Decided(Ended(request.Cut, cancellation), unpinned), null, OwnedRefusal.None);
            }
            bool admitted = false;
            RegisterStatus reason = RegisterStatus.Unavailable;
            OwnedRefusal refusal = OwnedRefusal.None;
            try
            {
                NativeSelf self = _host.ObserveSelf();
                if (self.Status != NativeSelfStatus.Observed) reason = RegisterStatus.Unavailable;
                else if (pin.StartTime == null) reason = RegisterStatus.Unavailable;
                else if (pin.StartTime.Value.UtcTicks != request.ExpectedStartTime.UtcTicks) reason = RegisterStatus.AlreadyExited;
                else if (self.Pid == pin.Pid) refusal = OwnedRefusal.Invalid;
                else if (Ended(request.Cut, cancellation) != CutEnd.None) reason = Decided(Ended(request.Cut, cancellation), RegisterStatus.Expired);
                else
                {
                    NativeExitOutcome observed = _host.ObserveExit(pin, request.Cut, cancellation);
                    if (observed.Status == NativeExitStatus.Exited) reason = RegisterStatus.AlreadyExited;
                    else if (observed.Status == NativeExitStatus.StillRunning)
                    {
                        CutEnd admission = Ended(request.Cut, cancellation);
                        if (admission != CutEnd.None) reason = Decided(admission, RegisterStatus.Expired);
                        else if (_registry.TryAdmit(reservation, pin)) admitted = true;
                        else refusal = OwnedRefusal.RetiredScope;
                    }
                    else if (observed.Status == NativeExitStatus.Expired) reason = RegisterStatus.Expired;
                    else if (observed.Status == NativeExitStatus.Cancelled) reason = RegisterStatus.Cancelled;
                    else reason = RegisterStatus.Unavailable;
                }
            }
            finally
            {
                if (admitted) _registry.EndAcquisition(reservation);
                else _slot.ReleaseNeverOwned(reservation, pin);
            }
            if (admitted) return new RegisterResult(RegisterStatus.Registered, Reference(pin, request.Scope), OwnedRefusal.None);
            if (refusal != OwnedRefusal.None) reason = RegisterStatus.Refused;
            RegisterStatus status = Decided(Ended(request.Cut, cancellation), reason);
            return new RegisterResult(status, null, status == RegisterStatus.Refused ? refusal : OwnedRefusal.None);
        }

        // [Constraint] Kill through every exact matching entry's retained capability, each claimed exclusively and
        //   returned unreleased; Observed only when every one answered Exited, Failed when any failed, else Unknown.
        //   No matching entry is Refused Foreign; matching entries held by another operation are Unknown, untouched.
        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Process == null || !ValidScope(request.Process.Scope)) return Intervention(InterventionStatus.Refused, null, OwnedRefusal.Invalid);
            if (request.Kind == InterventionKind.Stop) return Intervention(InterventionStatus.Refused, null, OwnedRefusal.Unsupported);
            if (request.Kind != InterventionKind.Kill) return Intervention(InterventionStatus.Refused, null, OwnedRefusal.Invalid);
            CutEnd before = Ended(request.Cut, cancellation);
            if (before != CutEnd.None) return Intervention(Decided(before, InterventionStatus.Expired), null, OwnedRefusal.None);
            bool present;
            ImmutableArray<PinnedProcess> claims = _registry.ClaimPins(request.Process, out present);
            if (!present) return Intervention(InterventionStatus.Refused, null, OwnedRefusal.Foreign);
            if (claims.Length == 0) return Intervention(InterventionStatus.Unknown, null, OwnedRefusal.None);
            bool failed = false, unobserved = false;
            NativeExitOutcome exited = null;
            int finished = 0;
            try
            {
                foreach (PinnedProcess claim in claims)
                {
                    try
                    {
                        if (Ended(request.Cut, cancellation) != CutEnd.None) unobserved = true;
                        else
                        {
                            NativeExitOutcome ended = _host.Terminate(claim, InterventionKind.Kill, request.Cut, cancellation);
                            if (ended.Status == NativeExitStatus.Exited) exited = ended;
                            else if (ended.Status == NativeExitStatus.Failed) failed = true;
                            else unobserved = true;
                        }
                    }
                    finally
                    {
                        _registry.FinishRetirement(claim, false);
                        finished++;
                    }
                }
            }
            finally
            {
                for (int at = finished; at < claims.Length; at++) _registry.FinishRetirement(claims[at], false);
            }
            InterventionStatus reason = failed ? InterventionStatus.Failed : unobserved ? InterventionStatus.Unknown : InterventionStatus.Observed;
            InterventionStatus status = Decided(Ended(request.Cut, cancellation), reason);
            return Intervention(status, status == InterventionStatus.Observed ? exited : null, OwnedRefusal.None);
        }

        // [Constraint] Order: refusal of an invalid request; then, whatever the caller's cut or token, closing the
        //   scope's admission and claiming its entries (registry), and handing those claims and the scope to the
        //   cleanup activity as one irrevocable request (IScopeCleanup.Request); only then the caller's bounded wait
        //   (AwaitSettled), and the ledger read deciding Retired or Owed with the established references, elapsed
        //   first, then cancellation. Every stop, exit observation and Release is the cleanup activity's, under its
        //   own budgets; this call never kills.
        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidScope(request.Scope)) return new RetireOwnedResult(RetireOwnedStatus.Unavailable, ImmutableArray<ProcessRef>.Empty);
            ImmutableArray<PinnedProcess> claims = _registry.ClaimRetirement(request.Scope);
            long ticket = _cleanup.Request(request.Scope, claims);
            _cleanup.AwaitSettled(request.Scope, ticket, request.Cut, cancellation);
            RetireOwnedResult ledger = _registry.ReadRetirement(request.Scope);
            CutEnd end = Ended(request.Cut, cancellation);
            if (end == CutEnd.Expired) return new RetireOwnedResult(RetireOwnedStatus.Expired, ledger.StillOwned);
            if (end == CutEnd.Withdrawn) return new RetireOwnedResult(RetireOwnedStatus.Cancelled, ledger.StillOwned);
            return ledger;
        }

        // [Constraint] Order: refusal of an invalid scope, the elapsed-first check, then the scope's containment
        //   (ClaimObservation), each with no native call: a closed scope is Refused RetiredScope, a scope in which no
        //   OwnedJob launch was ever reserved NoContainment, one with no Job owned now Unknown, one whose Job another
        //   native use holds Refused AcquisitionBusy. Otherwise one ObserveMembers round on the slot with the claim's
        //   held pins. Only a delivered round admits, and only under a passing check after it (elapsed first), its new
        //   pins becoming ordinary exact members; a round delivered after the check failed, or lost, keeps its pins
        //   owned and never admitted, and nothing stops the Job or a member. A busy or closed slot is Refused
        //   AcquisitionBusy or AcquisitionClosed with the claim returned. Members come from the ledger at the answer.
        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!ValidScope(scope)) return new ContainedMembersResult(ContainedMembersStatus.Refused, ImmutableArray<ProcessRef>.Empty, ContainedMembersCoverage.Unknown, 0, OwnedRefusal.Invalid, ObservedAt(null));
            CutEnd before = Ended(cut, cancellation);
            if (before != CutEnd.None) return Contained(scope, Decided(before, ContainedMembersStatus.Unknown), null, OwnedRefusal.None);
            ContainmentJob job;
            ImmutableArray<PinnedProcess> held;
            ContainmentView view = _registry.ClaimObservation(scope, out job, out held);
            if (view == ContainmentView.Closed) return Contained(scope, ContainedMembersStatus.Refused, null, OwnedRefusal.RetiredScope);
            if (view == ContainmentView.None) return Contained(scope, ContainedMembersStatus.NoContainment, null, OwnedRefusal.None);
            if (view == ContainmentView.Unestablished) return Contained(scope, ContainedMembersStatus.Unknown, null, OwnedRefusal.None);
            if (view == ContainmentView.Busy) return Contained(scope, ContainedMembersStatus.Refused, null, OwnedRefusal.AcquisitionBusy);
            AcquisitionStart start;
            try
            {
                start = _slot.BeginObserve(scope, job, held, cut, cancellation);
            }
            catch (Exception)
            {
                _registry.FinishObservation(scope, default(ImmutableArray<PinnedProcess>), false);
                throw;
            }
            if (start.Status != AcquisitionStartStatus.Started)
            {
                _registry.FinishObservation(scope, default(ImmutableArray<PinnedProcess>), false);
                return Contained(scope, ContainedMembersStatus.Refused, null, Unadmitted(start));
            }
            AcquisitionHandoff handoff = _slot.Await(start.Ticket);
            if (handoff.Status != HandoffStatus.Delivered) return Contained(scope, Decided(Lost(handoff.Status), ContainedMembersStatus.Unknown), null, OwnedRefusal.None);
            if (handoff.Fault != null) throw handoff.Fault;
            NativeMembership round = handoff.Membership;
            CutEnd admission = Ended(cut, cancellation);
            _registry.FinishObservation(scope, round != null ? round.Pinned : default(ImmutableArray<PinnedProcess>), admission == CutEnd.None);
            return Contained(scope, Decided(admission, Established(round)), round, OwnedRefusal.None);
        }

        // [Constraint] Protocol: claim the exact existing pins without closing the scope. For each claim, ObserveExit
        //   once under the caller's original cut; only Exited permits Release. Finish every claim even on
        //   expiry/failure; an unestablished observation/release remains owned and Owed. Released only after all
        //   matching pins returned; NoPin only when none existed. Never Terminate or create a released-process
        //   tombstone. Final answer uses elapsed-first Decide again.
        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd before = Ended(cut, cancellation);
            if (before != CutEnd.None) return before == CutEnd.Expired ? ExitPinRelease.Expired : ExitPinRelease.Cancelled;
            bool present;
            ImmutableArray<PinnedProcess> claims = _registry.ClaimPins(process, out present);
            if (!present) return ExitPinRelease.NoPin;
            if (claims.Length == 0) return ExitPinRelease.Owed;
            bool allReleased = true;
            int finished = 0;
            try
            {
                foreach (PinnedProcess claim in claims)
                {
                    bool released = false;
                    try
                    {
                        if (Ended(cut, cancellation) == CutEnd.None && _host.ObserveExit(claim, cut, cancellation).Status == NativeExitStatus.Exited)
                        {
                            _host.Release(claim);
                            released = true;
                        }
                    }
                    finally
                    {
                        _registry.FinishRetirement(claim, released);
                        if (!released) allReleased = false;
                        finished++;
                    }
                }
            }
            finally
            {
                for (int at = finished; at < claims.Length; at++) _registry.FinishRetirement(claims[at], false);
            }
            CutEnd end = Ended(cut, cancellation);
            if (end == CutEnd.Expired) return ExitPinRelease.Expired;
            if (end == CutEnd.Withdrawn) return ExitPinRelease.Cancelled;
            return allReleased ? ExitPinRelease.Released : ExitPinRelease.Owed;
        }

        private static OwnedRefusal Unadmitted(AcquisitionStart start)
        {
            return start.Status == AcquisitionStartStatus.Busy ? OwnedRefusal.AcquisitionBusy : OwnedRefusal.AcquisitionClosed;
        }

        private static OwnedRefusal LaunchRefusal(LaunchRequest request)
        {
            if (request == null || !ValidScope(request.Scope) || request.Arguments.IsDefault || request.Environment.IsDefault) return OwnedRefusal.Invalid;
            foreach (string argument in request.Arguments)
            {
                if (argument == null) return OwnedRefusal.Invalid;
            }
            for (int at = 0; at < request.Environment.Length; at++)
            {
                EnvironmentEntry entry = request.Environment[at];
                if (entry == null || string.IsNullOrEmpty(entry.Name) || entry.Value == null || Holds(entry.Name, '=')) return OwnedRefusal.Invalid;
                for (int earlier = 0; earlier < at; earlier++)
                {
                    if (string.Equals(request.Environment[earlier].Name, entry.Name, StringComparison.OrdinalIgnoreCase)) return OwnedRefusal.Invalid;
                }
            }
            if (request.Stdio != StdioInheritance.Disabled && request.Stdio != StdioInheritance.OwnedPipes) return OwnedRefusal.Invalid;
            if (request.Containment != ProcessContainment.None && request.Containment != ProcessContainment.OwnedJob) return OwnedRefusal.Invalid;
            if (!FullPath(request.Image)) return OwnedRefusal.InvalidImage;
            if (request.Stdio == StdioInheritance.OwnedPipes) return OwnedRefusal.Unsupported;
            return OwnedRefusal.None;
        }

        // [Constraint] A drive path (letter, colon, backslash) or a UNC path (two backslashes), with no quote or NUL.
        private static bool FullPath(string image)
        {
            if (string.IsNullOrEmpty(image) || Holds(image, '"') || Holds(image, '\0')) return false;
            bool drive = image.Length >= 4 && ((image[0] >= 'A' && image[0] <= 'Z') || (image[0] >= 'a' && image[0] <= 'z')) && image[1] == ':' && image[2] == '\\';
            bool unc = image.Length >= 5 && image[0] == '\\' && image[1] == '\\' && image[2] != '\\';
            return drive || unc;
        }

        private static bool Holds(string text, char wanted)
        {
            for (int at = 0; at < text.Length; at++)
            {
                if (text[at] == wanted) return true;
            }
            return false;
        }

        private static bool ValidScope(OwnedScope scope)
        {
            return scope != null && !string.IsNullOrEmpty(scope.ScopeId) && (scope.Kind == OwnedScopeKind.Execution || scope.Kind == OwnedScopeKind.SharedWorker);
        }

        private static ProcessRef Reference(PinnedProcess process, OwnedScope scope)
        {
            return new ProcessRef(process.Pid, process.StartTime.Value, scope);
        }

        private static LaunchStatus NotCreated(NativeLaunchOutcome outcome)
        {
            if (outcome == null || outcome.Status == NativeLaunchStatus.Created) return LaunchStatus.Unknown;
            if (outcome.Status == NativeLaunchStatus.Failed) return LaunchStatus.Failed;
            return outcome.Status == NativeLaunchStatus.Cancelled ? LaunchStatus.Cancelled : LaunchStatus.Expired;
        }

        private static LaunchStatus NotCreated(NativeContainedLaunch outcome)
        {
            if (outcome == null || outcome.Status == NativeLaunchStatus.Created) return LaunchStatus.Unknown;
            if (outcome.Status == NativeLaunchStatus.Failed) return LaunchStatus.Failed;
            return outcome.Status == NativeLaunchStatus.Cancelled ? LaunchStatus.Cancelled : LaunchStatus.Expired;
        }

        // [Constraint] How a caller lost its handoff, as the cut end it classifies: closure ended no cut.
        private static CutEnd Lost(HandoffStatus status)
        {
            if (status == HandoffStatus.Lapsed) return CutEnd.Expired;
            return status == HandoffStatus.Withdrawn ? CutEnd.Withdrawn : CutEnd.None;
        }

        private static LaunchStatus Decided(CutEnd end, LaunchStatus established)
        {
            if (end == CutEnd.Expired) return LaunchStatus.Expired;
            return end == CutEnd.Withdrawn ? LaunchStatus.Cancelled : established;
        }

        private static RegisterStatus Decided(CutEnd end, RegisterStatus established)
        {
            if (end == CutEnd.Expired) return RegisterStatus.Expired;
            return end == CutEnd.Withdrawn ? RegisterStatus.Cancelled : established;
        }

        private static InterventionStatus Decided(CutEnd end, InterventionStatus established)
        {
            if (end == CutEnd.Expired) return InterventionStatus.Expired;
            return end == CutEnd.Withdrawn ? InterventionStatus.Cancelled : established;
        }


        private static ContainedMembersStatus Established(NativeMembership round)
        {
            if (round == null) return ContainedMembersStatus.Unknown;
            if (round.Status == NativeMembershipStatus.Observed) return ContainedMembersStatus.Observed;
            if (round.Status == NativeMembershipStatus.Failed) return ContainedMembersStatus.Failed;
            return round.Status == NativeMembershipStatus.Cancelled ? ContainedMembersStatus.Cancelled : ContainedMembersStatus.Expired;
        }

        private static ContainedMembersStatus Decided(CutEnd end, ContainedMembersStatus established)
        {
            if (end == CutEnd.Expired) return ContainedMembersStatus.Expired;
            return end == CutEnd.Withdrawn ? ContainedMembersStatus.Cancelled : established;
        }

        // [Constraint] Members from the ledger at the answer; Partial coverage only with Observed; the round's error
        //   only with Failed; its answer time only when a round ran, else Unavailable.
        private ContainedMembersResult Contained(OwnedScope scope, ContainedMembersStatus status, NativeMembership round, OwnedRefusal refusal)
        {
            bool partial = status == ContainedMembersStatus.Observed && round != null && round.Coverage == MembershipCoverage.Partial;
            int error = status == ContainedMembersStatus.Failed && round != null ? round.Win32Error : 0;
            return new ContainedMembersResult(status, _registry.ContainedMembers(scope), partial ? ContainedMembersCoverage.Partial : ContainedMembersCoverage.Unknown, error, refusal, ObservedAt(round));
        }

        private static ObservationTime ObservedAt(NativeMembership round)
        {
            return round == null
                ? new ObservationTime("", false, 0, 0, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1))
                : new ObservationTime("", false, 0, 0, Disposition.Observed, round.ObservedUtc, round.ObservedUtc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        // [Constraint] An observed exit is a UTC point at the port's observation instant; anything else is Unavailable.
        private static InterveneResult Intervention(InterventionStatus status, NativeExitOutcome exited, OwnedRefusal refusal)
        {
            ObservationTime observed = exited == null
                ? new ObservationTime("", false, 0, 0, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1))
                : new ObservationTime("", false, 0, 0, Disposition.Observed, exited.ObservedUtc, exited.ObservedUtc, TimeShape.Point, TimeSpan.FromTicks(1));
            return new InterveneResult(status, observed, refusal);
        }

        private CutEnd Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private static IndependentLaunchDisposition Decided(CutEnd end, IndependentLaunchDisposition established)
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
