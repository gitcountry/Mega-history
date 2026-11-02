# Mega engineering basis and minimal sufficiency

Apply these established principles to actual responsibilities. CONVENTIONS owns the per-file header rule; this document holds shared rationale once. File headers state the local application and omitted unnecessary machinery, not copied essays. This is required design guidance, not a certificate that owed bodies or current source already conform.

## Common basis and review contract

**Best-known engineering.** Information hiding around a genuine responsibility/change boundary, received narrow interfaces, one owner of a mutable resource, bounded streaming, explicit failure/uncertainty, same-request idempotency where retry is permitted, and simple design for current requirements. Use existing BCL/OS/library facilities where they meet the actual contract. A pattern name is not permission for an extra layer.

**Why minimally sufficient.** Every part must name a PRODUCT obligation or a demonstrated necessary technical constraint. Compare it to the simplest plausible alternative. Retain the extra state/hop only when that alternative loses required behavior; name the omitted generalization. Runtime/maintenance cost is measured where material, otherwise explicitly unproved. Do not redefine the requirement or weaken a test to call the implementation minimal.

Each owner section has ONLY these two headings. Under them record concrete constraints, relevant primary source and verification, with paths/receipts in the existing change review rather than duplicated status history here. An inherited principle need not be repeated. An algorithm name, SOLID label, LOC reduction, passing compiler or prose assertion is not evidence of conformity.

Review the reached section before authoring; after a freeze trace actual caller→action→receiver, stored state, loops, boundaries and cleanup. The existing review receipt's owner/minimality item records **conforms / justified departure / gap**, one concrete source example and the applicable test/cost evidence or unproved limit. If a simpler route works, remove the machinery; don't rewrite this section to bless it. A changed constraint follows the existing consequential architecture/contract review, not an extra committee.

Machine checks enforce actual existing roles/references/capabilities and test execution/provenance. Add a small reusable check only for a concrete enforceable misuse existing checks miss. They cannot prove arbitrary semantic minimality; AI review and causal runtime controls supply that part. No 'best-art metadata' DSL, scoring system, per-file pattern checklist or new analyzer framework.

## Execution record — TestExecution/Keeps_ExecutionFacts (replaces old ER/authority/inventory persistence)

### Best-known engineering

Single-writer append with explicit durable acknowledgment; independent failure domains for Commands/Evidence; bounded sequential decoding; same typed key+payload convergence. Use BCL FileStream/FileShare/Flush and ordinary checksummed framing, not a database/platform. See [FileShare](https://learn.microsoft.com/en-us/dotnet/api/system.io.fileshare?view=netframework-4.8.1), [flush](https://learn.microsoft.com/en-us/dotnet/api/system.io.filestream.flush?view=netframework-4.8.1) and [idempotent request identity](https://aws.amazon.com/builders-library/making-retries-safe-with-idempotent-APIs/).

### Why this is minimally sufficient

REQ001/010/028/033/034 require durable identity/work, no replay and exclusion. Memory alone loses accepted work; one blocking evidence course can hold commands. Two ordinary append files share one framing implementation, one slot each. No catalog, epochs/grants, producer registry, generic projection or cumulative-count gate. Tests must discriminate absent flush, duplicate/conflicting retry, torn versus complete corruption, actual Busy/late native exit and healthy command progress under held Evidence I/O. Recovery/reader cost and metadata peak remain measured obligations.

## Foreground execution — Controls_LiveExecution and Connects_FitSharpToRuntime/Exposes_FitSharpFixture

### Best-known engineering

One command/outcome owner, explicit states and preconditions, authenticated typed channel, narrow effect boundary and one original budget. Keep policy decisions pure and protocol ordering at its owner. Modules hide actual decisions rather than mirror every processing step ([Parnas](https://prl.khoury.northeastern.edu/img/p-tr-1971.pdf)).

### Why this is minimally sufficient

REQ002/017/020/021/022/036/042 need ordered supported lines, correct terminal/continuation and lost-answer safety. Direct browser calls from a fixture lose isolation and durable issuance; an uncertain retry cannot safely repeat an action. Keep the existing endpoint/gate and native channel, remove grants/store adapters and unused wire fields. No new supervisor or generic workflow. Prove real next test with pending video, lost replies, terminal/refusal truth and exact cleanup; clean source alone is insufficient.

## Browser — BrowserAutomation/Operates_BrowserSessions

### Best-known engineering

Narrow adapter to the real provider, explicit custody of asynchronous tasks/operations and deterministic retirement of owned unmanaged resources ([Microsoft resource ownership](https://learn.microsoft.com/en-us/dotnet/standard/design-guidelines/dispose-pattern)). Provider observations and execution policy remain different owners.

### Why this is minimally sufficient

REQ004/023/030/036 need actual Chrome actions, waits/sessions, before-auth capture and no uncertain replay. A timed-out await does not end a native/provider activity. Keep required held-operation state and exact session loss/own-close distinctions; remove no ownership merely to reduce LOC. No speculative second browser abstraction, generic retry layer or extra observer route for diagnostics already returned in command observations. Real provider/late-stop tests earn the retained complexity.

## Native processes and resources — Controls_OwnedProcesses and Observes_HostMachine

### Best-known engineering

Explicit ownership, handle-based identity validation, OS containment and measured observations; use actual [Windows Job Objects](https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects). Dispose/Stop request and observed native exit are separate facts. Never infer ownership from executable name.

### Why this is minimally sufficient

REQ003/014/015/016/023 require safe cleanup, process-loss distinctions and resource evidence. PID alone may target a different process; containment alone does not establish every exit. Keep PID+birth, contained handles and real Join. Drop unreached Intervene/always-unsupported options after caller check. No host-monitoring service or guessed resource admission threshold. Prove reuse/loss/late native completion and missing sample truth; actual receiving resources and distortion still need measurement.

## Capture and settings — Collects_BrowserFramesAndResourceSamples and Resolves_EvidenceSettings

### Best-known engineering

Bounded producer/consumer work, explicit lifetime, prospective priority, frozen configuration snapshot and direct disk spooling; sharing immutable facts rather than copying payloads. Simplicity excludes unneeded future capability ([YAGNI](https://martinfowler.com/bliki/Yagni.html)).

### Why this is minimally sufficient

REQ027/028/035/045/047 need protected failure footage, required priority, durable promised windows and declared gaps. A rolling folder alone can evict promised bytes. Keep protection/retained bit/unique byte charge and one uncertain sample; remove producer/batch/submission platform and per-window copying/jobs. Existing timer only wakes the sampling owner; no callback teardown retry platform. Prove overlap partition, no retained eviction, uncertain protection, selective cleanup and healthy successor under held I/O. Measure flush pressure; don't add batching speculatively.

## Worker, recovery and finish — Settles_ExecutionObligations (replaces sealed-bundle store)

### Best-known engineering

Small explicit work states, idempotent convergence after process loss, exact resource tenure and staged verified publication. Existing kick plus bounded sweep gives discovery; it is not a new scheduler. Keep operations tied to exact identities ([retry semantics](https://aws.amazon.com/builders-library/making-retries-safe-with-idempotent-APIs/)); use same-volume no-replace moves with actual platform semantics ([MoveFileEx](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-movefileexw)).

### Why this is minimally sufficient

REQ010/017/028/043 need missed-kick discovery, pending work survival, exact recovery and verified final output. Kick-only can lose work when another worker is Busy; filename-only can publish invalid results. Keep sweep/exclusions and one active native tenure. Remove old store orchestration, repeated prefix scans, grants/pins/producer retirement/seal families and same-root bundle copies. No permanent supervisor or durable job tracker beyond the actual facts. Prove crash points, healthy job progress after transiently pending jobs, output verification before completion/deletion and derived-source integrity.

## Media — Encodes_EvidenceVideos and Qualifies_EvidenceBytes

### Best-known engineering

One actual native attempt owner; fail-closed artifact validation separate from transport identity; bounded file reads; reuse one small pure JPEG parser. A hash checks the bytes' identity, not whether the format is valid. Native handles follow actual [resource ownership](https://learn.microsoft.com/en-us/dotnet/standard/design-guidelines/dispose-pattern).

### Why this is minimally sufficient

REQ011/028 need usable profile-correct MP4, count/timing verification and exact qualified stills. Decode-back alone misses output profile/extra-track errors; structure alone misses unreadable samples/timing. Keep both properties and actual custody. Drop invented graph-memory admission, unused text qualifier and duplicate per-frame decode/segment walker; parser merging is optional, never a reason for losing a check. Prove real valid/bad bytes, actual resource failure versus definite corruption, a maximum legal job, output race/crash and native cleanup. OOM ambiguity stays visible.

## Investigation and runtime presentation — Serves_ReviewReads and Runs_RuntimeCommands

### Best-known engineering

Read-only source-bound views, separation of authoritative data from derived output, bounded streaming and direct rendering. A useful abstraction must reduce actual complexity rather than speculate about future readers ([YAGNI](https://martinfowler.com/bliki/Yagni.html)).

### Why this is minimally sufficient

REQ013/038/040 and Jenkins acceptance need exact test-name occurrence lookup, timeline, qualified payloads, HTTP/resource facts and offline results. Raw events alone are not command rows; loading whole histories or repeated per-row scans wastes memory/time. Keep a compact per-invocation metadata fold and bounded chosen payload page, direct qualified byte range and a verified output stage. Remove generic ItemUses/legacy ordering, measure twins, duplicated source render passes and publication stores. No query engine/dashboard/index service. Prove filters/unknown counts/continuation and exact fields, malformed/missing sources, no unqualified raw fallback, staged cleanup and ordinary human/fresh-AI investigation.

## Shared primitives, architecture checks and build/test/development tooling

### Best-known engineering

Shared vocabulary only for real common values, acyclic declared dependencies, compiler-enforced boundaries, deterministic builds and isolated test resources. Match test scope to the claim, with complete owned setup/teardown ([Google's test engineering](https://abseil.io/resources/swe-book/html/ch11.html)).

### Why this is minimally sufficient

The owner's clean architecture/test requirements need trustworthy names/roles/directions, untangled tests and honest results. Convention alone drifts; a universal checker cannot prove behavior. Keep existing shared Roslyn/build checks, exact execution/cleanup receipts and small neutral reused facilities. Drop retired-mechanism tests only after their behavior is mapped. No per-file registry, generic fixture framework, mandatory mutation quota or whole-machine serialization without a real conflict. Positive/negative guard controls, causal assertions and actual parallel overlap/cleanup must support claims. No framework is introduced just to enforce this document.

## Deleted groups

Enforces_SingleExecutionWriter, Maintains_ExecutionRecord old persistence, Maintains_EvidenceInventory and Publishes_SealedReviewBundles do not get new 'best art' wrappers to preserve them. Their required guarantees are assigned above. The direct330-reference/96-consumer cutover inventory is temporary change evidence, not a permanent ownership map.
