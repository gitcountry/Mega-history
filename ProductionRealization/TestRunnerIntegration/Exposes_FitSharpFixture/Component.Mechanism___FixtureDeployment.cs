//◆ Scope: Resolves this fixture package's own host image and reads its optional sibling settings.
//◆ Best-known arts: platform adapter; bounded input; least authority.
//◇ Minimal sufficiency: one fixed location and one typed setting keep deployment I/O out of Entry.
using System;
using System.IO;
using System.Reflection;
using System.Security;
using System.Text;

namespace Mega.Automation.RunnerIntegration
{
    //◇ CiteReliedOnFact:
    //◇   Source:     The supported stage layout.
    //◇   Fact:       One package per Entry under the same stage root. The host image is in its named sibling package.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Derive the stage from the executing assembly's file location.
    //◇   Because:    The assembly location identifies the package the runner loaded independently of its working
    //◇               directory.
    //◆ Scope:
    //◆   Covers:     This assembly's deployed location and its own fixed settings sibling.
    //◆   Excludes:   Current directory, environment and caller-supplied locations.
    internal sealed class FixtureDeployment : IFixtureDeployment
    {
        private const string RuntimePackage = "Runs_RuntimeCommands.Entry";
        private const string RuntimeImage = "Mega.TestExecution.Runs_RuntimeCommands.Entry.exe";
        private const string FixtureSettingsSuffix = ".fixture.settings";
        private const string FixtureSettingsHeader = "MEGA-FIXTURE-SETTINGS-V1";
        private const string LoginStepTimeoutKey = "login-step-timeout-ms=";
        private const int MaximumSettingsBytes = 256;
        private const int MinimumOperationMilliseconds = 100;
        private const int MaximumOperationMilliseconds = 90000;

        //◆ Scope:
        //◆   Covers:     Location derivation and its absent answer.
        //◆   Excludes:   Checking existence of the image. Native start owns that failure.
        public string HostImage()
        {
            string stage = OwnStage();
            return stage == null ? null : Path.Combine(stage, RuntimePackage, RuntimeImage);
        }

        public bool TryReadLoginStepTimeout(out TimeSpan? timeout)
        {
            timeout = null;
            string stage = OwnStage();
            if (stage == null) return false;

            byte[] bytes = new byte[MaximumSettingsBytes + 1];
            try
            {
                using (var input = new FileStream(stage + FixtureSettingsSuffix, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    int length = 0;
                    while (length < bytes.Length)
                    {
                        int count = input.Read(bytes, length, bytes.Length - length);
                        if (count == 0) return ParseLoginStepTimeout(bytes, length, out timeout);
                        length += count;
                    }
                    return false;
                }
            }
            catch (FileNotFoundException) { return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (SecurityException) { return false; }
            catch (DecoderFallbackException) { return false; }
        }

        private static bool ParseLoginStepTimeout(byte[] bytes, int length, out TimeSpan? timeout)
        {
            timeout = null;
            string text = new UTF8Encoding(false, true).GetString(bytes, 0, length);
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            if (lines.Length != 3 && (lines.Length != 4 || lines[3].Length != 0)) return false;
            if (lines[0].Length != 0 && lines[0][0] == '\uFEFF') lines[0] = lines[0].Substring(1);
            if (lines[0] != FixtureSettingsHeader || lines[2] != "end"
                || !lines[1].StartsWith(LoginStepTimeoutKey, StringComparison.Ordinal)) return false;

            int milliseconds = 0;
            for (int at = LoginStepTimeoutKey.Length; at < lines[1].Length; at++)
            {
                char digit = lines[1][at];
                if (digit < '0' || digit > '9') return false;
                milliseconds = milliseconds * 10 + (digit - '0');
                if (milliseconds > MaximumOperationMilliseconds) return false;
            }
            if (milliseconds < MinimumOperationMilliseconds) return false;

            timeout = TimeSpan.FromMilliseconds(milliseconds);
            return true;
        }

        private static string OwnStage()
        {
            string located = Assembly.GetExecutingAssembly().Location;
            if (string.IsNullOrEmpty(located)) return null;
            string package = Path.GetDirectoryName(located);
            if (string.IsNullOrEmpty(package)) return null;
            string stage = Path.GetDirectoryName(package);
            return string.IsNullOrEmpty(stage) ? null : stage;
        }
    }
}
