//◆ Resolves this fixture package's own deployed location and the host image staged beside it.
//◆ Best-known arts: platform adapter; least authority.
//◇ Minimal sufficiency: one own-location question keeps platform lookup out of Entry startup.
using System.IO;
using System.Reflection;

namespace Mega.Automation.RunnerIntegration
{
    //◆ The supported stage holds one package folder per Entry project under one stage root, so the host image
    //◆  is that sibling package's own image: <this package>\..\RuntimePackage\RuntimeImage. These two names pin the
    //◆  staged layout for this side of the launch; the runtime names its own image on its own side.
    //◆ GetExecutingAssembly answers about the assembly this code is compiled into, which is the package the
    //◆  runner actually loaded this fixture from, so the answer stays correct wherever that package is deployed and
    //◆  whatever directory the runner itself runs from. No probing, no file read, no current directory, no
    //◆  environment and no caller-supplied location take part.
    internal sealed class FixtureDeployment : IFixtureDeployment
    {
        private const string RuntimePackage = "Runs_RuntimeCommands.Entry";
        private const string RuntimeImage = "Mega.TestExecution.Runs_RuntimeCommands.Entry.exe";

        //◆ Null when this assembly reports no file location, or when its location names no package directory
        //◆  with a parent: an answer, never a guessed or partial path. Whether that image exists is not asked
        //◆  here; a deployment missing it fails visibly at the one start that needs it.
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
