// ◆ Blocking, continuation-permitted or neutral per supported operation and authored wait intent.
namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    internal sealed class Classification : IClassification
    {
        // [Constraint] PRODUCT REQ-023: session establishment and ending, the hard actions and the timeout settings
        //   block (an unapplied budget must not continue silently); property and collection verification and
        //   verification-only waits permit continuation; a standalone wait is neutral. A wait intent is valid only on
        //   WaitCondition and WaitCondition needs one; an unsupported pair is rejected (Accepted false).
        public ClassificationDecision Classify(ProtectedCommandMeaning meaning)
        {
            switch (meaning.Intent)
            {
                case CommandIntent.EstablishSession:
                case CommandIntent.EndSession:
                case CommandIntent.Navigate:
                case CommandIntent.ConfigureViewport:
                case CommandIntent.ActivateTarget:
                case CommandIntent.EnterText:
                case CommandIntent.SelectOption:
                case CommandIntent.SetOperationTimeout:
                case CommandIntent.ResetOperationTimeout:
                    return meaning.WaitIntent == WaitIntent.NotAWait ? Accept(EffectiveClassification.Blocking) : Reject();
                case CommandIntent.VerifyProperty:
                case CommandIntent.VerifyCollection:
                    return meaning.WaitIntent == WaitIntent.NotAWait ? Accept(EffectiveClassification.ContinuationPermitted) : Reject();
                case CommandIntent.WaitCondition when meaning.WaitIntent == WaitIntent.Verification:
                    return Accept(EffectiveClassification.ContinuationPermitted);
                case CommandIntent.WaitCondition when meaning.WaitIntent == WaitIntent.Neutral:
                    return Accept(EffectiveClassification.Neutral);
                default:
                    return Reject();
            }
        }

        private static ClassificationDecision Accept(EffectiveClassification classification)
        {
            return new ClassificationDecision(true, classification);
        }

        private static ClassificationDecision Reject()
        {
            return new ClassificationDecision(false, EffectiveClassification.Blocking);
        }
    }
}
