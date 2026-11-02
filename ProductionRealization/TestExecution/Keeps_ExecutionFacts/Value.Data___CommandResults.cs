//◆ Keep objective conclusions, actual observations, uncertainty and continuation distinct.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public enum ObjectiveResultKind { Succeeded, Failed, WaitExpired, Unobservable }
    public enum CommandStage { Admitted, Issued, Completed, Uncertain }
    public enum ContinuationKind { Continue, Stop }
    public enum UncertaintyKind { None, DeliveryUnconfirmed, CompletionUnobserved, ProviderLost }

    public sealed class ComparisonCell
    {
        public ComparisonCell(int row,
            string column,
            string protectedExpected,
            Disposition observation,
            string protectedObserved,
            string matcher,
            bool matched)
        { Row = row;
            Column = column;
            ProtectedExpected = protectedExpected;
            Observation = observation;
            ProtectedObserved = protectedObserved;
            Matcher = matcher;
            Matched = matched;
            }
        public int Row { get; }
        public string Column { get; }
        public string ProtectedExpected { get; }
        public Disposition Observation { get; }
        public string ProtectedObserved { get; }
        public string Matcher { get; }
        public bool Matched { get; }
    }

    public sealed class CommandDetail
    {
        public CommandDetail(string identity,
            string parentIdentity,
            string stage,
            Disposition observation,
            ObservationTime observed,
            ImmutableArray<ComparisonCell> cells)
        { Identity = identity;
            ParentIdentity = parentIdentity;
            Stage = stage;
            Observation = observation;
            Observed = observed;
            Cells = cells;
            }
        public string Identity { get; }
        public string ParentIdentity { get; }
        public string Stage { get; }
        public Disposition Observation { get; }
        public ObservationTime Observed { get; }
        public ImmutableArray<ComparisonCell> Cells { get; }
    }
    public sealed class ResultDiagnostic
    {
        public ResultDiagnostic(string kind,
            string message,
            int omittedBytes,
            ObservationTime observed) { Kind = kind;
            Message = message;
            OmittedBytes = omittedBytes;
            Observed = observed;
            }
        public string Kind { get; }
        public string Message { get; }
        public int OmittedBytes { get; }
        public ObservationTime Observed { get; }
    }
    public enum DiagnosticsCollection { NotApplicable, Observed, Interrupted, NotCollected }
    public sealed class ResultPoll
    {
        public ResultPoll(int index,
            bool satisfied,
            ObservationTime observed) { Index = index;
            Satisfied = satisfied;
            Observed = observed;
            }
        public int Index { get; }
        public bool Satisfied { get; }
        public ObservationTime Observed { get; }
    }
    public sealed class CommandObservations
    {
        public CommandObservations(string providerCode,
            ImmutableArray<CommandDetail> details,
            ImmutableArray<ResultDiagnostic> diagnostics,
            DiagnosticsCollection diagnosticsCollection,
            ImmutableArray<ResultPoll> polls,
            ObservedSession session,
            ObservationTime effectStarted,
            bool effectObserved,
            bool completionObserved,
            TimeSpan? elapsed,
            ObservationTime observed)
        { ProviderCode = providerCode;
            Details = details;
            Diagnostics = diagnostics;
            DiagnosticsCollection = diagnosticsCollection;
            Polls = polls;
            Session = session;
            EffectStarted = effectStarted;
            EffectObserved = effectObserved;
            CompletionObserved = completionObserved;
            Elapsed = elapsed;
            Observed = observed;
            }
        public string ProviderCode { get; }
        public ImmutableArray<CommandDetail> Details { get; }
        public ImmutableArray<ResultDiagnostic> Diagnostics { get; }
        public DiagnosticsCollection DiagnosticsCollection { get; }
        public ImmutableArray<ResultPoll> Polls { get; }
        public ObservedSession Session { get; }
        public ObservationTime EffectStarted { get; }
        public bool EffectObserved { get; }
        public bool CompletionObserved { get; }
        public TimeSpan? Elapsed { get; }
        public ObservationTime Observed { get; }
    }

    public sealed class ObjectiveResult
    {
        public ObjectiveResult(ObjectiveResultKind kind,
            CommandObservations observations) { Kind = kind;
            Observations = observations;
            }
        public ObjectiveResultKind Kind { get; }
        public CommandObservations Observations { get; }
    }

    public sealed class CommandFact
    {
        public CommandFact(CommandAdmission admission,
            CommandStage stage,
            EffectIssuance issuance,
            ObjectiveResult result,
            UncertaintyKind uncertainty,
            CommandObservations observations,
            ContinuationKind continuation,
            int softFailureCount,
            long revision)
        { Admission = admission;
            Stage = stage;
            Issuance = issuance;
            Result = result;
            Uncertainty = uncertainty;
            Observations = observations;
            Continuation = continuation;
            SoftFailureCount = softFailureCount;
            Revision = revision;
            }
        public CommandAdmission Admission { get; }
        public CommandStage Stage { get; }
        public EffectIssuance Issuance { get; }
        public ObjectiveResult Result { get; }
        public UncertaintyKind Uncertainty { get; }
        public CommandObservations Observations { get; }
        public ContinuationKind Continuation { get; }
        public int SoftFailureCount { get; }
        public long Revision { get; }
    }

    //◆ Collection describes this batch's own attachment/loss, never omitted-callback coverage. Received/
    //◆  Dropped/DroppedBytes are the observer's own cumulative EXECUTION-wide totals at this exact reading --
    //◆  never this batch's own Session, never summed across rows by this unit. CountsExact qualifies those
    //◆  three; CallbacksActing is a live gauge at this reading, not a cumulative total. A reading may carry
    //◆  zero events and a null Session while all five still report real, durable coverage.
    public sealed class UnassignedDiagnostics
    {
        public UnassignedDiagnostics(
            string identity,
            ObservedSession session,
            ImmutableArray<ResultDiagnostic> diagnostics,
            DiagnosticsCollection collection,
            long received,
            long dropped,
            long droppedBytes,
            //◆ Whether Received/Dropped/DroppedBytes above are the observer's own exact totals or a
            //◆  saturated/inexact reading; the raw source's own inexactness is preserved verbatim, never
            //◆  rounded to a false zero.
            bool countsExact,
            int callbacksActing,
            ObservationTime observed)
        {
            Identity = identity;
            Session = session;
            Diagnostics = diagnostics;
            Collection = collection;
            Received = received;
            Dropped = dropped;
            DroppedBytes = droppedBytes;
            CountsExact = countsExact;
            CallbacksActing = callbacksActing;
            Observed = observed;
        }
        public string Identity { get; }
        public ObservedSession Session { get; }
        public ImmutableArray<ResultDiagnostic> Diagnostics { get; }
        public DiagnosticsCollection Collection { get; }
        public long Received { get; }
        public long Dropped { get; }
        public long DroppedBytes { get; }
        public bool CountsExact { get; }
        public int CallbacksActing { get; }
        public ObservationTime Observed { get; }
    }
}
