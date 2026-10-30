# receiving-v1 derivation

`receiving-v1.json` is the one named, versioned launch profile used by the course, staged Prove, the product tests and the receiving laptop. Every launch records the profile by name and SHA-256.

**Status of the values.**
- Each value is derived from (a) the PRODUCT.md Bounds envelope and (b) the source charge formula that consumes it.
- A value marked **PENDING** rests on an unmeasured quantity. It was chosen from a stated anchor, never tuned so that a particular course fits.
- `managed-review-small-v1.json` remains lane I's fixture profile and is unchanged.

**Classes.**
- **Host**: a host capacity, i.e. memory, concurrency or time the host grants.
- **Fixed**: a fixed implementation size (page, window, scratch, quantum, buffer, lease, row ceiling).
- **Derived**: a reservation computed from other settings.

Classification here does not change code. Turning a Fixed value into a source constant is a later owner decision.

## Notation

**Variables.**

| Symbol | Meaning | Value |
|---|---|---|
| H | `ER_RETAINED_BYTES_PER_SCAN` | 16,777,216 |
| E | `EI_STATE_BYTES_PER_READ` | 50,331,648 |
| P | `SRB_STATE_BYTES_PER_READ` | 8,388,608 |
| G | max(H, E, P) | E |
| n | `REVIEW_PAGE_ITEMS` | 20 |
| B | `HistoryFormat.ProvisionalCommitBytes` | 4,194,304 |
| C | chunk payload | 262,144 |
| h | chunk header | 96 |
| IDs | identifier and root lengths, assumed ≤ 260 characters (MAX_PATH) | PENDING |

**Source paths.** All are under `ProductionRealization/`.

| Key | File |
|---|---|
| HML | `TestExecution/Maintains_ExecutionRecord/Commits_ExecutionHistory/Value.Data___HistoryMemoryLimits.cs` |
| HF | `…/Commits_ExecutionHistory/Component.Computation___HistoryFormat.cs` |
| HC | `…/Commits_ExecutionHistory/Component.Protocol___HistoryCommitter.cs` |
| HRH | `…/Commits_ExecutionHistory/Component.State___HistoryReadHolds.cs` |
| HDS | `…/Commits_ExecutionHistory/Component.State___HistoryDecisionState.cs` |
| HP | `…/Commits_ExecutionHistory/Component.Computation___HistoryProbe.cs` |
| UC | `…/Commits_ExecutionHistory/Component.State___UnsettledCommits.cs` |
| CS | `TestExecution/Maintains_ExecutionRecord/ActivatesAndIndexes_Executions/Component.Mechanism___CatalogStore.cs` |
| CRM | `…/ActivatesAndIndexes_Executions/Component.Computation___CatalogReadMemory.cs` |
| AC | `…/ActivatesAndIndexes_Executions/Component.Protocol___ActivationCatalog.cs` |
| RCE | `TestExecution/Runs_RuntimeCommands/Component.Entry___RuntimeCommandEntry.cs` |
| ORE | `TestExecution/Runs_RuntimeCommands/Component.Entry___OfflineReviewEntry.cs` |
| ROUT | `TestExecution/Runs_RuntimeCommands/Component.Mechanism___ReviewOutput.cs` |
| RHC | `TestExecution/Runs_RuntimeCommands/Wiring.Composition___RuntimeHostComposition.cs` |
| EIM | `TestExecutionEvidence/Maintains_EvidenceInventory/Commits_InventoryRecord/Component.State___InventoryReadMemory.cs` |
| EIC | `…/Commits_InventoryRecord/Component.Computation___InventoryReadMemory.cs` |
| Fold | `…/Commits_InventoryRecord/Component.State___InventoryCensusFold.cs` |
| Proj | `…/Commits_InventoryRecord/Component.State___InventoryPayloadProjection.cs` |
| RR | `…/Commits_InventoryRecord/Component.Protocol___InventoryRowReads.cs` |
| Scan | `…/Commits_InventoryRecord/Component.Mechanism___InventoryRowScanning.cs` |
| VSC | `TestExecutionReview/Publishes_SealedReviewBundles/Copies_SealedSource/Component.Protocol___VerifiedSourceCopy.cs` |
| Stg | `…/Copies_SealedSource/Component.Mechanism___PublicationStaging.cs` |
| PRA | `…/Copies_SealedSource/Component.Mechanism___PublicationReadAdmission.cs` |
| PRd | `…/Copies_SealedSource/Component.Mechanism___PublicationReads.cs` |
| PVW | `…/Copies_SealedSource/Component.Mechanism___PublicationValueWindow.cs` |
| Slot | `TestExecutionEvidence/Encodes_EvidenceVideos/Encodes_AcceptedJobFrames/Component.State___EncodeJobSlot.cs` |
| EMC | `…/Encodes_AcceptedJobFrames/Component.Computation___EncodeMemoryCharge.cs` |
| DL | `TestExecution/Settles_ExecutionObligations/Dispatches_OwedWork/Component.Lifetime___DispatchLoop.cs` |
| ED | `TestExecutionReview/Serves_ReviewReads/Locates_Executions/Component.Protocol___ExecutionDiscovery.cs` |
| RO | `TestExecutionReview/Serves_ReviewReads/Derives_ExecutionReadiness/Component.Protocol___ReadinessObservation.cs` |
| RRt | `TestExecutionReview/Serves_ReviewReads/Reads_ReviewSlices/Component.Protocol___ReviewRetrieval.cs` |
| RSEL | `…/Reads_ReviewSlices/Component.Protocol___ReviewSelection.cs` |
| BFW | `TestExecutionReview/Serves_ReviewReads/Waits_ForFinalReadiness/Component.Protocol___BoundedFinalWait.cs` |

**How the formulas were checked.** Three read-only helper audits supplied the source formulas. Lane O re-derived these against source:
- **ER:** HML:24 and the chunk constants HF:40-41.
- **EI/SRB:** Stg:46-51, reproducing the fixture's 86,491,872 exactly, and EIC PayloadFits.
- **Review:** ED:46-55 Fits and RO PendingRoom.

## Execution record (ER)

| Setting | Value | Class | Derivation: (a) envelope, (b) source formula | Status |
|---|---|---|---|---|
| ER_ENCODED_REVISION_BYTES | 4,195,840 | Fixed (format) | (b) Readers and the writer's reload must read back any committed revision. The writer admits bodies ≤ B (HC:995, HF:43-45), framed in 16 chunks: B + 16h. Too small leaves committed revisions unreadable (HC:619, 862-867). | derived; B is "provisional" in source |
| ER_DECODED_REVISION_BYTES | 67,110,912 | Fixed (codec) | (b) Decode charge: texts cost 64 + 4L, arrays 64 + 16c (HF:303-304, 647, 680). The upper ratio is 16×, giving 16B + 2048. | PENDING: measure the real decoded/encoded ratio; this is the dominant term of both scratch pools |
| ER_COMPACT_COMMAND_CAPACITY | 10,000 | Fixed (table) | (a) 10,000 commands per execution. (b) One pass when Nc ≥ N, otherwise ceil(N/Nc) full-history passes (HDS:134-137, HC:525-534). Costs 512·Nc of H (HML:24). | derived |
| ER_RETAINED_BYTES_PER_SCAN (H) | 16,777,216 | Host, with a source floor | (b) H ≥ 4096 + 512·Nc + E_er = 9,319,936 (HML:24). The remaining 7,457,280 covers request BR + probe (HP:26-36), 512·PAGE_ITEMS (HDS:176), retained header/candidate/page values (HDS:119, 289) and Proof. Also covers the catalog at W = 20: 6,603,310 + 14r (CRM:39-55, AC:144-154). | PENDING: retained decoded header/command sizes |
| ER_MAX_SCANS | 8 | Host | (b) Number of concurrent ER read cursors (HC:75-80, 356-363). The source names 8 reader kinds that can hold a cursor: lifecycle, authored lines, handoff, reconciliation, encoder, inventory history, review readiness/slices, catalog activation (AC:180). | PENDING: per-mode concurrency census |
| ER_RETAINED_BYTES_TOTAL | 134,217,728 | Host | (b) 8·H, so all 8 scans fit at once. Must be ≥ H + 4096(S−1) (HRH:17, 37, 45), and S ≤ T/4096 (HML:25). | derived |
| ER_SCAN_LIFETIME_MS | 90,000 | Host (time) | (a) Longest product operation cut: 90 s (PRODUCT.md operation timeout 100 ms–90 s). The dispatch cut is 30 s (DL:39). (b) A cursor is never renewed (HRH:31, 59, 87). | PENDING: full-history scan duration |
| ER_PAGE_ITEMS | 1 | Fixed (page) | (b) Any value ≥ 1 is correct; it only trades 512·PI of H for fewer calls (HDS:176-177). Review requests 1 item. Kept at the inspected value. | performance unmeasured |
| ER_PAGE_BYTES | 12,582,912 | Fixed (page) | (b) Summary and the largest single row must fit, otherwise PageBudget (HC:543-607). A row is < B, and Summary (activation + terminal + closure) is < 3B. The page bound allocates nothing. | derived from B |
| ER_WORK_BYTES | 262,240 | Fixed (quantum) | (b) At least one whole chunk frame C + h, otherwise WorkBudget (HC:468-475, store reads one frame). | derived |
| ER_WORK_REVISIONS | 16 | Fixed (quantum) | (b) Any value ≥ 1 is correct; it is checked before decode (HC:468). Kept at the inspected value. | performance unmeasured |
| ER_MAX_UNSETTLED_BINDINGS (U) | 5 | Host | (a) About 5 isolated runners. (b) Must be ≥ the number of bindings one process writes at once, i.e. ≥ DISPATCH_ACTIVE_BINDING_CAPACITY (UC:23, HC:1007, RHC:216-220). | derived; that relation is not enforced in code |
| ER_MAX_UNSETTLED_BYTES | 83,616 | Host | (b) 4096 + U·Proof (UC:16, 23), where Proof = 5,504 + 8·(5 IDs × 260) = 15,904 (HP:23-24). | PENDING: identifier lengths |
| ER_READ_SCRATCH_BYTES | 641,914,368 | Host (pool) | (b) Each read call takes DS = D + 3E_er + 2(C+h) + 16,384 = 80,239,296 (HML:33-34, HC:367-370). Here k = MAX_SCANS = 8, giving 8·DS. | PENDING: D ratio and concurrency |
| ER_WRITER_SCRATCH_BYTES | 485,082,560 | Host (pool) | (b) 4096U + c·(DS + H − 4096) with c = U = 5 (HML:17-18, 29; HC:749-756, 819). | PENDING: D ratio |
| ER_CATALOG_WINDOW_ITEMS (W) | 20 | Fixed (window) | (a) 20-item lookup page. (b) K = min(request, W) (CS:55-96); needs H ≥ 6,603,310 + 14r. | derived |

## Evidence inventory (EI)

| Setting | Value | Class | Derivation | Status |
|---|---|---|---|---|
| EI_STATE_BYTES_PER_READ (E) | 50,331,648 | Host | Two requirements:<br>(1) **Payload law (product extraction).** Requires length ≤ (E − control − 64)/2 at length 23,592,960, so E ≥ 47,185,984 + control (EIC PayloadFits). E leaves 3,145,664 for control.<br>(2) **Fold cliff (E1 §1, §7).** Fold ≈ 4,096 × 7.5 KB = 30.7 MB, plus job rows 3,232 × ~1.4 KB = 4.6 MB (the IdentityRow Job kind, which the E1 estimate omitted), plus projection 4,096 × 672 B = 2.75 MB (Proj:123-130). Central total 38.1 MB; with +30% on the fold, 47.3 MB (Fold:74-75, 114-120; RR:142-152). | **PENDING: E1 measurement.** E1's ~34 MiB forecast is below requirement (1) alone |
| EI_MAX_READS | 4 | Host | (b) One publication copy holds 2 at once (VSC:194-238). The dispatch summary holds 1 (DL:325-358). The encoder holds 1. | PENDING: concurrency census |
| EI_STATE_BYTES_TOTAL | 201,328,896 | Host | (b) MaxReads·E + 256 + 512·MaxReads (EIM:40-44). | derived |
| EI_DECODED_ROW_BYTES | 23,593,376 | Fixed (row ceiling) | (a) A 23,592,960-byte extraction page. (b) Payload length ≤ D − (256 + Text(sha)) = D − 416 (EIC PayloadFits; Text = 32 + 2·64). Must be ≥ H (RCE:312) and ≤ E (Slot:40-41). It also covers a JPEG of 196,608 + 416 and a 404-frame job row of about 0.56 MB (Scan:305-307). | derived |
| EI_READ_LIFETIME_MS | 1,200,000 | Fixed (lease) | (a) Anchored to the product maximum execution length of 20 minutes. (b) One Entries cursor must outlive the whole copy walk (VSC:194-235); expiry stops publication (VSC:184). E1 forecasts 1,090 s for that walk at 4,096 frames on the current body. | **PENDING: measurement**; an abandoned cursor holds a slot and E until expiry |
| EI_PAGE_ITEMS | 1 | Fixed (page) | (b) Cursor pages hold one row regardless of this value (RR:369-383). | derived |
| EI_PAGE_BYTES | 524,800 | Fixed (page) | (a) The largest framed durable record is 524,800 bytes. (b) A row larger than the page is PageBudget (RR:379-381). min(page, 196,608) ≤ D − 416 holds. | PENDING: exact maximum encoded command row (see open question 1) |
| EI_WORK_BYTES | 1,574,400 | Fixed (quantum) | (b) A scalar needs ≤ 3× its encoded size per call (Scan:299-322): 3 × 524,800. It is also ReadStanding's SRB work budget (VSC:101), which needs ≥ 524,800. | PENDING: UTF-16 scalar sizes |

## Sealed review bundles (SRB), encoder, dispatch

| Setting | Value | Class | Derivation | Status |
|---|---|---|---|---|
| SRB_DECODED_ROW_BYTES (Dp) | 1,048,576 | Fixed (row ceiling) | (a) Covers a SealedJob of about 0.56 MB at 404 frames and a 524,800-byte record. (b) Dp ≤ P − (16,384 + 16·root) (PRA:62-63); the value window (PVW:71-83). | PENDING: decoded charge of the largest atom |
| SRB_STATE_BYTES_PER_READ (P) | 8,388,608 | Host | (b) Floor 16,384 + 16·46 + 8,192 + 3·Dp + raw atom 524,800 = 3,695,840 (PRA:60-67, PVW:20-33, PRd:125-126). The remaining ~4.5 MiB covers selector, header and selected review rows. P is also the review's PublicationTransferBytes (RHC:228-229). | PENDING: selected-row term |
| SRB_MAX_READS | 2 | Host | (b) Dispatch read plus ReadStanding (DL:361-383, VSC:93-126). The review CLI runs in its own process. | derived |
| SRB_STATE_BYTES_TOTAL | 16,777,216 | Host | (b) MaxReads·P (PRA:61, 135-148). | derived |
| SRB_READ_LIFETIME_MS | 1,200,000 | Fixed (lease) | (a) Same anchor as the EI lease. (b) Covers a whole multi-call foundation read; expiry is StaleContinuation (PRd:172). | **PENDING: measurement** |
| SRB_WORK_BYTES | 524,800 | Fixed (quantum) | (b) ≥ max(326 index line, largest encoded atom) (PRd:263-264, PVW:27-30). | PENDING with record size |
| SRB_MAX_ACTIVE_PUBLICATIONS | 1 | Host | (b) Reconciliation is the single caller (ActiveBindings.cs:8; Stg:54-57). | derived |
| SRB_PUBLICATION_RESIDENT_BYTES | 253,216,480 | Derived | (b) fixed + 5E + 2·EI_PAGE_BYTES (Stg:46-51). fixed = 16·2048 + 5·81,920 + 65,536 + 16·46 = 508,640. | derived |
| SRB_TOTAL_PUBLICATION_RESIDENT_BYTES | 253,216,480 | Derived | (b) MAX_ACTIVE × per-publication value (Stg:26, 55). | derived |
| SRB_MAX_TIMELINE_RUN_ROWS | 16 | Fixed (run buffer) | (b) Any value ≥ 1 is correct; it costs 2,048 per row (VSC:164-166). Kept at the inspected value. | performance unmeasured |
| ENCODER_NATIVE_RESERVE_BYTES | 33,554,432 | Host | (b) Opaque H.264 session memory at 960×600. Source calls it "a deployment assumption to measure" (EncoderMemoryProfile.cs:1). Kept at the inspected value. | **PENDING: measurement** |
| ENCODER_CHARGED_BYTES_TOTAL | 201,326,592 | Host | (a) One job holds ≤ 404 frames (one window). (b) readFloor = 16,384 + 2H + 2E = 134,234,112 (EMC:67-68). Add 2·Plan 5,410,712, compose 9,033,216, Decode 2,172,064, Input ≈ 585 K, KeyPeak/fixed ≈ 24 K and NR (EMC:84-117, Slot:47-51). Total ≈ 185.0 MB plus custody for up to 8 owed jobs (≈ 0.6 MB each). | PENDING: the Input and KeyPeak terms are estimates |
| DISPATCH_WINDOW_ITEMS | 2 | Fixed (window) | (b) Any value ≥ 1 is correct. The effective window is min(value, W) (CS:55, DL:73). Kept at the inspected value. | performance unmeasured |
| DISPATCH_ACTIVE_BINDING_CAPACITY | 5 | Host | (a) About 5 isolated runners, i.e. executions holding routes at once (LaterWriterReconciliation.cs:147-153). | derived from the envelope |

## Review and output (review modes only)

| Setting | Value | Class | Derivation | Status |
|---|---|---|---|---|
| REVIEW_PAGE_ITEMS (n) | 20 | Fixed (page) | (a) A lookup page has at most 20 items, and the CLI accepts `--max-items 1..20` (ORE:129). (b) Locate refuses more than n (ED:49). | derived. **The fixture's 16 is below the envelope** |
| REVIEW_PAGE_BYTES | 23,592,960 | Fixed (page) | (a) Extraction of 120 × 196,608. (b) Evidence MaxBytes ≤ page (RRt:168). It is also ≥ 65,536 (AC:139) and ≥ the largest source row. | derived |
| REVIEW_SOURCE_QUANTUM_BYTES | 1,574,400 | Fixed (quantum) | (b) ≥ max(ER chunk 262,240; 3 × largest EI scalar; 326 SRB) (HC:474-475, Scan:299-322, PRd:263-264). | PENDING with record size |
| REVIEW_SOURCE_QUANTUM_REVISIONS | 16 | Fixed (quantum) | (b) Any value ≥ 1 is correct (HC:468). Kept at the inspected value. | performance unmeasured |
| REVIEW_MAX_CONCURRENT_PER_UNIT | 1 | Fixed | (b) The CLI performs one operation per process (ReviewReads `*Admission`). | derived |
| REVIEW_READINESS_BYTES (Rd) | 125,902,848 | Derived | (b) 8192 + H + 2E + P + pending room 65,536 (RO:238-251). The pending room admits J jobs at 16 + 224 + 2·(3 IDs) each, i.e. ≥ 36 jobs at 260-character IDs, versus 8 video windows. | derived |
| REVIEW_LOCATE_BYTES (L) | 2,534,844,928 | Derived | (b) 8192 + H + n·(Rd + 128) (ED:46-55). | derived |
| REVIEW_SLICE_BYTES (S) | 1,510,110,208 | Derived | (b) fixed 8192 + H + E + P + Rd + 6G = 503,398,400 (RRt:58-64), plus room 8192 + filter allowance 65,536 + r·(G + 256) with r = n = 20 (RSEL:22-24, 313-334). Room exceeds the evidence floor 2 × 23,592,960 (RRt:168). | derived; r = 20 so a 20-row request is honoured in one page |
| REVIEW_FINAL_WAIT_BYTES | 2,660,747,776 | Derived | (b) 8192 + H + Rd + N·(Rd + 128) with N = 20 bindings (BFW:70-79). | N = 20 is an owner choice (no CLI bound) |
| REVIEW_OUTPUT_SEGMENT_CHARACTERS | 1,024 | Fixed (buffer) | (b) Must be ≥ 3 (ROUT:48). Kept at the inspected value; F = 26,120. | performance unmeasured |
| REVIEW_OUTPUT_COPY_BUFFER_BYTES | 4,096 | Fixed (buffer) | (b) Must be ≥ 4 (ROUT:48). Kept at the inspected value. | performance unmeasured |
| REVIEW_OUTPUT_TRANSIENT_BYTES | 7,073,564,160 | Derived | (b) The caller term is max(L + 3S = 7,065,175,552, 4S, 2S evidence) (ORE:291-293, ROUT:60-109), plus F, path, document and formatter allowance of 8,388,608. | PENDING: no closed form for document/formatter; the 8 MiB inspected allowance is kept |
| OPERATOR_READ_TIMEOUT_MS | 10,000 | Host (time) | (b) One cut per review view (ORE:144-323); no source floor. Kept at the inspected value. | **PENDING: worst full scan on host**; at 4,096 frames the current body is forecast to exceed it |
| REPORT_WRITE_TIMEOUT_MS | 10,000 | Host (time) | (a) Must cover a 22.5 MiB CreateNew write (ORE:261, OPE:55). Kept at the inspected value. | PENDING |
| RETIRE_ATTEMPT_TIMEOUT_MS | 5,000 | Host (time) | (b) Per-attempt cut, retried every 1,000 ms (PX:25, 56-71). Liveness only. Kept at the inspected value. | PENDING |

## Open questions for owners

These are facts found during the derivation. Nothing here changes code.

1. **Record size: product versus code.** PRODUCT.md gives a framed record of 524,800 bytes, while the ER writer admits 4 MiB bodies (`ProvisionalCommitBytes`, "provisional until the producer bounds fix the shipping value").
   - ER readers here cover what the code admits (B).
   - EI and SRB rows are sized to the product's 524,800.
   - So a command between 524,800 and 4 MiB is committable, but not readable by inventory or publication. The owner should lower B to the product bound, or else these rows must rise.
2. **Relations that code does not check.** The profile meets each of these, but a launch violating one fails only at run time:
   - RS ≥ DS
   - WS ≥ 4096U + DS + H − 4096
   - UB ≥ 4096 + Proof
   - T ≥ H + 4096(S−1)
   - U ≥ dispatch capacity
   - DISPATCH_WINDOW ≤ W
   - EI_WORK ≥ the SRB work floor
3. **EI fold.** E is set by the product's 22.5 MiB extraction page before the fold matters. E1's measurement confirms or raises it. B2 (a compact fold) remains the code alternative.
4. **Measurements owed:**
   - the ER decode ratio;
   - retained header sizes;
   - identifier lengths;
   - the per-mode concurrency census;
   - scan and walk durations at 4,096 frames;
   - native encoder memory.
5. **Logical sizes.** The review reservations sum to about 7 GB logical. That is V2's P-N1/P-N2 coarseness (per-item Rd, S per supplement page) scaled by H/E/P and n = 20. These are logical comparisons, not allocations. Tightening them is a producer-seam decision.
