//◆ Prepared command meaning and the original unresolved line-fact standing.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;


namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public enum OwedLineFacts { None, Owed, Refused, RefusedParticipantOnly }
    public sealed class CommandPreparation
    {
        public CommandPreparation(ProtectedCommandMeaning meaning, EffectiveClassification classification,
            RefusalExplanation refusal)
        { Meaning = meaning; Classification = classification; Refusal = refusal; }
        public ProtectedCommandMeaning Meaning { get; }
        public EffectiveClassification Classification { get; }
        public RefusalExplanation Refusal { get; }
    }
}
