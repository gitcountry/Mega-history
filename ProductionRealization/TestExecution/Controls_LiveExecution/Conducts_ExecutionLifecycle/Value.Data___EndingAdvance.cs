//◆ An actual ending attempt's observed progress and foreground release, never a media-completion claim.
namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal sealed class EndingAdvanceAnswer
    {
        internal EndingAdvanceAnswer(bool progressed, bool released)
        { Progressed = progressed; Released = released; }
        internal bool Progressed { get; }
        internal bool Released { get; }
    }
}
