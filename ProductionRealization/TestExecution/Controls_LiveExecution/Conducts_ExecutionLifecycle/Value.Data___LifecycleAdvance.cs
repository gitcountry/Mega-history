//◆ Scope: Carries observed progress and foreground release without claiming media completion.
namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal sealed class LifecycleAdvanceAnswer
    {
        internal LifecycleAdvanceAnswer(bool progressed, bool released)
        { Progressed = progressed; Released = released; }
        internal bool Progressed { get; }
        //◆ BoundInference:
        //◆   From:       Released.
        //◆   Warrants:   Foreground release was observed. An empty live pass leaves the activity running.
        internal bool Released { get; }
    }
}
