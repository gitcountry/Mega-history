// ◆ Case-owned original-format byte fixtures and literal index binding; only offered reads decode them.
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;
namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class CodecBundle : IDisposable
    {
        internal CodecBundle(byte[] foundation, byte[] series = null, byte[] failure = null, string execution = "x")
        {
            Root = new PublicationRoot(); Clock = new SteppingClock(); Binding = new ExecutionBinding(new StorageRoot("reader"), execution, "reader-activation");
            try
            {
                string space = Root.Namespace(execution); Directory.CreateDirectory(space);
                if (failure != null) File.WriteAllBytes(Path.Combine(space, ".failure-record"), failure);
                else
                {
                    File.WriteAllBytes(Path.Combine(space, "foundation"), foundation);
                    string index = "mega-bundle-index/1\n" + SealedSourceValues.Sha(foundation) + " " + foundation.Length + " foundation\n";
                    if (series != null) { File.WriteAllBytes(Path.Combine(space, "series"), series); index += SealedSourceValues.Sha(series) + " " + series.Length + " series\n"; }
                    File.WriteAllText(Path.Combine(space, ".bundle-index"), index + "end " + (series == null ? "1" : "2") + "\n");
                }
                Store = new PublicationStore(Root.Path, new ScriptedExecutionWriteTail(), Clock, null, SourceCopy.ReadLimits(), 1, 16 * 1024 * 1024, 16 * 1024 * 1024);
            }
            catch { Root.Dispose(); throw; }
        }
        internal PublicationRoot Root { get; }
        internal SteppingClock Clock { get; }
        internal ExecutionBinding Binding { get; }
        internal PublicationStore Store { get; }
        internal MonotonicCut Cut() { return new MonotonicCut(Clock.Now, TimeSpan.FromMinutes(1)); }
        internal FoundationAnswer Header()
        { return Store.ReadFoundation(new ReadPublicationRequest(Binding, new PublicationReadWorkBudget(16 * 1024 * 1024), null, Cut()), CancellationToken.None); }
        internal PublicationAnswer Read()
        { return Store.ReadPublication(new ReadPublicationRequest(Binding, new PublicationReadWorkBudget(16 * 1024 * 1024), null, Cut()), CancellationToken.None); }
        internal PublicationPageAnswer Page(PublicationRef publication, PublishedReviewList list)
        { return Store.ReadPublicationPage(new ReadPublicationPageRequest(Binding, publication, list, 0, new PublicationReadPageBudget(128, 4 * 1024 * 1024), new PublicationReadWorkBudget(16 * 1024 * 1024), null, Cut()), CancellationToken.None); }
        public void Dispose() { Root.Dispose(); }
    }
}
