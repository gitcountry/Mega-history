//◆ Scope:        Carries observed progress and foreground release without claiming media completion.
namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal sealed class LifecycleAdvanceAnswer
    {
        internal LifecycleAdvanceAnswer(bool progressed, bool released)
        { Progressed = progressed; Released = released; }
        internal bool Progressed { get; }
        //◇ Meaning:
        //◇   From:       Released.
        //◇   Warrants:   Foreground release was observed.
        //◇   Excludes:   An empty live pass cannot stop the activity.
        internal bool Released { get; }
    }
}
