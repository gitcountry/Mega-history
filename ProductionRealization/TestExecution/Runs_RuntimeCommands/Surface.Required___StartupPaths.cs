//◆ Scope:        Admits deployment locations and observes actual native validation lifetime.
//◆ Best-known arts: least authority; resource ownership.
//◇ Minimal sufficiency: validate selected-mode paths without installation, root repair or directory guessing.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IStartupPaths
    {
        StartupPathAnswer Admit(string path, bool directory, MonotonicCut cut, CancellationToken cancellation);
        //◆ Scope:
        //◆   Owns:       Platform lookup and admission of the standard machine-wide CommonApplicationData location.
        //◆   Excludes:   Creation or repair of the parent or its caller-derived child.
        StartupPathAnswer AdmitCommonApplicationData(MonotonicCut cut, CancellationToken cancellation);
        //◆ Scope:
        //◆   Owns:       Platform lookup and admission of this program's own deployment directory. The caller derives
        //◆               its fixed worker image child.
        //◆   Excludes:   A configured image path.
        StartupPathAnswer AdmitOwnDeployment(MonotonicCut cut, CancellationToken cancellation);
        //◆ Duty:
        //◆   When:       The caller needs the active evidence policy.
        //◆   Actor:      Startup path owner.
        //◆   Do:         Derive and admit the editable evidence-policy file from this package's deployed stage layout.
        //◆               Refuse a missing file without creation, repair or default.
        StartupPathAnswer AdmitOwnStageSettings(MonotonicCut cut, CancellationToken cancellation);
        OutputRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    internal sealed class StartupPathAnswer
    {
        public StartupPathAnswer(bool admitted, string canonicalPath, string reason)
        { Admitted = admitted; CanonicalPath = canonicalPath; Reason = reason; }
        public bool Admitted { get; }
        public string CanonicalPath { get; }
        public string Reason { get; }
    }
}
