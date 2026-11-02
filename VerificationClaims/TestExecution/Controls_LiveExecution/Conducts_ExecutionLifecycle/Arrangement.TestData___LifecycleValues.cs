//◆ Closed typed values of the real producer shapes this unit receives: identities, admissions, results and facts.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.BrowserAutomation.Operates_BrowserSessions;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal static class LifecycleValues
    {
        internal const string ClockDomain = "mega-clock-test";
        internal const string ExecutionId = "exec-mi31";
        internal const string ActivationId = "activation-mi31";
        internal static readonly DateTimeOffset Birth = new DateTimeOffset(2026, 10, 31, 17, 0, 0, TimeSpan.Zero);

        //◆ A persisted observation at one persisted 100 ns coordinate of this domain. Its ticks are deliberately
        //◆ not the raw TimeProvider units a MonotonicCut carries.
        internal static ObservationTime At(long receiptTick)
        {
            DateTimeOffset utc = Birth.AddTicks(receiptTick);
            return new ObservationTime(ClockDomain, true, receiptTick, receiptTick, Disposition.Observed, utc, utc,
                TimeShape.Point, TimeSpan.Zero);
        }

        //◆ The same observation with its producing clock domain unestablished; no domain is substituted.
        internal static ObservationTime AtWithoutDomain(long receiptTick)
        {
            DateTimeOffset utc = Birth.AddTicks(receiptTick);
            return new ObservationTime(null, true, receiptTick, receiptTick, Disposition.Observed, utc, utc,
                TimeShape.Point, TimeSpan.Zero);
        }

        internal static StorageRoot Root()
        { return new StorageRoot("C:/MW/t/mi31-lifecycle-01/store"); }

        internal static ExecutionBinding Binding()
        { return new ExecutionBinding(Root(), ExecutionId, ActivationId); }

        internal static OwnedScope Scope()
        { return new OwnedScope(ExecutionId, OwnedScopeKind.Execution); }

        internal static ProcessRef Process(int pid)
        { return new ProcessRef(pid, Birth, Scope()); }

        internal static ParticipantIdentity Participant(int pid, string role)
        { return new ParticipantIdentity(pid, Birth, role); }

        internal static ExternalReferences References()
        { return new ExternalReferences("run-1", "test-1", "attempt-1"); }

        //◆ The activation an accepted Activate would have retained. Its armed coordinate is a persisted receipt
        //◆ tick of this domain, never the raw TimeProvider timestamp the live cut carries.
        internal static ActivationSnapshot Activation(long armedReceiptTick, TimeSpan duration,
            int softFailureMaximum)
        {
            return new ActivationSnapshot(Binding(), "invocation-1", References(),
                new LifecycleSettings(duration, false, softFailureMaximum, false),
                new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null,
                    InvalidSettingsReason.None),
                new DeadlineCoordinates(armedReceiptTick, ClockDomain, duration),
                Participant(4242, "runtime-host"), Participant(1111, "runner"), At(armedReceiptTick), 1,
                "meaning-digest-1");
        }

        //◆ A durable activation header of another invocation and another clock domain: historical evidence only.
        internal static ActivationSnapshot ForeignDurableActivation(long armedReceiptTick, TimeSpan duration)
        {
            ExecutionBinding binding = new ExecutionBinding(Root(), "exec-historical", "activation-historical");
            DateTimeOffset utc = Birth.AddTicks(armedReceiptTick);
            return new ActivationSnapshot(binding, "invocation-historical", References(),
                new LifecycleSettings(duration, false, 4, false),
                new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "digest-historical", null,
                    InvalidSettingsReason.None),
                new DeadlineCoordinates(armedReceiptTick, "mega-clock-another-process", duration),
                Participant(9999, "runtime-host"), Participant(8888, "runner"),
                new ObservationTime("mega-clock-another-process", true, armedReceiptTick, armedReceiptTick,
                    Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.Zero),
                1, "meaning-digest-historical");
        }

        //◆ One browser loss exactly as the browser reports it: its own sequence, received and source times, the
        //◆ exact participant birth identity, the session it concerns and the closure context it was received in.
        internal static BrowserLoss Loss(long sequence, BrowserLossKind kind, int pid, long receiptTick,
            string sessionId, int occurrence)
        {
            return new BrowserLoss(sequence, kind,
                new SessionRef(ExecutionId, sessionId, occurrence), Process(pid), At(receiptTick),
                At(receiptTick + 5), ClosureScope.None, null, null);
        }

        //◆ A resolved policy whose only term is one per-run BrowserDiagnostics obligation at the given
        //◆ requirement. It is the activation's own frozen policy, which is the only place a diagnostics gap may
        //◆ take its requirement from.
        internal static PolicyResolutionResult DiagnosticsPolicy(EvidenceRequirement requirement)
        {
            return new PolicyResolutionResult(PolicyResolutionStatus.Resolved, "policy-digest-1",
                new PolicyTerms("v1", ImmutableArray.Create(
                    new EvidenceObligation(EvidenceSourceKind.BrowserDiagnostics, requirement, null)),
                    null, null, null),
                InvalidSettingsReason.None);
        }

        //◆ A resolved policy whose admission terms carry this worker idle linger and no evidence obligation. It
        //◆ is the only place an activation's frozen idle bound can come from, and a case reads the value back
        //◆ from the activation rather than from this argument.
        internal static PolicyResolutionResult AdmissionPolicy(TimeSpan workerIdleBound)
        {
            return new PolicyResolutionResult(PolicyResolutionStatus.Resolved, "policy-digest-admission",
                new PolicyTerms("v1", ImmutableArray<EvidenceObligation>.Empty, null, null,
                    new AdmissionTerms(90, 95, "machine-wide", workerIdleBound)),
                InvalidSettingsReason.None);
        }

        //◆ One console or page-error callback exactly as the browser reports it: the producer's own sequence over
        //◆ all of its pages, the exact session (id and occurrence) whose page produced it, and the receipt
        //◆ reading of the observer that took it. No command is named, because none owns it.
        internal static SessionDiagnosticEvent Diagnostic(long sequence, string sessionId, int occurrence,
            string kind, string message, long receiptTick)
        {
            return new SessionDiagnosticEvent(sequence, new SessionRef(ExecutionId, sessionId, occurrence),
                kind, message, 0, At(receiptTick));
        }

        //◆ The same callback with no clock reading obtained for it, which must stay absent rather than acquire
        //◆ an invented time on the way to the record.
        internal static SessionDiagnosticEvent DiagnosticWithoutTime(long sequence, string sessionId,
            int occurrence, string kind, string message)
        {
            return new SessionDiagnosticEvent(sequence, new SessionRef(ExecutionId, sessionId, occurrence),
                kind, message, 0, null);
        }

        internal static CommandReference Command(string admissionId, long sequence)
        { return new CommandReference(ExecutionId, admissionId, sequence); }

        internal static ProtectedCommandMeaning Meaning(string authoredId, CommandIntent intent, string target)
        {
            return new ProtectedCommandMeaning(authoredId, 7, intent, "command-text", target, "group-1",
                "session-1", null, WaitIntent.NotAWait, "page-1", ImmutableArray<string>.Empty, null,
                TimeSpan.FromSeconds(10), "default", null);
        }

        internal static CommandAdmission Admission(string admissionId, long sequence, long startedTick,
            EffectiveClassification classification, CommandIntent intent)
        {
            return new CommandAdmission(Command(admissionId, sequence), Meaning(admissionId, intent, "target-1"),
                classification, At(startedTick), 1);
        }

        internal static ObservedSession Session(string sessionId, int occurrence)
        { return new ObservedSession(sessionId, occurrence); }

        //◆ Provider facts exactly as a line supplies them; a read-only or definite pre-dispatch result carries no
        //◆ issuance, so no attempt identity is present to fabricate.
        internal static CommandObservations Observations(string providerCode, long observedTick,
            ObservedSession session, bool completionObserved)
        {
            return new CommandObservations(providerCode, ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.Observed,
                ImmutableArray<ResultPoll>.Empty, session, At(observedTick), true, completionObserved,
                TimeSpan.FromMilliseconds(40), At(observedTick));
        }

        internal static ObjectiveResult Result(ObjectiveResultKind kind, CommandObservations observations)
        { return new ObjectiveResult(kind, observations); }

        //◆ The capture closure a retiring capture owner answers with, as the handoff must carry it.
        internal static CaptureClosure CaptureClosed(long cutoffReceiptTick)
        {
            return new CaptureClosure("capture-closed", 1, At(cutoffReceiptTick), CaptureClosureReason.Deadline,
                ImmutableArray<string>.Empty, ImmutableArray<string>.Empty, ImmutableArray<string>.Empty);
        }

        internal static CommandOutcomeSummary Summary(int softFailureCount, bool supportedFailure, int unresolved)
        { return new CommandOutcomeSummary(softFailureCount, supportedFailure, unresolved); }

        internal static TerminalProposal Proposal(TerminalOutcome outcome, long admittedThroughSequence,
            long observedTick, BasisKind kind, string factId)
        {
            return new TerminalProposal(outcome, admittedThroughSequence, At(observedTick),
                new TerminalBasis(kind, factId));
        }

        internal static ExecutionDecision Decision(ContinuationKind continuation, CommandOutcomeSummary next,
            TerminalProposal terminal)
        { return new ExecutionDecision(continuation, next, terminal); }

        internal static AuthoredLine Line(string authoredId, string target)
        {
            return new AuthoredLine(authoredId, 7, "command-text", CommandIntent.EnterText, WaitIntent.NotAWait,
                TimeSpan.FromSeconds(10), target, null, ImmutableArray<string>.Empty, "group-1", "page-1",
                ImmutableArray<string>.Empty, null, null);
        }

        internal static RunnerPredecessor UnreleasedPredecessor()
        {
            return new RunnerPredecessor(PredecessorStanding.Unreleased, "invocation-0",
                new ExecutionBinding(Root(), "exec-previous", "activation-previous"), "terminal-previous", true,
                Process(2222));
        }
    }
}
