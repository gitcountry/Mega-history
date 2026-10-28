// ◆ Pure translation between the lifecycle's collaborators and its own record: the effective lifecycle settings
//   (REQ-020/021 defaults and ranges), fact values and identities, observations from frozen readings, the frozen
//   policy, trigger classes, stop standings and release blockers.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal static class LifecycleTranslation
    {
        // [Constraint] one identity per fact of this execution's lifecycle, stable across retries (an exact resend is
        //   ExistingFact): the ending's own facts by name, a loss by its browser sequence, a Cleanup by its change
        //   count.
        internal const string NormalEndIdentity = "normal-end";
        internal const string DeadlineIdentity = "deadline";
        internal const string InterventionIdentity = "intervention";
        internal const string DeliveryIdentity = "terminal-delivery";

        internal static string LossIdentity(long sequence)
        {
            return "loss:" + sequence.ToString(CultureInfo.InvariantCulture);
        }

        internal static string CleanupIdentity(int change)
        {
            return "cleanup:" + change.ToString(CultureInfo.InvariantCulture);
        }

        // [Constraint] the exact associated process and neutral kind identify one fact, independently of poll time.
        //   UTC ticks identify birth; the stored participant retains its original offset. Execution IDs are derived
        //   ASCII, folded for their existing case-insensitive identity. The six-part tuple is normative on
        //   IExecutionRecoveryRecord.RecordRecoveredProcessObservation; this owner conforms independently.
        internal static string ProcessObservationIdentity(ExecutionBinding binding, string role, ProcessRef process, BoundaryObservationKind kind)
        {
            return ValueDigest.Of(ImmutableArray.Create(LowerExecution(binding.ExecutionId), "process-observation", role,
                process.Pid.ToString(CultureInfo.InvariantCulture), process.StartTime.UtcTicks.ToString(CultureInfo.InvariantCulture), ProcessObservationName(kind)));
        }

        private static string LowerExecution(string execution)
        {
            char[] folded = new char[execution.Length];
            for (int i = 0; i < execution.Length; i++)
            {
                char value = execution[i];
                folded[i] = value >= 'A' && value <= 'Z' ? (char)(value - 'A' + 'a') : value;
            }
            return new string(folded);
        }

        private static string ProcessObservationName(BoundaryObservationKind kind)
        {
            switch (kind)
            {
                case BoundaryObservationKind.ProcessIdentityObserved: return "ProcessIdentityObserved";
                case BoundaryObservationKind.ProcessExitObserved: return "ProcessExitObserved";
                case BoundaryObservationKind.ProcessNotPresent: return "ProcessNotPresent";
                default: throw new ArgumentException("Unsupported neutral process observation", nameof(kind));
            }
        }

        internal static LifecycleFact HostAssociation(ExecutionBinding binding, ProcessRef self, ObservationTime observed)
        {
            return ProcessFact(binding, self, "RuntimeHost", BoundaryKind.RuntimeHost,
                BoundaryObservationKind.ProcessIdentityObserved, Unavailable(), observed);
        }

        // [Constraint] only an actual exact associated standing is supplied here. NotPresent stays distinct from an
        //   exit; absence/unknown/alive is never inferred to be a control loss, occurrence or ownership assertion.
        internal static LifecycleFact RunnerObservation(ExecutionBinding binding, ProcessStanding standing)
        {
            if (standing == null || standing.Process == null || standing.Process.Pid <= 0 || standing.Process.StartTime == default(DateTimeOffset)) return null;
            BoundaryObservationKind kind;
            if (standing.State == ProcessState.Exited) kind = BoundaryObservationKind.ProcessExitObserved;
            else if (standing.State == ProcessState.NotPresent) kind = BoundaryObservationKind.ProcessNotPresent;
            else return null;
            return ProcessFact(binding, standing.Process, "Runner", BoundaryKind.Runner, kind,
                standing.SourceTime ?? Unavailable(), standing.Observed ?? Unavailable());
        }

        private static LifecycleFact ProcessFact(ExecutionBinding binding, ProcessRef process, string role, BoundaryKind boundary,
            BoundaryObservationKind kind, ObservationTime source, ObservationTime observed)
        {
            return new LifecycleFact(ProcessObservationIdentity(binding, role, process, kind), LifecycleFactKind.BoundaryObservation,
                boundary, kind, ObservedEffect.None, TerminalDeliveryStanding.None, null,
                new ParticipantIdentity(process.Pid, process.StartTime, role), null, observed, source, null,
                OwnClosureScope.None, null, null, null, 0);
        }

        // [Constraint] an observation built from one raw TimeProvider timestamp the lifecycle froze (the normal end's
        //   receipt, the lapse): its tick converted once to persisted units, the held clock domain kept exactly (null
        //   or empty stays unestablished; none is invented), no source time, UTC Unavailable, and a precision of one
        //   timestamp period, never finer than one unit.
        internal static ObservationTime Reading(long timestamp, long frequency, string domain)
        {
            long units = ObservedDuration.ToPersistedUnits(timestamp, frequency);
            long period = (TimeSpan.TicksPerSecond + frequency - 1) / frequency;
            if (period < 1) period = 1;
            return new ObservationTime(domain, false, 0, units, Disposition.Unavailable, new DateTimeOffset(), new DateTimeOffset(), TimeShape.Point, TimeSpan.FromTicks(period));
        }

        // [Constraint] the record's Unavailable observation: SourceKnown false, an empty domain, UTC Unavailable.
        internal static ObservationTime Unavailable()
        {
            return new ObservationTime("", false, 0, 0, Disposition.Unavailable, new DateTimeOffset(), new DateTimeOffset(), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        // [Constraint] history only: the cut's entry timestamp in persisted units, the domain of the S2 reading and
        //   the execution duration; never a live bound.
        internal static DeadlineCoordinates Coordinates(MonotonicCut cut, long frequency, string domain, TimeSpan duration)
        {
            return new DeadlineCoordinates(ObservedDuration.ToPersistedUnits(cut.EntryTimestamp, frequency), domain, duration);
        }

        // [Constraint] facts from the execution's own ending use OwnClosureScope Execution with the frozen cutoff as
        //   the closure's beginning; they name no session, command or participant.
        internal static LifecycleFact NormalEnd(ObservationTime receipt)
        {
            return Own(NormalEndIdentity, LifecycleFactKind.NormalEnd, ObservedEffect.None, TerminalDeliveryStanding.None, receipt, receipt);
        }

        internal static LifecycleFact Deadline(ObservationTime lapse)
        {
            return Own(DeadlineIdentity, LifecycleFactKind.Deadline, ObservedEffect.None, TerminalDeliveryStanding.None, lapse, lapse);
        }

        // [Constraint] the deadline course's intervention as D2's Intervene answered it: its observation when it
        //   carried one, otherwise the lapse at which the stop was requested; NothingOutstanding records no fact. No
        //   answer (Intervene threw or answered nothing) is an Unknown effect at the lapse, never "nothing to stop".
        internal static LifecycleFact Intervention(BrowserInterveneAnswer answer, ObservationTime lapse)
        {
            if (answer == null) return Own(InterventionIdentity, LifecycleFactKind.Intervention, ObservedEffect.Unknown, TerminalDeliveryStanding.None, lapse, lapse);
            ObservationTime observed = answer.Observed ?? lapse;
            return Own(InterventionIdentity, LifecycleFactKind.Intervention, Effect(answer.Status), TerminalDeliveryStanding.None, observed, lapse);
        }

        internal static LifecycleFact Cleanup(int change, ObservedEffect effect, ObservationTime observed, ObservationTime cutoff)
        {
            return Own(CleanupIdentity(change), LifecycleFactKind.Cleanup, effect, TerminalDeliveryStanding.None, observed, cutoff);
        }

        internal static LifecycleFact Delivery(TerminalDeliveryStanding delivery, ObservationTime observed, ObservationTime cutoff)
        {
            return Own(DeliveryIdentity, LifecycleFactKind.TerminalDelivery, ObservedEffect.None, delivery, observed, cutoff);
        }

        // [Constraint] one browser loss as the BoundaryObservation that ExecutionLifecycle's Losses declare (kind to
        //   boundary and observation, its own times, closure and session); Command is the attribution as answered.
        //   Only MemberExited can name an established process here; BrowserMember claims no specific browser role.
        internal static LifecycleFact Loss(BrowserLoss loss, CommandReference command)
        {
            BoundaryKind boundary = loss.Kind == BrowserLossKind.PageClosed ? BoundaryKind.PageLifecycle : BoundaryKind.Chrome;
            BoundaryObservationKind observation = loss.Kind == BrowserLossKind.ControlDisconnected ? BoundaryObservationKind.Disconnected : BoundaryObservationKind.StopObserved;
            ObservationTime source = loss.SourceTime ?? Unavailable();
            ObservationTime began = loss.ClosureBegan ?? Unavailable();
            ParticipantIdentity participant = loss.Kind == BrowserLossKind.MemberExited && loss.Participant != null
                ? new ParticipantIdentity(loss.Participant.Pid, loss.Participant.StartTime, "BrowserMember") : null;
            return new LifecycleFact(LossIdentity(loss.Sequence), LifecycleFactKind.BoundaryObservation, boundary, observation, ObservedEffect.None,
                TerminalDeliveryStanding.None, null, participant, command, loss.Received, source, began, Scope(loss.ClosureScope), Session(loss.ClosureTarget), Session(loss.Session), null, 0);
        }

        internal static ObservedSession Session(SessionRef session)
        {
            return session == null ? null : new ObservedSession(session.SessionId, session.Occurrence);
        }

        // [Constraint] a loss received at or before the normal end's receipt, by receipt ticks of one clock domain
        //   (an order of receipts, never of occurrence). Ticks of unestablished or different domains have no order:
        //   such a loss counts as received before, so it is never moved behind the terminal (a loss with no
        //   attributed command elects nothing either way).
        internal static bool ReceivedBefore(ObservationTime received, ObservationTime receipt)
        {
            if (received == null || receipt == null) return true;
            if (string.IsNullOrEmpty(received.ClockDomain) || !string.Equals(received.ClockDomain, receipt.ClockDomain, StringComparison.Ordinal)) return true;
            return received.ReceiptTick <= receipt.ReceiptTick;
        }

        // [Constraint] REQ-021: the whole-execution production default is exactly 20 minutes, with accepted overrides
        //   from 20 seconds through 20 minutes inclusive.
        private const long DefaultExecutionTicks = 20 * 60 * TimeSpan.TicksPerSecond;
        private const long ShortestExecutionTicks = 20 * TimeSpan.TicksPerSecond;
        private const long LongestExecutionTicks = DefaultExecutionTicks;
        // [Constraint] REQ-020: the continuation counter's global default soft maximum is 4; a per-execution override
        //   is an integer from 0 through 4.
        private const int DefaultSoftFailureMaximum = 4;
        private const int LargestSoftFailureMaximum = 4;

        // [Constraint] the activation's effective lifecycle settings, the only values the lifecycle stamps, compares
        //   and freezes: a value not overridden is the default above and the request's carried value is ignored; an
        //   overridden value is taken exactly when inside its range. Null when any override is outside its range
        //   (never clamped), so the caller refuses the request.
        internal static LifecycleSettings Settings(RunActivationRequest request)
        {
            TimeSpan duration = TimeSpan.FromTicks(DefaultExecutionTicks);
            if (request.DurationOverridden)
            {
                if (request.Duration.Ticks < ShortestExecutionTicks || request.Duration.Ticks > LongestExecutionTicks) return null;
                duration = request.Duration;
            }
            int softMaximum = DefaultSoftFailureMaximum;
            if (request.SoftMaximumOverridden)
            {
                if (request.SoftMaximum < 0 || request.SoftMaximum > LargestSoftFailureMaximum) return null;
                softMaximum = request.SoftMaximum;
            }
            return new LifecycleSettings(duration, request.DurationOverridden, softMaximum, request.SoftMaximumOverridden);
        }

        // [Constraint] the resolution exactly as ResolvePolicy answered it; Expired and Cancelled are no resolution
        //   and are never frozen (the caller answers them).
        internal static FrozenPolicyResolution Frozen(PolicyResolutionResult result)
        {
            FrozenPolicyKind kind;
            switch (result.Status)
            {
                case PolicyResolutionStatus.Resolved: kind = FrozenPolicyKind.Resolved; break;
                case PolicyResolutionStatus.NoConfiguredCoverage: kind = FrozenPolicyKind.NoConfiguredCoverage; break;
                case PolicyResolutionStatus.Invalid: kind = FrozenPolicyKind.Invalid; break;
                case PolicyResolutionStatus.Incompatible: kind = FrozenPolicyKind.Incompatible; break;
                default: kind = FrozenPolicyKind.Unavailable; break;
            }
            return new FrozenPolicyResolution(kind, result.Digest, result.Terms, result.InvalidReason);
        }

        internal static bool Resolution(PolicyResolutionStatus status)
        {
            return status != PolicyResolutionStatus.Expired && status != PolicyResolutionStatus.Cancelled;
        }

        internal static RefusalExplanation Explain(AuthorityRefusal refusal)
        {
            switch (refusal)
            {
                case AuthorityRefusal.Invalid: return RefusalExplanation.Invalid;
                case AuthorityRefusal.Foreign: return RefusalExplanation.Foreign;
                default: return RefusalExplanation.None;
            }
        }

        // [Constraint] Intervene's answer in StopStanding's declared vocabulary (its home: Value.Data___RunControl):
        //   Observed, Failed or Unknown as answered; Requested for NothingOutstanding; Unknown when there is no answer
        //   (Intervene threw or answered nothing), since a request was not established.
        internal static StopStanding Stop(BrowserInterveneAnswer answer)
        {
            if (answer == null) return StopStanding.Unknown;
            switch (answer.Status)
            {
                case BrowserInterveneStatus.Observed: return StopStanding.Observed;
                case BrowserInterveneStatus.Failed: return StopStanding.Failed;
                case BrowserInterveneStatus.Unknown: return StopStanding.Unknown;
                default: return StopStanding.Requested;
            }
        }

        internal static ObservedEffect Effect(BrowserInterveneStatus status)
        {
            switch (status)
            {
                case BrowserInterveneStatus.Observed: return ObservedEffect.Observed;
                case BrowserInterveneStatus.Failed: return ObservedEffect.Failed;
                case BrowserInterveneStatus.Unknown: return ObservedEffect.Unknown;
                default: return ObservedEffect.None;
            }
        }

        // [Constraint] the TerminalClass (ExecutionLifecycle step 3, which owns the mapping under Root's TerminalClass
        //   ruling) of the committed command an elected terminal's selected basis names: a translation of established
        //   record facts, never a fresh classification or election, and not EI's own trigger classification. A command
        //   classified ContinuationPermitted gives ContinuationThreshold; any other electing command (Blocking or
        //   Neutral) gives BlockingFailure; no command, no class.
        internal static TriggerClass? CommandClass(CommandFact command)
        {
            if (command == null || command.Admission == null) return null;
            return command.Admission.Classification == EffectiveClassification.ContinuationPermitted ? TriggerClass.ContinuationThreshold : TriggerClass.BlockingFailure;
        }

        // [Constraint] the TerminalClass of the lifecycle fact an elected terminal's selected basis names (the same
        //   step 3 translation): a Deadline gives ExecutionTimeout; an electing required-boundary or loss observation
        //   (an established necessary loss of a required boundary, or a recovery's LiveAuthorityEnded) gives
        //   InterruptionOrBoundaryLoss; NormalEnd and every other fact give none.
        internal static TriggerClass? LifecycleClass(LifecycleFact fact)
        {
            if (fact == null) return null;
            if (fact.Kind == LifecycleFactKind.Deadline) return TriggerClass.ExecutionTimeout;
            return fact.Kind == LifecycleFactKind.BoundaryObservation ? TriggerClass.InterruptionOrBoundaryLoss : (TriggerClass?)null;
        }

        // [Constraint] `blockers` with `added` once more (unchanged when already named).
        internal static ImmutableArray<ReleaseBlocker> With(ImmutableArray<ReleaseBlocker> blockers, ReleaseBlocker added)
        {
            if (blockers.IsDefault) return ImmutableArray.Create(added);
            for (int i = 0; i < blockers.Length; i++)
            {
                if (blockers[i] == added) return blockers;
            }
            ReleaseBlocker[] grown = new ReleaseBlocker[blockers.Length + 1];
            for (int i = 0; i < blockers.Length; i++) grown[i] = blockers[i];
            grown[blockers.Length] = added;
            return ImmutableArray.Create(grown);
        }

        // [Constraint] `blockers` with each of `added` once more, in order (unchanged when already named).
        internal static ImmutableArray<ReleaseBlocker> With(ImmutableArray<ReleaseBlocker> blockers, ImmutableArray<ReleaseBlocker> added)
        {
            if (added.IsDefault) return blockers;
            foreach (ReleaseBlocker blocker in added) blockers = With(blockers, blocker);
            return blockers;
        }

        // [Constraint] the handoff's blockers in the release vocabulary, each named once and in a fixed order;
        //   HandoffOwed is always among them.
        internal static ImmutableArray<ReleaseBlocker> Blockers(ImmutableArray<HandoffBlocker> handoff)
        {
            bool terminal = false, writers = false, cleanup = false, producers = false;
            if (!handoff.IsDefault)
            {
                for (int i = 0; i < handoff.Length; i++)
                {
                    switch (handoff[i])
                    {
                        case HandoffBlocker.TerminalNotDurable: terminal = true; break;
                        case HandoffBlocker.WritersNotRetired: writers = true; break;
                        case HandoffBlocker.CleanupNotObserved: cleanup = true; break;
                        case HandoffBlocker.ProducersNotRetired: producers = true; break;
                    }
                }
            }
            int count = 1 + (terminal ? 1 : 0) + (writers ? 1 : 0) + (cleanup ? 1 : 0) + (producers ? 1 : 0);
            ReleaseBlocker[] mapped = new ReleaseBlocker[count];
            int next = 0;
            if (producers) mapped[next++] = ReleaseBlocker.CaptureOwed;
            if (cleanup) mapped[next++] = ReleaseBlocker.CleanupNotObserved;
            if (writers) mapped[next++] = ReleaseBlocker.WritersOwed;
            mapped[next++] = ReleaseBlocker.HandoffOwed;
            if (terminal) mapped[next] = ReleaseBlocker.TerminalOwed;
            return ImmutableArray.Create(mapped);
        }

        // [Constraint] the held runner's own standing in an ObserveProcesses answer, matched by exact PID and start
        //   time; null when the reading is not Found or names it not.
        internal static ProcessStanding StandingOf(ObserveProcessesResult result, ProcessRef runner)
        {
            if (result == null || runner == null || result.Status != ReadingStatus.Found || result.Standings.IsDefault) return null;
            for (int i = 0; i < result.Standings.Length; i++)
            {
                ProcessStanding standing = result.Standings[i];
                if (standing == null || standing.Process == null) continue;
                if (standing.Process.Pid == runner.Pid && standing.Process.StartTime.Equals(runner.StartTime)) return standing;
            }
            return null;
        }

        // [Constraint] the outcome of a store write that may still have landed: only an established answer counts;
        //   Uncertain, Unavailable, Expired and Cancelled stay owed and are resent unchanged.
        internal static bool Established(LifecycleStatus status)
        {
            return status == LifecycleStatus.Accepted || status == LifecycleStatus.ExistingFact || status == LifecycleStatus.AppendedAfterTerminal;
        }

        private static LifecycleFact Own(string identity, LifecycleFactKind kind, ObservedEffect effect, TerminalDeliveryStanding delivery, ObservationTime observed, ObservationTime closureBegan)
        {
            return new LifecycleFact(identity, kind, BoundaryKind.None, BoundaryObservationKind.None, effect, delivery, null, null, null, observed, Unavailable(), closureBegan, OwnClosureScope.Execution, null, null, null, 0);
        }

        private static OwnClosureScope Scope(ClosureScope scope)
        {
            switch (scope)
            {
                case ClosureScope.Session: return OwnClosureScope.Session;
                case ClosureScope.Execution: return OwnClosureScope.Execution;
                default: return OwnClosureScope.None;
            }
        }
    }
}
