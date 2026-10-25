// ◆ Read-only operator views over exact bindings, typed continuations and verified evidence references.
using System;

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
        private static class OfflineReviewEntry
        {
            internal static int Run(string[] arguments, RuntimeDeployment deployment, TimeProvider time) { throw new NotImplementedException(); }
        }
    }
}
