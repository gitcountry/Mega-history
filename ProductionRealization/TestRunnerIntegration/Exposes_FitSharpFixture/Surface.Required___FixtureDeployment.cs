//◆ Scope: Answers the host image this fixture package's own deployment supplies.
//◆ Best-known arts: least authority; platform adapter behind a port.
//◇ Minimal sufficiency: one own-location answer; no location input, probing or search path.
namespace Mega.Automation.RunnerIntegration
{
    //◆ Scope:
    //◆   Covers:     The private host image supplied by this fixture package's deployment.
    //◆   Excludes:   A caller-provided location or operator setting.
    //◆ BoundInference:
    //◆   From:       HostImage returning null.
    //◆   Warrants:   The assembly location, package directory or stage parent was unavailable. Entry refuses
    //◆               startup without an empty, partial or fallback image path.
    internal interface IFixtureDeployment
    {
        string HostImage();
    }
}
