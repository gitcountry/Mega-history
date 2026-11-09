//◆ Scope:        Answers the runner timeout without waiting for blocked dispatch or record I/O.
//◆ Best-known arts: first-answer-wins delivery; separation of control and persistence.
//◇ Minimal sufficiency: one runner response carries known terminal durability; no notification service.


namespace Mega.TestExecution.Controls_LiveExecution
{
    public interface IScriptStop
    {
        ScriptStopAnswer AnswerTimeout(ScriptStopRequest request);
    }
}
