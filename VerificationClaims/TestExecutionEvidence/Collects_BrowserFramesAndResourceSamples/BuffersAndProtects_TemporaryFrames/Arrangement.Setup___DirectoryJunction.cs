// ◆ Owns one real NTFS directory junction inside an owned root, made by the system's mklink, and removes only the
//   link (never its target) on disposal.
using System;
using System.Diagnostics;
using System.IO;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] The junction is established positively (mklink exits 0 and the link carries
    //   FILE_ATTRIBUTE_REPARSE_POINT) before the subject runs; the child is bounded to 10 s and killed if it overruns.
    internal sealed class DirectoryJunction : IDisposable
    {
        private bool _removed;

        internal DirectoryJunction(string link, string target)
        {
            Link = link;
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /c mklink /J \"" + link + "\" \"" + target + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (Process child = Process.Start(start))
            {
                child.StandardOutput.ReadToEndAsync();
                child.StandardError.ReadToEndAsync();
                if (!child.WaitForExit(10000))
                {
                    child.Kill();
                    child.WaitForExit(10000);
                    throw new InvalidOperationException("mklink did not finish within 10 s");
                }
                if (child.ExitCode != 0) throw new InvalidOperationException("mklink failed with exit code " + child.ExitCode);
            }
            if ((File.GetAttributes(link) & FileAttributes.ReparsePoint) == 0) throw new InvalidOperationException("the link is not a reparse point: " + link);
        }

        internal string Link { get; }

        public void Dispose()
        {
            if (_removed) return;
            if (Directory.Exists(Link)) Directory.Delete(Link, false);
            _removed = true;
        }
    }
}
