// ◆ Literal settings-file specimens and their independently computed SHA-256 digests; byte arrays and line
//   lists only.
using System;
using System.Collections.Generic;
using System.Text;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    internal static class SettingsSpecimen
    {
        // [Constraint] a complete file in which every numeric field has a distinct value, so a field read into the
        //   wrong term is caught, with four obligations in a deliberate order.
        internal static readonly string[] Typical =
        {
            "MEGA-EVIDENCE-SETTINGS-V1",
            "schema=mega-evidence-terms/v1",
            "frame-cadence-ms=251",
            "frame-width=961",
            "frame-height=601",
            "jpeg-quality=56",
            "max-jpeg-bytes=196609",
            "lead-in-ms=10000",
            "active-protection-maximum-ms=90001",
            "max-frames-per-window=405",
            "max-windows=9",
            "max-execution-frames=4097",
            "evidence-byte-bound=805306369",
            "required-reserve-bytes=2097153",
            "sample-cadence-ms=1001",
            "max-owed-records=257",
            "video-width=962",
            "video-height=602",
            "video-fps=5",
            "video-target-bits-per-second=700001",
            "max-video-bytes=100663297",
            "video-queue-frames=61",
            "video-queue-bytes=11796481",
            "max-video-jobs=5",
            "admission-start-below-cpu-percent=61",
            "admission-pause-at-cpu-percent=86",
            "admission-exclusion-scope=machine-wide",
            "admission-worker-idle-bound-ms=30001",
            "obligation=BrowserDiagnostics,Required,run",
            "obligation=VerificationStills,Optional,BlockingFailure",
            "obligation=FailureVideo,Required,ExecutionTimeout",
            "obligation=LifecycleObservations,Optional,InterruptionOrBoundaryLoss",
            "end",
        };

        // [Constraint] the smallest complete file: every value at its lowest permitted value (zero reserve, zero idle
        //   bound, equal CPU percents, the exact lead-in and the minimum active protection), sample cadence omitted
        //   and no obligations.
        internal static readonly string[] Minimal =
        {
            "MEGA-EVIDENCE-SETTINGS-V1",
            "schema=mega-evidence-terms/v1",
            "frame-cadence-ms=1",
            "frame-width=1",
            "frame-height=1",
            "jpeg-quality=1",
            "max-jpeg-bytes=1",
            "lead-in-ms=10000",
            "active-protection-maximum-ms=90000",
            "max-frames-per-window=1",
            "max-windows=1",
            "max-execution-frames=1",
            "evidence-byte-bound=1",
            "required-reserve-bytes=0",
            "max-owed-records=1",
            "video-width=1",
            "video-height=1",
            "video-fps=1",
            "video-target-bits-per-second=1",
            "max-video-bytes=1",
            "video-queue-frames=1",
            "video-queue-bytes=1",
            "max-video-jobs=1",
            "admission-start-below-cpu-percent=0",
            "admission-pause-at-cpu-percent=0",
            "admission-exclusion-scope=m",
            "admission-worker-idle-bound-ms=0",
            "end",
        };

        // [Constraint] SHA-256 of the exact bytes, computed outside the code under test (sha256sum of the same bytes).
        internal const string TypicalLfDigest = "a854697c828aaa8e9c301446f1a83e86332b5402327a13b096147a58f446d608";
        internal const string TypicalCrlfDigest = "481b019afbc004cbba486c27ba83a7c8d868afc45bca03d19fd848638f3d2c2f";
        internal const string TypicalBomDigest = "eb26d2f590f9cd9f725bc18f34b9193187be7438664c982705cda688218c941b";
        internal const string TypicalNoFinalNewlineDigest = "b2226fd850cf2f0af9dfd9dbaf4bcd08d2194f2c24037ad9e9ce2ef7dcf7304c";
        internal const string MinimalDigest = "090b8d3c184798cd552b88c3388385cd7e0755ab941004736fc69969c6bde1bc";
        internal const string EmptyDigest = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

        internal static byte[] Lf(string[] lines) { return Bytes(lines, "\n", true, false); }

        internal static byte[] Bytes(string[] lines, string ending, bool finalNewline, bool bom)
        {
            var text = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                text.Append(lines[i]);
                if (i < lines.Length - 1 || finalNewline) text.Append(ending);
            }
            byte[] body = Encoding.UTF8.GetBytes(text.ToString());
            if (!bom) return body;
            byte[] marked = new byte[body.Length + 3];
            marked[0] = 0xEF;
            marked[1] = 0xBB;
            marked[2] = 0xBF;
            Array.Copy(body, 0, marked, 3, body.Length);
            return marked;
        }

        // [Constraint] a copy of `lines` with the line starting with `prefix` replaced (null removes it).
        internal static string[] With(string[] lines, string prefix, string replacement)
        {
            var result = new List<string>();
            bool found = false;
            foreach (string line in lines)
            {
                if (!found && line.StartsWith(prefix, StringComparison.Ordinal))
                {
                    found = true;
                    if (replacement != null) result.Add(replacement);
                }
                else
                {
                    result.Add(line);
                }
            }
            if (!found) throw new InvalidOperationException("no line starts with " + prefix);
            return result.ToArray();
        }

        // [Constraint] a copy of `lines` with `extra` inserted just before the end line.
        internal static string[] Plus(string[] lines, params string[] extra)
        {
            var result = new List<string>(lines);
            result.InsertRange(result.Count - 1, extra);
            return result.ToArray();
        }
    }
}
