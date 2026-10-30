//◆ The clock that lapses a real installed tenure once, at the first elapsed read after its installation.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ A primitive clock control, observing only A1's public standing. It moves once, at the first
    //◆  elapsed read after a real tenure is installed, so Acquire's own elapsed-first reply is Expired/null. No
    //◆  authority answer, grant, file layout or store body is substituted. Reentrant clock reads cannot probe again.
    internal sealed class InstalledTenureLapseClock : TimeProvider
    {
        private bool _probing;
        private bool _armed;
        private long _stamp = 1000;
        internal Func<bool> Installed { get; set; }
        internal int Lapses { get; private set; }
        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }
        internal void Arm() { _armed = true; }
        internal void Disarm() { _armed = false; }
        internal long Stamp { get { return _stamp; } }

        public override long GetTimestamp()
        {
            if (_armed && !_probing && Installed != null)
            {
                _probing = true;
                try
                {
                    if (Installed()) { _stamp += TimeSpan.FromSeconds(31).Ticks; _armed = false; Lapses++; }
                }
                finally { _probing = false; }
            }
            return _stamp;
        }
    }
}
