//◆ Obtains cryptographically random per-launch secrets for the fixture entry.
//◆ Best-known arts: cryptographic randomness; capability authentication.
//◇ Minimal sufficiency: fresh launch secrets; no credential store.
namespace Mega.Automation.RunnerIntegration
{
    internal interface ILaunchSecrets
    {
        //◆ Each call answers fresh text drawn from the platform's cryptographic random source: exactly 64
        //◆  lowercase hexadecimal characters over 256 random bits, never reused and never derived from an input or an
        //◆  earlier call. A source failure throws; no weaker source is substituted.
        string Draw();
    }
}
