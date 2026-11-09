//◆ Scope:        Supplies the fixture entry's invocation labels and launch secrets.
//◆ Best-known arts: cryptographic randomness; capability authentication.
//◇ Minimal sufficiency: one randomness source for both needs; no credential store, no identity registry.
namespace Mega.Automation.RunnerIntegration
{
    internal interface IFixtureRandomness
    {
        //◆ Invariant:    Each call draws and formats a fresh public invocation label independently. BindInvocation uses
        //◆               it to bind storage.

        //◆ Scope:
        //◆   Owns:       The public invocation label.
        //◆   Excludes:   Authentication or bootstrap credentials.
        string NewInvocationId();

        //◆ Invariant:    Each call draws a fresh independent platform cryptographic secret, represented as 64 lowercase
        //◆               hexadecimal characters over 256 random bits. Source failure throws without a fallback.
        string DrawLaunchSecret();
    }
}
