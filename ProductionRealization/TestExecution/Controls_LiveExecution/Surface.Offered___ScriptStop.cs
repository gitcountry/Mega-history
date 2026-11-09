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
        //◆               ScriptStopAnswer in Value.Data___RunControl defines the answer and its limits.
        ScriptStopAnswer AnswerTimeout(ScriptStopRequest request);
    }
}
