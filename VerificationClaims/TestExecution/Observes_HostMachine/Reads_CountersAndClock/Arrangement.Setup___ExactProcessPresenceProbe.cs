// ◆ Real-OS probe of one exact process identity through the same access mask WindowsCounters opens with: what Windows
//   answers to the open and the creation-time read. It decides nothing and derives no state.
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.TestExecution.Observes_HostMachine.Reads_CountersAndClock
{
    // [Constraint] the raw answers of one observation. OpenError is the error Windows gave the refused open and is
    //   meaningful only when Opened is false; TimesRead, TimesError and CreationFileTime only when a handle was
    //   obtained. There is no exit code, exit time or process state here: an absent identity is not a death.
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
        // [Constraint] exactly the rights WindowsCounters asks for: PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE,
        //   never terminate, write or read-memory rights.
        private const uint QueryLimitedInformation = 0x1000;
        private const uint Synchronize = 0x00100000;

        // [Constraint] one observation of this case's own child by its identifier. The refusal error is read in the
        //   statement after the open, before any other native call or managed clock read could replace it, and the
        //   handle is closed on every course. It opens nothing else, and acts on nothing it opens.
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
