// ◆ Finite actual-file read fixtures; setup publishes first, then a fresh real clock measures the owned read course.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class PublicationReadCourse : IDisposable
    {
        internal PublicationReadCourse(bool unsortedTable)
        {
            Source = new SourceCopy();
            try
            {
                var rows = new IndexEntry[33]; Source.Bytes.Clear();
                for (int at = 0; at < rows.Length; at++)
                {
                    byte[] bytes = { (byte)at };
                    var item = SealedSourceValues.Item("cost-" + at.ToString("D2", CultureInfo.InvariantCulture), bytes);
                    Source.Bytes.Add(item.ItemId, bytes); rows[at] = SealedSourceValues.Entry(item, SealedPayload.Present, true);
                }
                Source.Index = ImmutableArray.Create(rows);
                SourceManifest old = Source.Manifest;
                Source.Manifest = new SourceManifest(old.Reference, new SealedSourceCounts(Source.Commands.Length, Source.Lifecycle.Length,
                    rows.Length, Source.Jobs.Length, Source.Triggers.Length, Source.Gaps.Length), old.Policy, old.Series, old.Completeness, old.Execution);
                PublicationResult published = Source.Copy.PublishReview(Source.Request(), CancellationToken.None);
                if (published.Status != PublicationStatus.Completed || published.Publication == null)
                    throw new InvalidOperationException("The actual read fixture did not publish: " + published.Status);
                Publication = published.Publication;
                string tablePath = Path.Combine(Source.Root.Namespace(SealedSourceValues.ExecutionId), ".bundle-index");
                if (unsortedTable)
                {
                    string[] lines = File.ReadAllLines(tablePath);
                    // [Constraint] original ASCII v1 table grammar: foundation stays first, all original entries/end
                    //   remain identical; only the following 33 original member lines reverse. No foundation re-encode.
                    if (lines.Length != 36 || lines[0] != "mega-bundle-index/1" || lines[35] != "end 34")
                        throw new InvalidOperationException("Another original file-table shape.");
                    var reordered = new[] { lines[0], lines[1] }.Concat(lines.Skip(2).Take(33).Reverse()).Concat(new[] { lines[35] });
                    File.WriteAllText(tablePath, string.Join("\n", reordered) + "\n", Encoding.ASCII);
                }
                TableBytes = new FileInfo(tablePath).Length;
                Reader = new PublicationStore(Source.Root.Path, Source.Tail, TimeProvider.System, Source.Projection,
                    new PublicationReadAdmissionLimits(1, 16 * 1024 * 1024, 16 * 1024 * 1024, 1024 * 1024, TimeSpan.FromMinutes(2)),
                    1, 16 * 1024 * 1024, 16 * 1024 * 1024);
            }
            catch { Source.Dispose(); throw; }
        }
        internal SourceCopy Source { get; }
        internal PublicationRef Publication { get; }
        internal PublicationStore Reader { get; }
        internal long TableBytes { get; }
        public void Dispose() { Source.Dispose(); }
    }
}
