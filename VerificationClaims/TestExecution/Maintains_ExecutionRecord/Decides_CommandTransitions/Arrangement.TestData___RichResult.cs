// ◆ An ObjectiveResult and its CommandObservations with every compared field set, so a case can change exactly one
//   field and rebuild either.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    internal sealed class RichResult
    {
        public ObjectiveResultKind Kind = ObjectiveResultKind.Failed;
        public bool EffectObserved = true;
        public bool CompletionObserved = true;
        public string ProviderCode = "code";
        public DiagnosticsCollection Collection = DiagnosticsCollection.Observed;
        public TimeSpan? Elapsed = TimeSpan.FromSeconds(1);
        public long ObservedTick = 6;
        public long EffectStartedTick = 4;
        public bool HasEffectStarted = true;
        public bool HasSession = true;
        public string SessionId = "s1";
        public int Occurrence = 1;
        public bool HasDetail = true;
        public string DetailIdentity = "d1";
        public string DetailParent = "p1";
        public string DetailStage = "stage";
        public Disposition DetailObservation = Disposition.Observed;
        public long DetailTick = 11;
        public bool HasCell = true;
        public int CellRow = 1;
        public string CellColumn = "col";
        public string CellExpected = "expected";
        public Disposition CellObservation = Disposition.Observed;
        public string CellObserved = "observed";
        public string CellMatcher = "equals";
        public bool CellMatched = false;
        public bool HasDiagnostic = true;
        public string DiagnosticKind = "console";
        public string DiagnosticMessage = "message";
        public int DiagnosticOmitted = 0;
        public long DiagnosticTick = 12;
        public bool HasPoll = true;
        public int PollIndex = 0;
        public bool PollSatisfied = true;
        public long PollTick = 13;
        // [Constraint] with its Has flag false, an array is empty (observed empty) unless its Missing flag also holds:
        //   then it is default (no observation), a different value.
        public bool DetailsMissing = false;
        public bool DiagnosticsMissing = false;
        public bool PollsMissing = false;
        // [Constraint] with a present array, Second appends one more element to each (details, cells, diagnostics,
        //   polls): a null one when SecondIsNull (the codecs keep null elements), else a copy of the first.
        public bool Second = false;
        public bool SecondIsNull = true;

        internal ObjectiveResult Build()
        {
            return new ObjectiveResult(Kind, BuildObservations());
        }

        internal CommandObservations BuildObservations()
        {
            ImmutableArray<ComparisonCell> cells = HasCell
                ? Elements(new ComparisonCell(CellRow, CellColumn, CellExpected, CellObservation, CellObserved, CellMatcher, CellMatched))
                : ImmutableArray<ComparisonCell>.Empty;
            ImmutableArray<CommandDetail> details = HasDetail
                ? Elements(new CommandDetail(DetailIdentity, DetailParent, DetailStage, DetailObservation, CommandValues.Time(DetailTick), cells))
                : DetailsMissing ? default(ImmutableArray<CommandDetail>) : ImmutableArray<CommandDetail>.Empty;
            ImmutableArray<ResultDiagnostic> diagnostics = HasDiagnostic
                ? Elements(new ResultDiagnostic(DiagnosticKind, DiagnosticMessage, DiagnosticOmitted, CommandValues.Time(DiagnosticTick)))
                : DiagnosticsMissing ? default(ImmutableArray<ResultDiagnostic>) : ImmutableArray<ResultDiagnostic>.Empty;
            ImmutableArray<ResultPoll> polls = HasPoll
                ? Elements(new ResultPoll(PollIndex, PollSatisfied, CommandValues.Time(PollTick)))
                : PollsMissing ? default(ImmutableArray<ResultPoll>) : ImmutableArray<ResultPoll>.Empty;
            return new CommandObservations(ProviderCode, details, diagnostics, Collection, polls,
                HasSession ? new ObservedSession(SessionId, Occurrence) : null,
                HasEffectStarted ? CommandValues.Time(EffectStartedTick) : null, EffectObserved, CompletionObserved, Elapsed, CommandValues.Time(ObservedTick));
        }

        private ImmutableArray<T> Elements<T>(T first) where T : class
        {
            if (!Second) return ImmutableArray.Create(first);
            return ImmutableArray.Create(first, SecondIsNull ? null : first);
        }
    }
}
