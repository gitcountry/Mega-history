//◆ Maps the PFBN-spelled fixture calls this slice supports onto the same runner-scoped row boundary.
//◆ Best-known arts: anti-corruption layer at the pinned external surface; one typed route per outward call.
//◇ Minimal sufficiency: existing rows on the existing port; no second fixture, bootstrap or vocabulary owner.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;

namespace Mega.Automation.RunnerIntegration
{
    //◆ The company's own PFBN member spellings, on the one fixture object FitNesse already binds. Each runs the
    //◆  same IScriptExecution row port, under the same budgets, bootstrap, session and host identity as the
    //◆  packed row member, and keeps this entry's visible-refusal rule: a typed Passed row returns, and every
    //◆  other status throws ArgumentException carrying that row's own message.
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

        //◆ A second, eager-activation constructor on the same partial class: browser and testName are checked
        //◆  here, before anything reaches Execution, and an unsupported browser or an empty testName throws with
        //◆  nothing sent. browser accepts exactly "chromenogui"; headed chrome and any other spelling are refused
        //◆  visibly, never coerced toward the supported one. This chains to the existing no-arg constructor for
        //◆  the one root/budgets/secrets/Execution acquisition, so there is still one private bootstrap.
        //◆ Disclosed delta from a literal System.Guid: MEGA012 refuses Entry's own System.Guid.NewGuid()/
        //◆  ToString() (confirmed by a scoped build, not assumed), and no Mechanism exists in this writable
        //◆  scope to mint one for Entry to receive. This reuses the one already-received fresh-per-call
        //◆  Mechanism Entry has, ILaunchSecrets.Draw, through an independent call never shared with Began's own
        //◆  bootstrap credential draw: BindInvocation derives ExecutionIdentity from invocationId alone, so two
        //◆  constructions sharing testName still bind distinct storage. testName crosses unchanged as
        //◆  scriptIdentity, which Terms carries into ExternalReferences.Test; requestIdentity/runnerIdentity stay
        //◆  empty so Run/Attempt stay absent. No new identity field, type, registry or lookup is added.
        //◆ Begin runs eagerly, before any script row, reusing the existing Began/Terms. A refusal before
        //◆  Execution.StartOwnedRuntime was ever called (validation above, or a Terms refusal) throws that
        //◆  refusal alone. Once a native start was sent (_started true) and the begin still failed, the existing
        //◆  Retire runs once, exactly DoTable's own pattern: the primary failure is preserved and an owed or
        //◆  failed retirement is appended rather than replacing it, because no caller ever receives this object
        //◆  to retire it itself.
        public Mega(string browser, string testName) : this()
        {
            if (browser != SupportedConstructionBrowser) throw new ArgumentException(UnsupportedConstructionBrowser + browser);
            if (string.IsNullOrEmpty(testName)) throw new ArgumentException(EmptyConstructionTestName);
            string invocationId = _secrets.Draw();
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
        //◆ Each returns true for a settled Passed row and false for a settled Failed one, and nothing else: a
        //◆  Refused, Expired or unestablished row throws with that row's own message, so an answer Mega could not
        //◆  establish is NEVER returned as false. EqualsIgnoreCase folds A-Z against a-z only, on every host.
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
            ScriptRowAnswer answer = Submit(VerifyPropertyCommand, cssSelector, attributeName, rule, expected);
            if (answer.Status == ScriptRowStatus.Passed) return true;
            //◆ Only a settled failure is false. Every other status is an answer this fixture may not reduce to
            //◆  one, so it throws the row's own message and asserts nothing.
            if (answer.Status == ScriptRowStatus.FailedContinue || answer.Status == ScriptRowStatus.FailedStop)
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
            return Execution.Execute(new ScriptRowRequest(UnnumberedRow, cells, null, null, _budgets.Row),
                CancellationToken.None);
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
