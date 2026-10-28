// ◆ Verified read pins, bounded pages and owner-issued scan continuations; inert values confer no authority.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public sealed class ExecutionHistoryPin
    {
        public ExecutionHistoryPin(ExecutionBinding binding, long revision, long committedEndOffset, string tailDigest)
        { Binding = binding; Revision = revision; CommittedEndOffset = committedEndOffset; TailDigest = tailDigest; }
        public ExecutionBinding Binding { get; }
        public long Revision { get; }
        public long CommittedEndOffset { get; }
        public string TailDigest { get; }
    }

    // [Constraint] all supplied expectations apply together. ExactPin is optional; MinimumRevision=0 and empty
    //   TerminalIdentity impose no such expectation. An exact pin reads that immutable prefix, not a newer substitute.
    public sealed class ExecutionReadExpectation
    {
        public ExecutionReadExpectation(ExecutionHistoryPin exactPin, long minimumRevision, string terminalIdentity)
        { ExactPin = exactPin; MinimumRevision = minimumRevision; TerminalIdentity = terminalIdentity; }
        public ExecutionHistoryPin ExactPin { get; }
        public long MinimumRevision { get; }
        public string TerminalIdentity { get; }
    }

    // [Constraint] positive page bounds on full rows and their encoded payload bytes, measured by the owning format.
    //   These do not bound CLR overhead; owner decoded-state admission remains independently binding. No partial row
    //   or silent truncation fits a quota: a required row that cannot fit yields Unavailable(PageBudget).
    public sealed class ExecutionReadPageBudget
    {
        public ExecutionReadPageBudget(int maxItems, long maxPayloadBytes)
        { MaxItems = maxItems; MaxPayloadBytes = maxPayloadBytes; }
        public int MaxItems { get; }
        public long MaxPayloadBytes { get; }
    }

    // [Constraint] positive per-call quantum of encoded input bytes and revisions examined, including repeated passes;
    //   never an extension of Cut. A quantum too small for admitted progress is Unavailable(WorkBudget).
    public sealed class ExecutionReadWorkBudget
    {
        public ExecutionReadWorkBudget(long maxInputBytes, int maxRevisions)
        { MaxInputBytes = maxInputBytes; MaxRevisions = maxRevisions; }
        public long MaxInputBytes { get; }
        public int MaxRevisions { get; }
    }

    // [Constraint] owner configuration, never request authority: positive bounds; lifetime starts at admission on the
    //   owner's monotonic clock and polling never renews it. Retained bytes include output/compact decision state.
    //   Concrete values, decoded-byte accounting and accepted legacy handling precede body adoption; encoded limits
    //   alone establish no peak-memory bound. Caller limits only narrow these capacities, never enlarge them.
    public sealed class ExecutionReadAdmissionLimits
    {
        public ExecutionReadAdmissionLimits(int maxScans, long maxRetainedBytesPerScan, long maxRetainedBytesTotal,
            long maxEncodedRevisionBytes, long maxDecodedRevisionBytes, TimeSpan scanLifetime)
        {
            MaxScans = maxScans; MaxRetainedBytesPerScan = maxRetainedBytesPerScan;
            MaxRetainedBytesTotal = maxRetainedBytesTotal; MaxEncodedRevisionBytes = maxEncodedRevisionBytes;
            MaxDecodedRevisionBytes = maxDecodedRevisionBytes; ScanLifetime = scanLifetime;
        }
        public int MaxScans { get; }
        public long MaxRetainedBytesPerScan { get; }
        public long MaxRetainedBytesTotal { get; }
        public long MaxEncodedRevisionBytes { get; }
        public long MaxDecodedRevisionBytes { get; }
        public TimeSpan ScanLifetime { get; }
    }

    // [Constraint] token for this owner's trusted state, bound to pin/selection/expectation/page limits/position.
    //   Copying/forging it establishes no facts/effects; unknown/foreign tokens are stale. It holds no native/file
    //   handle. The owner's finite lease ends an abandoned hold without a later caller or native retirement.
    public sealed class ExecutionReadCursor
    {
        public ExecutionReadCursor(string token) { Token = token; }
        public string Token { get; }
    }

    // [Constraint] null Continuation begins a read; otherwise its bound fields must match. WorkBudget/Cut are per-call.
    //   Missing required values/invalid bounds are Refused(Invalid); constructors never validate or grant authority.
    public sealed class ReadExecutionRequest
    {
        public ReadExecutionRequest(ExecutionBinding binding, ExecutionReadExpectation expectation,
            ExecutionReadSelection selection, ExecutionReadPageBudget pageBudget, ExecutionReadWorkBudget workBudget,
            ExecutionReadCursor continuation, MonotonicCut cut)
        {
            Binding = binding; Expectation = expectation; Selection = selection; PageBudget = pageBudget;
            WorkBudget = workBudget; Continuation = continuation; Cut = cut;
        }
        public ExecutionBinding Binding { get; }
        // [Constraint] null imposes no expectation; its presence never authenticates a write or effect.
        public ExecutionReadExpectation Expectation { get; }
        public ExecutionReadSelection Selection { get; }
        public ExecutionReadPageBudget PageBudget { get; }
        public ExecutionReadWorkBudget WorkBudget { get; }
        public ExecutionReadCursor Continuation { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] admitted work advances: offset increases within a pass; CompletedPasses increases before offset
    //   restarts. CapturedPin is an unvalidated target, never facts/authority; no selected payload is carried here.
    public sealed class ExecutionReadProgress
    {
        public ExecutionReadProgress(ExecutionHistoryPin capturedPin, long completedPasses, long nextOffset,
            ExecutionReadCursor continuation)
        { CapturedPin = capturedPin; CompletedPasses = completedPasses; NextOffset = nextOffset;
            Continuation = continuation; }
        public ExecutionHistoryPin CapturedPin { get; }
        public long CompletedPasses { get; }
        public long NextOffset { get; }
        public ExecutionReadCursor Continuation { get; }
    }

    public enum ExecutionPageEnd { More, Complete }

    // [Constraint] default Items means missing, never empty. Exact command selections have one full latest fact and
    //   Complete; pages preserve fold order, with no loss or duplication across a continuation. More requires the
    //   owner-issued next-page cursor; Complete has none. Limits never cut a fact into fragments.
    //   Known sequences keep first-encounter position and latest-content replacement. Keyless legacy paths whose
    //   fold/selection meaning is unestablished answer SelectionUnknown; no invented merge key/order or compatibility.
    public sealed class CommandReadPage
    {
        public CommandReadPage(ImmutableArray<CommandFact> items, ExecutionPageEnd end, ExecutionReadCursor continuation)
        { Items = items; End = end; Continuation = continuation; }
        public ImmutableArray<CommandFact> Items { get; }
        public ExecutionPageEnd End { get; }
        public ExecutionReadCursor Continuation { get; }
    }

    // [Constraint] LifecycleIdentity selects the full LAST exact Identity match in committed append order; repetition
    //   alone never causes AmbiguousKey/SelectionUnknown. Pages retain committed append order. ParticipantsPage is
    //   limited to Kind=Participant and keeps its full ownership provenance; neutral associations use LifecyclePage.
    //   Empty is present and empty, default is missing; End/Continuation obey CommandReadPage's completion meaning.
    public sealed class LifecycleReadPage
    {
        public LifecycleReadPage(ImmutableArray<LifecycleFact> items, ExecutionPageEnd end,
            ExecutionReadCursor continuation)
        { Items = items; End = end; Continuation = continuation; }
        public ImmutableArray<LifecycleFact> Items { get; }
        public ExecutionPageEnd End { get; }
        public ExecutionReadCursor Continuation { get; }
    }

    // [Constraint] exactly the selected payload arm is present, with the validated pin and admitted selection echoed.
    //   Summary has no list; exact/page Commands and Lifecycle never masquerade as a complete execution snapshot.
    public sealed class ExecutionReadPage
    {
        public ExecutionReadPage(ExecutionHistoryPin pin, ExecutionReadSelection selection, ExecutionSummary summary)
        { Pin = pin; Selection = selection; Summary = summary; }
        public ExecutionReadPage(ExecutionHistoryPin pin, ExecutionReadSelection selection, CommandReadPage commands)
        { Pin = pin; Selection = selection; Commands = commands; }
        public ExecutionReadPage(ExecutionHistoryPin pin, ExecutionReadSelection selection, LifecycleReadPage lifecycle)
        { Pin = pin; Selection = selection; Lifecycle = lifecycle; }
        public ExecutionHistoryPin Pin { get; }
        public ExecutionReadSelection Selection { get; }
        public ExecutionSummary Summary { get; }
        public CommandReadPage Commands { get; }
        public LifecycleReadPage Lifecycle { get; }
    }

    public enum ReadSelectionIssue { None, KeyUnavailable, AmbiguousKey }

    // [Constraint] a fully validated selection conclusion without selected facts: None means established absence
    //   for an exact selector. A page with zero matches is Ready with present Empty and Complete, not execution absence.
    //   A missing or ambiguous semantic key means unknown, never empty/success, corruption or invented absence.
    public sealed class ExecutionSelectionConclusion
    {
        public ExecutionSelectionConclusion(ExecutionHistoryPin pin, ExecutionReadSelection selection,
            ReadSelectionIssue issue)
        { Pin = pin; Selection = selection; Issue = issue; }
        public ExecutionHistoryPin Pin { get; }
        public ExecutionReadSelection Selection { get; }
        public ReadSelectionIssue Issue { get; }
    }

    public enum ReadExecutionStatus
    {
        Ready, ExecutionAbsent, SelectionAbsent, SelectionUnknown, Scanning, Changing, StaleContinuation,
        Unavailable, Refused, Expired, Cancelled
    }
    public enum ReadUnavailableReason { None, Storage, ExpectedRecordMissing, ReaderCapacity, PageBudget, WorkBudget }

    // [Constraint] Page only for Ready; Conclusion only for SelectionAbsent/SelectionUnknown; Progress only for
    //   Scanning or retained progress on Expired/Cancelled. Other statuses carry no selected facts. Refusal retains
    //   the existing explanation vocabulary. Invalid construction never itself establishes a source fact.
    public sealed class ReadExecutionResult
    {
        public ReadExecutionResult(ExecutionReadPage page) { Status = ReadExecutionStatus.Ready; Page = page; }
        public ReadExecutionResult(ExecutionSelectionConclusion conclusion)
        { Status = conclusion != null && conclusion.Issue == ReadSelectionIssue.None ?
            ReadExecutionStatus.SelectionAbsent : ReadExecutionStatus.SelectionUnknown; Conclusion = conclusion; }
        public ReadExecutionResult(ReadExecutionStatus status, ExecutionReadProgress progress)
        { Status = status; Progress = progress; }
        public ReadExecutionResult(ReadExecutionStatus status, ReadUnavailableReason unavailable,
            RefusalExplanation refusal)
        { Status = status; Unavailable = unavailable; Refusal = refusal; }
        public ReadExecutionStatus Status { get; }
        public ExecutionReadPage Page { get; }
        public ExecutionSelectionConclusion Conclusion { get; }
        public ExecutionReadProgress Progress { get; }
        public ReadUnavailableReason Unavailable { get; }
        public RefusalExplanation Refusal { get; }
    }
}
