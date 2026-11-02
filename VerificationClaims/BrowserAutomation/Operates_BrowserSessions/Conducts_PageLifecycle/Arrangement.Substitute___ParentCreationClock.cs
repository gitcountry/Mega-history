//◆ Lapses or cancels at the next timestamp after profile-parent creation.
//◆ Best-known arts: deterministic rendezvous; boundary fault injection.
//◇ Minimal sufficiency: A semantic filesystem point avoids an ordinal clock script.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Native case stimulus: the next timestamp after actual parent creation lapses the cut or cancels
    //◆  the caller. It positively observes that filesystem effect, not an implementation-specific reading count.
    internal sealed class ParentCreationClock : TimeProvider
    {
        private string _parent;
        private bool _expire;
        private CancellationTokenSource _withdrawn;
        private int _armed;
        private int _observed;
        private long _offset;
        internal bool ParentCreated { get { return Volatile.Read(ref _observed) != 0; } }
        internal void Arm(string parent, bool expire, CancellationTokenSource withdrawn)
        { _parent = parent; _expire = expire; _withdrawn = withdrawn; Volatile.Write(ref _armed, 1); }
        public override long TimestampFrequency { get { return TimeProvider.System.TimestampFrequency; } }
        public override long GetTimestamp()
        {
            if (Volatile.Read(ref _armed) != 0)
            {
                bool present = false;
                try { present = (File.GetAttributes(_parent) & FileAttributes.Directory) != 0; }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
                if (present && Interlocked.Exchange(ref _armed, 0) != 0)
                {
                    Volatile.Write(ref _observed, 1);
                    if (_expire) Interlocked.Add(ref _offset, TimestampFrequency * 40);
                    else _withdrawn.Cancel();
                }
            }
            return TimeProvider.System.GetTimestamp() + Interlocked.Read(ref _offset);
        }
        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        { return TimeProvider.System.CreateTimer(callback, state, dueTime, period); }
    }
}
