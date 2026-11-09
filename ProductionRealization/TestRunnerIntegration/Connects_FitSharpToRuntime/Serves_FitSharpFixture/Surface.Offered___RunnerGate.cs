//◆ Scope:        Identifies the runner-local admission gate without exposing its mutation.
//◆ Best-known arts: opaque capability; information hiding.
//◇ Minimal sufficiency: one gate per runner; no cross-process admission registry.
namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ Scope:
    //◆   Owns:       An opaque NextTestGate identity carried in the runner scope into each fixture.
    //◆   Excludes:   Gate mutation outside FixtureEndpoint.

    //◆ Precondition: The endpoint receives a gate created by this unit.
    public interface IRunnerGate
    {
    }
}
