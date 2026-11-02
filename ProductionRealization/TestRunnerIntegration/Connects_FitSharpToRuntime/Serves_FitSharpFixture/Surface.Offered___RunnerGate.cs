//◆ Identifies the runner-local admission gate without exposing its mutation.
//◆ Best-known arts: opaque capability; information hiding.
//◇ Minimal sufficiency: one gate per runner; no cross-process admission registry.
namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ no operation. The gate itself is this unit's internal NextTestGate: UnitFactory.CreateGate creates
    //◆  it and the box composition carries it as this identity in RunnerScope, one per runner process, to every later
    //◆  fixture; only FixtureEndpoint, given it back, recovers and operates its own NextTestGate. A value this unit did
    //◆  not create is refused when the endpoint is constructed.
    public interface IRunnerGate
    {
    }
}
