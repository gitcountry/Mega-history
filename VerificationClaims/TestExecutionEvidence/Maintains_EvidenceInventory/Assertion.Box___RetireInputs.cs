// ◆ Owed Box cases for RetireInputs: each Fact fails as owed until implemented; nameof subjects are compile-bound
//   intent, not coverage.

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    public sealed class RetireInputsBoxTest
    {
        [global::Xunit.Fact]
        public void RetireInputs_AnswersExpiredWithoutStartingWrite_WhenAttemptAlreadyExpiredAndTimerCallbackUndelivered()
        {
            _ = nameof(global::Mega.TestExecutionEvidence.Maintains_EvidenceInventory.IVideoJobs.RetireInputs);
            _ = nameof(global::Mega.TestExecutionEvidence.Maintains_EvidenceInventory.RetireInputsStatus.Expired);
            throw new global::System.NotImplementedException("owed: real store and controlled clock; the attempt has already lapsed before admission, so answer Expired and start no write. This does not forbid an earlier noncancellable OS step completing late under A32. During-write schedules belong to the committer Unit");
        }

        [global::Xunit.Fact]
        public void RetireInputs_NeverRemovesAnInput_WhenAnotherAcceptedJobStillNeedsIt()
        {
            _ = nameof(global::Mega.TestExecutionEvidence.Maintains_EvidenceInventory.IVideoJobs.RetireInputs);
            throw new global::System.NotImplementedException("owed: public payload stays readable while an unfinished accepted job needs it");
        }
    }
}
