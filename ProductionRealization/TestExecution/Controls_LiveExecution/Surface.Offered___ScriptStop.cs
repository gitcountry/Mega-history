// ◆ Defined here, implemented by Connects_FitSharpToRuntime, supplied through Activate and valid until release.
namespace Mega.TestExecution.Controls_LiveExecution
{
    public interface IScriptStop
    {
        // [Constraint] AnswerTimeout [REQ-021, REQ-042]: Answer the runner's outstanding request with the timeout
        //   notice at once, stating whether the Failed terminal is already durable; never wait for the blocked dispatch
        //   thread or for storage; first answer wins.
        ScriptStopAnswer AnswerTimeout(ScriptStopRequest request);
    }
}
