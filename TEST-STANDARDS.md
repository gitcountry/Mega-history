# Mega test-rewrite standards

Test and helper comments follow the single role-based header and symbol rule in [CONVENTIONS.md](CONVENTIONS.md#source-comments-specification-and-rationale). The header describes actual scope and necessary technique; a throwing owed Fact is intent, never coverage. No second test-specific comment catalogue applies.

Standards derived from the October21 source-backed review and later rehearsals, reconciled with the current marker and SDK route. They are not executed coverage. The assignment defines the permitted work. Use ordinary source/review/run evidence, with no compulsory per-test checklist, sidecar ledger, new framework or scheduler.

## S1. Scope and names must describe the actual claim

A test's named subject is exercised, its distinguishing condition is established, and its assertions observe the named outcome. Product tests may arrange persisted input through public box factories; their named subject still runs through the shipping entry. They never import another test assembly's setup or reach unit factories. Expected results come from approved requirements, current Contracts and independently justified regression knowledge; the subject's own algorithm cannot calculate its decisive expected answer. Setup may use production Data constructors and returned identities to arrange values. Incidental implementation counts/layout are not acceptance criteria unless themselves promised invariants.

Use the existing owner-first grammar: mirrored production Domain/Box/Unit, caller-owned Pair, stable CooperationGuarantees and ProductGoals, named ProviderAssumptions and specific-purpose TestFacilities. Assertion markers and their bars are:

| Marker | Evidence required |
|---|---|
| `Assertion.Unit` | Actual responsibility/component or native adapter; controlled collaborators as needed; relevant real observation for its native-effect claims. |
| `Assertion.Box` | Assembled box through its public offered surface or public Data invariant; no private-unit access from the assertion. |
| `Assertion.Pair` | Actual used caller-to-provider Contract relationship, both principal participants real, and an asserted cooperation property. |
| `Assertion.Cooperation` | Named invariant across the necessary real owners through public surfaces. |
| `Assertion.Product` | Operational goal through a shipping entry and relevant shipped implementations/effects. An honest early refusal need not start Chrome. |
| `Assertion.Assumption` | Actual external provider behavior on which Mega relies, with no Mega production on the tested path. |
| `Assertion.Tool` | The named checker/launcher/helper, with valid positives and refusal for the intended reason. |

Method names follow Subject_ObservableOutcome[_WhenDistinguishingCondition]. The real arrangement determines the scope; a filename grants neither access nor proof. Fake Busy does not establish a competing process; channel loss is not process death; pending acceptance is not encoding overlap; recovery completion alone is not browser-effect non-replay. GIGA, kill, stress, property testing and mutation are techniques/arrangements, not extra scopes.

## S2. Required observations must discriminate real failures

The suite must cover the behavior required by its promises, including the relevant failure, limit, timing, interleaving and recovery cases. These are case-selection prompts, not a fixed matrix to fill for every suite or every test. No count, line-coverage score, mutation percentage, name or AI consensus establishes completeness.

Establish important fault/contender entry points positively; an unused configured fake proves nothing. Where absence is inferred through a probe, independently establish that the probe can detect the prohibited effect and had an opportunity to observe it. Reuse that calibration at the probe/mechanism level rather than adding a separate positive test for every Assert.False/Null. An inherited-handle probe needs a known-inheriting control; child readiness alone only proves the child reached readiness.

For a kill claim, identify the exact target, establish the intended boundary, observe its death and assert the promised aftermath. Record the actual composition: a killed test-built runtime with fake video components remains useful controlled evidence but cannot be relabeled as shipped-runtime/real-encoder proof. Keep valid controlled cases and add the required shipping-path evidence; do not waive the product obligation. The same principle applies to real OS, durability, provider and next-test-release claims. REQ-017 needs the real next test to start under the required pending-work conditions, not just a Released return.

Use targeted faults or mutants to show important assertions detect plausible defects. Do not impose a per-case mutation quota, universal score threshold or resolve-every-mutant ritual. Distinguish compile-invalid, unmeasured/tool-failed, survived, uncovered and killed observations. A setup failure, unexpected exception, timeout, skipped prerequisite or owed body cannot satisfy the behavioral claim.

## S3. Share mechanisms; keep authority and scenario knowledge local

Keep helpers with the narrowest arrangement whose knowledge/lifetime they own. Setup constructs and owns live arrangements/resources and cleanup; it may validate preconditions while the assertion retains the decisive oracle. Substitute controls one coherent collaborator protocol. TestData supplies closed values/corpora; its builder disposes transient resources before returning. Shared corpora keep one canonical owner; consumers include them as content, never as compiled test source. Behaviorful collections are substitutes, not inert data.

Extract a facility for actual multiple consumers and one precise common mechanism, using existing libraries first (for example TimeProvider/FakeTimeProvider, with only the thin fault behavior needed). Share code and immutable assets; isolate mutable instances. No omnibus fixture, unrelated fake protocols, foreign private fixtures or reusable assertion classes. An assertion class is not another class's helper API, within or across assemblies; a class may use its own helpers. A little scenario-specific duplication can be cheaper than a configurable shared framework.

The current guard allows neutral TestFacilities with no Mega production/other-test dependencies. A Box test may consume its own box's narrow Unit setup exports of public box Contracts/Data/closed values; a Unit test cannot import another Unit test assembly and owns its own neighbor substitutes. Public-neighbor substitutes belong to their consumers. Multi-box composition belongs with the CooperationGuarantees or ProductGoals arrangement that needs it. Newly authored public-format corpora may be shared as inert content without importing another test assembly or private fixture. Earlier corpora are research only under the clean-rewrite decision. A product-aware typed builder needing cross-box reuse is a concrete design question only if real consumers establish the need; no extra identity/package is introduced pre-emptively.

Declare the actual resource lifetime: test, arrangement or run. Immutable compiled probe artifacts or read-only corpora can be prepared once and reused within that lifetime, then cleaned up by their owner after all consumers finish. Do not delete a shared artifact in one consumer's teardown. Retained diagnostic evidence stays explicitly owned and bounded; it is different from leaked live work.

## S4. Isolate mutable resources before claiming parallel safety

Each live arrangement owns its run/execution identities, mutable roots, endpoints, browser state and exact process identities. Logs, scratch/build outputs and results cannot overwrite another run. Share an expensive server/resource only with demonstrated state partition/reset and lifetime semantics. Shared implementation is not permission for shared mutable global fixtures.

Prefer explicit child launch environments. Necessary process-wide environment/current-directory mutations belong in an owned isolated process or a specifically justified exclusive scope; restoration in finally does not prevent concurrent capture. Never kill by process name or delete beyond owned roots. Use atomic endpoint binding where supported or existing admission for a named fixed range. Probe-then-close is not reservation. Reported bounded setup-acquisition retries before subject execution are allowed; failed product assertions are never retried green.

Runner-level parallelism, separate test-host concurrency and product concurrency inside a scenario are distinct. Collection names do not reserve machine-wide resources. A multi-run product case deliberately shares the resource under proof while remaining isolated from unrelated cases. Concurrent5's positive pending-overlap observation does not establish simultaneous encodes or general test independence.

## S5. Control logical time and contain real effects

Use injected time and controlled callback/interleaving delivery for logical timing; include delayed/undelivered callbacks where relevant. Do not rely on arbitrary sleeps or a fast host to establish a transition. Bounded polling of an actual external condition is legitimate; the observed condition is the evidence. A fake's lock must not serialize away the interleaving being tested. A 500 ms opportunity for contention is not sufficient proof of exclusion. Scope a scripted time or cancellation stimulus to the call it is meant for, and reset it before a follow-up call so that call has its own deliberate arrangement.

Real provider/OS/return-bound obligations keep their relevant real observations. Controlled time cannot replace them. Every injected hold/wait has a bounded failure path and releases even if setup/assertions fail. Setup or assertion failure never skips owned live-resource cleanup. Preserve the primary and cleanup errors, and retain available case-owned diagnostic inputs/results with their exact paths. Release/drain first and assert afterward, or explicitly combine cleanup failures. Retention does not claim missing or intentionally destroyed evidence can be reconstructed; the run owner removes retained data after diagnosis/review. A blanket syntax ban on every assertion in finally is unnecessary if errors are safely combined.

A framework timeout reports a timeout; it does not establish that the work stopped. A CancellationToken, finally block or timed Join does not prove an earlier uninterruptible native drain is bounded. Contain such work in an owned test process with an independent watchdog/cleanup boundary; never leave mutating work behind and report clean completion. Confirm cleanup or report it incomplete. Respect disclosed platform limits; tests do not invent stricter product promises or replace uncertain results with success.

Verify the exact runner's capabilities. The installed xUnit 2.9.2 documents Fact.Timeout as unsupported with parallelization enabled. Do not apply it everywhere and disable all parallelism to compensate. Use supported scoped bounds, bounded held operations and outer process watchdogs where needed. The SDK acceptance route executes ordinary Facts with exact identity and failure controls. Theory/custom discovery remains unsupported and fails closed; no extra discovery capability follows from a passing Fact scope.

## S6. Bound heavy work and validate economically

Independent correctness cases should tolerate ordinary competing host work. Serialize only a named genuinely shared resource or controlled physical measurement, with the narrowest justified scope. A load-only red remains unexplained until its cause is established; neither retrying green nor unnamed serialization resolves it. Use controlled interval inputs for admission-policy tests and separate real measurement/use-path evidence. An actual physical measurement may need controlled conditions; the whole suite need not demand a quiet machine.

Use existing runner/CI/launcher controls or small native resource exclusion, not a new scheduler. Resource acquisition/startup waits must also be bounded/cancellable or remain visibly queued outside an active test host. Checking a process list is diagnostic, not an atomic reservation. Do not stop another worker's campaign. Bound heavy mutation/media/stress concurrency from measured capacity; no claimed optimal worker count from design alone. Separate scratch/build outputs are necessary but do not guarantee enough host capacity.

Preserve an earlier full campaign's promised behavioral coverage in newly authored cases and aggregates; use the earlier campaign as research, not imported executable scripts. Cases remain individually selectable where feasible. Run focused cases for changed owners, required real OS cases at acceptance, integration when the connected path exists, affected GIGA/crash cases when the relevant path changes, and broad release campaigns on meaningful candidates. No full-world campaign after every small edit, no deferring locally deterministic faults to handover. This retains the earlier agreed cadence's intent without adopting superseded E/S milestone names.

After implementation is authorized, falsify proposed independence on representative risk-bearing arrangements: overlap instances with distinct resources, perturb start order, induce one setup/assertion failure while another completes, and observe outcomes and cleanup under normal competing work. Check product concurrency separately. Expand those checks when findings justify it; no mandatory exhaustive synthetic-load/order matrix or benchmark for every test.

Reuse evidence only with a valid binding to source/dependencies, relevant composition, tool/environment and actual invocation/results/artifacts. Changed wiring/native paths require current proof. Static reference queries are incomplete selectors: use conservative owner/dependency selection where reach is unknown. Derive linkage from source/build inputs; no Subject framework or permanent mapping ledger. Owed nameof links are intent only, explicit references are static associations, and neither is execution/coverage.

Rebuild coupled test implementations to the new boundaries; retain approved cases, independent expectations, defect knowledge and suitable corpora/utilities. Explain retired obsolete mechanisms in the migration work's existing report. Do not restore removed product features or preserve private layout just to save an old fixture, and do not duplicate assertions merely to populate a scope.

## Enforcement responsibilities

| Mechanism | Responsibility and limit |
|---|---|
| Compiler/projects and existing Roslyn guard | Visibility, source/project/scope identity, allowed references/construction, narrow exports, no assertion reuse, resolved symbol links, shared runtime/native declarations and exact reviewed analyzer inputs. Test watchdog clocks remain usable. Cannot establish arbitrary semantic behavior. |
| Build | Exact membership, inert specimens, attached unsuppressed checks. A compile is not a test run. |
| Runner/Setup/owned process | Actual execution, bounds, observations, resource lifetimes and cleanup using supported runner semantics. |
| Existing run admission | Named cross-host resource exclusions, bounded acquisition and capacity. Runner-local controls cannot do this alone. |
| AI review and targeted runtime challenges | Claim/name/oracle agreement, composition honesty, helper coherence, missing cases and observed parallel independence. No complete-coverage claim from review alone. |

No new analyzer is required to adopt these standards. Additional machine checks need a concrete valuable misuse, narrow scope, valid positive/negative controls and a check that existing tooling is insufficient. Prefer resolved symbols for semantic API checks and simple build checks for paths/membership. No general correctness prover, effect framework or per-test metadata DSL.

## Governing sources and limits

[CONVENTIONS.md](CONVENTIONS.md) owns the current marker/placement grammar; [CHECKS.md](CHECKS.md) states the actual fences and limits; [PRODUCT.md](PRODUCT.md) and the reached contracts own behavior. [BUILD-PLAYBOOK.md](BUILD-PLAYBOOK.md) and [the command route](DevelopmentPractice/COMMAND-ROUTE.md) say when and how to collect the due proof. Source/build facts navigate the code; no second maintained structural or test mapping is introduced.

The October21 design and later small state/native/provider rehearsals are research outside this repository, not full behavioral/GIGA/parallel independence or shipping proof. Fresh receipts must identify their actual source/composition/selection/cleanup. Current owed bodies and future named cases remain owed, and this standards document cannot make them pass.
Native declarations/bridge mechanics live in the Setup that owns the actual resource and cleanup, or a neutral Facility's Setup when it has real multiple consumers. Assertions and Substitutes do not acquire that authority merely by being test files. A local OS fixture is not moved to shared infrastructure solely for the checker. A child that runs a Mega subject uses a normal compiled entry in its checked test arrangement; generated script text is not a second unchecked implementation or reflective loader of the subject. A simple external-process stimulus may remain a script, with its actual launch, observations and cleanup proved by the owning fixture.
