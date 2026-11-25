# Change, proof and review procedure

This is the change, proof and review procedure for this repository. Its [Commands](#commands) and [Review](#review) sections can be read on their own. [Contract.Behavior___Product.md](Contract.Behavior___Product.md) owns behavior; source contracts/Blueprint declarations and project references own structure; [Guide.Rules___SourceAndTests.md](Guide.Rules___SourceAndTests.md) and [Test design standards](#test-design-standards) each own their concern. [Guide.Orientation___Mega.md](Guide.Orientation___Mega.md#develop-mega) is the shared entry.

No private chat is required. If an assignment omits a consequential starting identity, requirement, input or permission, establish it from current sources or ask the lead while continuing independent allowed work. Product requirements, source rules and task state each have one owner. Research outside the repository, including earlier rehearsal code, informs a disputed point or a regression; it is never copied in or treated as a certificate.

## Roles and coherent increments

One overall lead owns requirements, ownership/authority/profile decisions, unfamiliar risky mechanisms, repeated defect classes, real joins/locality and final readiness. An assignment names its builders, its integration owner and its independent reviewers; it does not require a separate foreman or a fixed model family for any role. Ordinary work inside a settled scope advances through its author and a nonbuilder reviewer without an extra lead approval hop; a requirement, contract, owner, permission, profile or oracle change still goes to the lead before dependents rely on it. A coherent implementation/test freeze gets an independent non-builder review; cross-family review is used where valuable, not mechanically for every increment. An unsupported reset requires a deliberate entry lifetime decision, not an invented predecessor query. If a required change crosses an offered boundary or changes a promise, describe that design delta before hiding it in a caller or fixture.

One writer owns a responsibility's protocol/shared State in one source/output root. Another can build its pure decisions or a disjoint owner against settled contracts. API/shared-build/profile changes have one integration owner and are reviewed before consumers depend on them. A lead who wrote a mechanism does not become its sole reviewer. Model allocation follows demonstrated risk and review capacity; pure decision code can still carry high product risk.

Read the focused owner/contract/purpose and assigned promise/regression knowledge. Write a decisive test and its healthy progress where relevant, implement the smallest complete owner behavior, then run its focused guarded scope. An initial NotImplemented red only proves reach; important assertions should also detect a plausible wrong implementation or known defect. Freeze production and its tests/helpers together and review actual names, ownership, inputs, outcomes and evidence. Cleanup/dead code removal belongs to that increment; no later cosmetic sprint or fixed cleanup ritual.

Put the change under the responsibility that owns the invariant, not whichever caller already has the needed data. Carry a promised fact through its actual durable consumers, tracing every reached consumer's branch, retained resource and progress or exit course, in production and tests. Give resources an owner-driven exit after successful returns as well as failed setup; do not assume another call or Dispose will arrive, and keep operation work separate from the owned recording/cleanup that remains after its budget ends, without restarting an effect. Predict a private change's footprint, make it in isolated work and inspect that only its owner/own tests change while public assertions remain intact.

Use actual producer values and cuts when available; a convenient default or substitute that ignores a cut can hide the required failure. If the real producer is unimplemented, record the assumed input shape, including omitted/not-set values, and keep the join unproved. If the available inputs cannot establish a promised fact, preserve uncertainty and resolve the contract; do not make the fixture invent it.

[Review](#review) is the one review home. A READY handoff identifies exact source, author/nonbuilder IDs, actual review and proof limits. The formation input table and adoption/binding JSON carry a `review_basis` for each input: reviewed source, review path/hash/verdict/reviewer, author, any inspected delta range/hash/basis, open items and unproved joins. Verify these with the existing file-hash/Git checks before acceptance. Run `BuildVerification/Test-ReviewBasis.ps1 -Record <json> -Candidate <commit>` (record form in its header) and cite its pass line at adoption. It compares metadata with Git and file hashes only and does not read the artifact's verdict, so a person reads the artifact. Ids and base are self-declared, and nothing forces it to run, so this stays a manual integration step. Missing, stale-source or unresolved review basis holds that input and its dependents. Do not fabricate historical checklist use or invalidate a valid unchanged basis solely for a newer checklist hash. Artifact checks cannot prove semantic review quality; no second checklist or ledger is needed.

A narrow follow-up may use an accepted review plus recorded inspection of its exact source delta when it implements that review's named correction or is a nonsemantic comment/test/stub adjustment, and introduces no further contract, guarantee, owner, admission/refusal, budget, failure-policy or test-oracle change. Respect an explicit request for re-review. Other semantic deltas return to a nonbuilder, preferably the same reviewer. A lead's own new semantic design, implementation or merge resolution cannot be accepted solely on that lead's inspection. Resume reviewers for deltas; do not repeat whole reviews unnecessarily.

A second occurrence of a defect class prompts examination of the owning mechanism and a concrete reproducer, rather than another round of fitted guards. Resume the reviewer for narrow fixes; broaden review when ownership/mechanism/promise changes. A new hash alone does not require another whole-architecture ceremony. If the guard rejects an ordinary legitimate representation, capture a minimal positive/negative case and propose a narrow guard amendment separately; do not distort the code or suppress the check.

## Build/test order and claims

Use [the actual command route](#commands): API/support plus reached Unit/test/Composition closure for local work; whole graph at the meaningful structural checkpoint. Keep declarations usable before all collaborator bodies exist, but never substitute an owed principal and call the resulting join real.

Prove one thin shipping path through Fixture/Host, a Record-authorized Browser effect, the durable result, public review and real next-test release before expanding dependent slices. A private seed or a scripted writer does not establish that join.

Test from the narrowest genuine owner outward. Pure/unit tests establish local decisions and protocols; real-effects Unit tests establish native claims; Box tests assemble the actual box; Pair tests use the real caller and provider on a declared edge; Cooperation and Product tests establish their actual joined/shipping claim. GIGA, kills, faults, stress and mutation are techniques at those scopes, not new catch-all categories. Test access and static links do not establish coverage.

Choose cases from the actual guarantee, limits, identity/time/uncertainty, lifetime/interleavings and retained regression knowledge. Establish the distinguishing condition or fault entry point positively; a fake's configured response is insufficient if it was never reached. Preserve clear tests at their owner, local scripted protocols and neutral shared mechanics with independent mutable instances.

Run affected owner/helper/contract consumers and the due real joins, conservatively when reach is unknown. Do not run every previously accepted suite after every private edit, or force the first Unit to finish its Box's future owed cases. Intentional removed/replaced cases are reviewed against prior accepted identities and the guarantee, not accepted because discovery also shrank. Preserve refused prior comparisons and resolve their exact identity/intent deltas; a bare passing rerun is not a retained-regression claim.

Each owning freeze adjudicates its assigned earlier behavior cases before acceptance. Use legacy material to understand causal conditions and independent expected outcomes; write fresh production, assertions and product-aware setup for this architecture. Do not import legacy or earlier rehearsal implementation bodies, utilities, private fixture wiring or corpora under an assumed reuse exception. Retire cases tied solely to deleted internals with a reason. A routed filename is not a preservation receipt. If a cited donor is unavailable, report that before accepting a preservation claim. The integration owner closes cross-family leftovers before the donor tree is removed. Compatibility is what [the product contract](Contract.Behavior___Product.md) actually promises, not automatic support for every development-era format. Replace private wiring that imposes friction.

## Test design standards

Test and helper comments follow the single role-based header and symbol rule in [Guide.Rules___SourceAndTests.md](Guide.Rules___SourceAndTests.md#source-comments-specification-and-rationale). The header describes actual scope and necessary technique; a throwing owed Fact is intent, never coverage. No second test-specific comment catalogue applies.

The assignment defines scope. Use existing source, review and run evidence; no per-test checklist, sidecar ledger or new framework is required.

### S1. Scope and names must describe the actual claim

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

### S2. Required observations must discriminate real failures

The suite must cover the behavior required by its promises, including the relevant failure, limit, timing, interleaving and recovery cases. These are case-selection prompts, not a fixed matrix to fill for every suite or every test. No count, line-coverage score, mutation percentage, name or AI consensus establishes completeness.

Establish important fault/contender entry points positively; an unused configured fake proves nothing. Where absence is inferred through a probe, independently establish that the probe can detect the prohibited effect and had an opportunity to observe it. Reuse that calibration at the probe/mechanism level rather than adding a separate positive test for every Assert.False/Null. An inherited-handle probe needs a known-inheriting control; child readiness alone only proves the child reached readiness.

A progress claim must distinguish an always-refusing, always-unknown or permanently owed implementation.

For a kill claim, identify the exact target, establish the intended boundary, observe its death and assert the promised aftermath. Record the actual composition: a killed test-built runtime with fake video components remains useful controlled evidence but cannot be relabeled as shipped-runtime/real-encoder proof. Keep valid controlled cases and add the required shipping-path evidence; do not waive the product obligation. The same principle applies to real OS, durability, provider, queued-video, recovery and next-test-release claims. REQ-017 needs the real next test to start under the required pending-work conditions, not just a Released return.

Use targeted faults or mutants to show important assertions detect plausible defects. Do not impose a per-case mutation quota, universal score threshold or resolve-every-mutant ritual. Distinguish compile-invalid, unmeasured/tool-failed, survived, uncovered and killed observations. A setup failure, unexpected exception, timeout, skipped prerequisite or owed body cannot satisfy the behavioral claim.

### S3. Share mechanisms; keep authority and scenario knowledge local

Keep helpers with the narrowest arrangement whose knowledge/lifetime they own. Setup constructs and owns live arrangements/resources and cleanup; it may validate preconditions while the assertion retains the decisive oracle. Substitute controls one coherent collaborator protocol. TestData supplies closed values/corpora; its builder disposes transient resources before returning. Shared corpora keep one canonical owner; consumers include them as content, never as compiled test source. Behaviorful collections are substitutes, not inert data.

Extract a facility for actual multiple consumers and one precise common mechanism, using existing libraries first (for example TimeProvider/FakeTimeProvider, with only the thin fault behavior needed). Share code and immutable assets; isolate mutable instances. No omnibus fixture, unrelated fake protocols, foreign private fixtures or reusable assertion classes. An assertion class is not another class's helper API, within or across assemblies; a class may use its own helpers. A little scenario-specific duplication can be cheaper than a configurable shared framework.

The current guard allows neutral TestFacilities with no Mega production/other-test dependencies. A Box test may consume its own box's narrow Unit setup exports of public box Contracts/Data/closed values; a Unit test cannot import another Unit test assembly and owns its own neighbor substitutes. Public-neighbor substitutes belong to their consumers. Multi-box composition belongs with the CooperationGuarantees or ProductGoals arrangement that needs it. Newly authored public-format corpora may be shared as inert content without importing another test assembly or private fixture. A product-aware typed builder needing cross-box reuse is a concrete design question only if real consumers establish the need; no extra identity/package is introduced pre-emptively.

Declare the actual resource lifetime: test, arrangement or run. Immutable compiled probe artifacts or read-only corpora can be prepared once and reused within that lifetime, then cleaned up by their owner after all consumers finish. Do not delete a shared artifact in one consumer's teardown. Retained diagnostic evidence stays explicitly owned and bounded; it is different from leaked live work.

### S4. Isolate mutable resources before claiming parallel safety

Each live arrangement owns its run/execution identities, mutable roots, endpoints, browser state and exact process identities. Logs, scratch/build outputs and results cannot overwrite another run. Share an expensive server/resource only with demonstrated state partition/reset and lifetime semantics. Shared implementation is not permission for shared mutable global fixtures.

Prefer explicit child launch environments. Necessary process-wide environment/current-directory mutations belong in an owned isolated process or a specifically justified exclusive scope; restoration in finally does not prevent concurrent capture. Never kill by process name or delete beyond owned roots. Use atomic endpoint binding where supported or existing admission for a named fixed range. Probe-then-close is not reservation. Reported bounded setup-acquisition retries before subject execution are allowed; failed product assertions are never retried green.

Runner-level parallelism, separate test-host concurrency and product concurrency inside a scenario are distinct. Collection names do not reserve machine-wide resources. A multi-run product case deliberately shares the resource under proof while remaining isolated from unrelated cases. Concurrent5's positive pending-overlap observation does not establish simultaneous encodes or general test independence.

### S5. Control logical time and contain real effects

Use injected time and controlled callback/interleaving delivery for logical timing; include delayed/undelivered callbacks where relevant. Do not rely on arbitrary sleeps or a fast host to establish a transition. Bounded polling of an actual external condition is legitimate; the observed condition is the evidence. A fake's lock must not serialize away the interleaving being tested. A 500 ms opportunity for contention is not sufficient proof of exclusion. Scope a scripted time or cancellation stimulus to the call it is meant for, and reset it before a follow-up call so that call has its own deliberate arrangement.

Real provider/OS/return-bound obligations keep their relevant real observations. Controlled time cannot replace them. Every injected hold/wait has a bounded failure path and releases even if setup/assertions fail. Setup or assertion failure never skips owned live-resource cleanup. Preserve the primary and cleanup errors, and retain available case-owned diagnostic inputs/results with their exact paths. Release/drain first and assert afterward, or explicitly combine cleanup failures. Retention does not claim missing or intentionally destroyed evidence can be reconstructed; the run owner removes retained data after diagnosis/review. A blanket syntax ban on every assertion in finally is unnecessary if errors are safely combined.

A framework timeout reports a timeout; it does not establish that the work stopped. A CancellationToken, finally block or timed Join does not prove an earlier uninterruptible native drain is bounded. Contain such work in an owned test process with an independent watchdog/cleanup boundary; never leave mutating work behind and report clean completion. Confirm cleanup or report it incomplete. Respect disclosed platform limits; tests do not invent stricter product promises or replace uncertain results with success.

Verify the exact runner's capabilities. The installed xUnit 2.9.2 documents Fact.Timeout as unsupported with parallelization enabled. Do not apply it everywhere and disable all parallelism to compensate. Use supported scoped bounds, bounded held operations and outer process watchdogs where needed. The SDK acceptance route executes ordinary Facts with exact identity and failure controls. No extra discovery capability follows from a passing Fact scope.

### S6. Bound heavy work and validate economically

Independent correctness cases should tolerate ordinary competing host work. Serialize only a named genuinely shared resource or controlled physical measurement, with the narrowest justified scope. A load-only red remains unexplained until its cause is established; neither retrying green nor unnamed serialization resolves it. Use controlled interval inputs for admission-policy tests and separate real measurement/use-path evidence. An actual physical measurement may need controlled conditions; the whole suite need not demand a quiet machine.

Use existing runner/CI/launcher controls or small native resource exclusion, not a new scheduler. Resource acquisition/startup waits must also be bounded/cancellable or remain visibly queued outside an active test host. Checking a process list is diagnostic, not an atomic reservation. Do not stop another worker's campaign. Bound heavy mutation/media/stress concurrency from measured capacity; no claimed optimal worker count from design alone. Separate scratch/build outputs are necessary but do not guarantee enough host capacity.

Preserve an earlier full campaign's promised behavioral coverage in newly authored cases and aggregates; use the earlier campaign as research, not imported executable scripts. Cases remain individually selectable where feasible. Run focused cases for changed owners, required real OS cases at acceptance, integration when the connected path exists, affected GIGA/crash cases when the relevant path changes, and broad release campaigns on meaningful candidates. No full-world campaign after every small edit, no deferring locally deterministic faults to handover. This retains the earlier agreed cadence's intent without adopting superseded E/S milestone names.

After implementation is authorized, falsify proposed independence on representative risk-bearing arrangements: overlap instances with distinct resources, perturb start order, induce one setup/assertion failure while another completes, and observe outcomes and cleanup under normal competing work. Check product concurrency separately. Expand those checks when findings justify it; no mandatory exhaustive synthetic-load/order matrix or benchmark for every test.

Reuse evidence only with a valid binding to source/dependencies, relevant composition, tool/environment and actual invocation/results/artifacts. Changed wiring/native paths require current proof. Static reference queries are incomplete selectors: use conservative owner/dependency selection where reach is unknown. Derive linkage from source/build inputs; no Subject framework or permanent mapping ledger. Owed nameof links are intent only, explicit references are static associations, and neither is execution/coverage.

Rebuild coupled test implementations to the new boundaries; retain approved cases, independent expectations, defect knowledge and suitable corpora/utilities. Explain retired obsolete mechanisms in the migration work's existing report. Do not restore removed product features or preserve private layout just to save an old fixture, and do not duplicate assertions merely to populate a scope.

### Enforcement responsibilities

| Mechanism | Responsibility and limit |
|---|---|
| Compiler/projects and existing Roslyn guard | Visibility, source/project/scope identity, allowed references/construction, narrow exports, no assertion reuse, resolved symbol links, shared runtime/native declarations and exact reviewed analyzer inputs. Test watchdog clocks remain usable. Cannot establish arbitrary semantic behavior. |
| Build | Exact membership, inert specimens, attached unsuppressed checks. A compile is not a test run. |
| Runner/Setup/owned process | Actual execution, bounds, observations, resource lifetimes and cleanup using supported runner semantics. |
| Existing run admission | Named cross-host resource exclusions, bounded acquisition and capacity. Runner-local controls cannot do this alone. |
| AI review and targeted runtime challenges | Claim/name/oracle agreement, composition honesty, helper coherence, missing cases and observed parallel independence. No complete-coverage claim from review alone. |

No new analyzer is required to adopt these standards. Additional machine checks need a concrete valuable misuse, narrow scope, valid positive/negative controls and a check that existing tooling is insufficient. Prefer resolved symbols for semantic API checks and simple build checks for paths/membership. No general correctness prover, effect framework, scoring system, or metadata DSL for tests or engineering basis.

### Governing sources and limits

Use fresh source-bound receipts for actual composition, selection, result and cleanup. Owed bodies and named future cases do not establish coverage.

Native declarations/bridge mechanics live in the Setup that owns the actual resource and cleanup, or a neutral Facility's Setup when it has real multiple consumers. Assertions and Substitutes do not acquire that authority merely by being test files. A local OS fixture is not moved to shared infrastructure solely for the checker. A child that runs a Mega subject uses a normal compiled entry in its checked test arrangement; generated script text is not a second unchecked implementation or reflective loader of the subject. A simple external-process stimulus may remain a script, with its actual launch, observations and cleanup proved by the owning fixture.

## Parallelism and wall time

Source authoring, review, integration and resource-limited execution are distinct queues. A heavy run need not idle unrelated source work. Stop opening work when review/integration backlog is the bottleneck. Integrate reviewed small increments rather than assembling all completed boxes at the end. Use disjoint roots and output paths; do not build/test against mutating outputs in one root.
At each active completion or continuation, inspect, dispatch and decide ready review/integration work and due consequential questions before opening more work; do not wait for unrelated in-flight reviews before advancing disjoint work. Dispatch ordinary next packets within existing authority without another lead approval hop. Keep the current checkpoint sufficient to resume: exact source, actual owner, ready/blocked state, queue age and next action. If all useful lanes wait on the lead, inspect that delay promptly; silence alone is not worker failure and never justifies duplicate writers. Use and verify the existing continuation route for unattended work; this adds no watcher, foreman or routine chat-queue notices. Owner pause wins.

Start with measured small-scope concurrency and named native/media exclusions, then adjust from verified completion time, queue wait, rework/conflicts and healthy cleanup. More seats or credits do not imply more throughput. No fixed optimum worker count, global all-native lock, extra scheduler or blanket quiet-machine requirement. Logical timing uses supplied time and controlled delivery. Operational measurements use the product contract's controlled conditions separately from ordinary correctness suites.

## Gate events and release of work

Review at a coherent implementation-plus-test freeze, before consumers rely on a requirement/contract/owner/capability/profile/oracle change, at a real joined/locality result, and at product release. These are events to combine sensibly, not four paid passes per file. Required uncertainty is unresolved work, not an approval. Source names and a passed compiler cannot prove semantic fit. Repair a discovered boundary miss before dependent expansion.

The assignment supplies the permitted work, writable root and exact starting freeze; these pages grant no implementation, adoption, merge, push or deployment authority on their own. An authored body, a compiled assembly and an executed proof are separate states; use source and source-bound receipts for actual completion. Baseline approval settles boundaries, contracts, necessary parts and test homes; it does not establish runtime acceptance.

For a bounded redesign that needs a new skeleton, freeze and independently review the affected skeleton and its boundary/recipe before dependent implementation relies on it; run the checks due to the affected scope. Earlier whole-candidate reviews and rehearsal passes do not transfer to this repository, and these rules cannot approve their own weakening.

Before any dependent join relies on a build or test result, confirm the actual console composition and owned cleanup in its receipt. Keep the affected refusal controls and their source binding.

Product acceptance later needs the shipping entries and retained behavior, actual provider/process/OS/media/queue/kill/recovery proof, real next-test progress, locality, operational measurements and laptop/Jenkins/company-environment commissioning at the relevant scope. These are named obligations, not claims already established by the skeleton or a small rehearsal. No date or agent consensus starts production.

## Commands

The local route uses the SDK pinned in `global.json`, net472/C#7.3, the installed Framework 4.7.2 targeting pack and existing cached packages. It does not require the Visual Studio IDE or prove a portable shipping installation. `global.json`, shared targets and the tools are the executable authority; an install is not authorized by this guide.

The build reads `global.json` for its SDK pin. Set process-local `DOTNET_ROOT` if the pinned SDK is outside the user-profile `.dotnet` installation; all build, provenance, acceptance and staging commands use that root. An explicitly unsuitable root refuses without fallback. The Framework targeting pack is resolved under Windows' Program Files (x86) folder.

From the assigned root in a console-attached PowerShell session:

Before creating a shipping stage, run `BuildVerification/Test-ShippingSettingComments.ps1`. Its fast controls bind the settings generator to the current Entry readers and retain refusals for hidden reads and unsupported source shapes. A changed startup reader requires reviewing those controls before staging; copying an old settings table is not a substitute.

```powershell
& ./BuildVerification/Invoke-VerifiedBuild.ps1 -OutName out-local1 -Project VerificationClaims/<domain>/<box>/<unit>/<unit>.Tests.csproj
& ./BuildVerification/Invoke-Acceptance.ps1 -BuildName out-local1 -Assemblies '<actual-AssemblyName>' -RunName local1
```

The calibrated route shares that existing console with the tool roots and sets VSTest's standard `RunConfiguration.CreateNoNewWindow=false` for its hosts. The receipt records the launcher's actual pre-launch console observation; a non-console runspace takes the windowless fallback and is outside this calibrated composition. This is a tool-route limit, not a product or CI installation claim. The owned test launcher uses the standard creation-time Job-list attribute (Windows10/Server2016+), so a created child is contained before fallible identity reads. Unsupported hosts refuse before creation. This local floor does not establish company VM/CI compatibility; that remains a commissioning check.

An observed launcher console is required for a passing stage configuration proof, the stage encoder evidence listing and the local Jenkins controller run.

Use the actual csproj/AssemblyName, not the illustrative placeholders. The test project's ProjectReference closure includes the reached production. A product-only build cannot run its tests. Omit `-Project` for the whole-root checkpoint. A scoped build is explicitly a closure, not whole-foundation acceptance. Fresh output/run names are mandatory.

Change builds according to the [runtime version contract](ProductionRealization/TestExecution/Runs_RuntimeCommands/Contract.Interface___RuntimeCommandLine.md#changing-mega-versions); keep old raw Records with their compatible builds and separate data roots.

If explicitly launching Windows PowerShell as a child, use its exercised per-process `-NoProfile -ExecutionPolicy Bypass -File` invocation; do not change machine policy. Managed receiving uses the [showcase instructions](Guide.Orientation___Mega.md#run-the-gigajenkins-showcase) under the host policy. Run in one-writer roots with stable sources and outputs. Current provenance is deliberately coarse over the workspace: editing an unrelated file during collection can invalidate a scoped run. Independent roots can overlap; one root is not a general shared build cache.

Read the actual `runs/<name>/receipt.json`, original logs and the build's `inventory.json`/`provenance.json`. Acceptance binds source/configuration/checker/producers/artifacts and exact expected versus executed Fact identities. Missing, changed, empty, skipped, partial, owed, timeout or forced/unconfirmed cleanup does not pass. Theory/custom discovery is currently unsupported and fails closed. Use ordinary Facts for the initial supported scopes; broaden discovery only with actual calibration. For a seeded fault, verify the intended changed bytes reached the compiler provenance; a rejected compilation is not a behavioral kill. A changed source with an old mtime still requires rebuild.

Metadata discovery uses one fresh owned child per selected assembly's exact manifest output. Every child shares the operation's remaining budget, and any failed, invalid, duplicate or out-of-scope listing fails the run. The receipt's additive `listingHosts` array retains each attempted child's assembly/path, exact command and raw output/error paths, remaining budget and actual completion (or a launch error without an invented completion). For a single assembly, `listing` and `listing.json`/`listing.stderr.txt` retain their existing meanings. With multiple assemblies `listing` is null; the numbered `listing-001.*` files and each `listingHosts[].completion` are the process records. A multi-assembly `listing.json` is derived merged metadata, never an aggregate PID or cleanup observation. Inspect every host; `expected` and `executed` still establish the test claim.

`-Prior <passing-run-in-this-root>` compares the same assembly/exclusion scope's stable identities. A failed red receipt cannot be a passing prior. Intentional case replacement/removal needs review; adding a test does not justify deleting another unnoticed. A new scope starts from its assigned promises/regressions and actual assertions, not a discovered count. Exclusions describe an explicitly limited claim; they do not skip unexpected owed/failing work to make it green.

The fresh build's `inventory.json` lists actual projects/roles/references; `edges.json` and `links.json` hold resolved compiler facts. Start with the changed owner and its contracts, then use the graph for conservative affected-consumer selection. A direct symbol link can miss a subject reached through setup; it is navigation, not a complete test selector. Do not create a permanent mapping ledger or run every Product/GIGA campaign after every edit.

`-Parallel` overlaps selected assembly hosts. It does not itself establish body overlap or a speedup. Isolate mutable resources and named output paths; measure total verified time and cleanup under ordinary competing work before increasing load. Do not overlap build/test execution against mutating outputs in one root.

Local logical time/interleavings use the supplied TimeProvider and controlled delivery. Native/provider promises need their actual effects at the owning scope; shipping next-test/queue/kill claims need the real entry and principals. A watchdog contains a run; it is not proof that a product call honored its cut. Test hosts may shadow-copy: resolve owned assets/cleanup roots from actual configuration, not a guessed Assembly.Location cache.

A test call runs on its caller unless the claim needs explicit concurrency. The acceptance runner enables standard xUnit long-running diagnostics in `stdout.txt`; a true hang ends the whole owned run at its outer budget, so that invocation may have no completed result file and needs a fresh run. Do not leave a background test caller acting after its Fact returns.

Earlier stock2022.11.13 provider research, outside this repository, supports a same-session fixture/static-context and dependency-load claim. It does not prove the company's FitNesse suite policy, full Mega fixture deployment or actual next-test release. Preserve those first-real-path obligations. Runtime dependency deployment uses ordinary resolved SDK outputs; never hand-pick top-level DLLs or silently depend on the developer cache/custom resolver.

### Which tests to run

`BuildVerification/Invoke-AcceptanceSet.ps1` names the acceptance sets and holds their membership; nothing else lists it. A set runs as ordinary `Invoke-Acceptance.ps1` invocations, one at a time, and every verdict is one of their receipts. Ask the script first:

```powershell
& ./BuildVerification/Invoke-AcceptanceSet.ps1 -Set list
& ./BuildVerification/Invoke-AcceptanceSet.ps1 -BuildName out-local1 -Set unit -Unit '<actual-AssemblyName>' -TempRoot <short folder>
```

For a normal edit, run `unit` for each unit you changed, plus any set whose "run when" line names your change. Run `managed` when a change spans units or touches shared primitives. Run `release` only for a release candidate: it reconciles the build's whole Fact listing once, stops on a Fact that is in no invocation or in two, and checks the same coverage again against the receipts. It never ends green: its last lines name the campaign Facts still pending. Exit codes: 0 every claim of the set stands; 1 a stopped claim, a refusal or a coverage gap; 2 (`release` only) the local part stands and the campaign Facts are pending. `-Plan` runs nothing and prints the set's invocations. A `release` plan also reconciles the whole listing; every other plan lists and describes only its own scope. No set is a standing gate before review; [Build/test order and claims](#buildtest-order-and-claims) still chooses the affected owners. Coordination with other work on the machine, such as a shared browser or a quiet window, stays with the caller.

`-Set list` prints each set's coverage and when to run it. Use `-BuildName <out> -Set <name> -TempRoot <short folder>` for the named local sets.
- `long-capture`: physical twenty-minute capture and late WaitUntil footage; each runs alone.
- `timing`: these receipts are timing evidence, so each invocation runs alone on a quiet machine, with a short machine sample written beside it.
- `product`: real shipping entries, stock runners and live hosts.
- `campaigns`: real Jenkins controllers and stock runners, LocalHttp on a stage and Giga on the verified whole build. The set does not run them: it names their pending Facts and points to [Jenkins course: LocalHttp vs Giga](#jenkins-course-localhttp-vs-giga).

### Jenkins course: LocalHttp vs Giga

Both `New-JenkinsCampaignConfig.ps1` and `Invoke-JenkinsCampaign.ps1` require `-OwnedRoot`, an existing plain directory short enough for the course publication root (owned root at most 25 characters). The [showcase initializer](Guide.Orientation___Mega.md#run-the-gigajenkins-showcase) creates a fresh suitable root by default.

| Course | Required inputs and proof |
| --- | --- |
| LocalHttp (default) | `-StageRoot`, `-StageManifestSha256`, `-JsonLibraryDirectory`, `-UnsafeCompatibilityFile`; `JenkinsCourseProductTest` verifies the staged runtime and the stimulus-aware result. |
| Giga | `-GigaRoot` at the [pinned checkout](Guide.Orientation___Mega.md#run-the-gigajenkins-showcase), optional exact `-GigaGreenCase`/`-GigaRedCase`; `GigaWalkingCourseProductTest` exercises the whole verified build's Entry closure. |

Both courses refuse the other course's inputs. The GIGA controller supplies `GIGA_CHECKOUT_ROOT` to its acceptance host; direct GIGA Facts require that variable too. The green case must pass and the red must reach its specific business assertion with qualified artifact and cleanup prerequisites. Preserve the run-owned raw evidence under `run/<RunId>/giga-temp`. A missing case or launch prerequisite is a course failure.

Start the prepared controller using `BuildVerification/Invoke-JenkinsCampaignController.ps1` with `-PreparedDirectory`, `-JavaExecutable`, `-JenkinsWar` and `-EvidenceDirectory`. It requires Node/Git on PATH, a fresh controller home and evidence directory, and the available loopback port 4179. Use the reported job URL during the serving window. The launcher retains `controller-results.json` and `controller-exit.json`.

### Pinned browser image resolution

The four browser-using test assemblies each resolve the pinned leaf `chromium-1228\chrome-win64\chrome.exe` under the explicit `PLAYWRIGHT_BROWSERS_PATH` or the user's Windows LocalApplicationData `ms-playwright` cache. The showcase sets its own prepared browser root. An explicitly empty override or an unavailable default cache location is refused. Each resolver checks the current exact SHA-256 pin and uses the resolved image; there is no fallback to another browser.

The owning controls `Assertion.Tool___PinnedChrome.cs` and `Assertion.Tool___PinnedChromeImage.cs` exercise the default and explicit roots, refusal and exact image pin. Preserve the four private resolvers and update all pins deliberately when changing the browser. Runtime deployment uses its own explicit `MEGA_BROWSER_EXECUTABLE`.

## Review

Review a coherent Mega production-and-test freeze for architectural fit, untangled tests and honest evidence: at the assigned freeze or a consequential contract/oracle change, not after every edit.

Start at [the shared entry](Guide.Orientation___Mega.md#develop-mega). Review the exact source and governing promises, not just the builder's summary. Save your own conclusion before opening another independent verdict; disclose an earlier read. This grants no implementation or merge authority.

### Core checklist

Scan all seven for changed code, tests, helpers and newly reached code; depth follows risk. When a new producer or consumer reaches an existing seam, the unchanged other side's handling of its values is in scope: trace it or label the join unproved. No mandatory N/A entries or per-test form. [Guide.Rules___SourceAndTests.md](Guide.Rules___SourceAndTests.md) and the sections above retain the detailed rules.

| Check | Question to settle |
|---|---|
| **Product and owner** | Is the promised behavior preserved in the right responsibility, including missing/not-set values, overrides/resets, limits and recovery? Each input, setting and identity needs an actual producer and purpose. Keep automation outcome, evidence readiness and the external framework verdict distinct. The contracts themselves must satisfy [the product contract](Contract.Behavior___Product.md). |
| **Names and component meaning** | Do path, name, kind, header and contract describe the body? Trace consequential caller → operation → target for proper placement, effects, knowledge and lifetime, including private helpers and assertion scope. Specifications have one necessary home; neither renaming nor rewritten prose may excuse a wrong body. |
| **Boundaries and contracts** | Do data, calls and authority follow permitted contracts without private-access, helper or reference shortcuts? Trace actual producer values through the reached consumer: identity, units, clock domains, provenance, unknown/absent facts and ordering retain meaning. Preserve declared encoding; shared types alone do not prove the join. |
| **Sufficient, lean design** | Compare the simplest sufficient alternative against the code and [Owner-specific review considerations](#owner-specific-review-considerations). Use existing standard-library, operating-system or adopted provider facilities where they satisfy the contract. No catch-all, scattered ownership, needless forwarding or speculative retry/cache/settings/identity framework. Retained complexity needs a current capability or concrete protection. Preserve real race, uncertainty and cleanup guarantees. |
| **Tests and oracles** | Does the real named composition discriminate its promise using independent expectations and retained regression knowledge? Substitutes must honor the real producer's shape, cut, failure and custody contract. Establish the fault positively, then healthy progress, supported-profile fit and meaningful wrong-implementation detection. An always-refusing, always-Unknown or permanently owed subject must not pass. Mocks and throwing skeletons do not prove integration. |
| **Test independence** | Are scenarios local, shared mechanics neutral and mutable resources isolated? Setup/assertion failure must release owned resources reliably, without test-order dependence or unnecessary suite/machine blocking. Cleanup requests are not observed cleanup. |
| **Evidence and completion** | Do the exact reviewed source/overlays, guarded build, expected/executed/prior test identities, console observations and owned cleanup support the claim? No silently dropped cases or unproved simulation/production equivalence. Preserve open limits and unproved joins; counts, links and forced termination do not establish success. |

### Go deeper where the change can break a promise

- **State/authority/time/lifetime:** trace the changed fact/resource through origin, admission, durable acceptance, retry/recovery, consumer and owner-driven exit, including success without a later caller. Keep original operation/execution cuts effective even when callbacks are delayed; transport delivery and cleanup have their own explicitly defined budgets. Separate operation, persistence and cleanup budgets by their actual purpose: after the original cut ends, who still owns obtained facts and unfinished work, and what can progress without replay? Check relevant failed-versus-absent observations, lost/late replies, original cut before cancellation, closing admission, in-flight work and actual joins. A request, acceptance, durable handoff and completed exit are different facts. At risk-bearing blocking/admission/read-back boundaries, place lapse or cancellation where it could change the outcome, using representative shared-path cases; disclose material unexercised boundaries. No case is required per identical check or loop iteration.
- **Shared contract/representation/setup:** trace reached consumers' branches, resources and progress/exit; verify reopened non-ASCII identities, since byte hashes alone do not prove decoded meaning. Would a private change unnecessarily break callers/tests? Challenge changed concurrency-sensitive setup with overlap or one instance failing while another progresses; unrelated edits need no repeat campaign.
- **Native/provider/cross-box/product claim:** use the appropriate real participants and establish the important fault/probe positively. Label simulation versus real-effects/Pair/shipping proof accurately. Check actual per-operation and cumulative read/allocation/write costs as command, window and frame counts grow; repeated prefix scans and whole-record copies can be quadratic. Prefer a bounded ordinary copy over new machinery unless measurements justify the latter. Paged I/O alone does not bound materialization. Preserve actual platform limits. Attribute a loss or process exit from its established observation/identity; distinguish a cause from a later owned shutdown, and preserve unknown rather than inferring causality from timestamp order. A returned Released or Admitted label alone does not establish the real runner's progress or finished background encoding.

### Verdict and upkeep

In the existing review report, identify the exact reviewed commit/tree or source manifest, author and nonbuilder reviewer IDs, this page's path/hash and its Review section, verdict and unproved obligations/joins. When owners have separate overlays, bind their actual combined versions; a missing fix on an older author branch is an integration dependency until the correct overlay is inspected. Do not ask a second writer to repair a stale version. Record session/model when known; never guess or backfill historical checks. For significant behavior, give the producer-to-consumer trace and a reviewer-chosen challenge (an independently justified existing case may be reused). Verifying the author's controls alone is evidence verification, not that challenge. Report findings and the traces carrying the verdict, not a heading per check. Narrow follow-ups use the criteria in [Roles and coherent increments](#roles-and-coherent-increments); a new hash of this page alone does not invalidate an unchanged accepted review basis.

For the changed responsibility, record conformity, justified departure or gap against the file Scope and the owner's review considerations with a concrete source trace and relevant proof or explicit unproved limit in this same report. Do not add another score, ledger or review layer.

Return exact scope, actionable findings, source/receipts and material unproved obligations, including on a clean verdict. Due missing proof blocks acceptance; unrelated future work does not. Resume the same reviewer for narrow fixes; escalate changed promises/owners/permissions or repeated defect classes under [Roles and coherent increments](#roles-and-coherent-increments).

Support consequential findings with source or a focused reproducer. Fix the owner; do not rename away the problem, weaken contracts, suppress guards or retry green. Keep unrelated work moving.

Evolve from demonstrated review misses: sharpen/merge first, add only an uncovered reusable question, and remove obsolete/duplicate guidance. Case history stays in work evidence. No new framework, analyzer or review round follows automatically.

## Owner-specific review considerations

This section records each owner's cross-file reasons, deliberately omitted machinery and proof or cost constraints. Each file states its Scope. A local design reason belongs with the declaration it governs. Approved product obligations and reached source contracts govern the choice. When a simpler route satisfies them, remove the extra machinery.

- **Execution record** (`TestExecution/Keeps_ExecutionFacts`). Commands must still progress while Evidence I/O is held; that is the reason for separate Commands and Evidence streams, and a test must show it. No producer registry. A test must discriminate a late native exit. Recovery and reader cost and the metadata peak remain measured obligations.
- **Browser** (`BrowserAutomation/Operates_BrowserSessions`). Reuse the existing time-linked browser diagnostics route. Console observations do not establish command causation. Real-provider late-stop tests earn the retained complexity.
- **Capture** (`Collects_BrowserFramesAndResourceSamples`). Measure flush pressure before adding batching.
- **Media** (`Encodes_EvidenceVideos` and `Qualifies_EvidenceBytes`). The verified MP4 that [REQ-028](Contract.Behavior___Product.md#req-028) needs keeps both checks: decode-back alone misses output-profile and extra-track errors, and structure alone misses unreadable samples and timing.
- **Investigation and runtime presentation** (`Serves_ReviewReads` and `Runs_RuntimeCommands`). Raw events alone are not command rows, so the per-invocation metadata fold stays; it serves the exact test-name lookup that the Jenkins acceptance in [Review output](Contract.Behavior___Product.md#review-output) requires.
