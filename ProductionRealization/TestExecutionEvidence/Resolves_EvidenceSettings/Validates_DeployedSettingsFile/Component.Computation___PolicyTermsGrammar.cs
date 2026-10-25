// ◆ Validates exact bytes into complete finite terms or a typed failure; no defaults.
using System;
using System.Collections.Immutable;
using System.Security.Cryptography;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    // [Constraint] the v1 settings file, described for operators with a checked complete example in
    //   SETTINGS-FILE-V1.md beside this unit: strict UTF-8 (one optional BOM at the very start, never replacement
    //   characters), lines ending in LF or CRLF (a bare CR is Malformed), the first line Header, then each scalar key
    //   exactly once in any order as key=value and zero or more obligation=Source,Requirement,ClassOrRun lines
    //   anywhere among them (kept in written order), then the line end, with or without a final newline; an empty
    //   line, an unknown, duplicate or missing key, or anything after end is Malformed. A file starting with
    //   RetiredHeader is Invalid(OldFormat) and is not parsed. Every answer from bytes carries the SHA-256 of
    //   exactly those bytes (BOM and line endings included).
    // [Constraint] numbers are ASCII decimal digits only (no sign, exponent or unit), refused when they overflow
    //   their field or its TimeSpan; *-ms keys are whole milliseconds. Ranges: counts, dimensions, cadences, codec
    //   rates, queue bounds and byte ceilings at least 1; required-reserve-bytes at least 0 (no reserve);
    //   admission-worker-idle-bound-ms at least 0; jpeg-quality 1..100; the CPU percents 0..100 with start at most
    //   pause; lead-in-ms exactly 10000 (REQ-027, REQ-045); active-protection-maximum-ms at least 90000 (it excludes
    //   the lead-in). No other cross-field rule. Text values are nonempty with no control characters.
    // [Constraint] trigger classes are read only from the fixed TriggerClass vocabulary; an unknown name is
    //   Invalid(Malformed), never ignored. A FailureVideo obligation for EvidenceDegradation is refused as
    //   Invalid(Malformed): a disclosed limit of the current footage contract, which is anchored to authored
    //   operations, not a product rule. A per-run FailureVideo obligation (Required or Optional) is
    //   Invalid(Malformed): footage is requested per trigger class, each with its own requirement, and no owner
    //   implements per-run footage. A ResourceSeries obligation that is Optional or class-scoped is
    //   Invalid(Malformed) (O75: the series is Required for every run, so terms cannot opt out). A BrowserFrames
    //   obligation is Invalid(Malformed): frames are buffered only for windows and stills, so raw full-run frames
    //   are a disclosed unsupported configuration, never silently accepted. Two obligation lines for one exact
    //   (Source, TriggerClass) are Invalid(Malformed), whatever their requirements. An absent sample cadence is O75's
    //   stated once a second; no other value is defaulted.
    // [Constraint] only fully valid terms reach the schema comparison: a schema other than the request's
    //   RequiredSchema (ordinal) is Incompatible with the digest and no terms.
    internal static class PolicyTermsGrammar
    {
        internal const string Header = "MEGA-EVIDENCE-SETTINGS-V1";
        internal const string RetiredHeader = "MEGA-EVIDENCE-POLICY-V1";

        private const int FrameCadence = 0;
        private const int FrameWidth = 1;
        private const int FrameHeight = 2;
        private const int JpegQuality = 3;
        private const int MaxJpegBytes = 4;
        private const int LeadIn = 5;
        private const int ActiveProtection = 6;
        private const int MaxFramesPerWindow = 7;
        private const int MaxWindows = 8;
        private const int MaxExecutionFrames = 9;
        private const int EvidenceByteBound = 10;
        private const int RequiredReserve = 11;
        private const int SampleCadence = 12;
        private const int MaxOwedRecords = 13;
        private const int VideoWidth = 14;
        private const int VideoHeight = 15;
        private const int VideoFps = 16;
        private const int VideoBits = 17;
        private const int MaxVideoBytes = 18;
        private const int QueueFrames = 19;
        private const int QueueBytes = 20;
        private const int MaxVideoJobs = 21;
        private const int StartBelow = 22;
        private const int PauseAt = 23;
        private const int WorkerIdle = 24;
        private const int NumericKeys = 25;

        private const long LeadInMilliseconds = 10000;
        private const long ActiveProtectionMinimumMilliseconds = 90000;
        private const long OmittedSampleCadenceMilliseconds = 1000;
        private const long LongestMilliseconds = long.MaxValue / TimeSpan.TicksPerMillisecond;

        private static readonly ImmutableArray<string> Keys = ImmutableArray.Create(
            "frame-cadence-ms", "frame-width", "frame-height", "jpeg-quality", "max-jpeg-bytes", "lead-in-ms",
            "active-protection-maximum-ms", "max-frames-per-window", "max-windows", "max-execution-frames",
            "evidence-byte-bound", "required-reserve-bytes", "sample-cadence-ms", "max-owed-records", "video-width",
            "video-height", "video-fps", "video-target-bits-per-second", "max-video-bytes", "video-queue-frames",
            "video-queue-bytes", "max-video-jobs", "admission-start-below-cpu-percent", "admission-pause-at-cpu-percent",
            "admission-worker-idle-bound-ms");

        internal static PolicyResolutionResult Validate(SettingsSnapshot snapshot, PolicyResolutionRequest request)
        {
            byte[] bytes = snapshot.Bytes;
            string digest = Sha256Hex(bytes);
            int start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
            if (StartsWithAscii(bytes, start, RetiredHeader)) return Refused(digest, InvalidSettingsReason.OldFormat);
            char[] chars = Decode(bytes, start);
            if (chars == null) return Refused(digest, InvalidSettingsReason.Malformed);

            long[] values = new long[NumericKeys];
            bool[] seen = new bool[NumericKeys];
            EvidenceObligation[] found = new EvidenceObligation[Lines(chars)];
            int obligations = 0;
            string schema = null;
            string scope = null;
            bool ended = false;
            int line = 0;
            int at = 0;
            while (true)
            {
                int newline = Find(chars, at, chars.Length, '\n');
                bool terminated = newline < chars.Length;
                int stop = newline;
                if (terminated && stop > at && chars[stop - 1] == '\r') stop--;
                if (Find(chars, at, stop, '\r') < stop) return Refused(digest, InvalidSettingsReason.Malformed);
                if (ended)
                {
                    if (stop != at || terminated) return Refused(digest, InvalidSettingsReason.Malformed);
                    break;
                }
                if (line == 0)
                {
                    if (!Same(chars, at, stop, Header)) return Refused(digest, InvalidSettingsReason.Malformed);
                }
                else if (Same(chars, at, stop, "end"))
                {
                    ended = true;
                }
                else
                {
                    int equals = Find(chars, at, stop, '=');
                    if (equals >= stop || equals == at) return Refused(digest, InvalidSettingsReason.Malformed);
                    int from = equals + 1;
                    if (Same(chars, at, equals, "obligation"))
                    {
                        EvidenceObligation obligation = Obligation(chars, from, stop);
                        if (obligation == null) return Refused(digest, InvalidSettingsReason.Malformed);
                        found[obligations++] = obligation;
                    }
                    else if (Same(chars, at, equals, "schema"))
                    {
                        if (schema != null || !Text(chars, from, stop)) return Refused(digest, InvalidSettingsReason.Malformed);
                        schema = new string(chars, from, stop - from);
                    }
                    else if (Same(chars, at, equals, "admission-exclusion-scope"))
                    {
                        if (scope != null || !Text(chars, from, stop)) return Refused(digest, InvalidSettingsReason.Malformed);
                        scope = new string(chars, from, stop - from);
                    }
                    else
                    {
                        int key = KeyIndex(chars, at, equals);
                        if (key < 0 || seen[key]) return Refused(digest, InvalidSettingsReason.Malformed);
                        long value = Decimal(chars, from, stop, Ceiling(key));
                        if (value < 0) return Refused(digest, InvalidSettingsReason.Malformed);
                        values[key] = value;
                        seen[key] = true;
                    }
                }
                line++;
                if (!terminated) break;
                at = newline + 1;
            }
            if (!ended || schema == null || scope == null) return Refused(digest, InvalidSettingsReason.Malformed);
            if (!seen[SampleCadence])
            {
                values[SampleCadence] = OmittedSampleCadenceMilliseconds;
                seen[SampleCadence] = true;
            }
            for (int key = 0; key < NumericKeys; key++)
            {
                if (!seen[key] || !InRange(key, values[key])) return Refused(digest, InvalidSettingsReason.Malformed);
            }
            if (values[StartBelow] > values[PauseAt]) return Refused(digest, InvalidSettingsReason.Malformed);
            for (int i = 0; i < obligations; i++)
            {
                for (int j = i + 1; j < obligations; j++)
                {
                    if (found[i].Source == found[j].Source && found[i].TriggerClass == found[j].TriggerClass) return Refused(digest, InvalidSettingsReason.Malformed);
                }
            }
            if (!string.Equals(schema, request.RequiredSchema)) return new PolicyResolutionResult(PolicyResolutionStatus.Incompatible, digest, null, InvalidSettingsReason.None);

            EvidenceObligation[] kept = new EvidenceObligation[obligations];
            for (int i = 0; i < obligations; i++) kept[i] = found[i];
            var capture = new CaptureTerms(
                Milliseconds(values[FrameCadence]), (int)values[FrameWidth], (int)values[FrameHeight], (int)values[JpegQuality],
                values[MaxJpegBytes], Milliseconds(values[LeadIn]), Milliseconds(values[ActiveProtection]),
                (int)values[MaxFramesPerWindow], (int)values[MaxWindows], (int)values[MaxExecutionFrames], values[EvidenceByteBound],
                values[RequiredReserve], Milliseconds(values[SampleCadence]), (int)values[MaxOwedRecords]);
            var video = new VideoSpecification(
                (int)values[VideoWidth], (int)values[VideoHeight], (int)values[VideoFps], (int)values[VideoBits],
                values[MaxVideoBytes], (int)values[QueueFrames], values[QueueBytes], (int)values[MaxVideoJobs]);
            var admission = new AdmissionTerms((int)values[StartBelow], (int)values[PauseAt], scope, Milliseconds(values[WorkerIdle]));
            var terms = new PolicyTerms(schema, ImmutableArray.Create(kept), capture, video, admission);
            return new PolicyResolutionResult(PolicyResolutionStatus.Resolved, digest, terms, InvalidSettingsReason.None);
        }

        // [Constraint] Source,Requirement,ClassOrRun with the exact enum spellings; run means per-run (no class).
        //   Null for any malformed or refused obligation.
        private static EvidenceObligation Obligation(char[] chars, int from, int stop)
        {
            int first = Find(chars, from, stop, ',');
            if (first >= stop) return null;
            int second = Find(chars, first + 1, stop, ',');
            if (second >= stop) return null;
            int source = SourceIndex(chars, from, first);
            int requirement = Same(chars, first + 1, second, nameof(EvidenceRequirement.Required)) ? 0 : Same(chars, first + 1, second, nameof(EvidenceRequirement.Optional)) ? 1 : -1;
            bool run = Same(chars, second + 1, stop, "run");
            int trigger = run ? -1 : ClassIndex(chars, second + 1, stop);
            if (source < 0 || requirement < 0 || (!run && trigger < 0)) return null;
            EvidenceSourceKind kind = (EvidenceSourceKind)source;
            EvidenceRequirement need = requirement == 0 ? EvidenceRequirement.Required : EvidenceRequirement.Optional;
            if (kind == EvidenceSourceKind.BrowserFrames) return null;
            if (kind == EvidenceSourceKind.ResourceSeries && (need != EvidenceRequirement.Required || !run)) return null;
            if (kind == EvidenceSourceKind.FailureVideo && (run || trigger == (int)TriggerClass.EvidenceDegradation)) return null;
            TriggerClass? scoped = run ? (TriggerClass?)null : (TriggerClass)trigger;
            return new EvidenceObligation(kind, need, scoped);
        }

        private static int SourceIndex(char[] chars, int from, int stop)
        {
            if (Same(chars, from, stop, nameof(EvidenceSourceKind.BrowserFrames))) return (int)EvidenceSourceKind.BrowserFrames;
            if (Same(chars, from, stop, nameof(EvidenceSourceKind.BrowserDiagnostics))) return (int)EvidenceSourceKind.BrowserDiagnostics;
            if (Same(chars, from, stop, nameof(EvidenceSourceKind.LifecycleObservations))) return (int)EvidenceSourceKind.LifecycleObservations;
            if (Same(chars, from, stop, nameof(EvidenceSourceKind.ResourceSeries))) return (int)EvidenceSourceKind.ResourceSeries;
            if (Same(chars, from, stop, nameof(EvidenceSourceKind.VerificationStills))) return (int)EvidenceSourceKind.VerificationStills;
            if (Same(chars, from, stop, nameof(EvidenceSourceKind.FailureVideo))) return (int)EvidenceSourceKind.FailureVideo;
            return -1;
        }

        private static int ClassIndex(char[] chars, int from, int stop)
        {
            if (Same(chars, from, stop, nameof(TriggerClass.ContinuedFailure))) return (int)TriggerClass.ContinuedFailure;
            if (Same(chars, from, stop, nameof(TriggerClass.BlockingFailure))) return (int)TriggerClass.BlockingFailure;
            if (Same(chars, from, stop, nameof(TriggerClass.ContinuationThreshold))) return (int)TriggerClass.ContinuationThreshold;
            if (Same(chars, from, stop, nameof(TriggerClass.ExecutionTimeout))) return (int)TriggerClass.ExecutionTimeout;
            if (Same(chars, from, stop, nameof(TriggerClass.InterruptionOrBoundaryLoss))) return (int)TriggerClass.InterruptionOrBoundaryLoss;
            if (Same(chars, from, stop, nameof(TriggerClass.EvidenceDegradation))) return (int)TriggerClass.EvidenceDegradation;
            return -1;
        }

        private static int KeyIndex(char[] chars, int from, int stop)
        {
            for (int key = 0; key < Keys.Length; key++)
            {
                if (Same(chars, from, stop, Keys[key])) return key;
            }
            return -1;
        }

        // [Constraint] the largest value a key's field (and, for a *-ms key, its TimeSpan) can represent.
        private static long Ceiling(int key)
        {
            switch (key)
            {
                case MaxJpegBytes:
                case EvidenceByteBound:
                case RequiredReserve:
                case MaxVideoBytes:
                case QueueBytes:
                    return long.MaxValue;
                case FrameCadence:
                case LeadIn:
                case ActiveProtection:
                case SampleCadence:
                case WorkerIdle:
                    return LongestMilliseconds;
                default:
                    return int.MaxValue;
            }
        }

        private static bool InRange(int key, long value)
        {
            switch (key)
            {
                case LeadIn: return value == LeadInMilliseconds;
                case ActiveProtection: return value >= ActiveProtectionMinimumMilliseconds;
                case JpegQuality: return value >= 1 && value <= 100;
                case StartBelow:
                case PauseAt: return value <= 100;
                case RequiredReserve:
                case WorkerIdle: return true;
                default: return value >= 1;
            }
        }

        // [Constraint] ASCII decimal digits only, at most `ceiling`; -1 for anything else, including overflow.
        private static long Decimal(char[] chars, int from, int stop, long ceiling)
        {
            if (from >= stop) return -1;
            long value = 0;
            for (int i = from; i < stop; i++)
            {
                char c = chars[i];
                if (c < '0' || c > '9') return -1;
                int digit = c - '0';
                if (value > (ceiling - digit) / 10) return -1;
                value = value * 10 + digit;
            }
            return value;
        }

        private static bool Text(char[] chars, int from, int stop)
        {
            if (from >= stop) return false;
            for (int i = from; i < stop; i++)
            {
                char c = chars[i];
                if (c < 0x20 || (c >= 0x7F && c <= 0x9F)) return false;
            }
            return true;
        }

        private static TimeSpan Milliseconds(long milliseconds)
        {
            return new TimeSpan(milliseconds * TimeSpan.TicksPerMillisecond);
        }

        private static int Lines(char[] chars)
        {
            int count = 1;
            for (int i = 0; i < chars.Length; i++)
            {
                if (chars[i] == '\n') count++;
            }
            return count;
        }

        // [Constraint] the index of the first `c` in [from, stop), or stop when there is none.
        private static int Find(char[] chars, int from, int stop, char c)
        {
            for (int i = from; i < stop; i++)
            {
                if (chars[i] == c) return i;
            }
            return stop;
        }

        private static bool Same(char[] chars, int from, int stop, string text)
        {
            if (stop - from != text.Length) return false;
            for (int i = 0; i < text.Length; i++)
            {
                if (chars[from + i] != text[i]) return false;
            }
            return true;
        }

        private static bool StartsWithAscii(byte[] bytes, int from, string text)
        {
            if (bytes.Length - from < text.Length) return false;
            for (int i = 0; i < text.Length; i++)
            {
                if (bytes[from + i] != text[i]) return false;
            }
            return true;
        }

        // [Constraint] strict UTF-8 (Unicode Table 3-7) to UTF-16; null for any ill-formed or truncated sequence.
        private static char[] Decode(byte[] bytes, int from)
        {
            int units = 0;
            int at = from;
            while (at < bytes.Length)
            {
                int width = SequenceWidth(bytes, at);
                if (width == 0) return null;
                units += width == 4 ? 2 : 1;
                at += width;
            }
            char[] chars = new char[units];
            int written = 0;
            at = from;
            while (at < bytes.Length)
            {
                int width = SequenceWidth(bytes, at);
                int point;
                if (width == 1) point = bytes[at];
                else if (width == 2) point = ((bytes[at] & 0x1F) << 6) | (bytes[at + 1] & 0x3F);
                else if (width == 3) point = ((bytes[at] & 0x0F) << 12) | ((bytes[at + 1] & 0x3F) << 6) | (bytes[at + 2] & 0x3F);
                else point = ((bytes[at] & 0x07) << 18) | ((bytes[at + 1] & 0x3F) << 12) | ((bytes[at + 2] & 0x3F) << 6) | (bytes[at + 3] & 0x3F);
                if (point >= 0x10000)
                {
                    int offset = point - 0x10000;
                    chars[written++] = (char)(0xD800 + (offset >> 10));
                    chars[written++] = (char)(0xDC00 + (offset & 0x3FF));
                }
                else
                {
                    chars[written++] = (char)point;
                }
                at += width;
            }
            return chars;
        }

        // [Constraint] the length of the well-formed sequence starting at `at`, or 0 when it is ill-formed or cut off.
        private static int SequenceWidth(byte[] bytes, int at)
        {
            int lead = bytes[at];
            if (lead <= 0x7F) return 1;
            int trailing;
            int low = 0x80;
            int high = 0xBF;
            if (lead >= 0xC2 && lead <= 0xDF) trailing = 1;
            else if (lead == 0xE0) { trailing = 2; low = 0xA0; }
            else if (lead >= 0xE1 && lead <= 0xEC) trailing = 2;
            else if (lead == 0xED) { trailing = 2; high = 0x9F; }
            else if (lead == 0xEE || lead == 0xEF) trailing = 2;
            else if (lead == 0xF0) { trailing = 3; low = 0x90; }
            else if (lead >= 0xF1 && lead <= 0xF3) trailing = 3;
            else if (lead == 0xF4) { trailing = 3; high = 0x8F; }
            else return 0;
            if (at + trailing >= bytes.Length) return 0;
            for (int k = 1; k <= trailing; k++)
            {
                int next = bytes[at + k];
                int min = k == 1 ? low : 0x80;
                int max = k == 1 ? high : 0xBF;
                if (next < min || next > max) return 0;
            }
            return trailing + 1;
        }

        private static string Sha256Hex(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed())
            {
                hash = sha.ComputeHash(bytes);
            }
            const string Digits = "0123456789abcdef";
            char[] hex = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                hex[2 * i] = Digits[hash[i] >> 4];
                hex[2 * i + 1] = Digits[hash[i] & 0xF];
            }
            return new string(hex);
        }

        private static PolicyResolutionResult Refused(string digest, InvalidSettingsReason reason)
        {
            return new PolicyResolutionResult(PolicyResolutionStatus.Invalid, digest, null, reason);
        }
    }
}
