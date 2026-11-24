//◆ Scope: Identifies the runner-local admission gate without exposing its mutation.
namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls
{
    //◆ Scope:
    //◆   Covers:     An opaque NextTestGate identity carried in the runner scope into each fixture.
    //◆   Excludes:   Gate mutation outside FixtureEndpoint.
    //◆ Precondition: The endpoint receives a gate created by this unit.
    public interface IRunnerGate
    {
    }
}
