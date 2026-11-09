//◆ Scope: Offers the runner's timeout answer without waiting for blocked dispatch or record I/O.
//◆ Best-known arts: first-answer-wins admission; separation of control and persistence.
//◇ Minimal sufficiency: one runner response carries known terminal durability; no notification service.


namespace Mega.TestExecution.Controls_LiveExecution
{
    public interface IScriptStop
    {
        //◆ Duty:
        //◆   When:       The caller's own execution deadline has actually lapsed.
        //◆   Actor:      Runner stop port.
        //◆   Do:         Offer the typed notice as the first answer of the frame that dispatches the named invocation
        //◆               or binding, and report only that admission.
        //◆ Meaning:
        //◆   From:       Any answer of this operation.
        //◆   Warrants:   Only whether the notice was admitted as that one dispatch's first answer.
        //◆   Excludes:   A transport write, runner receipt and every terminal-delivery standing. Admission here is
        //◆               not receipt.
        ScriptStopAnswer AnswerTimeout(ScriptStopRequest request);
    }
}
