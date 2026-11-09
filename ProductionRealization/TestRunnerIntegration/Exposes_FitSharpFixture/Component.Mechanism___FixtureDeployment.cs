//◆ Scope: Resolves this fixture package's own deployed location and the host image staged beside it.
//◆ Best-known arts: platform adapter; least authority.
//◇ Minimal sufficiency: one own-location question keeps platform lookup out of Entry startup.
using System.IO;
using System.Reflection;

namespace Mega.Automation.RunnerIntegration
{
    //◇ CiteReliedOnFact:
    //◇   Source:     The supported stage layout.
    //◇   Fact:       One package per Entry under the same stage root. The host image is in its named sibling package.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Derive the stage from the executing assembly's file location.
    //◇   Because:    The assembly location identifies the package the runner loaded independently of its working
    //◇               directory.
    //◆ Scope:
    //◆   Covers:     A path derived from this assembly's deployed location.
    //◆   Excludes:   Filesystem probing, file reads, current directory, environment and caller-supplied location.
    internal sealed class FixtureDeployment : IFixtureDeployment
    {
        private const string RuntimePackage = "Runs_RuntimeCommands.Entry";
        private const string RuntimeImage = "Mega.TestExecution.Runs_RuntimeCommands.Entry.exe";

        //◆ Scope:
        //◆   Covers:     Location derivation and its absent answer.
        //◆   Excludes:   Checking existence of the image. Native start owns that failure.
        public string HostImage()
        {
            string located = Assembly.GetExecutingAssembly().Location;
            if (string.IsNullOrEmpty(located)) return null;
            string package = Path.GetDirectoryName(located);
            if (string.IsNullOrEmpty(package)) return null;
            string stage = Path.GetDirectoryName(package);
            if (string.IsNullOrEmpty(stage)) return null;
            return Path.Combine(stage, RuntimePackage, RuntimeImage);
        }
    }
}
