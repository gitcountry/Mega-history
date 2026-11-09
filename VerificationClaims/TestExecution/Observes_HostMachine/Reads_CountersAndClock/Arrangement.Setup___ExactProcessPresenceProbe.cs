//◆ Scope:        Reads one exact process identity with the same Windows rights as the counter mechanism.
//◆ Best-known arts: independent native calibration; least privilege.
//◇ Minimal sufficiency: reports open/start-time facts only; derives no product state.
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    //◆ Meaning:
    //◆   From:       Raw open observation.
    //◆   Warrants:   OpenError only on refused open and creation results only after an acquired handle.
    //◆   Excludes:   Exit, time of exit or a product state.
    internal sealed class RawPresence
    {
        internal RawPresence(bool opened, int openError, bool timesRead, int timesError, long creationFileTime)
        {
            Opened = opened;
            OpenError = openError;
            TimesRead = timesRead;
            TimesError = timesError;
            CreationFileTime = creationFileTime;
        }

        internal bool Opened { get; }
        internal int OpenError { get; }
        internal bool TimesRead { get; }
        internal int TimesError { get; }
        internal long CreationFileTime { get; }

        internal string Describe()
        {
            if (!Opened) return "the open was refused with error " + OpenError.ToString(CultureInfo.InvariantCulture);
            if (!TimesRead) return "opened; the creation time could not be read (error " + TimesError.ToString(CultureInfo.InvariantCulture) + ")";
            return "opened; creation filetime " + CreationFileTime.ToString(CultureInfo.InvariantCulture)
                + " (" + DateTime.FromFileTimeUtc(CreationFileTime).ToString("o", CultureInfo.InvariantCulture) + ")";
        }
    }

    internal static class ExactProcessPresenceProbe
    {
        private const uint QueryLimitedInformation = 0x1000;
        private const uint Synchronize = 0x00100000;

        //◆ Duty:
        //◆   Actor:      Probe.
        //◆   Do:         Read the refusal error immediately. Close any acquired handle to the case’s own child.
        internal static RawPresence Observe(int pid)
        {
            SafeProcessHandle handle = OpenProcess(QueryLimitedInformation | Synchronize, false, pid);
            int openError = Marshal.GetLastWin32Error();
            using (handle)
            {
                if (handle.IsInvalid) return new RawPresence(false, openError, false, 0, 0);
                long creation, exit, kernel, user;
                bool read = GetProcessTimes(handle, out creation, out exit, out kernel, out user);
                int timesError = Marshal.GetLastWin32Error();
                return new RawPresence(true, 0, read, read ? 0 : timesError, read ? creation : 0);
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetProcessTimes(SafeProcessHandle handle, out long creation, out long exit, out long kernel, out long user);
    }
}
