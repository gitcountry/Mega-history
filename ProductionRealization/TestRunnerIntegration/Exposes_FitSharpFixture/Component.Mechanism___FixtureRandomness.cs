//◆ Owns the fixture entry's one platform-randomness source: a fresh Guid invocation label and launch secret.
//◆ Best-known arts: cryptographic randomness; per-launch capability.
//◇ Minimal sufficiency: one random source for both needs; no persistent secret or identity service.
using System;
using System.Security.Cryptography;

namespace Mega.Automation.RunnerIntegration
{
    internal sealed class FixtureRandomness : IFixtureRandomness
    {
        private const int SecretBytes = 32;
        private const string Digits = "0123456789abcdef";

        public string NewInvocationId()
        {
            return Guid.NewGuid().ToString();
        }

        public string DrawLaunchSecret()
        {
            var drawn = new byte[SecretBytes];
            using (var source = new RNGCryptoServiceProvider()) source.GetBytes(drawn);
            var text = new char[SecretBytes * 2];
            for (int i = 0; i < SecretBytes; i++)
            {
                text[2 * i] = Digits[drawn[i] >> 4];
                text[2 * i + 1] = Digits[drawn[i] & 15];
            }
            return new string(text);
        }
    }
}
