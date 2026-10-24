// ◆ The opaque identity of one runner process's next-test gate, as it leaves the fixture unit.
namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    // [Constraint] no operation. The gate itself is this unit's internal NextTestGate: UnitFactory.CreateGate creates
    //   it and the box composition carries it as this identity in RunnerScope, one per runner process, to every later
    //   fixture; only FixtureEndpoint, given it back, recovers and operates its own NextTestGate. A value this unit did
    //   not create is refused when the endpoint is constructed.
    public interface IRunnerGate
    {
    }
}
