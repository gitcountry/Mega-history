//◆ Scope: Supplies literal settings bytes/lines and independently computed SHA-256 digests.
using System;
using System.Collections.Generic;
using System.Text;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    internal static class SettingsSpecimen
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use distinct numeric values in the complete profile.
        //◇   Because:    Swapping field wiring then fails the literal expectation.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the lowest supported values and omit cadence.
        //◇   Because:    The specimen exercises both numeric boundaries and the one permitted default.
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
            "admission-start-below-cpu-percent=0",
            "admission-pause-at-cpu-percent=0",
            "admission-exclusion-scope=m",
            "admission-worker-idle-bound-ms=0",
            "end",
        };

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compute digest literals outside the parser.
        //◇   Because:    The expected digest must not share the reader’s mistakes.
        internal const string TypicalLfDigest = "19a4030927d5e4a079763e03c91161892a53ac27dcdedc37b9a313a4562f1f26";
        internal const string TypicalCrlfDigest = "bb2025c2eb8cca5f78d4dc34f24da8ddae7a89b2b2a8b5ecdfdb61dd892ec3b8";
        internal const string TypicalBomDigest = "abf11c92b637a5f985e0659b0027adb94a95b40c2c899e88b0713043dedb3629";
        internal const string TypicalNoFinalNewlineDigest = "4bd714e8cf22703e380eb7c4c61597c31b1b7c82b816674891914c88f674d0de";
        internal const string MinimalDigest = "1d001048afdc0c93cbc444ecdef743406ae617246cdaae701a71fb4a439de895";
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

        internal static string[] Plus(string[] lines, params string[] extra)
        {
            var result = new List<string>(lines);
            result.InsertRange(result.Count - 1, extra);
            return result.ToArray();
        }
    }
}
