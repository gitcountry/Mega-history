//◆ Declares owed current-source next-test observations, reached only by its explicit driver action.
//◆ Best-known arts: public-read-only observation; exact process identity; bounded cleanup.
//◇ Minimal sufficiency: One course observer replaces old census/payload parsing and blanket worker selection.
using System;
namespace Mega.Tests.ProductGoals
{
    internal sealed class NextTestReleaseObservation : IDisposable
    {
        internal NextTestReleaseObservation(int runnerPid, string runnerImage, Func<int> remaining, Action<string> report)
        { throw new System.NotImplementedException(); }
        internal void Checkpoint(string phase, string path)
        { throw new System.NotImplementedException(); }
        internal void EndWorkers(string path, string prerequisiteFailure)
        { throw new System.NotImplementedException(); }
        public void Dispose()
        { throw new System.NotImplementedException(); }
    }
}