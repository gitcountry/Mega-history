//◆ Obtains the fixture entry's two platform-randomness needs: a fresh invocation label and a launch secret.
//◆ Best-known arts: cryptographic randomness; capability authentication.
//◇ Minimal sufficiency: one randomness source for both needs; no credential store, no identity registry.
namespace Mega.Automation.RunnerIntegration
{
    internal interface IFixtureRandomness
    {
        //◆ One ordinary fresh invocation label per call, generated and formatted by the Mechanism: never reused
        //◆  and never derived from an input or an earlier call. Not a secret and not authenticated; this is the
        //◆  public invocation identity BindInvocation binds storage to, never the bootstrap credential below.
        string NewInvocationId();

        //◆ Unchanged cryptographic behavior: each call answers fresh text drawn from the platform's
        //◆  cryptographic random source, exactly 64 lowercase hexadecimal characters over 256 random bits, never
        //◆  reused and never derived from an input or an earlier call. A source failure throws; no weaker source
        //◆  is substituted.
        string DrawLaunchSecret();
    }
}
