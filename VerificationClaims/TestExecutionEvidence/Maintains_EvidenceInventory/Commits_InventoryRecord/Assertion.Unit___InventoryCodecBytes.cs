// ◆ Small byte oracles/splices of immutable legacy fixtures, never a second inventory decoder or fold.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    public sealed partial class InventoryFormatUnitTest
    {
        private static byte[] Slice(byte[] bytes, int from, int to)
        { byte[] result = new byte[to - from]; Array.Copy(bytes, from, result, 0, result.Length); return result; }
        private static byte[] Concat(params byte[][] parts)
        { int count = 0; foreach (byte[] p in parts) count += p.Length; byte[] bytes = new byte[count]; int at = 0; foreach (byte[] p in parts) { Array.Copy(p, 0, bytes, at, p.Length); at += p.Length; } return bytes; }
        private static byte[] Flag(bool value) { return new[] { value ? (byte)1 : (byte)0 }; }
        private static byte[] Int32Bytes(int value) { return BitConverter.GetBytes(value); }
        private static byte[] Int64Bytes(long value) { return BitConverter.GetBytes(value); }
        private static void PutInt32(byte[] bytes, int at, int value) { Array.Copy(Int32Bytes(value), 0, bytes, at, 4); }
        private static void PutInt64(byte[] bytes, int at, long value) { Array.Copy(Int64Bytes(value), 0, bytes, at, 8); }
        // [Constraint] explicit raw UTF16 units; framework replacement fallback cannot respell a surrogate.
        private static byte[] Text(string value)
        {
            if (value == null) return Flag(false);
            var b = new List<byte>(Concat(Flag(true), Int32Bytes(value.Length)));
            foreach (char c in value) { b.Add((byte)c); b.Add((byte)(c >> 8)); } return b.ToArray();
        }
        private static int OnlyIndex(byte[] bytes, byte[] pattern)
        {
            int found = -1;
            for (int i = 0; i <= bytes.Length - pattern.Length; i++)
            {
                bool same = true; for (int j = 0; j < pattern.Length; j++) if (bytes[i + j] != pattern[j]) { same = false; break; }
                if (!same) continue; Assert.Equal(-1, found); found = i;
            }
            Assert.True(found >= 0, "distinctive fixture bytes absent"); return found;
        }
        private static byte[] HashBytes(byte[] bytes) { using (var sha = new SHA256Managed()) return sha.ComputeHash(bytes); }
        private static string Hash(byte[] bytes) { return BitConverter.ToString(HashBytes(bytes)).Replace("-", "").ToLowerInvariant(); }
        private static byte[] Redigest(byte[] bytes)
        { byte[] result = (byte[])bytes.Clone(); Array.Copy(HashBytes(Slice(result, 0, result.Length - 32)), 0, result, result.Length - 32, 32); return result; }
        private static byte[] WithDigest(byte[] content) { return Concat(content, HashBytes(content)); }
        private static byte[] Hex(string hex)
        { hex = hex.Replace(" ", ""); byte[] bytes = new byte[hex.Length / 2]; for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16); return bytes; }
        private static int BindingLength(ExecutionBinding b)
        { return 2 + Text(b.Root.Identity).Length + Text(b.ExecutionId).Length + Text(b.ActivationId).Length; }

        // [Constraint] the immutable D: fixture is never changed. Its native twin replaces the FULL binding bytes,
        //   body length and OUTER frame checksum. The canonical source bytes/digest are left byte-identical. This is
        //   an explicit self-consistent owned-temp fixture, not a claim that moving just a file authenticates a root.
        private static byte[] Relocate(byte[] original, ExecutionBinding binding)
        {
            int version = BitConverter.ToInt32(original, 8), header = version == 8 ? 60 : 56;
            InventoryScalarDecoding old = InventoryFormat.DecodeBindingScalar(original, header, original.Length - header - 32,
                original.Length - header - 32, 4L << 20, version);
            Assert.Equal(InventoryScalarStatus.Valid, old.Shape.Status);
            byte[] replacement = Concat(Flag(true), Flag(true), Text(binding.Root.Identity), Text(binding.ExecutionId), Text(binding.ActivationId));
            byte[] frame = Concat(Slice(original, 0, header), replacement, Slice(original, header + old.Shape.EncodedBytes, original.Length));
            if (version == 8) PutInt64(frame, 52, frame.Length - header - 32); else PutInt32(frame, 52, frame.Length - header - 32);
            return Redigest(frame);
        }
        private static byte[] ScalarBytes(byte[] source, int at, InventoryScalarKind kind, int version)
        {
            InventoryScalarShape shape = InventoryFormat.DescribeScalar(kind, source, at, source.Length - at,
                source.Length - at, 4L << 20, version);
            Assert.Equal(InventoryScalarStatus.Valid, shape.Status); return Slice(source, at, at + shape.EncodedBytes);
        }
        private static byte[] LegacyCommand(byte[] frame, int version)
        {
            byte[] prefix = Concat(Flag(true), Flag(true), Flag(true), Text("exec-1"), Text("adm-1"), Int64Bytes(7), Flag(true), Text("authored-1"));
            return ScalarBytes(frame, OnlyIndex(frame, prefix), InventoryScalarKind.CommandFact, version);
        }
        private static byte[] LegacyLifecycle(byte[] frame, int version)
        {
            byte[] prefix = Concat(Flag(true), Text("fact-1"), Int32Bytes((int)LifecycleFactKind.Participant));
            return ScalarBytes(frame, OnlyIndex(frame, prefix), InventoryScalarKind.Lifecycle, version);
        }
        private static CommandFact DecodeCommand(byte[] bytes, int version)
        {
            InventoryScalarDecoding d = InventoryFormat.DecodeCommandScalar(bytes, 0, bytes.Length, bytes.Length, 4L << 20, version);
            Assert.Equal(InventoryScalarStatus.Valid, d.Shape.Status); Assert.Equal(bytes.Length, d.Shape.EncodedBytes); return d.Command;
        }
        private static LifecycleFact DecodeLifecycle(byte[] bytes, int version)
        {
            InventoryScalarDecoding d = InventoryFormat.DecodeLifecycleScalar(bytes, 0, bytes.Length, bytes.Length, 4L << 20, version);
            Assert.Equal(InventoryScalarStatus.Valid, d.Shape.Status); Assert.Equal(bytes.Length, d.Shape.EncodedBytes); return d.Lifecycle;
        }

        // [Constraint] derive ONLY the documented command changes from the literal v2 row: its Stage, result/
        //   observations placement and Elapsed presence. No inventory/source serializer or business model is copied.
        private static byte[] CommandBytes(int frameVersion = 3, CommandStage stage = CommandStage.Completed,
            bool elapsed = true, bool observations = false, byte[] selection = null, byte[] resultOverride = null)
        {
            byte[] old = LegacyCommand(Version2SealFrame.Bytes(), 2);
            int stageAt = OnlyIndex(old, Concat(Int32Bytes((int)CommandStage.Uncertain), Flag(true), Text("attempt-1")));
            int result = OnlyIndex(old, Concat(Flag(true), Int32Bytes((int)ObjectiveResultKind.Unobservable), Flag(true), Flag(true), Text("provider-1")));
            int elapsedAt = OnlyIndex(old, Int64Bytes(123456789)), tail = old.Length - 20;
            byte[] obs = Concat(Slice(old, result + 5, elapsedAt), Flag(elapsed), elapsed ? Slice(old, elapsedAt, elapsedAt + 8) : new byte[0], Slice(old, elapsedAt + 8, tail));
            byte[] head = Concat(Slice(old, 0, stageAt), Int32Bytes((int)stage), Slice(old, stageAt + 4, result));
            if (frameVersion >= 5)
            {
                int at = OnlyIndex(head, Text("settings")) + Text("settings").Length;
                head = Concat(Slice(head, 0, at), selection ?? Flag(false), Slice(head, at, head.Length));
            }
            byte[] resultBytes = resultOverride ?? (stage == CommandStage.Completed ? Concat(Flag(true), Int32Bytes((int)ObjectiveResultKind.Unobservable), obs) : Flag(false));
            return Concat(head, resultBytes, Slice(old, tail, tail + 4), Flag(observations), observations ? obs : new byte[0], Slice(old, tail + 4, old.Length));
        }
        private static CommandFact Shaped(CommandFact f, CommandStage stage, ObjectiveResult result, CommandObservations observations)
        { return new CommandFact(f.Admission, stage, f.Issuance, result, f.Uncertainty, observations, f.Continuation, f.SoftFailureCount, f.Revision); }
        private static CommandObservations WithElapsed(CommandObservations o, TimeSpan? elapsed)
        { return new CommandObservations(o.ProviderCode, o.Details, o.Diagnostics, o.DiagnosticsCollection, o.Polls, o.Session, o.EffectStarted, o.EffectObserved, o.CompletionObserved, elapsed, o.Observed); }
        private static byte[] CanonicalLegacy(byte[] frame, string digest)
        {
            int at = OnlyIndex(frame, Text(digest)) + Text(digest).Length;
            // [Constraint] the source ends before this literal delta's present empty cleanup array (01,00000000).
            Assert.Equal(Concat(Flag(true), Int32Bytes(0)), Slice(frame, frame.Length - 37, frame.Length - 32));
            return Concat(Int32Bytes(InventoryFormat.ManifestEncodingOf(BitConverter.ToInt32(frame, 8))), Text("exec-1"), Slice(frame, at, frame.Length - 37));
        }
        private static byte[] TimeBytes(long tick)
        {
            byte[] old = Version2SealFrame.Bytes(); string domain = "boot-\uD800x";
            byte[] prefix = Concat(Flag(true), Text(domain), Flag(true), Int64Bytes(130), Int64Bytes(133));
            int at = OnlyIndex(old, prefix); byte[] time = Slice(old, at, at + 66 + Text(domain).Length);
            PutInt64(time, 2 + Text(domain).Length, tick); PutInt64(time, 10 + Text(domain).Length, tick + 3);
            return time;
        }
        private static byte[] SelectionBytes(BrowserReadSelection s)
        {
            if (s == null) return Flag(false);
            byte[] columns = s.Columns.IsDefault ? Flag(false) : Concat(Flag(true), Int32Bytes(s.Columns.Length), Concat(s.Columns.Select(Text).ToArray()));
            return Concat(Flag(true), Int32Bytes((int)s.Kind), Text(s.KeyColumn), Text(s.RowKey), columns);
        }
        private static byte[] SparseCommandBytes()
        { return Concat(Flag(true), Flag(false), Int32Bytes((int)CommandStage.Admitted), Flag(false), Flag(false), Int32Bytes(0), Flag(false), Int32Bytes(0), Int32Bytes(0), Int64Bytes(0)); }
        private static byte[] SecondCommandBytes()
        {
            // [Constraint] exactly the original finite authored-2 specimen, with missing Diagnostics/Elapsed but
            //   present-empty Details and a null poll, contrasting the literal first command. This is a declared byte
            //   oracle.
            return Concat(Flag(true), Flag(true), Flag(true), Text("exec-1"), Text("adm-2"), Int64Bytes(8), Flag(true),
                Text("authored-2"), Int32Bytes(15), Int32Bytes((int)CommandIntent.EnterText), Text("type"), Text("#field"), Text("group-2"), Text("session-2"), Text("input-digest-2"),
                Int32Bytes((int)WaitIntent.NotAWait), Flag(false), Flag(false), Flag(false), Int64Bytes(TimeSpan.FromSeconds(31).Ticks), Text(""),
                Int32Bytes((int)EffectiveClassification.Blocking), TimeBytes(111), Int64Bytes(46), Int32Bytes((int)CommandStage.Uncertain),
                Flag(true), Text("attempt-2"), Int32Bytes((int)EffectReason.First), Flag(false), Int64Bytes(47), Flag(false), Int32Bytes((int)UncertaintyKind.ProviderLost),
                Flag(true), Flag(false), Flag(true), Flag(false), Flag(true), Int32Bytes(0), Flag(false), Int32Bytes((int)DiagnosticsCollection.Interrupted),
                Flag(true), Int32Bytes(2), Flag(false), Flag(true), Int32Bytes(2), Flag(false), TimeBytes(160), Flag(true), Text("\uD802"), Int32Bytes(5), Flag(false), Flag(false), TimeBytes(161),
                Int32Bytes((int)ContinuationKind.Continue), Int32Bytes(3), Int64Bytes(48));
        }
        private static byte[] Version3Fixture()
        {
            byte[] frame = Version2SealFrame.Bytes(), command = LegacyCommand(frame, 2);
            int at = OnlyIndex(frame, command), end = at + command.Length;
            end += ScalarBytes(frame, end, InventoryScalarKind.CommandFact, 2).Length;
            end += ScalarBytes(frame, end, InventoryScalarKind.CommandFact, 2).Length;
            Assert.Equal(Concat(Flag(true), Int32Bytes(3)), Slice(frame, at - 5, at));
            byte[] completed = CommandBytes(); PutInt32(completed, completed.Length - 21, (int)UncertaintyKind.DeliveryUnconfirmed);
            frame = Concat(Slice(frame, 0, at - 5), Flag(true), Int32Bytes(4), completed, SecondCommandBytes(), SparseCommandBytes(), Flag(false), Slice(frame, end, frame.Length));
            PutInt32(frame, 8, 3); PutInt32(frame, 52, frame.Length - 88);
            byte[] canonical = CanonicalLegacy(frame, Version2SealFrame.ManifestDigest);
            string digest = Hash(canonical); int digestAt = OnlyIndex(frame, Text(Version2SealFrame.ManifestDigest));
            Array.Copy(Text(digest), 0, frame, digestAt, Text(digest).Length);
            return Redigest(frame);
        }
        private static byte[] LegacyCommandMarker(bool present)
        {
            byte[] frame = Version2SealFrame.Bytes(), command = LegacyCommand(frame, 2);
            int at = OnlyIndex(frame, command), end = at + command.Length;
            end += ScalarBytes(frame, end, InventoryScalarKind.CommandFact, 2).Length;
            end += ScalarBytes(frame, end, InventoryScalarKind.CommandFact, 2).Length;
            frame = Concat(Slice(frame, 0, at - 5), present ? Concat(Flag(true), Int32Bytes(0)) : Flag(false), Slice(frame, end, frame.Length));
            PutInt32(frame, 52, frame.Length - 88);
            string digest = Hash(CanonicalLegacy(frame, Version2SealFrame.ManifestDigest));
            Array.Copy(Text(digest), 0, frame, OnlyIndex(frame, Text(Version2SealFrame.ManifestDigest)), Text(digest).Length);
            return Redigest(frame);
        }
    }
}
