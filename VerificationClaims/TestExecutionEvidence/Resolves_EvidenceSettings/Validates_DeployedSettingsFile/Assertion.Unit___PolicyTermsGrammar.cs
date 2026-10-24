// ◆ Owed unit cases for PolicyTermsGrammar: each Fact fails as owed until implemented; nameof subjects are
//   compile-bound intent, not coverage.

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    public sealed class PolicyTermsGrammarUnitTest
    {
        [global::Xunit.Fact]
        public void Validate_AnswersInvalidMalformed_WhenTriggerClassUnknown()
        {
            _ = nameof(global::Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile.PolicyTermsGrammar.Validate);
            _ = nameof(global::Mega.TestExecutionEvidence.Resolves_EvidenceSettings.InvalidSettingsReason.Malformed);
            throw new global::System.NotImplementedException("owed: U01 retained observable: malformed terms are refused at validation; removed donor fields are retired");
        }
    }
}
