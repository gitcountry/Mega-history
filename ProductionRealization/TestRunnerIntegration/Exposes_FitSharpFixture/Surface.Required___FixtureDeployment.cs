//◆ Answers the host image this fixture package's own deployment supplies.
//◆ Best-known arts: least authority; platform adapter behind a port.
//◇ Minimal sufficiency: one own-location answer; no location input, probing or search path.
namespace Mega.Automation.RunnerIntegration
{
    //◆ The private host image this deployment supplies, or null when the platform reports no file location for
    //◆  this assembly (a single-file or in-memory host). Null is that answer, never an empty or partial path: the
    //◆  Entry refuses its startup configuration honestly and substitutes nothing. No value selects this and no
    //◆  caller supplies a location to it.
    internal interface IFixtureDeployment
    {
        string HostImage();
    }
}
