// ◆ Bounded full-prefix qualification and first-encounter/latest-row rescans at one observed inventory head.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private void DrainReadMemory(bool includeHistory = true)
        {
            long id;
            while ((id = _terms.TakeClosingCursor(includeHistory)) != 0)
            {
                IInventoryRowScan main = _terms.CursorMain(id);
                IInventoryRowScan probe = _terms.CursorProbe(id);
                IInventoryFrameScan frame = _terms.CursorFrame(id);
                InventoryHistoryPageState history = _terms.CursorHistory(id);
                if (main != null) main.Close();
                if (probe != null) probe.Close();
                if (frame != null) frame.Close();
                if (history != null && history.Cursor != null) _history.ReleaseRead(history.Cursor);
                main = null; probe = null; frame = null; history = null;
                _terms.AcknowledgeCursorClose(id);
            }
        }

        private void ReleaseReadToken(string token, InventoryReadOperation operation)
        {
            if (!string.IsNullOrEmpty(token))
            {
                _terms.ReleaseCursor(token, operation);
                if (operation == InventoryReadOperation.Source)
                    _terms.ReleaseCursor(token, InventoryReadOperation.OpenSource);
            }
            DrainReadMemory();
        }

        private static InventoryCursorState NewCursorState(long fromIndex, long passes = 0)
        {
            return new InventoryCursorState(InventoryCursorPhase.Reading, 0, 0, passes, 0, null, null,
                true, 0, InventoryCensusRules.Empty(), 0, fromIndex, ImmutableArray<InventoryLogRow>.Empty, 0, false);
        }

        private IInventoryRowScan NewCursorScan(InventoryCursorQuery query, InventoryCursorState state,
            MonotonicCut cut, CancellationToken cancellation, long otherHeld = 0)
        {
            long held = SealPlus(InventoryReadMemoryCharge.Rows(query, state), otherHeld);
            long native = InventoryReadMemoryCharge.NativeContext(query.Binding) + 32 + 4096;
            if (held > _readLimits.MaxStateBytesPerRead || native > _readLimits.MaxStateBytesPerRead - held)
                return null;
            return _store.BeginRowScan(query.Binding, query.Head, _readLimits.MaxStateBytesPerRead,
                _readLimits.MaxDecodedRowBytes, cut, cancellation);
        }

        // [Constraint] each identity search/probe finishes its whole prefix before the next pass starts. Only one
        //   native context acts, so progress offsets never jump backwards without a completed pass. Rescans replace
        //   an unbounded identity registry; staged output remains at most one whole row and never escapes early.
        private InventoryCursorRun WalkCursor(long id, ref InventoryCursorQuery query, InventoryCursorState state,
            ref long work, MonotonicCut cut, CancellationToken cancellation)
        {
            if (state.Phase == InventoryCursorPhase.Complete)
            {
                IInventoryRowScan old = _terms.CursorMain(id);
                if (old != null) old.Close();
                _terms.ReplaceCursorMain(id, null); old = null;
                state = NewCursorState(state.NextIndex, state.CompletedPasses);
                if (!_terms.UpdateCursor(id, state)) return CursorEnd(InventoryCursorRunStatus.Stale, SourceReadIssue.None, state);
                BeginCursorFold(id, query, state);
                IInventoryRowScan next = NewCursorScan(query, state, cut, cancellation,
                    SealPlus(InventoryReadMemoryCharge.History(_terms.CursorHistory(id)), _terms.CensusFoldBytes(id)));
                if (next == null) return CursorStopped(state, cut, cancellation, SourceReadIssue.ReaderCapacity);
                _terms.ReplaceCursorMain(id, next); next = null;
            }
            bool progressed = false;
            while (true)
            {
                Outcome ended = Late(cut, cancellation);
                if (ended != Outcome.Done) return CursorEnd(ended == Outcome.Expired
                    ? InventoryCursorRunStatus.Expired : InventoryCursorRunStatus.Cancelled, SourceReadIssue.None, state);
                if (!_terms.UpdateCursor(id, state)) return CursorEnd(InventoryCursorRunStatus.Stale, SourceReadIssue.None, state);
                if (work <= 0) return CursorEnd(progressed ? InventoryCursorRunStatus.Scanning :
                    InventoryCursorRunStatus.Unavailable, progressed ? SourceReadIssue.None : SourceReadIssue.WorkBudget, state);
                if (state.Phase == InventoryCursorPhase.Authenticating)
                {
                    IInventoryFrameScan frame = _terms.CursorFrame(id);
                    if (frame == null) return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Storage, state);
                    InventoryFrameScanStep read = frame.Advance(work, cut, cancellation);
                    work -= read.BytesExamined; progressed |= read.BytesExamined > 0;
                    state = CursorPosition(state, read.NextOffset);
                    if (read.Status == InventoryFrameScanStatus.Frame)
                    {
                        InventoryReadPin pin = query.Expected.ExactPin;
                        if (read.FrameEnd.Revision != pin.Revision) continue;
                        if (read.FrameEnd.EndOffset != pin.CommittedEndOffset ||
                            !string.Equals(read.FrameEnd.TailDigest, pin.TailDigest))
                            return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.DigestMismatch, state);
                        if (state.CompletedPasses == long.MaxValue)
                            return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, state);
                        InventoryHead authenticated = read.FrameEnd;
                        frame.Close(); _terms.ReplaceCursorFrame(id, null); frame = null; read = null;
                        query = new InventoryCursorQuery(query.Operation, query.Binding, authenticated, query.Expected,
                            query.Selection, query.Source, query.List, query.Parent, query.Digest, query.FromIndex,
                            query.PageBudget, query.ExpectedSeries, query.ExactProducer, query.RetainEmpty, query.WriteKey);
                        _terms.ReplaceCursorQuery(id, query);
                        state = NewCursorState(state.PageStart, state.CompletedPasses + 1);
                        if (!_terms.UpdateCursor(id, state)) return CursorEnd(InventoryCursorRunStatus.Stale, SourceReadIssue.None, state);
                        BeginCursorFold(id, query, state);
                        IInventoryRowScan rows = NewCursorScan(query, state, cut, cancellation,
                            SealPlus(InventoryReadMemoryCharge.History(_terms.CursorHistory(id)), _terms.CensusFoldBytes(id)));
                        if (rows == null) return CursorStopped(state, cut, cancellation, SourceReadIssue.ReaderCapacity);
                        _terms.ReplaceCursorMain(id, rows); rows = null;
                        continue;
                    }
                    if (read.Status == InventoryFrameScanStatus.Scanning) continue;
                    if (read.Status == InventoryFrameScanStatus.Expired || read.Status == InventoryFrameScanStatus.Cancelled)
                        return CursorEnd(read.Status == InventoryFrameScanStatus.Expired ? InventoryCursorRunStatus.Expired :
                            InventoryCursorRunStatus.Cancelled, SourceReadIssue.None, state);
                    return CursorEnd(InventoryCursorRunStatus.Unavailable,
                        read.Status == InventoryFrameScanStatus.Corrupt ? SourceReadIssue.Corrupt :
                        read.Status == InventoryFrameScanStatus.Incompatible ? SourceReadIssue.IncompatibleFormat :
                        read.Status == InventoryFrameScanStatus.Complete ? SourceReadIssue.ExpectedDataMissing :
                        SourceReadIssue.Storage, state);
                }
                IInventoryRowScan scan = _terms.CursorMain(id);
                if (scan == null) return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Storage, state);
                long historyBytes = InventoryReadMemoryCharge.History(_terms.CursorHistory(id));
                long foldBytes = _terms.CensusFoldBytes(id);
                InventoryRowScanStep step = scan.Advance(work, SealPlus(InventoryReadMemoryCharge.Rows(query, state),
                    SealPlus(historyBytes, foldBytes)), cut, cancellation);
                work -= step.BytesExamined;
                progressed |= step.BytesExamined > 0;
                state = CursorPosition(state, step.NextInputOffset);
                if (step.Status == InventoryRowScanStatus.Row)
                {
                    InventoryLogRow row = step.Row;
                    long nativeHeld = SealPlus(step.RetainedBytes, historyBytes);
                    step = null;
                    InventoryCursorRun handled = CursorRow(query, state, row, SealPlus(nativeHeld, foldBytes));
                    if (handled.Issue == SourceReadIssue.ReaderCapacity && foldBytes != 0)
                    {
                        handled = null; _terms.ClearCensusFold(id); foldBytes = 0;
                        handled = CursorRow(query, state, row, nativeHeld);
                    }
                    if (handled.Status == InventoryCursorRunStatus.Scanning && foldBytes != 0)
                    {
                        bool bad;
                        if (!_terms.ObserveCensusFold(id, row, query.WriteKey == null ? null : query.WriteKey.CandidateUse,
                            SealPlus(InventoryReadMemoryCharge.Rows(query, handled.State), nativeHeld), out bad))
                            _terms.ClearCensusFold(id);
                        // [Constraint] derived semantic failures are decided only after the native whole-prefix
                        //   status. This preserves checksum/unsupported-layout precedence of the original first
                        //   reading pass.
                    }
                    row = null;
                    if (handled.Status != InventoryCursorRunStatus.Scanning) return handled;
                    state = handled.State; handled = null;
                    continue;
                }
                if (step.Status == InventoryRowScanStatus.Complete)
                {
                    scan.Close(); _terms.ReplaceCursorMain(id, null); scan = null; step = null;
                    InventoryCursorRun finished = null;
                    if (foldBytes != 0)
                    {
                        try
                        {
                            if (_terms.CensusFoldBad(id)) return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, state);
                            finished = FinishFold(id, query, state, historyBytes);
                            if (finished.Status == InventoryCursorRunStatus.Complete)
                                _terms.CompletePayloadProjection(id, query, finished.State, historyBytes);
                            if (finished.Issue == SourceReadIssue.ReaderCapacity) finished = null;
                        }
                        finally { _terms.ClearCensusFold(id); }
                    }
                    if (finished == null) finished = CursorPass(query, state, historyBytes);
                    state = finished.State;
                    if (finished.Status != InventoryCursorRunStatus.Scanning) return finished;
                    finished = null;
                    if (!_terms.UpdateCursor(id, state)) return CursorEnd(InventoryCursorRunStatus.Stale, SourceReadIssue.None, state);
                    IInventoryRowScan next = NewCursorScan(query, state, cut, cancellation, historyBytes);
                    if (next == null) return CursorStopped(state, cut, cancellation, SourceReadIssue.ReaderCapacity);
                    _terms.ReplaceCursorMain(id, next); next = null;
                    continue;
                }
                InventoryRowScanStatus status = step.Status;
                step = null; scan = null;
                if (status == InventoryRowScanStatus.Capacity && foldBytes != 0)
                { _terms.ClearCensusFold(id); continue; }
                if (status == InventoryRowScanStatus.Scanning) continue;
                if (status == InventoryRowScanStatus.WorkBudget)
                    return CursorEnd(progressed ? InventoryCursorRunStatus.Scanning : InventoryCursorRunStatus.Unavailable,
                        progressed ? SourceReadIssue.None : SourceReadIssue.WorkBudget, state);
                if (status == InventoryRowScanStatus.Expired || status == InventoryRowScanStatus.Cancelled)
                    return CursorEnd(status == InventoryRowScanStatus.Expired ? InventoryCursorRunStatus.Expired :
                        InventoryCursorRunStatus.Cancelled, SourceReadIssue.None, state);
                if (status == InventoryRowScanStatus.Foreign)
                    return CursorEnd(InventoryCursorRunStatus.Refused, SourceReadIssue.Foreign, state);
                return CursorEnd(InventoryCursorRunStatus.Unavailable, status == InventoryRowScanStatus.Capacity
                    ? SourceReadIssue.ReaderCapacity : status == InventoryRowScanStatus.Corrupt
                    ? SourceReadIssue.Corrupt : status == InventoryRowScanStatus.Incompatible
                    ? SourceReadIssue.IncompatibleFormat : SourceReadIssue.Storage, state);
            }
        }

        private InventoryCursorRun CursorStopped(InventoryCursorState state, MonotonicCut cut,
            CancellationToken cancellation, SourceReadIssue issue)
        {
            Outcome end = Late(cut, cancellation);
            return CursorEnd(end == Outcome.Expired ? InventoryCursorRunStatus.Expired : end == Outcome.Cancelled
                ? InventoryCursorRunStatus.Cancelled : InventoryCursorRunStatus.Unavailable,
                end == Outcome.Done ? issue : SourceReadIssue.None, state);
        }

        private static InventoryCursorRun CursorEnd(InventoryCursorRunStatus status, SourceReadIssue issue,
            InventoryCursorState state)
        { return new InventoryCursorRun(status, issue, state); }

        private static InventoryCursorState CursorPosition(InventoryCursorState s, long offset)
        {
            return new InventoryCursorState(s.Phase, s.MainOrdinal, s.ProbeOrdinal, s.CompletedPasses, offset,
                s.Candidate, s.Latest, s.First, s.Matches, s.Census, s.SelectedRows, s.PageStart, s.Page,
                s.PageBytes, s.More, s.NextIndex, s.SelectedParent, s.QualifiedSeriesEnd, s.UseFacts);
        }

        private InventoryCursorRun CursorRow(InventoryCursorQuery query, InventoryCursorState s,
            InventoryLogRow row, long nativeHeld)
        {
            InventoryCensus census = s.Census;
            InventoryLogRow candidate = s.Candidate, latest = s.Latest, parent = s.SelectedParent;
            long ordinal = s.ProbeOrdinal, matches = s.Matches;
            bool first = s.First;
            long? qualifiedSeriesEnd = s.QualifiedSeriesEnd;
            InventoryUseCensus useFacts = s.UseFacts;
            if (s.Phase == InventoryCursorPhase.Uses)
            {
                bool source = query.Operation != InventoryReadOperation.Evidence;
                InventoryLogRowKind kind = source ? InventoryLogRowKind.EntryUse : InventoryLogRowKind.ItemUse;
                bool included = row.Kind == kind && parent != null && (source ? row.Revision == parent.Revision &&
                    row.ParentIndex == parent.Index && InventoryCensusRules.SameItem(row.Parent, parent.Entry.Item) :
                    InventoryUseCensusRules.Includes(parent.UseFacts, row));
                if (!included) return CursorEnd(InventoryCursorRunStatus.Scanning, SourceReadIssue.None, s);
                if (row.Index != s.SelectedRows) return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, s);
                return CaptureCursorRow(query, s, row, nativeHeld, true);
            }
            if (s.Phase == InventoryCursorPhase.Probing)
            {
                useFacts = InventoryUseCensusRules.Observe(useFacts, InventoryUseCensusRules.Target(candidate), row,
                    query.WriteKey == null ? null : query.WriteKey.CandidateUse);
                if (useFacts != null && useFacts.Bad)
                    return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, s);
            }
            if (s.Phase == InventoryCursorPhase.Reading && s.MainOrdinal == 0)
            {
                census = InventoryCensusRules.ObservePhysical(census, row);
                if (census == null) return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, s);
                if (row.Kind == InventoryLogRowKind.FrameEnd && census.Series != null &&
                    query.ExpectedSeries != null && query.ExpectedSeries.Count == census.Samples &&
                    query.ExpectedSeries.Revision == census.Series.Revision &&
                    string.Equals(query.ExpectedSeries.Sha256, census.Series.Digest)) qualifiedSeriesEnd = census.Series.End;
                if (query.Operation == InventoryReadOperation.Source && query.List == SealedSourceList.ItemUses &&
                    row.Kind == InventoryLogRowKind.Entry && row.Entry != null && parent == null &&
                    InventoryCensusRules.SameItem(query.Parent, row.Entry.Item)) parent = row;
            }
            if (InventoryCensusRules.IdentityRow(row))
            {
                if (ordinal == long.MaxValue) return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, s);
                if (s.Phase == InventoryCursorPhase.Reading && ordinal == s.MainOrdinal) candidate = row;
                if (s.Phase == InventoryCursorPhase.Probing && InventoryCensusRules.SameKey(candidate, row))
                {
                    if (matches == long.MaxValue) return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, s);
                    matches++; latest = row; if (ordinal < s.MainOrdinal) first = false;
                }
                ordinal++;
            }
            s = new InventoryCursorState(s.Phase, s.MainOrdinal, ordinal, s.CompletedPasses, s.InputOffset,
                candidate, latest, first, matches, census, s.SelectedRows, s.PageStart, s.Page, s.PageBytes,
                s.More, s.NextIndex, parent, qualifiedSeriesEnd, useFacts);
            if (s.Phase == InventoryCursorPhase.Reading && s.MainOrdinal == 0 &&
                query.Operation == InventoryReadOperation.Source && SourceAppendKind(query.List, row.Kind))
                return CaptureCursorRow(query, s, row, nativeHeld, true);
            return CursorEnd(InventoryCursorRunStatus.Scanning, SourceReadIssue.None, s);
        }

        private InventoryCursorRun CursorPass(InventoryCursorQuery query, InventoryCursorState s, long otherHeld)
        {
            if (s.CompletedPasses == long.MaxValue) return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, s);
            long passes = s.CompletedPasses + 1;
            if (s.Phase == InventoryCursorPhase.Uses)
            {
                if (!s.SelectedParent.EnumeratedUseCount.HasValue ||
                    s.SelectedRows != s.SelectedParent.EnumeratedUseCount.Value)
                    return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, s);
                return CursorEnd(InventoryCursorRunStatus.Complete, SourceReadIssue.None,
                    new InventoryCursorState(InventoryCursorPhase.Complete, s.MainOrdinal, 0, passes, 0, null, null,
                        true, 0, s.Census, s.SelectedRows, s.PageStart, s.Page, s.PageBytes, s.More,
                        s.NextIndex, s.SelectedParent, s.QualifiedSeriesEnd, s.UseFacts));
            }
            if (s.Phase == InventoryCursorPhase.Reading && s.Candidate == null)
            {
                bool uses = query.Operation == InventoryReadOperation.Evidence &&
                    query.Selection.Kind == EvidenceReadKind.ItemUsesPage ||
                    query.Operation == InventoryReadOperation.Source && query.List == SealedSourceList.ItemUses;
                InventoryCursorPhase phase = uses && s.SelectedParent != null && s.SelectedParent.EnumeratedUseCount.HasValue
                    ? InventoryCursorPhase.Uses : InventoryCursorPhase.Complete;
                s = new InventoryCursorState(phase, s.MainOrdinal, 0, passes, 0, null, null, true, 0,
                    s.Census, 0, s.PageStart, s.Page, s.PageBytes, s.More, s.NextIndex, s.SelectedParent,
                    s.QualifiedSeriesEnd, null);
                return CursorEnd(phase == InventoryCursorPhase.Complete ? InventoryCursorRunStatus.Complete :
                    InventoryCursorRunStatus.Scanning, SourceReadIssue.None, s);
            }
            if (s.Phase == InventoryCursorPhase.Reading && InventoryCensusRules.NeedsProbe(s.Candidate))
            {
                return CursorEnd(InventoryCursorRunStatus.Scanning, SourceReadIssue.None,
                    new InventoryCursorState(InventoryCursorPhase.Probing, s.MainOrdinal, 0, passes, 0,
                        s.Candidate, null, true, 0, s.Census, s.SelectedRows, s.PageStart, s.Page,
                        s.PageBytes, s.More, s.NextIndex, s.SelectedParent, s.QualifiedSeriesEnd));
            }
            InventoryLogRow logical = s.Phase == InventoryCursorPhase.Probing ? s.Latest : s.Candidate;
            if (s.Phase == InventoryCursorPhase.Probing && (s.Matches == 0 ||
                InventoryCensusRules.IsAppendIdentity(s.Candidate) && s.Matches != 1))
                return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, s);
            if (s.Phase == InventoryCursorPhase.Probing && InventoryUseCensusRules.Target(s.Candidate) != null)
            {
                if (!InventoryUseCensusRules.Consistent(s.UseFacts))
                    return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, s);
                if (s.Candidate.Kind == InventoryLogRowKind.Item)
                {
                    long added = InventoryUseCensusRules.Charge(s.UseFacts) + 512;
                    if (added > _readLimits.MaxDecodedRowBytes || logical.RetainedBytes > _readLimits.MaxDecodedRowBytes - added)
                        return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ReaderCapacity, s);
                    logical = InventoryUseCensusRules.Qualified(logical, s.UseFacts);
                }
            }
            if (s.First)
            {
                InventoryCensus census = InventoryCensusRules.ObserveLogical(s.Census, logical);
                if (census == null) return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, s);
                InventoryLogRow parent = s.SelectedParent;
                if (query.Operation == InventoryReadOperation.Evidence &&
                    query.Selection.Kind == EvidenceReadKind.ItemUsesPage && logical.Kind == InventoryLogRowKind.Item &&
                    InventoryCensusRules.SameItem(query.Selection.Item, logical.Item.Item)) parent = logical;
                s = new InventoryCursorState(s.Phase, s.MainOrdinal, s.ProbeOrdinal, s.CompletedPasses, s.InputOffset,
                    s.Candidate, s.Latest, s.First, s.Matches, census, s.SelectedRows, s.PageStart,
                    s.Page, s.PageBytes, s.More, s.NextIndex, parent, s.QualifiedSeriesEnd, s.UseFacts);
                if (SelectedLogicalKind(query, logical))
                {
                    InventoryCursorRun captured = CaptureCursorRow(query, s, logical, otherHeld, SelectedLogicalRow(query, logical));
                    if (captured.Status != InventoryCursorRunStatus.Scanning) return captured;
                    s = captured.State;
                }
            }
            if (s.MainOrdinal == long.MaxValue) return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, s);
            return CursorEnd(InventoryCursorRunStatus.Scanning, SourceReadIssue.None,
                new InventoryCursorState(InventoryCursorPhase.Reading, s.MainOrdinal + 1, 0, passes, 0,
                    null, null, true, 0, s.Census, s.SelectedRows, s.PageStart, s.Page, s.PageBytes,
                    s.More, s.NextIndex, s.SelectedParent, s.QualifiedSeriesEnd));
        }

        private InventoryCursorRun CaptureCursorRow(InventoryCursorQuery query, InventoryCursorState s,
            InventoryLogRow row, long nativeHeld, bool matches)
        {
            long index = s.SelectedRows;
            if (index == long.MaxValue) return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, s);
            ImmutableArray<InventoryLogRow> page = s.Page;
            long bytes = s.PageBytes, next = s.NextIndex;
            bool more = s.More;
            if (matches && index >= s.PageStart)
            {
                if (page.Length != 0) more = true;
                else
                {
                    long held = InventoryReadMemoryCharge.Rows(query, s);
                    long remaining = _readLimits.MaxStateBytesPerRead - held - nativeHeld;
                    if (remaining < 4096 || row.RetainedBytes > (remaining - 4096) / 3)
                        return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ReaderCapacity, s);
                    int commandEncoding = s.Census.Source == null ? 6 : s.Census.Source.Encoding;
                    long encoded = InventoryFormat.PageRowBytes(row, commandEncoding);
                    if (encoded > query.PageBudget.MaxPayloadBytes)
                        return CursorEnd(InventoryCursorRunStatus.Unavailable, SourceReadIssue.PageBudget, s);
                    page = ImmutableArray.Create(row); bytes = row.RetainedBytes + 128; next = index + 1;
                }
            }
            return CursorEnd(InventoryCursorRunStatus.Scanning, SourceReadIssue.None,
                new InventoryCursorState(s.Phase, s.MainOrdinal, s.ProbeOrdinal, s.CompletedPasses, s.InputOffset,
                    s.Candidate, s.Latest, s.First, s.Matches, s.Census, index + 1, s.PageStart, page,
                    bytes, more, next, s.SelectedParent, s.QualifiedSeriesEnd, s.UseFacts));
        }

        private static bool SourceAppendKind(SealedSourceList list, InventoryLogRowKind kind)
        {
            return list == SealedSourceList.Entries && kind == InventoryLogRowKind.Entry ||
                list == SealedSourceList.Jobs && kind == InventoryLogRowKind.SealedJob ||
                list == SealedSourceList.Triggers && kind == InventoryLogRowKind.Trigger ||
                list == SealedSourceList.Gaps && kind == InventoryLogRowKind.SourceGap ||
                list == SealedSourceList.Lifecycle && kind == InventoryLogRowKind.Lifecycle;
        }

        private static bool SelectedLogicalKind(InventoryCursorQuery query, InventoryLogRow row)
        {
            if (query.Operation == InventoryReadOperation.Writer)
                return query.WriteKey != null && row.Kind == query.WriteKey.Kind;
            if (query.Operation == InventoryReadOperation.Source)
                return query.List == SealedSourceList.Commands && row.Kind == InventoryLogRowKind.Command;
            if (query.Operation != InventoryReadOperation.Evidence) return false;
            switch (query.Selection.Kind)
            {
                case EvidenceReadKind.ProducersPage: return row.Kind == InventoryLogRowKind.Producer;
                case EvidenceReadKind.Item:
                case EvidenceReadKind.ItemsPage: return row.Kind == InventoryLogRowKind.Item;
                case EvidenceReadKind.GapsPage: return row.Kind == InventoryLogRowKind.Gap;
                case EvidenceReadKind.Job:
                case EvidenceReadKind.JobsPage: return row.Kind == InventoryLogRowKind.Job;
                case EvidenceReadKind.JobCleanup:
                case EvidenceReadKind.OpenCleanupPage: return row.Kind == InventoryLogRowKind.Cleanup;
                default: return false;
            }
        }

        private static bool SelectedLogicalRow(InventoryCursorQuery query, InventoryLogRow row)
        {
            if (query.Operation == InventoryReadOperation.Writer) return InventoryWriteKeys.Matches(query.WriteKey, row);
            if (query.Operation != InventoryReadOperation.Evidence) return true;
            switch (query.Selection.Kind)
            {
                case EvidenceReadKind.Item: return InventoryCensusRules.SameItem(query.Selection.Item, row.Item.Item);
                case EvidenceReadKind.Job: return InventoryCensusRules.SameJob(query.Selection.Job, row.Job.Job);
                case EvidenceReadKind.JobCleanup: return row.Cleanup.Kind == CleanupKind.EncoderScratch &&
                    InventoryCensusRules.SameJob(query.Selection.Job, row.Cleanup.Job);
                case EvidenceReadKind.OpenCleanupPage: return !row.Cleanup.Done;
                case EvidenceReadKind.ProducersPage: return query.ExactProducer == null ||
                    InventoryCensusRules.SameProducer(query.ExactProducer, row.Producer.Producer);
                default: return true;
            }
        }
    }
}
