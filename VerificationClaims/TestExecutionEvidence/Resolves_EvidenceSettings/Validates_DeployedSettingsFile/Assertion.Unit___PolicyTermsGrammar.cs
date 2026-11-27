//◆ Scope: Checks typed settings, raw digests, cadence defaults, obligation rules and rejected schemas/numbers.
using System;
using System.IO;
using System.Linq;
using System.Text;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile;
using Xunit;
using S = Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile.SettingsSpecimen;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    public sealed class PolicyTermsGrammarUnitTest
    {
        private const string Schema = "mega-evidence-terms/v1";

        [Fact]
        public void Validate_ResolvesEveryTypedTerm_WithTheExactDigest()
        {
            PolicyResolutionResult result = Validate(S.Lf(S.Typical));
            Assert.Equal(PolicyResolutionStatus.Resolved, result.Status);
            Assert.Equal(InvalidSettingsReason.None, result.InvalidReason);
            Assert.Equal(S.TypicalLfDigest, result.Digest);
            PolicyTerms terms = result.Terms;
            Assert.Equal(Schema, terms.SchemaVersion);
            CaptureTerms capture = terms.Capture;
            Assert.Equal(TimeSpan.FromMilliseconds(251), capture.FrameCadence);
            Assert.Equal(961, capture.FrameWidth);
            Assert.Equal(601, capture.FrameHeight);
            Assert.Equal(56, capture.JpegQuality);
            Assert.Equal(196609L, capture.MaxJpegBytes);
            Assert.Equal(TimeSpan.FromSeconds(10), capture.LeadIn);
            Assert.Equal(TimeSpan.FromMilliseconds(90001), capture.ActiveProtectionMaximum);
            Assert.Equal(405, capture.MaxFramesPerWindow);
            Assert.Equal(9, capture.MaxWindows);
            Assert.Equal(4097, capture.MaxExecutionFrames);
            Assert.Equal(805306369L, capture.EvidenceByteBound);
            Assert.Equal(2097153L, capture.RequiredReserveBytes);
            Assert.Equal(TimeSpan.FromMilliseconds(1001), capture.SampleCadence);
            Assert.Equal(257, capture.MaxOwedRecords);
            VideoSpecification video = terms.Video;
            Assert.Equal(962, video.Width);
            Assert.Equal(602, video.Height);
            Assert.Equal(5, video.FramesPerSecond);
            Assert.Equal(700001, video.TargetBitsPerSecond);
            Assert.Equal(100663297L, video.MaxVideoBytes);
            AdmissionTerms admission = terms.Admission;
            Assert.Equal(61, admission.StartBelowCpuPercent);
            Assert.Equal(86, admission.PauseAtCpuPercent);
            Assert.Equal("machine-wide", admission.ExclusionScope);
            Assert.Equal(TimeSpan.FromMilliseconds(30001), admission.WorkerIdleBound);
            Assert.Equal(4, terms.Obligations.Length);
            AssertObligation(terms.Obligations[0], EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Required, null);
            AssertObligation(terms.Obligations[1], EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, TriggerClass.BlockingFailure);
            AssertObligation(terms.Obligations[2], EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout);
            AssertObligation(terms.Obligations[3], EvidenceSourceKind.LifecycleObservations, EvidenceRequirement.Optional, TriggerClass.InterruptionOrBoundaryLoss);
        }

        [Fact]
        public void Validate_AcceptsBoundedFailureTail_AndRejectsInvalidValues()
        {
            Assert.Equal(TimeSpan.Zero, Resolved(S.Lf(S.Minimal)).Terms.Capture.FailureTail);
            foreach (int accepted in new[] { 0, 1500, 10000 })
                Assert.Equal(TimeSpan.FromMilliseconds(accepted),
                    Resolved(S.Lf(S.Plus(S.Minimal, "failure-tail-ms=" + accepted))).Terms.Capture.FailureTail);
            foreach (string refused in new[] { "-1", "10001", "1.5" })
                AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "failure-tail-ms=" + refused))), refused);
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "failure-tail-ms=0", "failure-tail-ms=1500"))),
                "duplicate failure tail");
        }

        [Fact]
        public void Validate_ResolvesMinimalCompleteTerms()
        {
            PolicyResolutionResult result = Validate(S.Lf(S.Minimal));
            Assert.Equal(PolicyResolutionStatus.Resolved, result.Status);
            Assert.Equal(S.MinimalDigest, result.Digest);
            Assert.Equal(0L, result.Terms.Capture.RequiredReserveBytes);
            Assert.Equal(TimeSpan.Zero, result.Terms.Admission.WorkerIdleBound);
            Assert.Equal(TimeSpan.FromSeconds(1), result.Terms.Capture.SampleCadence);
            Assert.Equal(TimeSpan.FromSeconds(90), result.Terms.Capture.ActiveProtectionMaximum);
            Assert.Empty(result.Terms.Obligations);
        }

        [Fact]
        public void Validate_AcceptsEditorVariants_EachWithItsOwnRawDigest()
        {
            Assert.Equal(S.TypicalCrlfDigest, Resolved(S.Bytes(S.Typical, "\r\n", true, false)).Digest);
            Assert.Equal(S.TypicalBomDigest, Resolved(S.Bytes(S.Typical, "\n", true, true)).Digest);
            Assert.Equal(S.TypicalNoFinalNewlineDigest, Resolved(S.Bytes(S.Typical, "\n", false, false)).Digest);
            string[] reordered = (string[])S.Typical.Clone();
            int cadenceIndex = Array.FindIndex(reordered, x => x.StartsWith("frame-cadence-ms=", StringComparison.Ordinal));
            int idleIndex = Array.FindIndex(reordered, x => x.StartsWith("admission-worker-idle-bound-ms=", StringComparison.Ordinal));
            string swap = reordered[cadenceIndex];
            reordered[cadenceIndex] = reordered[idleIndex];
            reordered[idleIndex] = swap;
            PolicyResolutionResult moved = Resolved(S.Lf(reordered));
            Assert.NotEqual(S.TypicalLfDigest, moved.Digest);
            Assert.Equal(TimeSpan.FromMilliseconds(251), moved.Terms.Capture.FrameCadence);
            Assert.Equal(TimeSpan.FromMilliseconds(30001), moved.Terms.Admission.WorkerIdleBound);
        }

        [Fact]
        public void Validate_DefaultsOptionalSettings_AndRequiresOtherScalars()
        {
            Assert.Equal(TimeSpan.FromSeconds(1), Resolved(S.Lf(S.With(S.Typical, "sample-cadence-ms=", null))).Terms.Capture.SampleCadence);
            for (int i = 1; i < S.Typical.Length - 1; i++)
            {
                string line = S.Typical[i];
                if (line.StartsWith("sample-cadence-ms=", StringComparison.Ordinal) || line.StartsWith("obligation=", StringComparison.Ordinal)) continue;
                string key = line.Substring(0, line.IndexOf('=') + 1);
                AssertMalformed(Validate(S.Lf(S.With(S.Typical, key, null))), "without " + key);
            }
        }

        [Fact]
        public void Validate_AnswersInvalidMalformed_WhenTriggerClassUnknown()
        {
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=BrowserDiagnostics,Required,NetworkFailure"))), "unknown class");
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=BrowserDiagnostics,Required,blockingfailure"))), "class spelling");
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=ScreenRecording,Required,run"))), "unknown source");
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=BrowserDiagnostics,Mandatory,run"))), "unknown requirement");
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=BrowserDiagnostics,Required"))), "two parts");
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=BrowserDiagnostics,Required,run,extra"))), "four parts");
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=BrowserDiagnostics, Required,run"))), "space");
            Assert.Equal(TriggerClass.ContinuationThreshold, Resolved(S.Lf(S.Plus(S.Minimal, "obligation=BrowserDiagnostics,Required,ContinuationThreshold"))).Terms.Obligations[0].TriggerClass);
        }

        [Fact]
        public void Validate_RefusesFailureVideoForEvidenceDegradation_OnlyForThatClass()
        {
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=FailureVideo,Required,EvidenceDegradation"))), "degradation footage");
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=FailureVideo,Optional,EvidenceDegradation"))), "optional degradation footage");
            Assert.Equal(PolicyResolutionStatus.Resolved, Validate(S.Lf(S.Plus(S.Minimal, "obligation=FailureVideo,Required,BlockingFailure"))).Status);
            Assert.Equal(PolicyResolutionStatus.Resolved, Validate(S.Lf(S.Plus(S.Minimal, "obligation=BrowserDiagnostics,Required,EvidenceDegradation"))).Status);
        }

        [Fact]
        public void Validate_RefusesPerRunFailureVideo_AndAcceptsItForAClass()
        {
            foreach (string line in new[] { "obligation=FailureVideo,Required,run", "obligation=FailureVideo,Optional,run" })
            {
                byte[] bytes = S.Lf(S.Plus(S.Minimal, line));
                PolicyResolutionResult result = Validate(bytes);
                AssertMalformed(result, line);
                Assert.Equal(Sha256Hex(bytes), result.Digest);
            }
            PolicyResolutionResult scoped = Resolved(S.Lf(S.Plus(S.Minimal, "obligation=FailureVideo,Optional,ContinuedFailure", "obligation=VerificationStills,Required,run", "obligation=BrowserDiagnostics,Optional,run", "obligation=LifecycleObservations,Required,run")));
            AssertObligation(scoped.Terms.Obligations[0], EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.ContinuedFailure);
            Assert.Equal(4, scoped.Terms.Obligations.Length);
        }

        [Fact]
        public void Validate_RefusesOptionalOrClassScopedResourceSeries()
        {
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=ResourceSeries,Optional,run"))), "optional series");
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=ResourceSeries,Required,BlockingFailure"))), "class series");
            AssertObligation(Resolved(S.Lf(S.Plus(S.Minimal, "obligation=ResourceSeries,Required,run"))).Terms.Obligations[0], EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null);
        }

        [Fact]
        public void Validate_RefusesBrowserFrames()
        {
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=BrowserFrames,Optional,run"))), "frames per run");
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=BrowserFrames,Required,BlockingFailure"))), "frames per class");
        }

        [Fact]
        public void Validate_RefusesARepeatedSourceAndClass_EvenWithAnotherRequirement()
        {
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=VerificationStills,Optional,run", "obligation=VerificationStills,Optional,run"))), "repeated");
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=VerificationStills,Optional,BlockingFailure", "obligation=VerificationStills,Required,BlockingFailure"))), "conflicting");
            AssertMalformed(Validate(S.Lf(S.Plus(S.Minimal, "obligation=ResourceSeries,Required,run", "obligation=ResourceSeries,Required,run"))), "series twice");
            PolicyResolutionResult distinct = Resolved(S.Lf(S.Plus(S.Minimal, "obligation=VerificationStills,Optional,run", "obligation=VerificationStills,Required,BlockingFailure", "obligation=BrowserDiagnostics,Required,BlockingFailure")));
            Assert.Equal(3, distinct.Terms.Obligations.Length);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Separate duplicate obligation keys with unrelated lines.
        //◇   Because:    The duplicate rule must apply beyond adjacent declarations.
        [Fact]
        public void Validate_RefusesARepeatedSourceAndClass_WhereverTheLinesStand()
        {
            string[] separatedByObligation = S.Plus(S.Minimal, "obligation=VerificationStills,Optional,BlockingFailure", "obligation=BrowserDiagnostics,Required,run", "obligation=VerificationStills,Optional,BlockingFailure");
            string[] separatedByScalar = S.With(S.Plus(S.Minimal, "obligation=LifecycleObservations,Required,run"), "frame-width=", "obligation=LifecycleObservations,Optional,run");
            string[] conflicting = S.Plus(S.Minimal, "obligation=FailureVideo,Required,ExecutionTimeout", "obligation=BrowserDiagnostics,Required,run", "obligation=VerificationStills,Optional,run", "obligation=FailureVideo,Optional,ExecutionTimeout");
            AssertMalformed(Validate(S.Lf(separatedByObligation)), "separated by an obligation");
            AssertMalformed(Validate(S.Lf(S.Plus(separatedByScalar, "frame-width=1"))), "separated by a scalar");
            AssertMalformed(Validate(S.Lf(conflicting)), "conflicting, apart");
            PolicyResolutionResult distinct = Resolved(S.Lf(S.Plus(S.Minimal, "obligation=FailureVideo,Required,ExecutionTimeout", "obligation=BrowserDiagnostics,Required,run", "obligation=VerificationStills,Optional,run", "obligation=FailureVideo,Optional,BlockingFailure")));
            Assert.Equal(4, distinct.Terms.Obligations.Length);
            AssertObligation(distinct.Terms.Obligations[3], EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.BlockingFailure);
        }

        [Fact]
        public void Validate_ResolvesIndependentFieldsInAnyRelation()
        {
            string[] inverted = S.Typical;
            inverted = S.With(inverted, "max-jpeg-bytes=", "max-jpeg-bytes=900000000");
            inverted = S.With(inverted, "evidence-byte-bound=", "evidence-byte-bound=1000");
            inverted = S.With(inverted, "max-video-bytes=", "max-video-bytes=5000");
            inverted = S.With(inverted, "required-reserve-bytes=", "required-reserve-bytes=2000");
            inverted = S.With(inverted, "max-execution-frames=", "max-execution-frames=3");
            inverted = S.With(inverted, "max-frames-per-window=", "max-frames-per-window=40");
            inverted = S.With(inverted, "video-width=", "video-width=320");
            PolicyResolutionResult result = Resolved(S.Lf(inverted));
            Assert.Equal(900000000L, result.Terms.Capture.MaxJpegBytes);
            Assert.Equal(1000L, result.Terms.Capture.EvidenceByteBound);
            Assert.Equal(2000L, result.Terms.Capture.RequiredReserveBytes);
            Assert.Equal(3, result.Terms.Capture.MaxExecutionFrames);
            Assert.Equal(5000L, result.Terms.Video.MaxVideoBytes);
            Assert.Equal(320, result.Terms.Video.Width);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the valid UTF-8 C2 80 sequence.
        //◇   Because:    It establishes refusal of the decoded control character independently of UTF-8 validity.
        [Fact]
        public void Validate_DecodesTextStrictly_AtEveryUtf8Edge()
        {
            int[][] illFormed =
            {
                new[] { 0xC0, 0x80 }, new[] { 0xC1, 0xBF }, new[] { 0xC1, 0x81 }, new[] { 0xC0, 0xAF },
                new[] { 0xE0, 0x80, 0x80 }, new[] { 0xE0, 0x9F, 0xBF }, new[] { 0xE0, 0x81, 0x81 },
                new[] { 0xED, 0xA0, 0x80 }, new[] { 0xF0, 0x80, 0x80, 0x80 }, new[] { 0xF0, 0x8F, 0xBF, 0xBF },
                new[] { 0xF4, 0x90, 0x80, 0x80 }, new[] { 0xF5, 0x80, 0x80, 0x80 }, new[] { 0xF7, 0xBF, 0xBF, 0xBF },
                new[] { 0x80 }, new[] { 0xBF }, new[] { 0xC2, 0x80 },
            };
            foreach (int[] sequence in illFormed) AssertMalformed(Validate(ScopeBytes(sequence)), "sequence " + Hex(sequence));
            Assert.Equal("aࠀb", Resolved(ScopeBytes(new[] { 0xE0, 0xA0, 0x80 })).Terms.Admission.ExclusionScope);
            Assert.Equal("a𐀀b", Resolved(ScopeBytes(new[] { 0xF0, 0x90, 0x80, 0x80 })).Terms.Admission.ExclusionScope);
            Assert.Equal("a􏿿b", Resolved(ScopeBytes(new[] { 0xF4, 0x8F, 0xBF, 0xBF })).Terms.Admission.ExclusionScope);
            Assert.Equal("a b", Resolved(ScopeBytes(new[] { 0xC2, 0xA0 })).Terms.Admission.ExclusionScope);
        }

        [Fact]
        public void Validate_RefusesControlCharacters_ExactlyAtTheirBoundaries()
        {
            for (int c = 0x00; c <= 0xA0; c++)
            {
                if (c == '\n' || c == '\r' || (c > 0x20 && c < 0x7F)) continue;
                bool control = c < 0x20 || (c >= 0x7F && c <= 0x9F);
                byte[] bytes = S.Lf(S.With(S.Typical, "admission-exclusion-scope=", "admission-exclusion-scope=a" + (char)c + "b"));
                PolicyResolutionResult result = Validate(bytes);
                if (control) AssertMalformed(result, "U+" + c.ToString("X4"));
                else Assert.True(result.Status == PolicyResolutionStatus.Resolved, "U+" + c.ToString("X4") + " answered " + result.Status);
            }
        }

        private static byte[] ScopeBytes(int[] sequence)
        {
            byte[] marked = S.Lf(S.With(S.Typical, "admission-exclusion-scope=", "admission-exclusion-scope=a\u0001b"));
            int at = Array.IndexOf(marked, (byte)0x01);
            byte[] result = new byte[marked.Length - 1 + sequence.Length];
            Array.Copy(marked, result, at);
            for (int i = 0; i < sequence.Length; i++) result[at + i] = (byte)sequence[i];
            Array.Copy(marked, at + 1, result, at + sequence.Length, marked.Length - at - 1);
            return result;
        }

        private static string Hex(int[] sequence)
        {
            var text = new StringBuilder();
            foreach (int b in sequence) text.Append(b.ToString("X2")).Append(' ');
            return text.ToString().Trim();
        }

        [Fact]
        public void Validate_RefusesMalformedEnvelopes_WithTheirDigest()
        {
            PolicyResolutionResult empty = Validate(new byte[0]);
            AssertMalformed(empty, "empty");
            Assert.Equal(S.EmptyDigest, empty.Digest);
            byte[][] malformed =
            {
                S.Lf(S.With(S.Minimal, "MEGA-EVIDENCE-SETTINGS-V1", "MEGA-EVIDENCE-SETTINGS-V2")),
                S.Lf(S.With(S.Minimal, "MEGA-EVIDENCE-SETTINGS-V1", "mega-evidence-settings-v1")),
                S.Lf(S.With(S.Minimal, "end", null)),
                S.Lf(S.Plus(S.Minimal, "")),
                S.Lf(S.Plus(S.Minimal, "frame-width=1")),
                S.Lf(S.Plus(S.Minimal, "unknown-key=1")),
                S.Lf(S.Plus(S.Minimal, "frame-width")),
                S.Lf(S.Plus(S.Minimal, "=1")),
                S.Lf(S.Plus(S.Minimal, "Frame-Width=1")),
                S.Lf(S.Plus(S.Minimal, "schema=mega-evidence-terms/v1")),
                S.Lf(S.Plus(S.Minimal, "admission-exclusion-scope=m")),
                S.Lf(S.Plus(S.Minimal, " frame-cadence-ms=1")),
                Concat(S.Lf(S.Minimal), Ascii("x")),
                Concat(S.Lf(S.Minimal), Ascii("\n")),
                Concat(S.Lf(S.Minimal), Ascii("end\n")),
                S.Bytes(S.Minimal, "\r", true, false),
                Replace(S.Lf(S.Minimal), "frame-width=1\n", "frame-width=1\r\r\n"),
                Replace(S.Lf(S.Minimal), "frame-width=1\n", "frame\rwidth=1\n"),
                S.Bytes(S.Minimal, "\n", false, false).Length > 0 ? Concat(S.Bytes(S.Minimal, "\n", false, false), Ascii("\r")) : null,
                Concat(new byte[] { 0xEF, 0xBB, 0xBF, 0xEF, 0xBB, 0xBF }, S.Lf(S.Minimal)),
                Replace(S.Lf(S.Minimal), "admission-exclusion-scope=m", "admission-exclusion-scope=mé", new byte[] { 0xC3 }),
                Replace(S.Lf(S.Minimal), "admission-exclusion-scope=m", "admission-exclusion-scope=mé", new byte[] { 0xED, 0xA0, 0x80 }),
            };
            for (int i = 0; i < malformed.Length; i++)
            {
                PolicyResolutionResult result = Validate(malformed[i]);
                AssertMalformed(result, "specimen " + i);
                Assert.Equal(Sha256Hex(malformed[i]), result.Digest);
            }
            Assert.Equal("mé", Resolved(Replace(S.Lf(S.Minimal), "admission-exclusion-scope=m", "admission-exclusion-scope=mé", null)).Terms.Admission.ExclusionScope);
        }

        [Fact]
        public void Validate_AnswersOldFormat_ForTheRetiredHeader_WithItsDigest()
        {
            byte[] retired = Ascii("MEGA-EVIDENCE-POLICY-V1\nanything=at all\n\u0001");
            PolicyResolutionResult result = Validate(retired);
            Assert.Equal(PolicyResolutionStatus.Invalid, result.Status);
            Assert.Equal(InvalidSettingsReason.OldFormat, result.InvalidReason);
            Assert.Null(result.Terms);
            Assert.Equal(Sha256Hex(retired), result.Digest);
            Assert.Equal(InvalidSettingsReason.OldFormat, Validate(Concat(new byte[] { 0xEF, 0xBB, 0xBF }, retired)).InvalidReason);
        }

        [Fact]
        public void Validate_RefusesNumbersOutOfRangeOrUnrepresentable_AndAcceptsTheirEdges()
        {
            string[][] refused =
            {
                new[] { "lead-in-ms=", "lead-in-ms=9999" }, new[] { "lead-in-ms=", "lead-in-ms=10001" },
                new[] { "active-protection-maximum-ms=", "active-protection-maximum-ms=89999" },
                new[] { "jpeg-quality=", "jpeg-quality=0" }, new[] { "jpeg-quality=", "jpeg-quality=101" },
                new[] { "admission-pause-at-cpu-percent=", "admission-pause-at-cpu-percent=101" },
                new[] { "frame-width=", "frame-width=0" }, new[] { "frame-cadence-ms=", "frame-cadence-ms=0" },
                new[] { "sample-cadence-ms=", "sample-cadence-ms=0" }, new[] { "max-video-bytes=", "max-video-bytes=0" },
                new[] { "evidence-byte-bound=", "evidence-byte-bound=0" },
                new[] { "frame-width=", "frame-width=2147483648" },
                new[] { "evidence-byte-bound=", "evidence-byte-bound=9223372036854775808" },
                new[] { "active-protection-maximum-ms=", "active-protection-maximum-ms=922337203685478" },
                new[] { "frame-width=", "frame-width=+5" }, new[] { "frame-width=", "frame-width=-5" },
                new[] { "frame-width=", "frame-width=1e3" }, new[] { "frame-width=", "frame-width= 5" },
                new[] { "frame-width=", "frame-width=5 " }, new[] { "frame-width=", "frame-width=" },
                new[] { "frame-width=", "frame-width=١" }, new[] { "frame-cadence-ms=", "frame-cadence-ms=1.5" },
            };
            foreach (string[] edit in refused)
            {
                AssertMalformed(Validate(S.Lf(S.With(S.Typical, edit[0], edit[1]))), edit[1]);
            }
            AssertMalformed(Validate(S.Lf(S.With(S.Typical, "admission-start-below-cpu-percent=", "admission-start-below-cpu-percent=87"))), "start above pause");
            Assert.Equal(PolicyResolutionStatus.Resolved, Validate(S.Lf(S.With(S.Typical, "admission-start-below-cpu-percent=", "admission-start-below-cpu-percent=86"))).Status);
            Assert.Equal(100, Resolved(S.Lf(S.With(S.With(S.Typical, "jpeg-quality=", "jpeg-quality=100"), "admission-pause-at-cpu-percent=", "admission-pause-at-cpu-percent=100"))).Terms.Capture.JpegQuality);
            Assert.Equal(2147483647, Resolved(S.Lf(S.With(S.Typical, "frame-width=", "frame-width=2147483647"))).Terms.Capture.FrameWidth);
            Assert.Equal(9223372036854775807L, Resolved(S.Lf(S.With(S.Typical, "evidence-byte-bound=", "evidence-byte-bound=9223372036854775807"))).Terms.Capture.EvidenceByteBound);
            Assert.Equal(TimeSpan.FromTicks(922337203685477L * TimeSpan.TicksPerMillisecond), Resolved(S.Lf(S.With(S.Typical, "active-protection-maximum-ms=", "active-protection-maximum-ms=922337203685477"))).Terms.Capture.ActiveProtectionMaximum);
            Assert.Equal(7, Resolved(S.Lf(S.With(S.Typical, "frame-width=", "frame-width=007"))).Terms.Capture.FrameWidth);
        }

        [Fact]
        public void Validate_RefusesCpuStartBelowZero_ButResolvesReachableAdmissionBounds()
        {
            AssertMalformed(Validate(S.Lf(S.With(S.Typical, "admission-start-below-cpu-percent=",
                "admission-start-below-cpu-percent=0"))), "start can never admit a known reading");

            foreach (int threshold in new[] { 1, 100 })
            {
                string[] changed = S.With(S.Typical, "admission-start-below-cpu-percent=",
                    "admission-start-below-cpu-percent=" + threshold);
                PolicyResolutionResult result = Resolved(S.Lf(S.With(changed, "admission-pause-at-cpu-percent=",
                    "admission-pause-at-cpu-percent=" + threshold)));
                Assert.Equal(threshold, result.Terms.Admission.StartBelowCpuPercent);
                Assert.Equal(threshold, result.Terms.Admission.PauseAtCpuPercent);
            }
        }

        [Fact]
        public void Validate_RefusesEmptyOrControlCharacterText()
        {
            AssertMalformed(Validate(S.Lf(S.With(S.Typical, "schema=", "schema="))), "empty schema");
            AssertMalformed(Validate(S.Lf(S.With(S.Typical, "admission-exclusion-scope=", "admission-exclusion-scope=a\tb"))), "tab");
            AssertMalformed(Validate(S.Lf(S.With(S.Typical, "admission-exclusion-scope=", "admission-exclusion-scope=a\u0085b"))), "C1 control");
            AssertMalformed(Validate(S.Lf(S.With(S.Typical, "admission-exclusion-scope=", "admission-exclusion-scope=a\u007Fb"))), "delete");
            Assert.Equal("a b=c", Resolved(S.Lf(S.With(S.Typical, "admission-exclusion-scope=", "admission-exclusion-scope=a b=c"))).Terms.Admission.ExclusionScope);
        }

        [Fact]
        public void Validate_AnswersIncompatible_OnlyForValidTermsOfAnotherSchema()
        {
            byte[] other = S.Lf(S.With(S.Typical, "schema=", "schema=mega-evidence-terms/v2"));
            PolicyResolutionResult result = Validate(other);
            Assert.Equal(PolicyResolutionStatus.Incompatible, result.Status);
            Assert.Equal(InvalidSettingsReason.None, result.InvalidReason);
            Assert.Null(result.Terms);
            Assert.Equal(Sha256Hex(other), result.Digest);
            Assert.Equal(PolicyResolutionStatus.Incompatible, Validate(S.Lf(S.With(S.Typical, "schema=", "schema=MEGA-EVIDENCE-TERMS/V1"))).Status);
            AssertMalformed(Validate(S.Lf(S.With(S.With(S.Typical, "schema=", "schema=mega-evidence-terms/v2"), "lead-in-ms=", "lead-in-ms=1"))), "malformed and other schema");
            Assert.Equal(PolicyResolutionStatus.Resolved, PolicyTermsGrammar.Validate(new SettingsSnapshot(SettingsReadStatus.Read, other), new PolicyResolutionRequest("mega-evidence-terms/v2", new MonotonicCut(0, TimeSpan.FromSeconds(1)))).Status);
        }

        //◆ Precondition: The isolated assembly output sits under the source root containing the settings format
        //◆               document.
        [Fact]
        public void Validate_ResolvesTheDocumentedExample()
        {
            PolicyResolutionResult result = Validate(DocumentedExample());
            Assert.Equal(PolicyResolutionStatus.Resolved, result.Status);
            Assert.Equal(6, result.Terms.Obligations.Length);
            Assert.Equal(TimeSpan.FromSeconds(1), result.Terms.Capture.SampleCadence);
        }

        //◆ Precondition: The isolated assembly output sits under the source root containing the shipped default.
        //◇ CiteReliedOnFact:
        //◇   Source:     Stage-ShippingFolders.ps1.
        //◇   Fact:       The stage ships evidence.settings.default and states that it is the documented Example.
        [Fact]
        public void Validate_ResolvesTheShippedDefaultAsTheExample_WithRequiredFootageForBlockingFailureAndLoss()
        {
            byte[] shipped = File.ReadAllBytes(Path.Combine(SourceRoot(), "BuildVerification",
                "evidence.settings.default"));
            Assert.Equal(DocumentedExample(), shipped);
            PolicyResolutionResult result = Resolved(shipped);
            EvidenceObligation[] footage = result.Terms.Obligations
                .Where(obligation => obligation.Source == EvidenceSourceKind.FailureVideo).ToArray();
            Assert.Equal(2, footage.Length);
            AssertObligation(footage[0], EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                TriggerClass.BlockingFailure);
            AssertObligation(footage[1], EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                TriggerClass.InterruptionOrBoundaryLoss);
            Assert.Equal(TimeSpan.Zero, result.Terms.Capture.FailureTail);
            Assert.Equal(100, result.Terms.Admission.StartBelowCpuPercent);
            Assert.Equal(100, result.Terms.Admission.PauseAtCpuPercent);
        }

        private static byte[] DocumentedExample()
        {
            string page = Path.Combine(SourceRoot(), "ProductionRealization", "TestExecutionEvidence", "Resolves_EvidenceSettings", "Validates_DeployedSettingsFile", "Contract.Format___EvidenceSettingsFile.md");
            string text = File.ReadAllText(page, new UTF8Encoding(false, true)).Replace("\r\n", "\n");
            int open = text.IndexOf("```text\n", StringComparison.Ordinal);
            int close = text.IndexOf("```", open + 8, StringComparison.Ordinal);
            Assert.True(open >= 0 && close > open, "the page has no text example");
            return Encoding.UTF8.GetBytes(text.Substring(open + 8, close - open - 8));
        }

        private static string SourceRoot()
        {
            string output = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
            var folder = new DirectoryInfo(output);
            while (folder != null && !folder.Name.StartsWith("out-", StringComparison.Ordinal)) folder = folder.Parent;
            Assert.True(folder != null && folder.Parent != null, "no out-* folder above " + output);
            return folder.Parent.FullName;
        }

        private static PolicyResolutionResult Validate(byte[] bytes)
        {
            return PolicyTermsGrammar.Validate(new SettingsSnapshot(SettingsReadStatus.Read, bytes), new PolicyResolutionRequest(Schema, new MonotonicCut(0, TimeSpan.FromSeconds(1))));
        }

        private static PolicyResolutionResult Resolved(byte[] bytes)
        {
            PolicyResolutionResult result = Validate(bytes);
            Assert.True(result.Status == PolicyResolutionStatus.Resolved, "expected Resolved, answered " + result.Status + "/" + result.InvalidReason);
            Assert.NotNull(result.Terms);
            return result;
        }

        private static void AssertMalformed(PolicyResolutionResult result, string label)
        {
            Assert.NotNull(result);
            Assert.True(result.Status == PolicyResolutionStatus.Invalid && result.InvalidReason == InvalidSettingsReason.Malformed, label + " answered " + result.Status + "/" + result.InvalidReason);
            Assert.Null(result.Terms);
            Assert.NotNull(result.Digest);
        }

        private static void AssertObligation(EvidenceObligation obligation, EvidenceSourceKind source, EvidenceRequirement requirement, TriggerClass? trigger)
        {
            Assert.Equal(source, obligation.Source);
            Assert.Equal(requirement, obligation.Requirement);
            Assert.Equal(trigger, obligation.TriggerClass);
        }

        private static byte[] Ascii(string text) { return Encoding.UTF8.GetBytes(text); }

        private static byte[] Concat(byte[] first, byte[] second)
        {
            byte[] all = new byte[first.Length + second.Length];
            Array.Copy(first, all, first.Length);
            Array.Copy(second, 0, all, first.Length, second.Length);
            return all;
        }

        private static byte[] Replace(byte[] bytes, string find, string with, byte[] tail)
        {
            string text = Encoding.UTF8.GetString(bytes);
            int at = text.IndexOf(find, StringComparison.Ordinal);
            if (at < 0) throw new InvalidOperationException("no " + find);
            byte[] head = Encoding.UTF8.GetBytes(text.Substring(0, at));
            byte[] middle = Encoding.UTF8.GetBytes(with);
            if (tail != null)
            {
                byte[] trimmed = Encoding.UTF8.GetBytes(with.Substring(0, with.Length - 1));
                middle = Concat(trimmed, tail);
            }
            byte[] rest = Encoding.UTF8.GetBytes(text.Substring(at + find.Length));
            return Concat(Concat(head, middle), rest);
        }

        private static byte[] Replace(byte[] bytes, string find, string with)
        {
            return Replace(bytes, find, with, null);
        }

        private static string Sha256Hex(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new System.Security.Cryptography.SHA256Managed()) hash = sha.ComputeHash(bytes);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }
    }
}
