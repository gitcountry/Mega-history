// ◆ Closed public values for one small real source join; transient image resources end before bytes return.
using System;
using System.Collections.Immutable;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Security.Cryptography;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.CooperationGuarantees
{
    internal static class InventorySourceJoinValues
    {
        private static readonly string ClockDomain = "source-join-" + Guid.NewGuid().ToString("N");

        internal static ObservationTime At(TimeProvider time)
        {
            long frequency = time.TimestampFrequency;
            long before = ObservedDuration.ToPersistedUnits(time.GetTimestamp(), frequency);
            DateTimeOffset utcBefore = time.GetUtcNow();
            long stamp = ObservedDuration.ToPersistedUnits(time.GetTimestamp(), frequency);
            DateTimeOffset utcAfter = time.GetUtcNow();
            long after = ObservedDuration.ToPersistedUnits(time.GetTimestamp(), frequency);
            if (after < before) throw new InvalidOperationException("source join monotonic clock moved backwards");
            long period = ObservedDuration.UnitsPerSecond / frequency;
            if (ObservedDuration.UnitsPerSecond % frequency != 0) period++;
            // [Constraint] Persisted 100ns units; include this read's bracket, source period and conversion error.
            long precision = checked(after - before + Math.Max(1, period) + 1);
            Disposition utc = utcAfter >= utcBefore ? Disposition.Observed : Disposition.Unavailable;
            return new ObservationTime(ClockDomain, true, stamp, stamp, utc,
                utcBefore, utcAfter, TimeShape.Point, TimeSpan.FromTicks(precision));
        }
        internal static string SettingsText()
        {
            // [Constraint] Proposed finite TEST corpus; assessment also requires baseline ResourceSeries.
            //   No completeness/video/physical performance claim follows from the one authored optional obligation.
            return "MEGA-EVIDENCE-SETTINGS-V1\nschema=" + EvidenceSettingsSchema.Current + "\n" +
                "frame-cadence-ms=250\nframe-width=16\nframe-height=12\njpeg-quality=60\nmax-jpeg-bytes=65536\n" +
                "lead-in-ms=10000\nactive-protection-maximum-ms=90000\nmax-frames-per-window=404\nmax-windows=2\n" +
                "max-execution-frames=808\nevidence-byte-bound=67108864\nrequired-reserve-bytes=65536\n" +
                "sample-cadence-ms=1000\nmax-owed-records=8\nvideo-width=16\nvideo-height=12\nvideo-fps=4\n" +
                "video-target-bits-per-second=100000\nmax-video-bytes=1048576\nvideo-queue-frames=4\n" +
                "video-queue-bytes=262144\nmax-video-jobs=2\nadmission-start-below-cpu-percent=50\n" +
                "admission-pause-at-cpu-percent=90\nadmission-exclusion-scope=source-join\nadmission-worker-idle-bound-ms=30000\n" +
                "obligation=VerificationStills,Optional,run\nend\n";
        }
        internal static ProtectedCommandMeaning Command(int row)
        {
            string id = "source-line-" + row.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return new ProtectedCommandMeaning(id, row, CommandIntent.VerifyProperty, "verifyText", "target",
                "group", "session", "input-" + id, WaitIntent.NotAWait, "page", ImmutableArray.Create("target"),
                null, TimeSpan.FromSeconds(5), "default", new BrowserReadSelection(BrowserReadKind.TextContent,
                    null, null, ImmutableArray<string>.Empty));
        }
        internal static ObjectiveResult Succeeded(TimeProvider time)
        {
            // [Constraint] Public producer input to ER; no browser effect or actual verification is claimed by this
            //   course.
            ObservationTime at = At(time);
            return new ObjectiveResult(ObjectiveResultKind.Succeeded, new CommandObservations("read-ok",
                ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.Observed,
                ImmutableArray<ResultPoll>.Empty, null, at, true, true, TimeSpan.Zero, at));
        }
        internal static LifecycleFact NormalEnd(TimeProvider time)
        {
            return new LifecycleFact("source-normal-end", LifecycleFactKind.NormalEnd, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null, null,
                At(time), null, null, OwnClosureScope.None, null, null, null, 0);
        }
        internal static byte[] Jpeg()
        {
            using (var bitmap = new Bitmap(16, 12))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var stream = new MemoryStream())
            using (var parameters = new EncoderParameters(1))
            {
                graphics.Clear(Color.CornflowerBlue);
                parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 60L);
                ImageCodecInfo jpeg = null;
                foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders())
                    if (codec.FormatID == ImageFormat.Jpeg.Guid) { jpeg = codec; break; }
                if (jpeg == null) throw new InvalidOperationException("platform JPEG encoder unavailable");
                bitmap.Save(stream, jpeg, parameters);
                byte[] bytes = stream.ToArray();
                if (bytes.Length > 65536) throw new InvalidOperationException("closed JPEG corpus exceeded its declared bound");
                return bytes;
            }
        }
        internal static string Sha(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
    }
}
