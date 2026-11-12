//◆ Scope: Resolves this fixture package's own host image and reads its optional sibling settings.
//◆ Best-known arts: platform adapter; bounded input; least authority.
//◇ Minimal sufficiency: one fixed location for per-test timing overrides.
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
        private const string ReleaseTimeoutKey = "release-timeout-ms=";
        private const int MaximumSettingsBytes = 256;
        private const int MinimumReleaseMilliseconds = 5000;
        private const int MaximumReleaseMilliseconds = 600000;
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

        public bool TryReadTiming(out TimeSpan? loginStepTimeout, out TimeSpan? releaseTimeout)
        {
            loginStepTimeout = null;
            releaseTimeout = null;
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
                        if (count == 0) return ParseTiming(bytes, length, out loginStepTimeout, out releaseTimeout);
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

        private static bool ParseTiming(byte[] bytes, int length, out TimeSpan? loginStepTimeout,
            out TimeSpan? releaseTimeout)
        {
            loginStepTimeout = null;
            releaseTimeout = null;
            string text = new UTF8Encoding(false, true).GetString(bytes, 0, length);
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            int end = lines.Length - 1;
            if (lines[end].Length == 0) end--;
            if (end < 2 || end > 3 || lines[end] != "end") return false;
            if (lines[0].Length != 0 && lines[0][0] == '\uFEFF') lines[0] = lines[0].Substring(1);
            if (lines[0] != FixtureSettingsHeader) return false;

            for (int at = 1; at < end; at++)
            {
                string line = lines[at];
                if (line.StartsWith(LoginStepTimeoutKey, StringComparison.Ordinal))
                {
                    if (loginStepTimeout.HasValue || !TryReadDuration(line, LoginStepTimeoutKey.Length,
                        MinimumOperationMilliseconds, MaximumOperationMilliseconds, out loginStepTimeout)) return false;
                }
                else if (line.StartsWith(ReleaseTimeoutKey, StringComparison.Ordinal))
                {
                    if (releaseTimeout.HasValue || !TryReadDuration(line, ReleaseTimeoutKey.Length,
                        MinimumReleaseMilliseconds, MaximumReleaseMilliseconds, out releaseTimeout)) return false;
                }
                else return false;
            }
            return true;
        }

        private static bool TryReadDuration(string line, int valueStart, int minimum, int maximum,
            out TimeSpan? duration)
        {
            duration = null;
            int milliseconds = 0;
            for (int at = valueStart; at < line.Length; at++)
            {
                char digit = line[at];
                if (digit < '0' || digit > '9') return false;
                milliseconds = milliseconds * 10 + (digit - '0');
                if (milliseconds > maximum) return false;
            }
            if (milliseconds < minimum) return false;

            duration = TimeSpan.FromMilliseconds(milliseconds);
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
