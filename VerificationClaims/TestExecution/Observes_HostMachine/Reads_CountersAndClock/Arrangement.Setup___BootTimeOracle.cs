// ◆ Real-OS oracle: this boot's start as Windows Management reports it (Win32_OperatingSystem.LastBootUpTime), read by
//   a separate Windows PowerShell child inside the Controls_TestProcesses owned Job.
using System;
using System.Globalization;
using System.IO;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    // [Constraint] an independent source and process: no subject code runs in the child. Null when the child did not
    //   complete normally or printed no boot time. WMI reports the boot at its own resolution (half a second here).
    internal static class BootTimeOracle
    {
        internal static DateTimeOffset? Read()
        {
            string control = Path.Combine(Path.GetTempPath(), "h1-boot-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(control);
            try
            {
                string stdout = Path.Combine(control, "stdout.txt"), stderr = Path.Combine(control, "stderr.txt");
                string command = "powershell.exe -NoProfile -NonInteractive -Command \"(Get-CimInstance Win32_OperatingSystem).LastBootUpTime.ToUniversalTime().ToFileTimeUtc()\"";
                JobLaunchResult result = JobLaunch.Run(command, control, stdout, stderr, 60000, IntPtr.Zero);
                if (!result.NormalCompletion || result.ExitCode != 0) return null;
                long filetime;
                if (!long.TryParse(File.ReadAllText(stdout).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out filetime)) return null;
                return new DateTimeOffset(DateTime.FromFileTimeUtc(filetime), TimeSpan.Zero);
            }
            finally
            {
                try { Directory.Delete(control, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }
}
