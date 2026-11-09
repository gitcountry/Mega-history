//◆ Scope:        Carries prepared command meaning and unresolved line-fact standing.
using Mega.TestExecution.Keeps_ExecutionFacts;


namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    //◇ Meaning:
    //◇   From:       ReaderOwed.
    //◇   Warrants:   All line facts settled. Only native reader close remains, mapped to RecordCloseOwed.
    //◇   Excludes:   A gate on otherwise admissible authored work.
    public enum OwedLineFacts { None, Owed, Refused, RefusedParticipantOnly, ReaderOwed }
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
