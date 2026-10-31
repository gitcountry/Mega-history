//◆ Draws per-launch secret text from the platform cryptographic random source.
//◆ Best-known arts: cryptographic randomness; per-launch capability.
//◇ Minimal sufficiency: one random secret per launch; no persistent secret service.
using System.Security.Cryptography;

namespace Mega.Automation.RunnerIntegration
{
    internal sealed class CryptographicLaunchSecrets : ILaunchSecrets
    {
        private const int SecretBytes = 32;
        private const string Digits = "0123456789abcdef";

        public string Draw()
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
