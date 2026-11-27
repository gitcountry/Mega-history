//◆ Scope: Defines the literal keys accepted by a current-focus browser key press.
namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public sealed class BrowserKey
    {
        private BrowserKey(string name) { Name = name; }

        public string Name { get; }

        public static BrowserKey FromName(string name)
        {
            return name == "Tab" || name == "Shift+Tab" || name == "Enter" ? new BrowserKey(name) : null;
        }
    }
}
