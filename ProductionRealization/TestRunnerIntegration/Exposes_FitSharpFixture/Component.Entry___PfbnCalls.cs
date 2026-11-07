//◆ Maps the PFBN-spelled fixture calls this slice supports onto the same runner-scoped row boundary.
//◆ Best-known arts: anti-corruption layer at the pinned external surface; one typed route per outward call.
//◇ Minimal sufficiency: existing rows on the existing port; no second fixture, bootstrap or vocabulary owner.
using System;
using System.Collections.Immutable;
using System.Threading;
using System.Globalization;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;

namespace Mega.Automation.RunnerIntegration
{
    //◆ The company's own PFBN member spellings, on the one fixture object FitNesse already binds. Each runs the
    //◆  same IScriptExecution row port, under the same budgets, bootstrap, session and host identity as the
    //◆  packed row member. Actions require Passed. Predicates may return false for a settled continuing failure.
    //◆ These are development spellings of the measured calls, not a commissioned PFBN compatibility claim: no
    //◆  other company member, overload or argument form is offered, and none is inferred from one of these.
    public sealed partial class Mega
    {
        private const string ObserveValueCommand = "ObserveValue";
        private const string VerifyPropertyCommand = "VerifyProperty";
        private const string SetVerificationPointCommand = "SetVerificationPoint";
        private const string SetOperationTimeoutCommand = "SetOperationTimeout";
        private const string ResetOperationTimeoutCommand = "ResetOperationTimeout";
        private const string PfbnRefused = "Mega PFBN row refused: ";
        //◆ Multiplying whole seconds by 1000 as decimal text, so the authored number reaches the vocabulary
        //◆  exactly and no culture-dependent formatting or arithmetic of this entry's own stands between them.
        private const string ThousandSuffix = "000";
        //◆ The index of the one row a single PFBN call translates to, which is call-local and always 0: a direct
        //◆  method call receives no page line number, so this is NOT the caller's FitNesse page coordinate and no
        //◆  consumer may read it as one. The page and the group stay absent for the same reason, rather than being
        //◆  invented.
        //◆ It is no part of any identity: each call's request id is the one the channel mints for it and each
        //◆  admitted command takes its own reserved sequence, so repeated calls are distinct commands with distinct
        //◆  results and an exact re-ask of one request id stays the idempotent re-ask it already is. No row
        //◆  counter, call ordinal or other locator is kept here.
        private const int UnnumberedRow = 0;
        private const string SupportedConstructionBrowser = "chromenogui";
        private const string UnsupportedConstructionBrowser = "Mega construction refused: only " + SupportedConstructionBrowser + " is supported, not ";
        private const string EmptyConstructionTestName = "Mega construction refused: testName is empty.";

        //◆ A second, eager-activation constructor on the same partial class. browser must be exactly
        //◆  "chromenogui"; testName must be nonempty and crosses unchanged as scriptIdentity, which Terms
        //◆  carries into ExternalReferences.Test (Run/Attempt stay absent) -- the caller's own exact label, never
        //◆  coerced or normalized. Both are checked by Validated, before the shared bootstrap constructor touches
        //◆  Root.Value, so a bad call never acquires or freezes the runner deployment. Begin then runs eagerly,
        //◆  before any script row, reusing the existing Began/Terms with a fresh IFixtureRandomness.NewInvocationId
        //◆  as scriptInvocationIdentity. A refusal before any native start (Validated's checks, or a Terms
        //◆  refusal) throws that refusal alone. Once a native start was sent (_started true) and the begin still
        //◆  failed, the existing Retire runs once, DoTable's own pattern: the primary failure is preserved and an
        //◆  owed or failed retirement is appended, never replacing it, because no caller receives this object to
        //◆  retire it itself.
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

        //◆ browser/testName checked here, strictly before Root.Value is read: a bad call throws with nothing
        //◆  acquired, so it never triggers or freezes the runner's first deployment acquisition. Returns the
        //◆  same Root.Value the no-arg constructor reads, for the one shared bootstrap constructor to use.
        private static RootOrRefusal Validated(string browser, string testName)
        {
            if (browser != SupportedConstructionBrowser) throw new ArgumentException(UnsupportedConstructionBrowser + browser);
            if (string.IsNullOrEmpty(testName)) throw new ArgumentException(EmptyConstructionTestName);
            return Root.Value;
        }

        //◆ These company calls cross as their exact spelling and raw arguments. The fixture-serving
        //◆ vocabulary owns their validation, locator mapping, and the bounded login course.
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

        //◆ Same company target forwarding as HWidgetElementIdentifiedBySetText, with no text cell: the
        //◆  fixture-serving vocabulary routes this to the already-owned strict ReplaceText with an empty value.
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

        //◆ Close ends the active UI session. EndExecution remains the explicit execution boundary.
        //◇ The legacy elapsed-time return is replaced by the recorded command timings.
        public void Close()
        {
            SubmitCompany(ImmutableArray.Create("Close"));
        }

        //◆ These three cross as their exact spelling and one raw value. The fixture-serving vocabulary owns
        //◆  arity/validation and the dropdown locator mapping; NoBuiltInPause shares ClickOnValue's own
        //◆  mapping there. Index, multi-value and double-click spellings are not offered by this entry.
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

        //◆ A genuine Neutral is this wait's own legitimate outcome, not a failure; every other
        //◆  status still throws, and the existing stop latch in SubmitRawRow still applies.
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

        //◆ Reads one named property of the one element the CSS selector resolves, and returns that read's own
        //◆  value from its accepted fact: the exact observed text, the empty string when that is what was there,
        //◆  or null for a DOM attribute the element does not set. "textContent", "value" and "childElementCount"
        //◆  name their own reads; every other spelling is the DOM attribute of exactly that name.
        //◆ A read the runtime did not establish -- an element that is not there, an ambiguous selector, an
        //◆  unsupported target or an unreadable page -- throws with that row's message and returns no value, so a
        //◆  null is never an unestablished read. The script stops only where the runtime's own continuation says
        //◆  Stop, through the existing row latch; this member raises no stop of its own.
        //◆ Caller duty, not a guarantee: this value is not a Mega assertion. A native Slim check compares the
        //◆  returned cell after this call has already succeeded, so a mismatch there is the framework's own red
        //◆  while this read truthfully succeeded, and Mega's promised failure capture does not fire for it. Use
        //◆  Mega's own expected-value verification where that capture is required, and this member for reading a
        //◆  symbol or datum. Nothing here parses, caches or revisits the framework's later comparison.
        public string HGetElementAttributeAndAttributeName(string cssSelector, string attributeName)
        {
            if (_rowsRefused) throw new ArgumentException(RowsStopped);
            if (string.IsNullOrEmpty(cssSelector)) throw StopRowsAndRefuse("cssSelector is empty");
            if (string.IsNullOrEmpty(attributeName)) throw StopRowsAndRefuse("attributeName is empty");
            ScriptRowAnswer answer = Submit(ObserveValueCommand, cssSelector, attributeName);
            if (answer.Status != ScriptRowStatus.Passed) throw new ArgumentException(answer.Message);
            return answer.ObservedValue;
        }

        //◆ Zero sets the execution's verification point, which leaves the operation budget and its winning source
        //◆  exactly as they stand; any other whole number of seconds is that operation timeout, which clears the
        //◆  point. The number crosses as whole milliseconds and the runtime alone judges its range, so a value
        //◆  outside the supported bounds is its visible failure and never a silently clamped setting here.
        public string HSetPollingTimeout(string seconds)
        {
            if (_rowsRefused) throw new ArgumentException(RowsStopped);
            long value = Digits(seconds, int.MaxValue);
            if (value < 0) throw StopRowsAndRefuse("seconds is not a decimal number of whole seconds");
            ScriptRowAnswer answer = value == 0
                ? Submit(SetVerificationPointCommand, "")
                : Submit(SetOperationTimeoutCommand, "", seconds + ThousandSuffix);
            if (answer.Status != ScriptRowStatus.Passed) throw new ArgumentException(answer.Message);
            return answer.Message;
        }

        //◆ Restores the product's own default operation timeout and clears the verification point with it.
        public string HResetPollingTimeout()
        {
            if (_rowsRefused) throw new ArgumentException(RowsStopped);
            ScriptRowAnswer answer = Submit(ResetOperationTimeoutCommand, "");
            if (answer.Status != ScriptRowStatus.Passed) throw new ArgumentException(answer.Message);
            return answer.Message;
        }

        //◆ Verifies one named property of the one element the CSS selector resolves against one expected value.
        //◆  The six spellings are the only comparisons offered: Equals, Contains, StartsWith and EqualsIgnoreCase
        //◆  assert their comparison holds; NotEquals and NotContains assert the same comparison does not hold.
        //◆  The expected value is literal text, so a caller supplies the text itself and this fixture reads no
        //◆  pattern syntax; a runtime symbol the runner has already substituted arrives as that text.
        //◆ Each returns true for Passed and false for a settled continuing failure.
        //◆  A stopped, Refused, Expired or unestablished row throws with its own message.
        //◆  EqualsIgnoreCase folds A-Z against a-z only.
        //◆ Unlike the raw read above, these are Mega's own assertions: the mismatch is Mega's own settled failure
        //◆  fact, which is what its failure-footage obligation is attached to. Use one of these where that capture
        //◆  is required, and the raw read for reading a symbol or datum.
        //◆ The property observed is the same closed alias set the raw read uses, and an attribute the element does
        //◆  not set is observed as absent: it satisfies NEITHER polarity, so a negative check never passes on a
        //◆  missing value. Comparing against the empty string is the one deliberate empty-value assertion.
        public bool HVerifyElementAttributeEquals(string cssSelector, string attributeName, string expected)
        {
            return Verified(cssSelector, attributeName, "Equals", expected);
        }

        public bool HVerifyElementAttributeContains(string cssSelector, string attributeName, string expected)
        {
            return Verified(cssSelector, attributeName, "Contains", expected);
        }

        public bool HVerifyElementAttributeStartsWith(string cssSelector, string attributeName, string expected)
        {
            return Verified(cssSelector, attributeName, "StartsWith", expected);
        }

        public bool HVerifyElementAttributeEqualsIgnoreCase(string cssSelector, string attributeName,
            string expected)
        {
            return Verified(cssSelector, attributeName, "EqualsIgnoreCase", expected);
        }

        public bool HVerifyElementAttributeNotEquals(string cssSelector, string attributeName, string expected)
        {
            return Verified(cssSelector, attributeName, "NotEquals", expected);
        }

        public bool HVerifyElementAttributeNotContains(string cssSelector, string attributeName, string expected)
        {
            return Verified(cssSelector, attributeName, "NotContains", expected);
        }

        //◆ The one submission every verifying spelling above runs: the six differ only in the Rule cell they name,
        //◆  so there is one argument check, one row form and one answer rule for all of them rather than six.
        //◆ An absent expected value is refused here: a comparison needs its own value, and the empty string is
        //◆  supplied as the empty string rather than as nothing.
        private bool Verified(string cssSelector, string attributeName, string rule, string expected)
        {
            if (_rowsRefused) throw new ArgumentException(RowsStopped);
            if (string.IsNullOrEmpty(cssSelector)) throw StopRowsAndRefuse("cssSelector is empty");
            if (string.IsNullOrEmpty(attributeName)) throw StopRowsAndRefuse("attributeName is empty");
            if (expected == null) throw StopRowsAndRefuse("expected is absent");
            return VerificationPassed(Submit(VerifyPropertyCommand, cssSelector, attributeName, rule, expected));
        }

        private static bool VerificationPassed(ScriptRowAnswer answer)
        {
            if (answer.Status == ScriptRowStatus.Passed) return true;
            if (answer.Status == ScriptRowStatus.FailedContinue && answer.ContinueScript)
                return false;
            throw new ArgumentException(answer.Message);
        }

        //◆ One row for one PFBN call, with the cells in the vocabulary's own positional order and this fixture's
        //◆  existing row budget. The vocabulary alone owns command spelling, field arity and meaning, so a cell
        //◆  this entry composed wrongly is refused there with nothing performed.
        private ScriptRowAnswer Submit(string command, string target, string field = null, string rule = null,
            string expected = null)
        {
            ImmutableArray<string> cells = rule == null
                ? field == null ? ImmutableArray.Create(command, target)
                    : ImmutableArray.Create(command, target, field)
                : ImmutableArray.Create(command, target, field, rule, expected);
            return SubmitRawRow(cells);
        }

        //◆ Acts: this call's own arguments are wrong, so nothing is sent and every later row of this fixture is
        //◆  refused locally, exactly as the packed row member's refusal stops the script.
        private ArgumentException StopRowsAndRefuse(string cause)
        {
            _rowsRefused = true;
            return new ArgumentException(PfbnRefused + cause);
        }
    }
}
