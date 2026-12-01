//◆ Scope: Temporary witness reader listing a kept Record's windows, stills, artifacts, gaps, samples and closure.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class WitRecordWindowsProductTest
    {
        private static readonly TimeSpan Budget = TimeSpan.FromMinutes(2);

        //◆ Scope:
        //◆   Covers:     Each line of WIT_READ_LIST (label, data root, execution, activation, tab-separated): the
        //◆               Evidence stream's window facts with their kept frames and Missing extents, its stills with
        //◆               the frame each points to, its qualified artifacts, its gap facts, its resource sample ticks
        //◆               with their observations, its capture closure, and one shape line.
        //◆   Excludes:   Verdicts; the outside analysis compares them with the review output.
        [Fact]
        public void WitRecordWindows_ListsTheKeptRecordsWindowsAndGaps()
        {
            string list = Environment.GetEnvironmentVariable("WIT_READ_LIST");
            string output = Environment.GetEnvironmentVariable("WIT_OUT");
            Assert.False(string.IsNullOrEmpty(list) || string.IsNullOrEmpty(output), "WIT_READ_LIST or WIT_OUT is not set");
            var lines = new List<string> { "label\tfact\tsequence\tid\tclass\tfrom\tto\tclamped\tmark\tframes\tmissing\treason" };
            ExecutionFactsOffer offer = ExecutionFactsBox.Create(TimeProvider.System, 1048576L);
            foreach (string entry in File.ReadAllLines(list))
            {
                string[] field = entry.Split('\t');
                if (field.Length != 4) continue;
                var root = new StorageRoot(field[1]);
                var binding = new ExecutionBinding(root, field[2], field[3]);
                SourceRead sources = offer.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                lines.Add(field[0] + "\tsources\t-\t-\t" + sources.Status + "\t-\t-\t-\t-\t-\t-\t"
                    + (sources.Evidence == null ? "no evidence prefix" : "end " + Number(sources.Evidence.End)));
                if (sources.Status != RecordReadStatus.Read || sources.Evidence == null) continue;
                IEvidenceFactReader reader;
                RecordFault fault;
                ReaderCloseAnswer close;
                RecordReadStatus opened = offer.Read.OpenEvidence(root, sources.Evidence, out reader, out fault, out close,
                    Cut(), CancellationToken.None);
                if (opened != RecordReadStatus.Read || reader == null)
                {
                    lines.Add(field[0] + "\topen\t-\t-\t" + opened + "\t-\t-\t-\t-\t-\t-\t" + fault);
                    continue;
                }
                var stills = new List<string>();
                var artifacts = new List<string>();
                var gaps = new List<string>();
                try
                {
                    while (true)
                    {
                        EvidencePage page = reader.ReadNext(1, sources.Evidence.End, Cut(), CancellationToken.None);
                        if (page == null || page.Facts.IsDefault) break;
                        foreach (var fact in page.Facts)
                        {
                            if (fact == null) continue;
                            if (fact.Kind == EvidenceFactKind.Window && fact.Window != null)
                            {
                                WindowFact window = fact.Window;
                                lines.Add(field[0] + "\twindow\t" + Number(fact.Sequence) + "\t" + window.WindowId + "\t"
                                    + window.TriggerClass + "\t" + Time(window.From) + "\t" + Time(window.To) + "\t"
                                    + window.Clamped + "\t" + Time(window.Mark) + "\t"
                                    + (window.Frames.IsDefault ? "null" : Number(window.Frames.Length)) + "\t"
                                    + Missing(window.Missing) + "\t-");
                            }
                            else if (fact.Kind == EvidenceFactKind.Gap && fact.Gap != null)
                            {
                                GapFact gap = fact.Gap;
                                lines.Add(field[0] + "\tgap\t" + Number(fact.Sequence) + "\t" + gap.Identity + "\t" + gap.Kind
                                    + "\t" + (gap.Extent == null ? "-" : Time(gap.Extent.From)) + "\t"
                                    + (gap.Extent == null ? "-" : Time(gap.Extent.To)) + "\t-\t-\t-\twindow "
                                    + (gap.WindowId ?? "null") + "\t" + (gap.Reason ?? "null"));
                                gaps.Add(gap.Identity + (gap.WindowId == null ? "" : "@" + gap.WindowId));
                            }
                            else if (fact.Kind == EvidenceFactKind.Still && fact.Still != null)
                            {
                                StillFact still = fact.Still;
                                string frame = still.Frame == null ? "null" : still.Frame.Identity;
                                lines.Add(field[0] + "\tstill\t" + Number(fact.Sequence) + "\t" + still.StillId + "\t"
                                    + (still.Command == null ? "null" : still.Command.AdmissionId) + "\t-\t-\t-\t-\t" + frame
                                    + "\t-\t-");
                                stills.Add(still.StillId + "->" + frame);
                            }
                            else if (fact.Kind == EvidenceFactKind.ResourceSample && fact.ResourceSample != null)
                            {
                                ResourceSample sample = fact.ResourceSample;
                                lines.Add(field[0] + "\tsample\t" + Number(fact.Sequence) + "\t" + (sample.TickId ?? "null")
                                    + "\t-\t" + Time(sample.Observed) + "\t-\t-\t-\t-\t-\t-");
                            }
                            else if (fact.Kind == EvidenceFactKind.CaptureClosed && fact.CaptureClosed != null)
                            {
                                CaptureClosure closed = fact.CaptureClosed;
                                lines.Add(field[0] + "\tclosed\t" + Number(fact.Sequence) + "\t" + (closed.Identity ?? "null")
                                    + "\t" + closed.Reason + "\t" + Time(closed.SourceCutoff) + "\t-\t-\t-\t-\t-\t-");
                            }
                            else if (fact.Kind == EvidenceFactKind.QualifiedArtifact && fact.Artifact != null)
                            {
                                QualifiedArtifact artifact = fact.Artifact;
                                lines.Add(field[0] + "\tartifact\t" + Number(fact.Sequence) + "\t" + artifact.ArtifactId + "\t"
                                    + (artifact.Command == null ? "null" : artifact.Command.AdmissionId) + "\t"
                                    + Time(artifact.Observed) + "\t-\t-\t-\t" + (artifact.RelativePath ?? "null") + "\t-\t"
                                    + (artifact.Representation ?? "null") + " " + (artifact.QualificationRule ?? "null"));
                                artifacts.Add((artifact.Command == null ? "null" : artifact.Command.AdmissionId) + "->"
                                    + (artifact.RelativePath ?? "null"));
                            }
                        }
                        if (page.Status != RecordReadStatus.Read) break;
                    }
                }
                finally
                {
                    ReaderCloseAnswer released = reader.Close(Cut(), CancellationToken.None);
                    lines.Add(field[0] + "\tclose\t-\t-\t" + released.Status + "\t-\t-\t-\t-\t-\t-\t-");
                }
                lines.Add(field[0] + "\tshape\t-\t-\t-\t-\t-\t-\t-\t-\t-\tstills " + string.Join(" ", stills)
                    + " | artifacts " + string.Join(" ", artifacts) + " | gaps " + string.Join(" ", gaps));
            }
            File.WriteAllLines(Path.Combine(output, "record-windows.tsv"), lines);
        }

        private static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Budget);
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Time(ObservationTime time)
        {
            if (time == null) return "null";
            return Number(time.ReceiptTick) + "@" + time.UtcBefore.UtcDateTime.ToString("o", CultureInfo.InvariantCulture);
        }

        private static string Missing(System.Collections.Immutable.ImmutableArray<MissingExtent> missing)
        {
            if (missing.IsDefault) return "null";
            if (missing.Length == 0) return "none";
            var parts = new List<string>();
            foreach (MissingExtent extent in missing)
                parts.Add((extent == null ? "null" : Time(extent.From) + ".." + Time(extent.To) + " " + (extent.Reason ?? "null")));
            return string.Join(" | ", parts);
        }
    }
}
