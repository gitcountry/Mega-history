// ◆ Blocking, continuation-permitted or neutral per supported operation and authored wait intent.
using System;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    internal sealed class Classification : IClassification
    {
        // [Constraint] PRODUCT REQ-023: session establishment and ending and the hard actions block; property and
        //   collection verification and verification-only waits permit continuation; a standalone wait is neutral. The
        //   remaining rows (viewport, timeout settings, a wait without wait intent) are owed.
        public ClassificationDecision Classify(ProtectedCommandMeaning meaning)
        {
            switch (meaning.Intent)
            {
                case CommandIntent.EstablishSession:
                case CommandIntent.EndSession:
                case CommandIntent.Navigate:
                case CommandIntent.ActivateTarget:
                case CommandIntent.EnterText:
                case CommandIntent.SelectOption:
                    return Accept(EffectiveClassification.Blocking);
                case CommandIntent.VerifyProperty:
                case CommandIntent.VerifyCollection:
                    return Accept(EffectiveClassification.ContinuationPermitted);
                case CommandIntent.WaitCondition when meaning.WaitIntent == WaitIntent.Verification:
                    return Accept(EffectiveClassification.ContinuationPermitted);
                case CommandIntent.WaitCondition when meaning.WaitIntent == WaitIntent.Neutral:
                    return Accept(EffectiveClassification.Neutral);
                default:
                    return Unclassified(meaning);
            }
        }

        private static ClassificationDecision Accept(EffectiveClassification classification)
        {
            return new ClassificationDecision(true, classification);
        }

        private static ClassificationDecision Unclassified(ProtectedCommandMeaning meaning) { throw new NotImplementedException(); }
    }
}
