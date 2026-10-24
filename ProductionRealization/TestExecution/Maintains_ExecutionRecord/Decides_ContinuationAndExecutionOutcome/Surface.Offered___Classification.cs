// ◆ The effective classification of an operation: its declared safe default; an override only where that exact
//   operation's contract permits one (REQ-020).
namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    public interface IClassification
    {
        // [Constraint] No operation in the supported vocabulary (PRODUCT REQ-023) declares a permitted override, so
        //   there is no requested-override input: the authored grammar has no such field and the FitSharp boundary
        //   refuses a row carrying one as an unsupported field. An operation contract that later permits one adds the
        //   input here together with that operation's permission.
        // [Constraint] Accepted false rejects an unsupported intent and wait-intent pair; Classification is then not
        //   meaningful, so callers read Accepted before Classification.
        ClassificationDecision Classify(ProtectedCommandMeaning meaning);
    }
}
