// ◆ The fixture entry's port to the platform's cryptographic random source for per-launch secrets, as StartupPaths
//   is Runs_RuntimeCommands' port for its startup input.
namespace Mega.Automation.RunnerIntegration
{
    internal interface ILaunchSecrets
    {
        // [Constraint] Each call answers fresh text drawn from the platform's cryptographic random source: exactly 64
        //   lowercase hexadecimal characters over 256 random bits, never reused and never derived from an input or an
        //   earlier call. A source failure throws; no weaker source is substituted.
        string Draw();
    }
}
