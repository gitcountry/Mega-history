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

        //◆ One row for one PFBN call, with the cells in the vocabulary's own positional order and this fixture's
        //◆  existing row budget. The vocabulary alone owns command spelling, field arity and meaning, so a cell
        //◆  this entry composed wrongly is refused there with nothing performed.
        private ScriptRowAnswer Submit(string command, string target, string field = null)
        {
            ImmutableArray<string> cells = field == null
                ? ImmutableArray.Create(command, target)
                : ImmutableArray.Create(command, target, field);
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
