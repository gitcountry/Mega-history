//◆ Scope: Supplies the fixture entry's launch secrets.
namespace Mega.Automation.RunnerIntegration
{
    internal interface IFixtureRandomness
    {
        //◆ Invariant:    Each call draws a fresh independent platform cryptographic secret, represented as 64 lowercase
        //◆               hexadecimal characters over 256 random bits. Source failure throws without a fallback.
        string DrawLaunchSecret();
    }
}
