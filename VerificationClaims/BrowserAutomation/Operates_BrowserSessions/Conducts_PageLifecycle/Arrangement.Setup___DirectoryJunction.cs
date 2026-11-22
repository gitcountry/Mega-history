//◆ Scope: Create a native directory junction through one bounded owned process; the caller owns the created link.
using System;
using System.Diagnostics;
using System.IO;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal static class DirectoryJunction
    {
        internal static void Create(string link, string target)
        {
            link = Path.GetFullPath(link);
            target = Path.GetFullPath(target);
            if (link.IndexOfAny(new[] { '"', '%', '\r', '\n' }) >= 0
                || target.IndexOfAny(new[] { '"', '%', '\r', '\n' }) >= 0)
                throw new ArgumentException("junction fixture paths contain shell metacharacters");
            if (Directory.Exists(link) || File.Exists(link))
                throw new InvalidOperationException("junction fixture link already exists");
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                "/d /v:off /c mklink /J \"" + link + "\" \"" + target + "\"")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (Process child = Process.Start(start))
            {
                if (child == null) throw new InvalidOperationException("junction stimulus did not start");
                if (!child.WaitForExit(10000))
                {
                    child.Kill();
                    if (!child.WaitForExit(10000)) throw new InvalidOperationException("junction stimulus cleanup unconfirmed");
                    throw new TimeoutException("junction stimulus timed out");
                }
                if (child.ExitCode != 0) throw new InvalidOperationException("junction stimulus failed");
            }
            if ((File.GetAttributes(link) & FileAttributes.ReparsePoint) == 0)
                throw new InvalidOperationException("junction stimulus was not established");
        }
    }
}
