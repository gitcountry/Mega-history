// ◆ Rewrites a box's owned inventory files so the last frame's stored qualification RuleId is another identity of the
//   same length, with that frame's digest and the head's digests recomputed, as a record qualified under an older rule
//   would read.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] names the Version 1 layout, as the codec's own cases do: a frame is a 56-byte header whose last four
    //   bytes are the body length, the body, then the SHA-256 of all preceding frame bytes; the head ends with the tail
    //   digest then its own digest over everything before it. It changes with that layout.
    internal static class RecordPatch
    {
        // [Constraint] the RuleId with its last character changed: a same-length identity that is not JPEG v1.
        internal static string OtherRuleId()
        {
            string id = RepresentationRules.JpegV1RuleId;
            char last = id[id.Length - 1];
            return id.Substring(0, id.Length - 1) + (last == '1' ? '2' : '1');
        }

        internal static void StoredRuleId(MaintainsEvidenceInventorySetup box)
        {
            string logPath = Path.Combine(box.Folder, "log");
            string headPath = Path.Combine(box.Folder, "head");
            byte[] log = File.ReadAllBytes(logPath);
            byte[] head = File.ReadAllBytes(headPath);
            int at = 0, lastStart = 0, lastLength = 0;
            while (at < log.Length)
            {
                lastStart = at;
                lastLength = 56 + BitConverter.ToInt32(log, at + 52) + 32;
                at += lastLength;
            }
            byte[] from = Encoding.Unicode.GetBytes(RepresentationRules.JpegV1RuleId);
            byte[] to = Encoding.Unicode.GetBytes(OtherRuleId());
            int found = -1;
            for (int i = lastStart; i + from.Length <= lastStart + lastLength && found < 0; i++)
            {
                int j = 0;
                while (j < from.Length && log[i + j] == from[j]) j++;
                if (j == from.Length) found = i;
            }
            Assert.True(found >= 0, "the last frame does not hold the JPEG v1 RuleId");
            Array.Copy(to, 0, log, found, to.Length);
            byte[] frameDigest;
            using (var sha = new SHA256Managed()) { frameDigest = sha.ComputeHash(log, lastStart, lastLength - 32); }
            Array.Copy(frameDigest, 0, log, lastStart + lastLength - 32, 32);
            Array.Copy(frameDigest, 0, head, head.Length - 64, 32);
            byte[] headDigest;
            using (var sha = new SHA256Managed()) { headDigest = sha.ComputeHash(head, 0, head.Length - 32); }
            Array.Copy(headDigest, 0, head, head.Length - 32, 32);
            File.WriteAllBytes(logPath, log);
            File.WriteAllBytes(headPath, head);
        }
    }
}
