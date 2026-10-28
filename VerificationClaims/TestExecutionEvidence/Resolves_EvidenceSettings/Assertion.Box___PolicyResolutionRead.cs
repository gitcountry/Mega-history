// ◆ Box cases for ResolvePolicy through EvidenceSettingsBox with the real reader and grammar over a real deployed
//   file: every typed outcome kept distinct, exact digests, frozen answers across redeployment, old format and schema.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings
{
    public sealed class PolicyResolutionReadBoxTest
    {
        private static readonly string[] Complete =
        {
            "MEGA-EVIDENCE-SETTINGS-V1",
            "schema=mega-evidence-terms/v1",
            "frame-cadence-ms=250", "frame-width=960", "frame-height=600", "jpeg-quality=55", "max-jpeg-bytes=196608",
            "lead-in-ms=10000", "active-protection-maximum-ms=90000", "max-frames-per-window=404", "max-windows=8",
            "max-execution-frames=4096", "evidence-byte-bound=805306368", "required-reserve-bytes=2097152",
            "max-owed-records=256", "video-width=960", "video-height=600", "video-fps=4", "video-target-bits-per-second=700000",
            "max-video-bytes=100663296", "video-queue-frames=60", "video-queue-bytes=11796480", "max-video-jobs=4",
            "admission-start-below-cpu-percent=60", "admission-pause-at-cpu-percent=85", "admission-exclusion-scope=machine",
            "admission-worker-idle-bound-ms=30000",
            "obligation=ResourceSeries,Required,run",
            "obligation=FailureVideo,Required,BlockingFailure",
            "end",
        };

        // [Constraint] REQ-035/045: malformed terms are Invalid(Malformed) with the digest of the exact deployed bytes
        //   and never a default or partial terms.
        [Fact]
        public void ResolvePolicy_AnswersInvalid_WhenTermsMalformed()
        {
            using (var root = new OwnedDeploymentRoot())
            {
                byte[] bytes = Lines(Edit(Complete, "lead-in-ms=", "lead-in-ms=9000"));
                root.Deploy(bytes);
                PolicyResolutionResult result = Resolve(root);
                Assert.Equal(PolicyResolutionStatus.Invalid, result.Status);
                Assert.Equal(InvalidSettingsReason.Malformed, result.InvalidReason);
                Assert.Equal(Sha256Hex(bytes), result.Digest);
                Assert.Null(result.Terms);
            }
        }

        // [Constraint] each outcome keeps its own type: a valid file is Resolved with terms and digest; no deployed
        //   file is NoConfiguredCoverage; another schema is Incompatible with the digest; a missing directory, a held
        //   writer and an over-ceiling file are Unavailable with no digest; none carries terms but Resolved.
        [Fact]
        public void ResolvePolicy_KeepsInvalidIncompatibleUnavailableAndNoCoverageDistinct()
        {
            using (var root = new OwnedDeploymentRoot())
            {
                AssertAnswer(PolicyResolutionStatus.NoConfiguredCoverage, false, Resolve(root));
                byte[] bytes = Lines(Complete);
                root.Deploy(bytes);
                PolicyResolutionResult resolved = Resolve(root);
                Assert.Equal(PolicyResolutionStatus.Resolved, resolved.Status);
                Assert.Equal(Sha256Hex(bytes), resolved.Digest);
                Assert.Equal(TimeSpan.FromSeconds(10), resolved.Terms.Capture.LeadIn);
                Assert.Equal(2, resolved.Terms.Obligations.Length);
                byte[] other = Lines(Edit(Complete, "schema=", "schema=mega-evidence-terms/v2"));
                root.Deploy(other);
                PolicyResolutionResult incompatible = Resolve(root);
                AssertAnswer(PolicyResolutionStatus.Incompatible, true, incompatible);
                Assert.Equal(Sha256Hex(other), incompatible.Digest);
                using (new FileStream(root.Settings, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                {
                    AssertAnswer(PolicyResolutionStatus.Unavailable, false, Resolve(root));
                }
                byte[] oversized = new byte[64 * 1024 + 1];
                root.Deploy(oversized);
                AssertAnswer(PolicyResolutionStatus.Unavailable, false, Resolve(root));
                AssertAnswer(PolicyResolutionStatus.Unavailable, false, ResolvesEvidenceSettingsSetup.Compose(Path.Combine(root.Path, "absent-directory", "evidence.settings")).ResolvePolicy(Request(), CancellationToken.None));
            }
        }

        // [Constraint] no retroactive policy: an answer keeps its digest and terms after a later deployment, and the
        //   next resolution reads the new file; a deployment of identical bytes gives the identical digest.
        [Fact]
        public void ResolvePolicy_FreezesDigestAndTerms_SoLaterDeploymentChangesNothing()
        {
            using (var root = new OwnedDeploymentRoot())
            {
                byte[] first = Lines(Complete);
                root.Deploy(first);
                PolicyResolutionResult earlier = Resolve(root);
                byte[] second = Lines(Edit(Complete, "jpeg-quality=", "jpeg-quality=70"));
                root.Deploy(second);
                PolicyResolutionResult later = Resolve(root);
                Assert.Equal(Sha256Hex(first), earlier.Digest);
                Assert.Equal(55, earlier.Terms.Capture.JpegQuality);
                Assert.Equal(Sha256Hex(second), later.Digest);
                Assert.Equal(70, later.Terms.Capture.JpegQuality);
                root.Deploy(first);
                Assert.Equal(earlier.Digest, Resolve(root).Digest);
            }
        }

        // [Constraint] O74/O25: the retired layout is Invalid(OldFormat) with its digest; it is not converted.
        [Fact]
        public void ResolvePolicy_AnswersInvalidOldFormat_ForRetiredSettingsLayout()
        {
            using (var root = new OwnedDeploymentRoot())
            {
                byte[] retired = Encoding.UTF8.GetBytes("MEGA-EVIDENCE-POLICY-V1\nframes=4\n");
                root.Deploy(retired);
                PolicyResolutionResult result = Resolve(root);
                Assert.Equal(PolicyResolutionStatus.Invalid, result.Status);
                Assert.Equal(InvalidSettingsReason.OldFormat, result.InvalidReason);
                Assert.Equal(Sha256Hex(retired), result.Digest);
                Assert.Null(result.Terms);
            }
        }

        // [Constraint] a null request or a missing RequiredSchema is a caller defect, refused by exception.
        [Fact]
        public void ResolvePolicy_RefusesCallerDefects()
        {
            using (var root = new OwnedDeploymentRoot())
            {
                IPolicyResolutionRead box = ResolvesEvidenceSettingsSetup.Compose(root.Settings);
                Assert.Throws<ArgumentNullException>(() => box.ResolvePolicy(null, CancellationToken.None));
                Assert.Throws<ArgumentException>(() => box.ResolvePolicy(new PolicyResolutionRequest("", Cut()), CancellationToken.None));
            }
        }

        private static PolicyResolutionResult Resolve(OwnedDeploymentRoot root)
        {
            return ResolvesEvidenceSettingsSetup.Compose(root.Settings).ResolvePolicy(Request(), CancellationToken.None);
        }

        private static PolicyResolutionRequest Request()
        {
            return new PolicyResolutionRequest(EvidenceSettingsSchema.Current, Cut());
        }

        private static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }

        private static byte[] Lines(string[] lines)
        {
            return Encoding.UTF8.GetBytes(string.Join("\n", lines) + "\n");
        }

        private static string[] Edit(string[] lines, string prefix, string replacement)
        {
            var result = new List<string>(lines);
            int at = result.FindIndex(line => line.StartsWith(prefix, StringComparison.Ordinal));
            result[at] = replacement;
            return result.ToArray();
        }

        private static string Sha256Hex(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed()) hash = sha.ComputeHash(bytes);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }

        private static void AssertAnswer(PolicyResolutionStatus status, bool digest, PolicyResolutionResult result)
        {
            Assert.NotNull(result);
            Assert.Equal(status, result.Status);
            Assert.Equal(InvalidSettingsReason.None, result.InvalidReason);
            Assert.Null(result.Terms);
            if (digest) Assert.NotNull(result.Digest);
            else Assert.Null(result.Digest);
        }
    }
}
