// ◆ External lookup references of an execution: run, test and attempt; never identity.
using System;
namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    // [Constraint] External ids are lookup references, never identity (REQ-001 O23); an absent reference is null.
    public sealed class ExternalReferences
    {
        public ExternalReferences(string run, string test, string attempt) { Run = run; Test = test; Attempt = attempt; }
        public string Run { get; }
        public string Test { get; }
        public string Attempt { get; }
    }
}
