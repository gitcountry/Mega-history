//◆ Scope: Supplies this fixture package's own host image and optional per-test timing settings.
//◆ Best-known arts: least authority; platform adapter behind a port.
//◇ Minimal sufficiency: fixed deployment inputs with no caller-supplied path.
using System;

namespace Mega.Automation.RunnerIntegration
{
    //◆ Scope:
    //◆   Covers:     The private host image supplied by this fixture package's deployment.
    //◆   Excludes:   Caller-provided paths and host-image overrides.
    //◆ BoundInference:
    //◆   From:       HostImage returning null.
    //◆   Warrants:   The assembly location, package directory or stage parent was unavailable. Entry refuses
    //◆               startup without an empty, partial or fallback image path.
    internal interface IFixtureDeployment
    {
        string HostImage();

        //◆ BoundInference:
        //◆   From:       A true result.
        //◆   Warrants:   Each present setting is a bounded duration. Absent overrides leave defaults in force.
        //◆ Duty:
        //◆   Actor:      Fixture entry.
        //◆   Do:         Read once before launch and refuse Begin on false.
        bool TryReadTiming(out TimeSpan? loginStepTimeout, out TimeSpan? releaseTimeout);
    }
}
