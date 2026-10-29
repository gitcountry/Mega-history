// ◆ Real old inventory admission over an owned root, with exact large text and durable bytes retained for migration.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] the box composes its real intake rules, committer and store; boundary collaborators are scripted.
    //   History and qualification must remain uncalled. Copies precede root deletion on every exit; the destination
    //   is an explicit fresh run input.
    internal sealed class LegacyAdmissionControl : IDisposable
    {
        private readonly MaintainsEvidenceInventorySetup _box;
        private int _givenBack;
        private readonly string _evidence;
        private readonly List<string> _outcomes = new List<string>();
        internal ScriptedWriteTail Tail { get { return _box.Tail; } }
        internal int GivenBack { get { return _givenBack; } }
        internal int HistoryReads { get { return _box.History.Reads; } }
        internal int QualificationCalls { get { return _box.Qualification.Calls; } }

        internal LegacyAdmissionControl(int units)
        {
            string destination = Environment.GetEnvironmentVariable("MEGA_LEGACY_ADMISSION_EVIDENCE");
            if (string.IsNullOrEmpty(destination)) throw new InvalidOperationException("explicit evidence destination missing");
            _evidence = Path.Combine(destination, "units-" + units.ToString(CultureInfo.InvariantCulture));
            if (Directory.Exists(_evidence)) throw new InvalidOperationException("evidence destination already exists");
            Directory.CreateDirectory(_evidence);
            ProducerId = Text(units, 'P');
            Diagnostics = Text(units, 'D');
            File.WriteAllBytes(Path.Combine(_evidence, "producer.utf16le"), Units(ProducerId));
            File.WriteAllBytes(Path.Combine(_evidence, "diagnostics.utf16le"), Units(Diagnostics));
            _box = new MaintainsEvidenceInventorySetup();
            try
            {
                Tail.AfterGiveBack = count => _givenBack = count;
                Record("root=" + _box.RootPath);
                Record("execution=" + Binding.ExecutionId);
                Record("activation=" + Binding.ActivationId);
                Record("codeUnits=" + units.ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception primary)
            {
                try { _box.Dispose(); }
                catch (Exception cleanup) { throw new AggregateException(primary, cleanup); }
                throw;
            }
        }

        internal ExecutionBinding Binding { get { return _box.Binding; } }
        internal string ProducerId { get; }
        internal string Diagnostics { get; }
        internal WriterGrant Grant { get { return _box.Grant; } }
        internal MonotonicCut Cut() { return _box.Cut(); }
        internal EvidenceInventoryOffer Compose()
        {
            return _box.Compose();
        }
        internal string Folder { get { return _box.Folder; } }
        internal byte[] Log() { return File.ReadAllBytes(Path.Combine(Folder, "log")); }
        internal byte[] Head() { return File.ReadAllBytes(Path.Combine(Folder, "head")); }
        internal void Record(string outcome)
        {
            _outcomes.Add(outcome);
            File.WriteAllLines(Path.Combine(_evidence, "outcomes.txt"), _outcomes, new UTF8Encoding(false));
        }

        public void Dispose()
        {
            try
            {
                foreach (string name in new[] { "log", "head", "head.tmp" })
                {
                    string path = Path.Combine(Folder, name);
                    if (File.Exists(path)) File.Copy(path, Path.Combine(_evidence, name), false);
                }
                Record("tailsBegun=" + Tail.Begun.ToString(CultureInfo.InvariantCulture));
                Record("tailsHeld=" + Tail.Held.ToString(CultureInfo.InvariantCulture));
                Record("tailsGivenBack=" + GivenBack.ToString(CultureInfo.InvariantCulture));
                Record("historyReads=" + HistoryReads.ToString(CultureInfo.InvariantCulture));
                Record("qualificationCalls=" + QualificationCalls.ToString(CultureInfo.InvariantCulture));
            }
            finally
            {
                try { _box.Dispose(); Record("rootCleanup=normal"); }
                catch (Exception failure) { Record("rootCleanup=" + failure.Message); throw; }
            }
        }

        private static string Text(int units, char first)
        {
            char[] text = new char[units];
            for (int i = 0; i < text.Length; i++) text[i] = (char)('a' + i % 23);
            text[0] = first;
            text[units / 2] = '\uD800';
            text[units - 2] = '\uDC00';
            text[units - 1] = '\u03A9';
            return new string(text);
        }

        private static byte[] Units(string text)
        {
            byte[] bytes = new byte[text.Length * 2];
            for (int i = 0; i < text.Length; i++)
            {
                bytes[i * 2] = (byte)text[i];
                bytes[i * 2 + 1] = (byte)(text[i] >> 8);
            }
            return bytes;
        }

    }
}
