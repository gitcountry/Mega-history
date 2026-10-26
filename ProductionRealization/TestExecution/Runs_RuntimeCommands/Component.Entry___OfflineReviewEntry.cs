// ◆ Read-only operator views over exact bindings, typed continuations and verified evidence references.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static partial class RuntimeCommandEntry
    {
        // [Constraint] --mega-review VIEW uses CreateOfflineReview only. Every read gets its configured fresh cut;
        //   The reading clock never supplies a stored capture-time bound. No qualification/encoding/recovery runs.
        //   Binding views require --execution EXECUTION ACTIVATION, preserving complete logical identity. Exit 0 is
        //   an observed successful read/output, 1 its completed non-success status, 2 invalid startup/input/output;
        //   always disclose typed status/readiness/Partial/Final/UnknownExcluded and the actual applied selection.
        // [Constraint] locate: --execution ID and --run R/--test T/--attempt A are optional conjunctions in
        //   ExecutionSelector(ExecutionId, ExternalReferences(Run, Test, Attempt)).
        //   Absent predicates constrain nothing.
        //   Require --max-items N (1..20) and --max-bytes N (>0 Int64). First page has null Continuation. A resumed
        //   page requires --after-key KEY --from-start BOOL --clean-so-far BOOL from the exact prior returned
        //   CatalogContinuation; Root/Selector/MaxItems/MaxBytes repeat the request, never inferred as clean from an
        //   empty or filtered page. Emit the entire returned continuation, TraversalComplete and typed status.
        // [Constraint] overview: only the binding; OpenReview returns overview/live summary/readiness, never rows.
        //   rows: require binding/--max-items positive Int32; optional --after TOKEN is the exact returned string.
        //   ReviewFilter uses --from-sequence/--to-sequence (default unconstrained 0..Int64.MaxValue), repeated --role,
        //   --producer, --availability, --window, --trigger and --session plus --gaps-only. Absent lists are Empty,
        //   absent captured bounds null, GapsOnly false. Enum spellings are exact, never unknown-to-default.
        //   --captured-from and --captured-to each supply every ObservationTime field, in order: ClockDomain,
        //   SourceKnown, SourceTick, ReceiptTick, UtcDisposition, UtcBefore, UtcAfter, Shape, Precision.Ticks. Ticks
        //   retain signed Int64 coordinates, UTC values invariant round-trip DateTimeOffset text; no UTC conversion
        //   guesses or this process's clock domain. Every unknown exclusion is counted by the read owner.
        // [Constraint] series: require binding, --from-index nonnegative Int64 and --max-items positive Int32.
        //   Published input requires the exact overview pin via --series-count, --series-sha256 and --series-revision
        //   (SampleSeriesReference.Count/Sha256/Revision). --live-series explicitly selects null Expected only for a
        //   non-final read. Never silently drop a missing/mismatched published pin into an unpinned request.
        // [Constraint] evidence: require binding and --item-id, --inventory-revision, --generation, --length, --sha256
        //   from the exact prior EvidenceReference; its ExecutionId is the selected execution. Require --offset
        //   nonnegative Int64, --max-bytes positive and at most 23592960, and --out-file absolute new output. These map
        //   to ReviewEvidenceRequest.Binding/Item/Offset/MaxBytes unchanged; no caller file path substitutes for Item.
        //   Hand only digest-checked returned bytes and --out-file's actual directory/leaf to CreateNew under its own
        //   cut. That output owner admits the destination; Entry does no filesystem check. Any non-Written is exit 2.
        //   Main retains actual output retirement, including validation-query and failed/partial/late write tails.
        // [Constraint] Digest-checked: a Bytes answer whose Sha256 is the requested item's, at most --max-bytes long,
        //   and, when it is the whole item from offset 0, whose own SHA-256 is that digest; any other answer is
        //   exit 1 with nothing written. Flags may appear in any order after VIEW; --out-file has the same text-only
        //   shape check as OperatorEntry's report, and every EXECUTION is a valid ExecutionId, both before any read.
        // [Constraint] A Partial locate is a completed non-success (1); a read that throws is reported and is 1.
        private static class OfflineReviewEntry
        {
            private const long MaxEvidenceBytes = 23592960;
            private static readonly string[] Flags =
            {
                "--execution", "--run", "--test", "--attempt", "--max-items", "--max-bytes", "--after-key", "--from-start",
                "--clean-so-far", "--after", "--from-sequence", "--to-sequence", "--role", "--producer", "--availability",
                "--window", "--trigger", "--session", "--gaps-only", "--captured-from", "--captured-to", "--from-index",
                "--series-count", "--series-sha256", "--series-revision", "--live-series", "--item-id",
                "--inventory-revision", "--generation", "--length", "--sha256", "--offset", "--out-file",
            };
            private const int Execution = 0, RunFlag = 1, Test = 2, Attempt = 3, MaxItems = 4, MaxBytes = 5, AfterKey = 6, FromStart = 7;
            private const int CleanSoFar = 8, After = 9, FromSequence = 10, ToSequence = 11, Role = 12, Producer = 13, Availability = 14;
            private const int Window = 15, Trigger = 16, Session = 17, GapsOnly = 18, CapturedFrom = 19, CapturedTo = 20, FromIndex = 21;
            private const int SeriesCount = 22, SeriesSha = 23, SeriesRevision = 24, LiveSeries = 25, ItemId = 26;
            private const int InventoryRevision = 27, Generation = 28, Length = 29, Sha = 30, Offset = 31, OutFile = 32;

            internal static int Run(string[] arguments, RuntimeDeployment deployment, TimeProvider time)
            {
                if (arguments.Length < 2) return Refuse("review needs a VIEW");
                string view = arguments[1];
                int[] allowed;
                if (view == "locate") allowed = new[] { Execution, RunFlag, Test, Attempt, MaxItems, MaxBytes, AfterKey, FromStart, CleanSoFar };
                else if (view == "overview") allowed = new[] { Execution };
                else if (view == "rows") allowed = new[] { Execution, MaxItems, After, FromSequence, ToSequence, Role, Producer, Availability, Window, Trigger, Session, GapsOnly, CapturedFrom, CapturedTo };
                else if (view == "series") allowed = new[] { Execution, FromIndex, MaxItems, SeriesCount, SeriesSha, SeriesRevision, LiveSeries };
                else if (view == "evidence") allowed = new[] { Execution, ItemId, InventoryRevision, Generation, Length, Sha, Offset, MaxBytes, OutFile };
                else return Refuse("unknown review view " + view);
                var values = new string[Flags.Length][];
                var counts = new int[Flags.Length];
                bool locate = view == "locate";
                for (int i = 2; i < arguments.Length; i++)
                {
                    int flag = Find(arguments[i], allowed);
                    if (flag < 0) return Refuse("unknown " + view + " token " + arguments[i]);
                    int arity = Arity(flag, locate);
                    bool repeatable = flag == Role || flag == Producer || flag == Availability || flag == Window || flag == Trigger || flag == Session;
                    if (!repeatable && counts[flag] > 0) return Refuse("duplicate " + Flags[flag]);
                    if (i + arity > arguments.Length - 1) return Refuse(Flags[flag] + " needs " + arity.ToString(System.Globalization.CultureInfo.InvariantCulture) + " value(s)");
                    string[] taken = values[flag] ?? new string[0];
                    var grown = new string[taken.Length + Math.Max(arity, 1)];
                    for (int k = 0; k < taken.Length; k++) grown[k] = taken[k];
                    for (int k = 0; k < arity; k++)
                    {
                        if (arguments[i + 1 + k].Length == 0) return Refuse(Flags[flag] + " has an empty value");
                        grown[taken.Length + k] = arguments[i + 1 + k];
                    }
                    if (arity == 0) grown[taken.Length] = "";
                    values[flag] = grown;
                    counts[flag]++;
                    i += arity;
                }
                var root = new StorageRoot(deployment.DataRoot);
                ExecutionBinding binding = null;
                if (!locate)
                {
                    if (counts[Execution] == 0) return Refuse(view + " needs --execution EXECUTION ACTIVATION");
                    if (!OperatorArgumentText.ExecutionId(values[Execution][0])) return Refuse("--execution EXECUTION is not a valid ExecutionId");
                    binding = new ExecutionBinding(root, values[Execution][0], values[Execution][1]);
                }
                if (view == "evidence") return Evidence(values, counts, binding, deployment, time);
                OfflineReviewOffer review = null;
                if (view == "locate")
                {
                    int maxItems;
                    long maxBytes;
                    if (counts[Execution] > 0 && !OperatorArgumentText.ExecutionId(values[Execution][0])) return Refuse("--execution ID is not a valid ExecutionId");
                    if (!Int32Value(values, counts, MaxItems, 1, 20, out maxItems)) return Refuse("--max-items accepts 1 through 20");
                    if (!Int64Value(values, counts, MaxBytes, 1, long.MaxValue, out maxBytes)) return Refuse("--max-bytes accepts a positive Int64");
                    var selector = new ExecutionSelector(One(values, Execution), new ExternalReferences(One(values, RunFlag), One(values, Test), One(values, Attempt)));
                    int resumed = counts[AfterKey] + counts[FromStart] + counts[CleanSoFar];
                    CatalogContinuation continuation = null;
                    if (resumed != 0)
                    {
                        bool fromStart, cleanSoFar;
                        if (resumed != 3 || !Flag(One(values, FromStart), out fromStart) || !Flag(One(values, CleanSoFar), out cleanSoFar))
                            return Refuse("a resumed page needs --after-key, --from-start true|false and --clean-so-far true|false together");
                        continuation = new CatalogContinuation(root, selector, One(values, AfterKey), maxItems, maxBytes, fromStart, cleanSoFar);
                    }
                    review = ConstructReview(deployment, root, time);
                    if (review == null) return Refused;
                    LocateAnswer located;
                    try { located = review.Locate.LocateExecutions(new LocateRequest(root, selector, maxItems, maxBytes, continuation, Stamp(time, deployment.ReadBudget)), CancellationToken.None); }
                    catch (Exception) { return ReadThrew(); }
                    try { Console.WriteLine(ReviewText.Locate(located)); }
                    catch (Exception) { return Refuse("review rendering or output threw"); }
                    return located != null && located.Status == LocateStatus.Page ? 0 : 1;
                }
                if (view == "overview")
                {
                    review = ConstructReview(deployment, root, time);
                    if (review == null) return Refused;
                    ReviewAnswer opened;
                    try { opened = review.Review.OpenReview(new OpenReviewRequest(binding, Stamp(time, deployment.ReadBudget)), CancellationToken.None); }
                    catch (Exception) { return ReadThrew(); }
                    try { Console.WriteLine(ReviewText.Overview(opened)); }
                    catch (Exception) { return Refuse("review rendering or output threw"); }
                    return opened != null && opened.Status == ReviewStatus.Found ? 0 : 1;
                }
                if (view == "rows")
                {
                    int maxItems;
                    if (!Int32Value(values, counts, MaxItems, 1, int.MaxValue, out maxItems)) return Refuse("--max-items accepts a positive Int32");
                    ReviewFilter filter;
                    string refusal = Filter(values, counts, out filter);
                    if (refusal != null) return Refuse(refusal);
                    review = ConstructReview(deployment, root, time);
                    if (review == null) return Refused;
                    ReviewSlice slice;
                    try { slice = review.Review.ReadReview(new ReadReviewRequest(binding, filter, maxItems, One(values, After), Stamp(time, deployment.ReadBudget)), CancellationToken.None); }
                    catch (Exception) { return ReadThrew(); }
                    try { Console.WriteLine(ReviewText.Slice(slice)); }
                    catch (Exception) { return Refuse("review rendering or output threw"); }
                    return slice != null && slice.Status == ReviewStatus.Found ? 0 : 1;
                }
                long fromIndex;
                int seriesItems;
                if (!Int64Value(values, counts, FromIndex, 0, long.MaxValue, out fromIndex)) return Refuse("--from-index accepts a nonnegative Int64");
                if (!Int32Value(values, counts, MaxItems, 1, int.MaxValue, out seriesItems)) return Refuse("--max-items accepts a positive Int32");
                int pinned = counts[SeriesCount] + counts[SeriesSha] + counts[SeriesRevision];
                SampleSeriesReference expected = null;
                if ((counts[LiveSeries] > 0) == (pinned > 0)) return Refuse("series needs exactly one of --live-series or the full pin --series-count --series-sha256 --series-revision");
                if (pinned != 0)
                {
                    long seriesCount, seriesRevision;
                    if (pinned != 3 || !Int64Value(values, counts, SeriesCount, 0, long.MaxValue, out seriesCount) || !Int64Value(values, counts, SeriesRevision, 0, long.MaxValue, out seriesRevision))
                        return Refuse("a published series needs --series-count, --series-sha256 and --series-revision together");
                    expected = new SampleSeriesReference(seriesCount, One(values, SeriesSha), seriesRevision);
                }
                review = ConstructReview(deployment, root, time);
                if (review == null) return Refused;
                SeriesAnswer page;
                try { page = review.Review.ReadSeries(new ReadSeriesRequest(binding, expected, fromIndex, seriesItems, Stamp(time, deployment.ReadBudget)), CancellationToken.None); }
                catch (Exception) { return ReadThrew(); }
                try { Console.WriteLine(ReviewText.SeriesPage(page, fromIndex)); }
                catch (Exception) { return Refuse("review rendering or output threw"); }
                return page != null && page.Status == SeriesReadStatus.Read ? 0 : 1;
            }

            private static int Evidence(string[][] values, int[] counts, ExecutionBinding binding, RuntimeDeployment deployment, TimeProvider time)
            {
                if (deployment.OutputBudget == TimeSpan.Zero) return Refuse(RuntimeDeployment.OutputBudgetSetting + " is missing");
                if (deployment.RetirementBudget == TimeSpan.Zero) return Refuse(RuntimeDeployment.RetirementBudgetSetting + " is missing");
                long revision, length, offset, maxBytes;
                if (counts[ItemId] == 0 || counts[Generation] == 0 || counts[Sha] == 0 || counts[OutFile] == 0) return Refuse("evidence needs --item-id, --inventory-revision, --generation, --length, --sha256, --offset, --max-bytes and --out-file");
                if (!Int64Value(values, counts, InventoryRevision, 0, long.MaxValue, out revision)) return Refuse("--inventory-revision accepts a nonnegative Int64");
                if (!Int64Value(values, counts, Length, 0, long.MaxValue, out length)) return Refuse("--length accepts a nonnegative Int64");
                if (!Int64Value(values, counts, Offset, 0, long.MaxValue, out offset)) return Refuse("--offset accepts a nonnegative Int64");
                if (!Int64Value(values, counts, MaxBytes, 1, MaxEvidenceBytes, out maxBytes)) return Refuse("--max-bytes accepts 1 through 23592960");
                string outFile = One(values, OutFile);
                string directory = LocalPathText.DirectoryOf(outFile), leaf = LocalPathText.LeafOf(outFile);
                if (directory == null || leaf == null) return Refuse("--out-file must be an absolute local directory and file name");
                string sha = One(values, Sha);
                var item = new EvidenceReference(binding.ExecutionId, One(values, ItemId), revision, One(values, Generation), length, sha);
                IOperatorOutputFile output;
                IProcessExit exit;
                OfflineReviewOffer review;
                try
                {
                    var options = new ReadEntryOptions(Records(deployment, binding.Root, time), time);
                    output = RuntimeHostComposition.CreateOperatorOutput(options);
                    review = RuntimeHostComposition.CreateOfflineReview(options);
                    exit = RuntimeHostComposition.CreateOutputExit(output, time, deployment.RetirementBudget, Report);
                }
                catch (Exception) { return Refuse("evidence construction threw before read/output admission"); }
                int code = Refused;
                try
                {
                    ReviewEvidenceAnswer answer;
                    try { answer = review.Review.ReadEvidence(new ReviewEvidenceRequest(binding, item, offset, maxBytes, Stamp(time, deployment.ReadBudget)), CancellationToken.None); }
                    catch (Exception) { return ReadThrew(); }
                    try { Console.WriteLine(ReviewText.Evidence(answer)); }
                    catch (Exception) { return Refuse("review rendering or output threw"); }
                    if (answer == null || answer.Status != PayloadStatus.Bytes || answer.Bytes.IsDefault || answer.Bytes.Length > maxBytes || answer.Sha256 != sha)
                        code = 1;
                    else if (offset == 0 && answer.Bytes.Length == length && !ExtractedEvidenceDigest.Matches(answer.Bytes, sha))
                    {
                        Report("returned bytes do not match the item digest; nothing written");
                        code = 1;
                    }
                    else
                    {
                        var bytes = new byte[answer.Bytes.Length];
                        for (int i = 0; i < bytes.Length; i++) bytes[i] = answer.Bytes[i];
                        OperatorOutputWrite written = output.CreateNew(directory, leaf, bytes, Stamp(time, deployment.OutputBudget), CancellationToken.None);
                        code = written == OperatorOutputWrite.Written ? 0 : Refuse("evidence output not written: " + written);
                    }
                }
                catch (Exception) { Report("evidence operation or output threw; exit 2 after output retirement"); }
                finally { exit.AwaitRetired(); }
                return code;
            }

            private static OfflineReviewOffer ConstructReview(RuntimeDeployment deployment, StorageRoot root, TimeProvider time)
            {
                try { return RuntimeHostComposition.CreateOfflineReview(new ReadEntryOptions(Records(deployment, root, time), time)); }
                catch (Exception)
                {
                    Refuse("review construction threw before read admission");
                    return null;
                }
            }

            private static int ReadThrew()
            {
                Report("review read threw; no answer to render");
                return 1;
            }

            private static string Filter(string[][] values, int[] counts, out ReviewFilter filter)
            {
                filter = null;
                long? fromText = counts[FromSequence] > 0 ? OperatorArgumentText.Signed(One(values, FromSequence)) : 0;
                long? toText = counts[ToSequence] > 0 ? OperatorArgumentText.Signed(One(values, ToSequence)) : long.MaxValue;
                if (!fromText.HasValue) return "--from-sequence accepts an Int64";
                if (!toText.HasValue) return "--to-sequence accepts an Int64";
                long from = fromText.Value, to = toText.Value;
                string[] roleText = values[Role] ?? new string[0];
                var roles = new ItemRole[roleText.Length];
                for (int i = 0; i < roleText.Length; i++)
                {
                    if (roleText[i] == "VideoInput") roles[i] = ItemRole.VideoInput;
                    else if (roleText[i] == "AdmittedStill") roles[i] = ItemRole.AdmittedStill;
                    else if (roleText[i] == "Diagnostic") roles[i] = ItemRole.Diagnostic;
                    else if (roleText[i] == "Lifecycle") roles[i] = ItemRole.Lifecycle;
                    else if (roleText[i] == "VideoOutput") roles[i] = ItemRole.VideoOutput;
                    else return "--role accepts VideoInput, AdmittedStill, Diagnostic, Lifecycle or VideoOutput";
                }
                string[] availabilityText = values[Availability] ?? new string[0];
                var availability = new SealedPayload[availabilityText.Length];
                for (int i = 0; i < availabilityText.Length; i++)
                {
                    if (availabilityText[i] == "Present") availability[i] = SealedPayload.Present;
                    else if (availabilityText[i] == "Retired") availability[i] = SealedPayload.Retired;
                    else if (availabilityText[i] == "Unavailable") availability[i] = SealedPayload.Unavailable;
                    else return "--availability accepts Present, Retired or Unavailable";
                }
                ObservationTime capturedFrom = null, capturedTo = null;
                if (counts[CapturedFrom] > 0 && (capturedFrom = ObservationTimeText.Parse(values[CapturedFrom], 0)) == null) return "--captured-from needs the nine ObservationTime fields";
                if (counts[CapturedTo] > 0 && (capturedTo = ObservationTimeText.Parse(values[CapturedTo], 0)) == null) return "--captured-to needs the nine ObservationTime fields";
                filter = new ReviewFilter(from, to, ImmutableArray.Create(roles), counts[GapsOnly] > 0, capturedFrom, capturedTo, Strings(values[Producer]),
                    ImmutableArray.Create(availability), Strings(values[Window]), Strings(values[Trigger]), Strings(values[Session]));
                return null;
            }

            private static ImmutableArray<string> Strings(string[] values)
            {
                return ImmutableArray.Create(values ?? new string[0]);
            }

            private static int Find(string token, int[] allowed)
            {
                for (int i = 0; i < allowed.Length; i++) if (Flags[allowed[i]] == token) return allowed[i];
                return -1;
            }

            private static int Arity(int flag, bool locate)
            {
                if (flag == Execution) return locate ? 1 : 2;
                if (flag == GapsOnly || flag == LiveSeries) return 0;
                if (flag == CapturedFrom || flag == CapturedTo) return ObservationTimeText.FieldCount;
                return 1;
            }

            private static string One(string[][] values, int flag)
            {
                return values[flag] == null ? null : values[flag][0];
            }

            private static bool Flag(string text, out bool value)
            {
                value = text == "true";
                return text == "true" || text == "false";
            }

            private static bool Int64Value(string[][] values, int[] counts, int flag, long minimum, long maximum, out long value)
            {
                value = 0;
                long? parsed = counts[flag] > 0 ? OperatorArgumentText.Signed(One(values, flag)) : null;
                if (parsed.HasValue) value = parsed.Value;
                return parsed.HasValue && value >= minimum && value <= maximum;
            }

            private static bool Int32Value(string[][] values, int[] counts, int flag, long minimum, long maximum, out int value)
            {
                long wide;
                value = 0;
                if (!Int64Value(values, counts, flag, minimum, maximum, out wide) || wide > int.MaxValue) return false;
                value = (int)wide;
                return true;
            }
        }
    }
}
