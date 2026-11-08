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

Each owning freeze adjudicates its assigned earlier behavior cases before acceptance. Use legacy material to understand causal conditions and independent expected outcomes; write fresh production, assertions and product-aware setup for this architecture. Do not import legacy or earlier rehearsal implementation bodies, utilities, private fixture wiring or corpora under an assumed reuse exception. Retire cases tied solely to deleted internals with a reason. A routed filename is not a preservation receipt. The integration owner closes cross-family leftovers before the donor tree is removed. Compatibility is what [the product contract](Contract.Behavior___Product.md) actually promises, not automatic support for every development-era format. Replace private wiring that imposes friction.

## Test design standards

Test and helper comments follow the single role-based header and symbol rule in [Guide.Rules___SourceAndTests.md](Guide.Rules___SourceAndTests.md#source-comments-specification-and-rationale). The header describes actual scope and necessary technique; a throwing owed Fact is intent, never coverage. No second test-specific comment catalogue applies.

Standards derived from the October21 source-backed review and later rehearsals, reconciled with the current marker and SDK route. They are not executed coverage. The assignment defines the permitted work. Use ordinary source/review/run evidence, with no compulsory per-test checklist, sidecar ledger, new framework or scheduler.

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

The current guard allows neutral TestFacilities with no Mega production/other-test dependencies. A Box test may consume its own box's narrow Unit setup exports of public box Contracts/Data/closed values; a Unit test cannot import another Unit test assembly and owns its own neighbor substitutes. Public-neighbor substitutes belong to their consumers. Multi-box composition belongs with the CooperationGuarantees or ProductGoals arrangement that needs it. Newly authored public-format corpora may be shared as inert content without importing another test assembly or private fixture. Earlier corpora are research only under the clean-rewrite decision. A product-aware typed builder needing cross-box reuse is a concrete design question only if real consumers establish the need; no extra identity/package is introduced pre-emptively.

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

No new analyzer is required to adopt these standards. Additional machine checks need a concrete valuable misuse, narrow scope, valid positive/negative controls and a check that existing tooling is insufficient. Prefer resolved symbols for semantic API checks and simple build checks for paths/membership. No general correctness prover, effect framework or per-test metadata DSL.

### Governing sources and limits

The October21 design and later small state/native/provider rehearsals are research outside this repository, not full behavioral/GIGA/parallel independence or shipping proof. Fresh receipts must identify their actual source/composition/selection/cleanup. Current owed bodies and future named cases remain owed, and this standards document cannot make them pass.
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

The local route uses pinned SDK10.0.302, net472/C#7.3, the installed Framework4.7.2 targeting pack and existing cached packages. It does not require the Visual Studio IDE or prove a portable shipping installation. `global.json`, shared targets and the tools are the executable authority; an install is not authorized by this guide.

A laptop whose pinned SDK10.0.302 sits outside the default user-profile install sets the standard process-local `DOTNET_ROOT` to that one tool root before invoking `build.ps1` (directly, or through `Invoke-VerifiedBuild.ps1`, which runs it as a child process and so inherits the same environment unchanged); `Build-Provenance.ps1`, `Invoke-Acceptance.ps1`, `Stage-ShippingFolders.ps1` and the standalone `Test-EngineeringHeaders.ps1` read the identical variable for the same root's compiler/versioning provenance, VSTest and the stage manifest. An explicit `DOTNET_ROOT` that resolves to no `dotnet.exe` refuses the build; it is never silently replaced by another default, so a laptop's own installed SDK (for example 9.0.316) is never picked up by mistake. Unset, the route is unchanged: the existing user-profile install. This sets no global environment, registry or PATH, installs nothing, and does not retarget `global.json`; SDK9 is not an accepted pin, and a side-by-side portable SDK10.0.302 at the `DOTNET_ROOT` location is the only supported alternative to the default.

From the assigned root in a console-attached PowerShell session:

```powershell
& ./BuildVerification/Invoke-VerifiedBuild.ps1 -OutName out-local1 -Project VerificationClaims/<domain>/<box>/<unit>/<unit>.Tests.csproj
& ./BuildVerification/Invoke-Acceptance.ps1 -BuildName out-local1 -Assemblies '<actual-AssemblyName>' -RunName local1
```

The calibrated route shares that existing console with the tool roots and sets VSTest's standard `RunConfiguration.CreateNoNewWindow=false` for its hosts. The receipt records the launcher's actual pre-launch console observation; a non-console runspace takes the windowless fallback and is outside this calibrated composition. This is a tool-route limit, not a product or CI installation claim. The owned test launcher uses the standard creation-time Job-list attribute (Windows10/Server2016+), so a created child is contained before fallible identity reads. Unsupported hosts refuse before creation. This local floor does not establish company VM/CI compatibility; that remains a commissioning check.

Use the actual csproj/AssemblyName, not the illustrative placeholders. The test project's ProjectReference closure includes the reached production. A product-only build cannot run its tests. Omit `-Project` for the whole-root checkpoint. A scoped build is explicitly a closure, not whole-foundation acceptance. Fresh output/run names are mandatory.

If explicitly launching Windows PowerShell as a child, use its exercised per-process `-NoProfile -ExecutionPolicy Bypass -File` invocation; do not change machine policy. Managed receiving uses the [showcase instructions](Guide.Orientation___Mega.md#run-the-gigajenkins-showcase) under the host policy. Run in one-writer roots with stable sources and outputs. Current provenance is deliberately coarse over the workspace: editing an unrelated file during collection can invalidate a scoped run. Independent roots can overlap; one root is not a general shared build cache.

Read the actual `runs/<name>/receipt.json`, original logs and the build's `inventory.json`/`provenance.json`. Acceptance binds source/configuration/checker/producers/artifacts and exact expected versus executed Fact identities. Missing, changed, empty, skipped, partial, owed, timeout or forced/unconfirmed cleanup does not pass. Theory/custom discovery is currently unsupported and fails closed. Use ordinary Facts for the initial supported scopes; broaden discovery only with actual calibration. For a seeded fault, verify the intended changed bytes reached the compiler provenance; a rejected compilation is not a behavioral kill. A changed source with an old mtime still requires rebuild.

Metadata discovery uses one fresh owned child per selected assembly's exact manifest output. Every child shares the operation's remaining budget, and any failed, invalid, duplicate or out-of-scope listing fails the run. The receipt's additive `listingHosts` array retains each attempted child's assembly/path, exact command and raw output/error paths, remaining budget and actual completion (or a launch error without an invented completion). For a single assembly, `listing` and `listing.json`/`listing.stderr.txt` retain their existing meanings. With multiple assemblies `listing` is null; the numbered `listing-001.*` files and each `listingHosts[].completion` are the process records. A multi-assembly `listing.json` is derived merged metadata, never an aggregate PID or cleanup observation. Inspect every host; `expected` and `executed` still establish the test claim.

`-Prior <passing-run-in-this-root>` compares the same assembly/exclusion scope's stable identities. A failed red receipt cannot be a passing prior. Intentional case replacement/removal needs review; adding a test does not justify deleting another unnoticed. A new scope starts from its assigned promises/regressions and actual assertions, not a discovered count. Exclusions describe an explicitly limited claim; they do not skip unexpected owed/failing work to make it green.

The fresh build's `inventory.json` lists actual projects/roles/references; `edges.json` and `links.json` hold resolved compiler facts. Start with the changed owner and its contracts, then use the graph for conservative affected-consumer selection. A direct symbol link can miss a subject reached through setup; it is navigation, not a complete test selector. Do not create a permanent mapping ledger or run every Product/GIGA campaign after every edit.

`-Parallel` overlaps selected assembly hosts. It does not itself establish body overlap or a speedup. Isolate mutable resources and named output paths; measure total verified time and cleanup under ordinary competing work before increasing load. Do not overlap build/test execution against mutating outputs in one root.

Local logical time/interleavings use the supplied TimeProvider and controlled delivery. Native/provider promises need their actual effects at the owning scope; shipping next-test/queue/kill claims need the real entry and principals. A watchdog contains a run; it is not proof that a product call honored its cut. Test hosts may shadow-copy: resolve owned assets/cleanup roots from actual configuration, not a guessed Assembly.Location cache.

Earlier stock2022.11.13 provider research, outside this repository, supports a same-session fixture/static-context and dependency-load claim. It does not prove the company's FitNesse suite policy, full Mega fixture deployment or actual next-test release. Preserve those first-real-path obligations. Runtime dependency deployment uses ordinary resolved SDK outputs; never hand-pick top-level DLLs or silently depend on the developer cache/custom resolver.

### Jenkins course: LocalHttp vs Giga

`BuildVerification/New-JenkinsCampaignConfig.ps1` and `BuildVerification/Invoke-JenkinsCampaign.ps1` both take `-Course LocalHttp` (default, unchanged) or `-Course Giga`. The two courses never share inputs: LocalHttp still takes `-StageRoot`/`-StageManifestSha256`/`-JsonLibraryDirectory`/`-UnsafeCompatibilityFile` and drives `JenkinsCourseProductTest`'s one stimulus-aware Fact; Giga takes `-GigaRoot` (the pinned external GIGA checkout, e.g. `D:\GW\gp-9213177`, or a laptop clone at the pinned commit from the [showcase instructions](Guide.Orientation___Mega.md#run-the-gigajenkins-showcase)) plus `-GigaGreenCase`/`-GigaRedCase` and drives `GigaWalkingCourseProductTest` directly against the whole verified build's Entry closure — it never uses Stage, because the real GIGA driver does not read one. Passing either group of inputs to the wrong course is a refused, fail-closed config error, not a silent ignore.

`-GigaGreenCase` and `-GigaRedCase` use the exact fully qualified defaults declared in `BuildVerification/New-JenkinsCampaignConfig.ps1`. Both selected cases have implemented bodies in `Assertion.Product___GigaWalkingCourse.cs`. The green case checks the pinned-wiki business result and release; the soft case preserves its artifact and cleanup prerequisites before failing on the missing confirmation. `Invoke-Acceptance.ps1` discovers the exact compiled identities and refuses missing cases. Do not substitute a blank or different case to hide failed discovery.

`Invoke-JenkinsCampaign.ps1 -Course Giga` forwards `GIGA_CHECKOUT_ROOT=<GigaRoot>` to the acceptance host (`GigaWalkingCourseProductTest` uses that value when set, otherwise its pinned `D:\GW\gp-9213177` default); it never restricts its own process environment, so any already-exported `DOTNET_ROOT`/`PLAYWRIGHT_BROWSERS_PATH` reaches the acceptance host and every child it starts unchanged. Giga archiving relies on the fact that this script already sets `TEMP`/`TMP` to one fresh, exclusively-owned run folder before launching the acceptance host: `GigaWalkingCourseProductTest`'s own `mega-giga-<runIdentity>` case root, sealed oracle record and launcher stdout/stderr all land directly under it, so the whole folder is copied into `run/<RunId>/giga-temp` as this run's own raw evidence (direct paths, no new viewer). A missing case root or missing rows/overview read there is treated as a prerequisite/launch gap (`throw`), never as the red stimulus's own business result; only the real VSTest exit code for the declared case ever becomes the script's own `exit`, so a genuine authored business failure still reaches Jenkins as FAILURE, never a synthetic exit 1.

`BuildVerification/Invoke-JenkinsCampaignController.ps1` is the owned, portable launcher for a controller already prepared by `New-JenkinsCampaignConfig.ps1` (either course): `-PreparedDirectory <prep>` `-JavaExecutable <...\bin\java.exe>` `-JenkinsWar <...\jenkins-2.580.1.war>` `-EvidenceDirectory <fresh evidence folder>`. It stages `JENKINS_HOME` from the prepared `controller-config.xml`/`api-token-config.xml`/`startup.groovy`, resolves Node/Git from the explicit checked PATH (`node.exe`/`git.exe`, refused if either does not resolve), refuses if `127.0.0.1:4179` is already held or the evidence/home directories already exist, and launches the controller as one owned Job (`JobLaunch.RunWithEnvironment`, never a bare `Start-Process`). The prepared startup queues each declared build once. When `controller-results.json` appears, use the job URL for direct artifact checks during the configured serving window. The controller then shuts down and records `controller-exit.json`.

### Pinned browser image resolution

`Arrangement.Setup___StockRunnerCase.cs`'s `PinnedBrowserImage.Image` resolves the standard `PLAYWRIGHT_BROWSERS_PATH` as its root when the environment explicitly sets it (portable-kit laptop use), else the existing default root `C:\MegaTools\ms-playwright`; either way it appends the fixed pinned leaf `chromium-1228\chrome-win64\chrome.exe` and keeps the exact existing SHA-256 pin unchanged. An explicitly set but empty `PLAYWRIGHT_BROWSERS_PATH` refuses outright (no fallback to the default root), and a resolved path that fails the pin refuses the same way a wrong default would (`StockRunnerCase`'s own `Require` check). This is read only by `StockRunnerCase`'s own default/explicit constructors; it does not change `GigaWalkingCourse`'s separate direct use of the same `PinnedBrowserImage.Image` field.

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
| **Sufficient, lean design** | Compare the simplest sufficient alternative against [Engineering basis and minimal sufficiency](#engineering-basis-and-minimal-sufficiency) and the local header. No catch-all, scattered ownership, needless forwarding or speculative retry/cache/settings/identity framework. Retained complexity needs a current capability or concrete protection. Preserve real race, uncertainty and cleanup guarantees; pattern labels prove nothing. |
| **Tests and oracles** | Does the real named composition discriminate its promise using independent expectations and retained regression knowledge? Substitutes must honor the real producer's shape, cut, failure and custody contract. Establish the fault positively, then healthy progress, supported-profile fit and meaningful wrong-implementation detection. An always-refusing, always-Unknown or permanently owed subject must not pass. Mocks and throwing skeletons do not prove integration. |
| **Test independence** | Are scenarios local, shared mechanics neutral and mutable resources isolated? Setup/assertion failure must release owned resources reliably, without test-order dependence or unnecessary suite/machine blocking. Cleanup requests are not observed cleanup. |
| **Evidence and completion** | Do the exact reviewed source/overlays, guarded build, expected/executed/prior test identities, console observations and owned cleanup support the claim? No silently dropped cases or unproved simulation/production equivalence. Preserve open limits and unproved joins; counts, links and forced termination do not establish success. |

### Go deeper where the change can break a promise

- **State/authority/time/lifetime:** trace the changed fact/resource through origin, admission, durable acceptance, retry/recovery, consumer and owner-driven exit, including success without a later caller. Keep original operation/execution cuts effective even when callbacks are delayed; transport delivery and cleanup have their own explicitly defined budgets. Separate operation, persistence and cleanup budgets by their actual purpose: after the original cut ends, who still owns obtained facts and unfinished work, and what can progress without replay? Check relevant failed-versus-absent observations, lost/late replies, original cut before cancellation, closing admission, in-flight work and actual joins. A request, acceptance, durable handoff and completed exit are different facts. At risk-bearing blocking/admission/read-back boundaries, place lapse or cancellation where it could change the outcome, using representative shared-path cases; disclose material unexercised boundaries. No case is required per identical check or loop iteration.
- **Shared contract/representation/setup:** trace reached consumers' branches, resources and progress/exit; verify reopened non-ASCII identities, since byte hashes alone do not prove decoded meaning. Would a private change unnecessarily break callers/tests? Challenge changed concurrency-sensitive setup with overlap or one instance failing while another progresses; unrelated edits need no repeat campaign.
- **Native/provider/cross-box/product claim:** use the appropriate real participants and establish the important fault/probe positively. Label simulation versus real-effects/Pair/shipping proof accurately. Check actual per-operation and cumulative read/allocation/write costs as command, window and frame counts grow; repeated prefix scans and whole-record copies can be quadratic. Prefer a bounded ordinary copy over new machinery unless measurements justify the latter. Paged I/O alone does not bound materialization. Preserve actual platform limits. Attribute a loss or process exit from its established observation/identity; distinguish a cause from a later owned shutdown, and preserve unknown rather than inferring causality from timestamp order. A returned Released or Admitted label alone does not establish the real runner's progress or finished background encoding.

### Verdict and upkeep

In the existing review report, identify the exact reviewed commit/tree or source manifest, author and nonbuilder reviewer IDs, this page's path/hash and its Review section, verdict and unproved obligations/joins. When owners have separate overlays, bind their actual combined versions; a missing fix on an older author branch is an integration dependency until the correct overlay is inspected. Do not ask a second writer to repair a stale version. Record session/model when known; never guess or backfill historical checks. For significant behavior, give the producer-to-consumer trace and a reviewer-chosen challenge (an independently justified existing case may be reused). Verifying the author's controls alone is evidence verification, not that challenge. Report findings and the traces carrying the verdict, not a heading per check. Narrow follow-ups use the criteria in [Roles and coherent increments](#roles-and-coherent-increments); a new hash of this page alone does not invalidate an unchanged accepted review basis.

For the changed responsibility, record conformity, justified departure or gap against the engineering basis/minimality with a concrete source trace and relevant proof or explicit unproved limit in this same report. Do not add another score, ledger or review layer.

Return exact scope, actionable findings, source/receipts and material unproved obligations, including on a clean verdict. Due missing proof blocks acceptance; unrelated future work does not. Resume the same reviewer for narrow fixes; escalate changed promises/owners/permissions or repeated defect classes under [Roles and coherent increments](#roles-and-coherent-increments). Routine review is not a compulsory Codex bottleneck.

Support consequential findings with source or a focused reproducer. Fix the owner; do not rename away the problem, weaken contracts, suppress guards or retry green. Keep unrelated work moving.

Evolve from demonstrated review misses: sharpen/merge first, add only an uncovered reusable question, and remove obsolete/duplicate guidance. Case history stays in work evidence. No new framework, analyzer or review round follows automatically.

## Engineering basis and minimal sufficiency

Apply these established principles to actual responsibilities. [Source comments](Guide.Rules___SourceAndTests.md#source-comments-specification-and-rationale) owns the per-file header rule; this section holds shared rationale once. File headers state the local application and omitted unnecessary machinery, not copied essays. This is required design guidance, not a certificate that owed bodies or current source already conform.

### Common basis and review contract

**Best-known engineering.** Information hiding around a genuine responsibility/change boundary, received narrow interfaces, one owner of a mutable resource, bounded streaming, explicit failure/uncertainty, same-request idempotency where retry is permitted, and simple design for current requirements. Use existing BCL/OS/library facilities where they meet the actual contract. A pattern name is not permission for an extra layer.

**Why minimally sufficient.** Every part must name a PRODUCT obligation or a demonstrated necessary technical constraint. Compare it to the simplest plausible alternative. Retain the extra state/hop only when that alternative loses required behavior; name the omitted generalization. Runtime/maintenance cost is measured where material, otherwise explicitly unproved. Do not redefine the requirement or weaken a test to call the implementation minimal.

Each owner section has ONLY these two headings. Under them record concrete constraints, relevant primary source and verification, with paths/receipts in the existing change review rather than duplicated status history here. An inherited principle need not be repeated. An algorithm name, SOLID label, LOC reduction, passing compiler or prose assertion is not evidence of conformity.

Review the reached section before authoring; after a freeze trace actual caller→action→receiver, stored state, loops, boundaries and cleanup. The existing review receipt's owner/minimality item records **conforms / justified departure / gap**, one concrete source example and the applicable test/cost evidence or unproved limit. If a simpler route works, remove the machinery; don't rewrite this section to bless it. A changed constraint follows the existing consequential architecture/contract review, not an extra committee.

Machine checks enforce actual existing roles/references/capabilities and test execution/provenance. Add a small reusable check only for a concrete enforceable misuse existing checks miss. They cannot prove arbitrary semantic minimality; AI review and causal runtime controls supply that part. No 'best-art metadata' DSL, scoring system, per-file pattern checklist or new analyzer framework.

### Execution record — TestExecution/Keeps_ExecutionFacts (replaces old ER/authority/inventory persistence)

#### Best-known engineering

Single-writer append with explicit durable acknowledgment; independent failure domains for Commands/Evidence; bounded sequential decoding; same typed key+payload convergence. Use BCL FileStream/FileShare/Flush and ordinary checksummed framing, not a database/platform. See [FileShare](https://learn.microsoft.com/en-us/dotnet/api/system.io.fileshare?view=netframework-4.8.1), [flush](https://learn.microsoft.com/en-us/dotnet/api/system.io.filestream.flush?view=netframework-4.8.1) and [idempotent request identity](https://aws.amazon.com/builders-library/making-retries-safe-with-idempotent-APIs/).

#### Why this is minimally sufficient

REQ001/010/028/033/034 require durable identity/work, no replay and exclusion. Memory alone loses accepted work; one blocking evidence course can hold commands. Two ordinary append files share one framing implementation, one slot each. No catalog, epochs/grants, producer registry, generic projection or cumulative-count gate. Tests must discriminate absent flush, duplicate/conflicting retry, torn versus complete corruption, actual Busy/late native exit and healthy command progress under held Evidence I/O. Recovery/reader cost and metadata peak remain measured obligations.

### Foreground execution — Controls_LiveExecution and Connects_FitSharpToRuntime/Exposes_FitSharpFixture

#### Best-known engineering

One command/outcome owner, explicit states and preconditions, authenticated typed channel, narrow effect boundary and one original budget. Keep policy decisions pure and protocol ordering at its owner. Modules hide actual decisions rather than mirror every processing step ([Parnas](https://prl.khoury.northeastern.edu/img/p-tr-1971.pdf)).

#### Why this is minimally sufficient

REQ002/017/020/021/022/036/042 need ordered supported lines, correct terminal/continuation and lost-answer safety. Direct browser calls from a fixture lose isolation and durable issuance; an uncertain retry cannot safely repeat an action. Keep the existing endpoint/gate and native channel, remove grants/store adapters and unused wire fields. No new supervisor or generic workflow. Prove real next test with pending video, lost replies, terminal/refusal truth and exact cleanup; clean source alone is insufficient.

### Browser — BrowserAutomation/Operates_BrowserSessions

#### Best-known engineering

Narrow adapter to the real provider, explicit custody of asynchronous tasks/operations and deterministic retirement of owned unmanaged resources ([Microsoft resource ownership](https://learn.microsoft.com/en-us/dotnet/standard/design-guidelines/dispose-pattern)). Provider observations and execution policy remain different owners.

#### Why this is minimally sufficient

REQ004/023/030/036 need actual Chrome actions, waits/sessions, before-auth capture and no uncertain replay. A timed-out await does not end a native/provider activity. Keep required held-operation state and exact session loss/own-close distinctions; remove no ownership merely to reduce LOC. No speculative second browser abstraction, generic retry layer or extra observer route for diagnostics already returned in command observations. Real provider/late-stop tests earn the retained complexity.

### Native processes and resources — Controls_OwnedProcesses and Observes_HostMachine

#### Best-known engineering

Explicit ownership, handle-based identity validation, OS containment and measured observations; use actual [Windows Job Objects](https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects). Dispose/Stop request and observed native exit are separate facts. Never infer ownership from executable name.

#### Why this is minimally sufficient

REQ003/014/015/016/023 require safe cleanup, process-loss distinctions and resource evidence. PID alone may target a different process; containment alone does not establish every exit. Keep PID+birth, contained handles and real Join. Drop unreached Intervene/always-unsupported options after caller check. No host-monitoring service or guessed resource admission threshold. Prove reuse/loss/late native completion and missing sample truth; actual receiving resources and distortion still need measurement.

### Capture and settings — Collects_BrowserFramesAndResourceSamples and Resolves_EvidenceSettings

#### Best-known engineering

Bounded producer/consumer work, explicit lifetime, prospective priority, frozen configuration snapshot and direct disk spooling; sharing immutable facts rather than copying payloads. Simplicity excludes unneeded future capability ([YAGNI](https://martinfowler.com/bliki/Yagni.html)).

#### Why this is minimally sufficient

REQ027/028/035/045/047 need protected failure footage, required priority, durable promised windows and declared gaps. A rolling folder alone can evict promised bytes. Keep protection/retained bit/unique byte charge and one uncertain sample; remove producer/batch/submission platform and per-window copying/jobs. Existing timer only wakes the sampling owner; no callback teardown retry platform. Prove overlap partition, no retained eviction, uncertain protection, selective cleanup and healthy successor under held I/O. Measure flush pressure; don't add batching speculatively.

### Worker, recovery and finish — Settles_ExecutionObligations (replaces sealed-bundle store)

#### Best-known engineering

Small explicit work states, idempotent convergence after process loss, exact resource tenure and staged verified publication. Existing kick plus bounded sweep gives discovery; it is not a new scheduler. Keep operations tied to exact identities ([retry semantics](https://aws.amazon.com/builders-library/making-retries-safe-with-idempotent-APIs/)); use same-volume no-replace moves with actual platform semantics ([MoveFileEx](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-movefileexw)).

#### Why this is minimally sufficient

REQ010/017/028/043 need missed-kick discovery, pending work survival, exact recovery and verified final output. Kick-only can lose work when another worker is Busy; filename-only can publish invalid results. Keep sweep/exclusions and one active native tenure. Remove old store orchestration, repeated prefix scans, grants/pins/producer retirement/seal families and same-root bundle copies. No permanent supervisor or durable job tracker beyond the actual facts. Prove crash points, healthy job progress after transiently pending jobs, output verification before completion/deletion and derived-source integrity.

### Media — Encodes_EvidenceVideos and Qualifies_EvidenceBytes

#### Best-known engineering

One actual native attempt owner; fail-closed artifact validation separate from transport identity; bounded file reads; reuse one small pure JPEG parser. A hash checks the bytes' identity, not whether the format is valid. Native handles follow actual [resource ownership](https://learn.microsoft.com/en-us/dotnet/standard/design-guidelines/dispose-pattern).

#### Why this is minimally sufficient

REQ011/028 need usable profile-correct MP4, count/timing verification and exact qualified stills. Decode-back alone misses output profile/extra-track errors; structure alone misses unreadable samples/timing. Keep both properties and actual custody. Drop invented graph-memory admission and duplicate per-frame decode/segment walker; parser merging is optional, never a reason for losing a check. Prove real valid/bad bytes, actual resource failure versus definite corruption, a maximum legal job, output race/crash and native cleanup. OOM ambiguity stays visible.

### Investigation and runtime presentation — Serves_ReviewReads and Runs_RuntimeCommands

#### Best-known engineering

Read-only source-bound views, separation of authoritative data from derived output, bounded streaming and direct rendering. A useful abstraction must reduce actual complexity rather than speculate about future readers ([YAGNI](https://martinfowler.com/bliki/Yagni.html)).

#### Why this is minimally sufficient

REQ013/038/040 and Jenkins acceptance need exact test-name occurrence lookup, timeline, qualified payloads, HTTP/resource facts and offline results. Raw events alone are not command rows; loading whole histories or repeated per-row scans wastes memory/time. Keep a compact per-invocation metadata fold and bounded chosen payload page, direct qualified byte range and a verified output stage. Remove generic ItemUses/legacy ordering, measure twins, duplicated source render passes and publication stores. No query engine/dashboard/index service. Prove filters/unknown counts/continuation and exact fields, malformed/missing sources, no unqualified raw fallback, staged cleanup and ordinary human/fresh-AI investigation.

### Shared primitives, architecture checks and build/test/development tooling

#### Best-known engineering

Shared vocabulary only for real common values, acyclic declared dependencies, compiler-enforced boundaries, deterministic builds and isolated test resources. Match test scope to the claim, with complete owned setup/teardown ([Google's test engineering](https://abseil.io/resources/swe-book/html/ch11.html)).

#### Why this is minimally sufficient

The owner's clean architecture/test requirements need trustworthy names/roles/directions, untangled tests and honest results. Convention alone drifts; a universal checker cannot prove behavior. Keep existing shared Roslyn/build checks, exact execution/cleanup receipts and small neutral reused facilities. Drop retired-mechanism tests only after their behavior is mapped. No per-file registry, generic fixture framework, mandatory mutation quota or whole-machine serialization without a real conflict. Positive/negative guard controls, causal assertions and actual parallel overlap/cleanup must support claims. No framework is introduced just to enforce this document.

### Deleted groups

Enforces_SingleExecutionWriter, Maintains_ExecutionRecord old persistence, Maintains_EvidenceInventory and Publishes_SealedReviewBundles do not get new 'best art' wrappers to preserve them. Their required guarantees are assigned above.
