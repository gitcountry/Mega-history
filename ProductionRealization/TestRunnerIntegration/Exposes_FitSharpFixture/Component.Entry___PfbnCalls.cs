//◆ Scope:        Maps the PFBN-spelled fixture calls this slice supports onto the same runner-scoped row boundary.
//◆ Best-known arts: anti-corruption layer at the pinned external surface; one typed route per outward call.
//◇ Minimal sufficiency: existing rows on the existing port; no second fixture, bootstrap or vocabulary owner.
using System;
using System.Collections.Immutable;
using System.Threading;
using System.Globalization;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;

namespace Mega.Automation.RunnerIntegration
{
    //◆ Scope:
    //◆   Owns:       The measured company spellings on the same fixture, row port, budgets, bootstrap, session and host
    //◆               as packed rows.
    //◆   Excludes:   Commissioned PFBN compatibility or any unlisted member, overload or argument form.
    public sealed partial class Mega
    {
        private const string PfbnRefused = "Mega PFBN row refused: ";
        //◆ Meaning:
        //◆   From:       The zero row index supplied by a direct PFBN call.
        //◆   Warrants:   This is the index within that one call. Page and group are absent. Each channel request and
        //◆               admitted sequence has its own identity.
        //◆   Excludes:   A FitNesse page coordinate, call ordinal or execution identity. An exact request-ID re-ask
        //◆               retains its existing idempotency.
        private const int UnnumberedRow = 0;
        private const string SupportedConstructionBrowser = "chromenogui";
        private const string UnsupportedConstructionBrowser = "Mega construction refused: only " + SupportedConstructionBrowser + " is supported, not ";
        private const string EmptyConstructionTestName = "Mega construction refused: testName is empty.";

        //◆ Precondition:
        //◆   Requires:   browser is exactly chromenogui and testName is nonempty.
        //◆   By:         Validated before the shared bootstrap reads Root.Value.
        //◆ Duty:
        //◆   Actor:      PFBN constructor.
        //◆   Do:         Begin eagerly before any script row. Draw a fresh invocation identity and carry testName
        //◆               unchanged as scriptIdentity and ExternalReferences.Test, with Run and Attempt absent.
        //◆ Duty:
        //◆   When:       Construction fails after sending Start.
        //◆   Actor:      PFBN constructor.
        //◆   Do:         Retire once because no caller receives the object. Keep the primary failure and append a
        //◆               non-Retired answer. A refusal before Start throws its original reason.
        public Mega(string browser, string testName) : this(Validated(browser, testName))
        {
            string invocationId = _randomness.NewInvocationId();
            string refusal = Began(Terms("", "", invocationId, "", testName, "", "", ""), null);
            if (refusal == null) return;
            string owed = null;
            if (_started)
            {
                ScriptRetireAnswer retired = Execution.Retire(new ScriptRetireRequest(_budgets.Retire), CancellationToken.None);
                if (retired != ScriptRetireAnswer.Retired) owed = RetirementOwed + retired;
            }
            throw new ArgumentException(owed == null ? refusal : refusal + "; " + owed);
        }

        private static RootOrRefusal Validated(string browser, string testName)
        {
            if (browser != SupportedConstructionBrowser) throw new ArgumentException(UnsupportedConstructionBrowser + browser);
            if (string.IsNullOrEmpty(testName)) throw new ArgumentException(EmptyConstructionTestName);
            return Root.Value;
        }

        //◆ Duty:
        //◆   Actor:      PFBN entry.
        //◆   Do:         Forward company calls under their exact spellings with their raw arguments. The vocabulary
        //◆               owns company validation, target mapping and the bounded login course.
        public void LoginWithWebAddressClientNameUserNamePassword(string webAddress, string clientName,
            string userName, string password)
        {
            SubmitCompany(ImmutableArray.Create("LoginWithWebAddressClientNameUserNamePassword",
                webAddress, clientName, userName, password));
        }

        public void HWidgetClickOnElementIdentifiedBy(string pageName, string type, string identifier)
        {
            SubmitCompany(ImmutableArray.Create("HWidgetClickOnElementIdentifiedBy", pageName, type, identifier));
        }

        public void HWidgetElementIdentifiedBySetText(string pageName, string type, string identifier, string text)
        {
            SubmitCompany(ImmutableArray.Create("HWidgetElementIdentifiedBySetText", pageName, type, identifier, text));
        }

        public void HWidgetElementIdentifiedByClearText(string pageName, string type, string identifier)
        {
            SubmitCompany(ImmutableArray.Create("HWidgetElementIdentifiedByClearText", pageName, type, identifier));
        }

        public void HWaitForWidgetElementIdentifiedByAppearWithTimeout(string pageName, string type, string identifier, string seconds)
        {
            SubmitWait(ImmutableArray.Create("HWaitForWidgetElementIdentifiedByAppearWithTimeout", pageName, type, identifier, seconds));
        }

        public void HWaitForWidgetElementIdentifiedByGoneWithTimeout(string pageName, string type, string identifier, string seconds)
        {
            SubmitWait(ImmutableArray.Create("HWaitForWidgetElementIdentifiedByGoneWithTimeout", pageName, type, identifier, seconds));
        }

        //◆ Scope:
        //◆   Owns:       Ending the active UI session.
        //◆   Excludes:   Ending the execution, which is explicit through EndExecution.
        //◇ Reason:
        //◇   Choice:     Report command timings through the record.
        //◇   Because:    The PFBN Close method carries no legacy elapsed-time return.
        public void Close()
        {
            SubmitCompany(ImmutableArray.Create("Close"));
        }

        //◆ Scope:
        //◆   Owns:       The three exact dropdown click spellings, each with one raw value.
        //◆   Excludes:   Index, multi-value and double-click forms. The vocabulary owns target mapping and validation.
        public void HDropDownClickOnValue(string value)
        {
            SubmitCompany(ImmutableArray.Create("HDropDownClickOnValue", value));
        }

        public void HDropDownClickOnPartialValue(string value)
        {
            SubmitCompany(ImmutableArray.Create("HDropDownClickOnPartialValue", value));
        }

        public void HDropDownClickOnValueNoBuiltInPause(string value)
        {
            SubmitCompany(ImmutableArray.Create("HDropDownClickOnValueNoBuiltInPause", value));
        }

        public bool HDropDownElementIsDisplayingByValue(string value)
        {
            return VerificationPassed(SubmitRawRow(ImmutableArray.Create(
                "HDropDownElementIsDisplayingByValue", value)));
        }

        public bool HDropDownElementIsDisplayingByPartialValue(string value)
        {
            return VerificationPassed(SubmitRawRow(ImmutableArray.Create(
                "HDropDownElementIsDisplayingByPartialValue", value)));
        }

        public void HWidgetGridClickCellByRowNumberColumnNumber(string pageName, string gridName, int rowNumber,
            int columnNumber)
        {
            SubmitCompany(ImmutableArray.Create("HWidgetGridClickCellByRowNumberColumnNumber", pageName, gridName,
                rowNumber.ToString(CultureInfo.InvariantCulture), columnNumber.ToString(CultureInfo.InvariantCulture)));
        }

        public bool HWidgetElementIsDisplayingByIdentifiers(string pageName, string type, string identifier)
        {
            return VerificationPassed(SubmitRawRow(ImmutableArray.Create(
                "HWidgetElementIsDisplayingByIdentifiers", pageName, type, identifier)));
        }

        public bool HWidgetElementIsNotDisplayingByIdentifiers(string pageName, string type, string identifier)
        {
            return VerificationPassed(SubmitRawRow(ImmutableArray.Create(
                "HWidgetElementIsNotDisplayingByIdentifiers", pageName, type, identifier)));
        }

        public bool HWidgetElementIdentifiedByStateIs(string pageName, string type, string identifiers, string states)
        {
            return VerificationPassed(SubmitRawRow(ImmutableArray.Create(
                "HWidgetElementIdentifiedByStateIs", pageName, type, identifiers, states)));
        }

        public bool HWidgetGridRowCountIs(string pageName, string gridName, int expRowCount)
        {
            return VerificationPassed(SubmitRawRow(ImmutableArray.Create(
                "HWidgetGridRowCountIs", pageName, gridName, expRowCount.ToString(CultureInfo.InvariantCulture))));
        }

        public bool HWidgetElementIsDisplayingTextByIdentifiers(string pageName, string type,
            string text, string identifier)
        {
            return VerificationPassed(SubmitRawRow(ImmutableArray.Create(
                "HWidgetElementIsDisplayingTextByIdentifiers", pageName, type, text, identifier)));
        }

        public bool HWidgetElementIsDisplayingPartialTextByIdentifiers(string pageName, string type,
            string text, string identifier)
        {
            return VerificationPassed(SubmitRawRow(ImmutableArray.Create(
                "HWidgetElementIsDisplayingPartialTextByIdentifiers", pageName, type, text, identifier)));
        }

        public bool HWidgetElementIsNotDisplayingTextByIdentifiers(string pageName, string type,
            string text, string identifier)
        {
            return VerificationPassed(SubmitRawRow(ImmutableArray.Create(
                "HWidgetElementIsNotDisplayingTextByIdentifiers", pageName, type, text, identifier)));
        }

        public bool HWidgetElementIsNotDisplayingPartialTextByIdentifiers(string pageName, string type,
            string text, string identifier)
        {
            return VerificationPassed(SubmitRawRow(ImmutableArray.Create(
                "HWidgetElementIsNotDisplayingPartialTextByIdentifiers", pageName, type, text, identifier)));
        }

        private void SubmitCompany(ImmutableArray<string> cells)
        {
            ScriptRowAnswer answer = SubmitRawRow(cells);
            if (answer.Status != ScriptRowStatus.Passed) throw new ArgumentException(answer.Message);
        }

        //◆ Meaning:
        //◆   From:       A typed Passed or Neutral wait answer.
        //◆   Warrants:   The wait returns normally. Every other status throws. The shared fixture row latch still
        //◆               governs subsequent dispatch.
        private void SubmitWait(ImmutableArray<string> cells)
        {
            ScriptRowAnswer answer = SubmitRawRow(cells);
            if (answer.Status != ScriptRowStatus.Passed && answer.Status != ScriptRowStatus.Neutral)
                throw new ArgumentException(answer.Message);
        }

        private ScriptRowAnswer SubmitRawRow(ImmutableArray<string> cells)
        {
            if (_rowsRefused) throw new ArgumentException(RowsStopped);
            return Execution.Execute(new ScriptRowRequest(UnnumberedRow, cells, null, null, _budgets.Row),
                CancellationToken.None);
        }

        //◆ Meaning:
        //◆   From:       A Passed property read for one element selected by CSS.
        //◆   Warrants:   Return the exact observed value, including empty text, or null for an unset DOM attribute.
        //◆               textContent, value and childElementCount select their named reads. Other spellings select
        //◆               exact DOM attribute names.
        //◆   Excludes:   A verdict on Slim's later comparison or a value for an unestablished read.
        //◆ Duty:
        //◆   Actor:      PFBN entry.
        //◆   Do:         Throw the row's message for an unsuccessful read. Apply the shared endpoint's continuation and
        //◆               the entry's own invalid-argument refusal.
        //◆ Duty:
        //◆   When:       A value mismatch must drive Mega's failure evidence.
        //◆   Actor:      Caller.
        //◆   Do:         Use Mega's expected-value verification. A native Slim check compares this read's returned cell
        //◆               after Mega has answered.
        public string HGetElementAttributeAndAttributeName(string cssSelector, string attributeName)
        {
            if (_rowsRefused) throw new ArgumentException(RowsStopped);
            if (string.IsNullOrEmpty(cssSelector)) throw StopRowsAndRefuse("cssSelector is empty");
            if (string.IsNullOrEmpty(attributeName)) throw StopRowsAndRefuse("attributeName is empty");
            ScriptRowAnswer answer = SubmitRawRow(ImmutableArray.Create(
                "HGetElementAttributeAndAttributeName", cssSelector, attributeName));
            if (answer.Status != ScriptRowStatus.Passed) throw new ArgumentException(answer.Message);
            return answer.ObservedValue;
        }

        //◆ Precondition:
        //◆   Requires:   A nonempty ASCII decimal cell for nonnegative whole seconds within Int32.
        //◆   By:         PFBN entry before dispatch.
        //◆ Duty:
        //◆   Actor:      PFBN entry and vocabulary.
        //◆   Do:         Forward the original cell unchanged (REQ-022). Map zero to the verification point without
        //◆               changing the budget or its source. Map another representable value to an operation timeout for
        //◆               runtime range admission.
        public string HSetPollingTimeout(string seconds)
        {
            if (_rowsRefused) throw new ArgumentException(RowsStopped);
            long value = Digits(seconds, int.MaxValue);
            if (value < 0) throw StopRowsAndRefuse("seconds is not a decimal number of whole seconds");
            ScriptRowAnswer answer = SubmitRawRow(ImmutableArray.Create("HSetPollingTimeout", seconds));
            if (answer.Status != ScriptRowStatus.Passed) throw new ArgumentException(answer.Message);
            return answer.Message;
        }

        //◆ Invariant:    Reset restores the default operation timeout and clears the verification point.
        public string HResetPollingTimeout()
        {
            if (_rowsRefused) throw new ArgumentException(RowsStopped);
            ScriptRowAnswer answer = SubmitRawRow(ImmutableArray.Create("HResetPollingTimeout"));
            if (answer.Status != ScriptRowStatus.Passed) throw new ArgumentException(answer.Message);
            return answer.Message;
        }

        //◆ Scope:
        //◆   Owns:       One named property of the CSS-selected element and a literal expected value. Equals, Contains,
        //◆               StartsWith and ASCII EqualsIgnoreCase assert their comparisons. NotEquals and NotContains
        //◆               assert the corresponding inverse.
        //◆   Excludes:   Pattern syntax. A substituted runtime symbol arrives as literal text.
        //◆ Meaning:
        //◆   From:       A typed verification row answer.
        //◆   Warrants:   Passed returns true and a settled continuing failure returns false. A stopped, refused,
        //◆               expired or unestablished row throws its own message.
        //◆ Invariant:    A missing attribute satisfies neither polarity. An empty string is a supplied expected value.
        //◆               Mega's own settled mismatch drives its failure-evidence obligation.
        public bool HVerifyElementAttributeEquals(string cssSelector, string attributeName, string expected)
        {
            return Verified("HVerifyElementAttributeEquals", cssSelector, attributeName, expected);
        }

        public bool HVerifyElementAttributeContains(string cssSelector, string attributeName, string expected)
        {
            return Verified("HVerifyElementAttributeContains", cssSelector, attributeName, expected);
        }

        public bool HVerifyElementAttributeStartsWith(string cssSelector, string attributeName, string expected)
        {
            return Verified("HVerifyElementAttributeStartsWith", cssSelector, attributeName, expected);
        }

        public bool HVerifyElementAttributeEqualsIgnoreCase(string cssSelector, string attributeName,
            string expected)
        {
            return Verified("HVerifyElementAttributeEqualsIgnoreCase", cssSelector, attributeName, expected);
        }

        public bool HVerifyElementAttributeNotEquals(string cssSelector, string attributeName, string expected)
        {
            return Verified("HVerifyElementAttributeNotEquals", cssSelector, attributeName, expected);
        }

        public bool HVerifyElementAttributeNotContains(string cssSelector, string attributeName, string expected)
        {
            return Verified("HVerifyElementAttributeNotContains", cssSelector, attributeName, expected);
        }

        //◆ Precondition:
        //◆   Requires:   A supplied expected value. Empty text is a value.
        //◆   By:         Verified refuses an absent expected value before sending.
        private bool Verified(string command, string cssSelector, string attributeName, string expected)
        {
            if (_rowsRefused) throw new ArgumentException(RowsStopped);
            if (string.IsNullOrEmpty(cssSelector)) throw StopRowsAndRefuse("cssSelector is empty");
            if (string.IsNullOrEmpty(attributeName)) throw StopRowsAndRefuse("attributeName is empty");
            if (expected == null) throw StopRowsAndRefuse("expected is absent");
            return VerificationPassed(SubmitRawRow(ImmutableArray.Create(command, cssSelector, attributeName, expected)));
        }

        private static bool VerificationPassed(ScriptRowAnswer answer)
        {
            if (answer.Status == ScriptRowStatus.Passed) return true;
            if (answer.Status == ScriptRowStatus.FailedContinue && answer.ContinueScript)
                return false;
            throw new ArgumentException(answer.Message);
        }

        //◆ Duty:
        //◆   When:       Local PFBN argument refusal.
        //◆   Actor:      PFBN entry.
        //◆   Do:         Send nothing and refuse all later rows on this fixture before dispatch.
        private ArgumentException StopRowsAndRefuse(string cause)
        {
            _rowsRefused = true;
            return new ArgumentException(PfbnRefused + cause);
        }
    }
}
