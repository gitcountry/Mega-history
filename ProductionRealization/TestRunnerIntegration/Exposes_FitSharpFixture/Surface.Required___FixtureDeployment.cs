//◆ Scope:        Answers the host image this fixture package's own deployment supplies.
//◆ Best-known arts: least authority; platform adapter behind a port.
//◇ Minimal sufficiency: one own-location answer; no location input, probing or search path.
namespace Mega.Automation.RunnerIntegration
{
    //◆ Scope:
    //◆   Owns:       The private host image supplied by this fixture package's deployment.
    //◆   Excludes:   A caller-provided location or operator setting.

    //◆ Meaning:
    //◆   From:       HostImage returning null.
    //◆   Warrants:   The assembly location or its package parent could not be identified. Entry refuses startup and
    //◆               substitutes no location.
    //◆   Excludes:   An empty or partial image path.
    internal interface IFixtureDeployment
    {
        string HostImage();
    }
}
