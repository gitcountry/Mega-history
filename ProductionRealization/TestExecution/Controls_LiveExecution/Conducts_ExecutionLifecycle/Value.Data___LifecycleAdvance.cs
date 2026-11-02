//◆ An actual autonomous pass's observed progress and foreground release, never a media-completion claim.
namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal sealed class LifecycleAdvanceAnswer
    {
        internal LifecycleAdvanceAnswer(bool progressed, bool released)
        { Progressed = progressed; Released = released; }
        internal bool Progressed { get; }
        //◆ Only an actually observed foreground release. A live pass, however empty, never sets it: that would
        //◆  latch the owned activity closed and abandon the idle console, the ending cause and the final joins.
        internal bool Released { get; }
    }
}
