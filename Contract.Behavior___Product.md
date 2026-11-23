# Mega

**In one screen**
Mega is a Windows browser automation and evidence system for supported Chrome test instructions.
It replaces legacy UI automation area by area using its own FitSharp vocabulary.
It serves test authors, migration and framework maintainers, operators, policy maintainers and human/AI reviewers.
Never fabricate success, completion, evidence or process attribution.
Keep automation outcome, external verdict, evidence, readiness and persistence facts separate.
Never replay uncertain browser effects during recovery.
Protect accepted work: retain accepted video until verified success or explicit irrecoverable failure.

## Index

| Section or area | Link |
|---|---|
| In one screen | [Mega](#mega) |
| Index | [Index](#index) |
| Users | [Users](#users) |
| Run lifecycle | [Run lifecycle](#run-lifecycle) |
| Requirements by area | [Requirements by area](#requirements-by-area) |
| REQ texts | [REQ texts](#req-texts) |
| Process loss reporting | [Process loss reporting](#process-loss-reporting) |
| Background video admission | [Background video admission](#background-video-admission) |
| Bounds | [Bounds](#bounds) |
| Survival and recovery | [Survival and recovery](#survival-and-recovery) |
| Operational prerequisites | [Operational prerequisites](#operational-prerequisites) |
| Retention | [Retention](#retention) |
| Review output | [Review output](#review-output) |
| Hard rules | [Hard rules](#hard-rules) |
| Non-goals | [Non-goals](#non-goals) |
| Open questions | [Open questions](#open-questions) |
| Area: Activation and identity | [Activation and identity](#area-activation-and-identity) |
| Area: Commands and sessions | [Commands and sessions](#area-commands-and-sessions) |
| Area: Timeouts and continuation | [Timeouts and continuation](#area-timeouts-and-continuation) |
| Area: Browser and migration | [Browser and migration](#area-browser-and-migration) |
| Area: Evidence capture | [Evidence capture](#area-evidence-capture) |
| Area: Time and attribution | [Time and attribution](#area-time-and-attribution) |
| Area: Process loss | [Process loss](#area-process-loss) |
| Area: Resources and admission | [Resources and admission](#area-resources-and-admission) |
| Area: Background video | [Background video](#area-background-video) |
| Area: Recovery | [Recovery](#area-recovery) |
| Area: Finalization and publication | [Finalization and publication](#area-finalization-and-publication) |
| Area: Review access | [Review access](#area-review-access) |
| Area: Evidence policy | [Evidence policy](#area-evidence-policy) |
| Area: Isolation | [Isolation](#area-isolation) |
| Area: Retention | [Retention](#area-retention) |

## Users

| Role | Needs |
|---|---|
| **Test authors** | Express supported browser actions and checks through FitNesse/FitSharp; understand failure and continuation behavior; set permitted operation and execution timeouts; receive reliable results without managing evidence processing. |
| **Failure reviewers** | Find the exact execution; see what failed or became unobservable, when it happened and which command was involved; inspect relevant video, images, command results and diagnostics without consuming an indiscriminate evidence dump. |
| **External AI reviewers** | Read a compact machine-consumable summary, discover available evidence, follow stable references and retrieve bounded selections. Mega supplies facts; the external reviewer performs interpretation. |
| **Operators** | Configure approved execution and evidence settings, provision the supported environment, run several isolated runners, see pending processing and failures, recover interrupted evidence work and know when selected results are ready. |
| **Evidence-policy maintainers** | Choose useful capture sources, required versus optional evidence and finite resource limits; apply changes prospectively and measure their investigation value and operational cost. |
| **Framework maintainers** | Add supported operations and migrate behavior while preserving command semantics, isolation, failure truth, recovery and evidence integrity. |

**Confidence:** High for the needs, from recorded requirements and operator workflows. The division into these
role names is inferred for this handover; it does not require separate people or permission systems.

## Run lifecycle

Required behavior; these explanatory steps do not claim complete implementation.

1. Prepare the approved Windows/Chrome environment, writable storage, evidence settings and isolated resources.
   [REQ-014](#req-014), [REQ-030](#req-030), [REQ-035](#req-035), [REQ-045](#req-045)

2. Activate Mega before setup or test activity; keep one UI engine per selected script.
   [REQ-001](#req-001), [REQ-024](#req-024)

3. Accept activation durably with identity, settings and policy resolution; refuse conflicts before browser effects.
   [REQ-001](#req-001), [REQ-033](#req-033), [REQ-035](#req-035)

4. Arm the independent execution deadline; begin approved capture before authentication; keep identity across logins.
   [REQ-001](#req-001), [REQ-021](#req-021), [REQ-030](#req-030)

5. Preserve authored commands, intent, targets and order; give each line one total elapsed-time budget.
   [REQ-021](#req-021), [REQ-022](#req-022), [REQ-036](#req-036)

6. Observe browser work, results, timings, sessions, diagnostics and resources within evidence bounds; preserve gaps.
   [REQ-005](#req-005), [REQ-007](#req-007), [REQ-016](#req-016), [REQ-022](#req-022), [REQ-025](#req-025), [REQ-027](#req-027), [REQ-029](#req-029)

7. Record success, soft failure, blocking failure or uncertainty; neutral wait expiry alone does not fail the test.
   [REQ-020](#req-020), [REQ-023](#req-023), [REQ-042](#req-042)

8. Protect failure video with up to 10 seconds of lead-in for failed operations, through observed failure or interruption. Use the frozen tail for qualifying authored failures.
   [REQ-027](#req-027), [REQ-040](#req-040), [REQ-045](#req-045)

9. Accept one truthful terminal winner for completion, failure, threshold, timeout or necessary boundary loss.
   [REQ-001](#req-001), [REQ-003](#req-003), [REQ-019](#req-019), [REQ-020](#req-020), [REQ-021](#req-021), [REQ-042](#req-042)

10. Attempt bounded cleanup of owned browser resources; preserve protected stills and accepted processing inputs.
   [REQ-023](#req-023), [REQ-028](#req-028)

11. Release the active path after durable terminal truth and attributable finite handoff; allow the next queued test.
   [REQ-017](#req-017), [REQ-046](#req-046)

12. Keep accepted video durably pending with a visible reason until resource admission permits processing.
   [REQ-007](#req-007), [REQ-017](#req-017), [REQ-028](#req-028)

13. Verify MP4 success or record irrecoverable failure; retain source JPEGs until verified success permits removal.
   [REQ-011](#req-011), [REQ-028](#req-028)

14. Recover only exact surviving durable facts; resume justified evidence/publication work without replaying uncertain effects.
   [REQ-003](#req-003), [REQ-010](#req-010), [REQ-028](#req-028)

15. Settle evidence and publish isolated results; keep outcome, completeness, readiness and persistence separate.
   [REQ-006](#req-006), [REQ-008](#req-008), [REQ-009](#req-009), [REQ-012](#req-012), [REQ-019](#req-019), [REQ-043](#req-043), [REQ-044](#req-044)

16. Offer bounded final waiting for selected executions; wait expiry neither changes outcome nor discards pending work.
   [REQ-008](#req-008), [REQ-017](#req-017), [REQ-028](#req-028), [REQ-043](#req-043)

17. Open a compact summary and timeline, then filtered evidence; support local/offline read-only review.
   [REQ-013](#req-013), [REQ-038](#req-038), [REQ-039](#req-039), [REQ-040](#req-040), [REQ-044](#req-044)

18. Leave finalized-record retention and manual administration to external owners.
   [REQ-PERSIST-004](#req-persist-004), [REQ-PERSIST-005](#req-persist-005)

Step 11 is required for the handover under O23; the actual FitSharp next-test queue remains an implementation gap.
See [OQ-10](#oq-10). Background scheduling and recovery also retain the qualifications below.

## Requirements by area

The active consolidated requirement register contains **43 requirements**, numbered within REQ-001 through REQ-047.
**The original numbering is preserved, with gaps for absent or retired requirements.**

The register retains its original requirement numbers. It incorporates owner decisions, including retirement of a former migration obligation. Historical implementation terms are translated into behavioral language where needed. O23 decisions are recorded in [Open questions](#open-questions).

- **H — High confidence, from history:** an explicitly recorded accepted requirement. This does **not** mean
  its implementation is complete or that every historical constraint has been reconfirmed for the redesign.
- **V — Verified current behavior/configuration:** observed in inspected implementation or operator documentation; not automatically a permanent product requirement.
- **I — Inferred:** an operational clarification derived from the recorded requirements, requiring confirmation where indicated.

The consolidated register was recovered at revision `498e5a61b`. The sanity pass on 2026-10-18 rechecked published revision `685509125` and newer local
integration revision `d93c6424e`. The published branch had not advanced; the local revision is not a shipped-release claim. No internal file layout
is prescribed here. Historical references to an “authority” describe accountability; they do not require a particular internal component.

**Status discipline:** H establishes that a requirement was recorded, not that the current product satisfies it. V establishes only the inspected behavior, setting or documented workflow;
it does not establish successful operation on the target VM. Current settings and implementation limitations must not silently become mandatory redesign choices. In particular, the next-test
queue remains unverified/undelivered in the inspected documentation, complete process-loss attribution is not guaranteed, and no fixed CPU averaging window has been specified.

Gists are navigation summaries, not requirement text. The original register has 44 entries; numbering gaps stay unfilled.
Retention is governed separately by [REQ-PERSIST-004](#req-persist-004) and [REQ-PERSIST-005](#req-persist-005).

| REQ | Area | Gist (summary only) |
|---|---|---|
| [REQ-001](#req-001) | <a id="area-activation-and-identity"></a>Activation and identity | Gist: Bind each invocation to a unique durable execution; external ids remain lookup references. |
| [REQ-033](#req-033) | Activation and identity | Gist: Freeze activation durably and atomically before authorizing effects. |
| [REQ-022](#req-022) | <a id="area-commands-and-sessions"></a>Commands and sessions | Gist: Preserve exact authored commands, targets, order, results, timing, and session context. |
| [REQ-023](#req-023) | Commands and sessions | Gist: Support current UI operations, distinct wait semantics, sequential sessions, and bounded cleanup. |
| [REQ-036](#req-036) | Commands and sessions | Gist: Attempt effects once unless justified; keep provider facts separate from outcome decisions. |
| [REQ-037](#req-037) | Commands and sessions | Gist: Keep distinct sequential UI sessions, with at most one active per execution. |
| [REQ-020](#req-020) | <a id="area-timeouts-and-continuation"></a>Timeouts and continuation | Gist: Resolve operation failure classifications and enforce bounded continuation. |
| [REQ-021](#req-021) | Timeouts and continuation | Gist: Enforce one command budget and an independent execution deadline. |
| [REQ-042](#req-042) | Timeouts and continuation | Gist: Resolve exactly succeeded, failed, or interrupted while preserving uncertainty and external verdicts. |
| [REQ-004](#req-004) | <a id="area-browser-and-migration"></a>Browser and migration | Gist: Keep authored commands provider-neutral; implement Chrome only. |
| [REQ-024](#req-024) | Browser and migration | Gist: Migrate selected scripts incrementally with one UI engine per script. |
| [REQ-006](#req-006) | <a id="area-evidence-capture"></a>Evidence capture | Gist: Preserve automation outcome when evidence fails. |
| [REQ-027](#req-027) | Evidence capture | Gist: Protect bounded JPEG failure windows; encode off the active path. |
| [REQ-030](#req-030) | Evidence capture | Gist: Begin approved capture before authentication without deliberate access-material extraction. |
| [REQ-047](#req-047) | Evidence capture | Gist: Expose evidence degradation without changing automation flow or outcome. |
| [REQ-005](#req-005) | <a id="area-time-and-attribution"></a>Time and attribution | Gist: Timestamp and correlate every observation and artifact. |
| [REQ-019](#req-019) | Time and attribution | Gist: Preserve independent outcome, discontinuity, evidence, readiness, persistence, and projection facts. |
| [REQ-025](#req-025) | Time and attribution | Gist: Preserve chronology, durations, order, source timing, and uncertainty. |
| [REQ-029](#req-029) | Time and attribution | Gist: Keep evidence identity, provenance, time, integrity, and gaps traceable. |
| [REQ-003](#req-003) | <a id="area-process-loss"></a>Process loss | Gist: Runner failure cannot invent terminal or evidence truth. |
| [REQ-015](#req-015) | Process loss | Gist: Report distinguishable first-observed boundary losses without causal inference. |
| [REQ-007](#req-007) | <a id="area-resources-and-admission"></a>Resources and admission | Gist: Bound capture, materialization, and persistence resources. |
| [REQ-016](#req-016) | Resources and admission | Gist: Correlate bounded machine and owned-process resource observations. |
| [REQ-046](#req-046) | Resources and admission | Gist: Keep automation distortion within accepted measured bounds. |
| [REQ-017](#req-017) | <a id="area-background-video"></a>Background video | Gist: Release the test path after durable terminal truth and finite work handoff. |
| [REQ-028](#req-028) | Background video | Gist: Retain accepted video work until verified MP4 success or explicit irrecoverable failure. |
| [REQ-010](#req-010) | <a id="area-recovery"></a>Recovery | Gist: Recover exact durable facts without replaying uncertain browser effects. |
| [REQ-009](#req-009) | <a id="area-finalization-and-publication"></a>Finalization and publication | Gist: Converge on one sealed authoritative source. |
| [REQ-011](#req-011) | Finalization and publication | Gist: Qualify exact artifact candidates fail-closed without raw fallback. |
| [REQ-012](#req-012) | Finalization and publication | Gist: Derive immutable review content by outcome from one foundation with versioned provenance. |
| [REQ-043](#req-043) | Finalization and publication | Gist: Publish finalized source idempotently into isolated filesystem namespaces. |
| [REQ-044](#req-044) | Finalization and publication | Gist: Keep derived projections immutable, provenance-bound, and separate from evidence completeness. |
| [REQ-013](#req-013) | <a id="area-review-access"></a>Review access | Gist: Provide progressive, bounded, read-only review of discoverable evidence. |
| [REQ-038](#req-038) | Review access | Gist: Expose one machine-consumable execution spine, command timeline, and evidence index. |
| [REQ-040](#req-040) | Review access | Gist: Expose failure triggers, command detail, protected windows, degradation, and explicit uncertainty. |
| [REQ-008](#req-008) | <a id="area-evidence-policy"></a>Evidence policy | Gist: Keep evidence and readiness states distinct without silent upgrades. |
| [REQ-026](#req-026) | Evidence policy | Gist: Admit evidence by investigation value, cost, and prospective priority. |
| [REQ-035](#req-035) | Evidence policy | Gist: Govern immutable prospective evidence policies centrally; preserve explicit resolution failures. |
| [REQ-045](#req-045) | Evidence policy | Gist: Freeze explicit evidence bounds, priorities, admission, and disclosure per execution. |
| [REQ-002](#req-002) | <a id="area-isolation"></a>Isolation | Gist: Authenticate and bound communication between stock FitSharp and a separate runtime. |
| [REQ-014](#req-014) | Isolation | Gist: Isolate approximately five runners and their explicitly owned resources. |
| [REQ-034](#req-034) | Isolation | Gist: Give each execution a private runtime host and single-writer authority. |
| [REQ-039](#req-039) | <a id="area-retention"></a>Retention | Gist: Substantiate successful verification while declaring coverage limits and evidence gaps. |

## REQ texts

### REQ-001

A Mega-enabled script explicitly activates Mega before its setup or test activity; each accepted activation binds one full script invocation to exactly one login-independent Mega execution that spans the invocation through one truthful terminal boundary. Login or session changes never split it, external run membership never aggregates it, and one durable identity, frozen effective context, and immutable terminal winner govern it. External run, test and attempt ids are lookup references, not execution identity; repeated attempts remain distinct and independently retrievable without overwriting results.

### REQ-002

Stock FitSharp communicates with a separate Mega runtime through an authenticated, bounded boundary that preserves execution isolation. Named pipes are the current transport choice, not a requirement; another transport must preserve authentication, isolation and finite resource bounds. The private runtime-host process per execution remains required by REQ-034.

### REQ-003

Runner failure cannot fabricate terminal, evidence, persistence, or projection truth.

### REQ-004

Mega supports provider-neutral authored command semantics, but Chrome is the only browser implementation.

### REQ-005

Every observation and artifact is objectively timestamped and correlated to exactly one owning execution; an activity is attached when it is known, and an observation whose activity is not known is still correlated and never dropped. Chronology and stated uncertainty belong to REQ-025 and the no-duplicate rule to REQ-029; this row owes no second proof for either.

### REQ-006

Evidence failure cannot rewrite the automation outcome. [REQ-047](#req-047) owns this principle and its proof; this stable ID owes no separate acceptance item.

### REQ-007

Capture, materialization, and persistence remain finite and resource-bounded.

### REQ-008

Unknown, Ambiguous, Incomplete, Pending, Failed, Reduced, Deferred, Omitted, and domain-equivalent evidence or readiness states remain distinct where applicable and never silently upgrade one another.

### REQ-009

Finalization converges to one sealed authoritative source without conflicting publication truth.

### REQ-010

Recovery uses exact durable facts in a fresh process and never replays uncertain browser effects.

### REQ-011

Artifact qualification is fail-closed, candidate-bound and has no raw fallback. Qualification happens once, at acceptance. A later read verifies the returned bytes by digest, within the caller supplied bounds, against the record that binds those bytes to artifact, execution, representation and rule; byte-identical bytes are never requalified and there is no verify-then-reopen race. New or derived bytes, such as previews, reductions and re-encodes, never inherit acceptance and qualify on their own.

### REQ-012

Merged into [REQ-044](#req-044), which owns the derived-view source binding and proof. [REQ-043](#req-043) governs publication idempotency; this stable ID adds no projection-version identity or separate acceptance item.

### REQ-013

A reviewer locates one execution by its unique Mega execution identity or explicit external run/test/attempt lookup references, distinguishes the readiness states owned by REQ-008, and progresses from a compact machine-consumable entry through filtered metadata or previews to selected bounded qualified payload retrieval while the full retained evidence index remains discoverable. Locate is bounded and read-only; authoritative filters select the review-index fields owned by REQ-038; every filtered view discloses its selection and never claims to be the whole case. Commands, triggers, sessions, and views reference one authoritative evidence identity and payload; near-duplicate reduction is explicit Evidence Policy and never silently erases distinct evidence, while previews or extractions are disposable traceable views rather than new source or projection authority. Mega neither monitors Jenkins nor invokes AI. Repeated attempts remain distinct and individually retrievable.

### REQ-014

Independent runners can operate on one Windows VM without cross-execution identity, database, artifact, session, browser, process, cleanup, or background-work contamination; membership is explicit and ambient similarity never authorizes adoption. Approximately five runners is a representative rehearsal workload, not an architectural count or a capacity promise.

### REQ-015

Objective lifecycle evidence identifies the first observed stop, disconnect, or discontinuity where distinguishable among FitSharp or runner, Mega runtime host, Playwright or browser-control boundary, and Chrome with its relevant owned process tree; otherwise the result remains Unknown or Ambiguous without causal inference.

### REQ-016

Every run records a bounded, cheap series at the steady cadence from the reviewed settings file, defaulting to once a second: machine CPU, memory in use and available, free disk space, and CPU and memory of Mega-owned processes. Disk read/write counters remain where already recorded. Relevant owned-process lifetime and resource observations stay attributable and correlated with the execution timeline. Show the series on that timeline. A missing sample is an explicit gap and never blocks a run, test result or acceptance.

### REQ-017

After automation terminal truth and an attributable finite work handoff are durably committed, the originating test or runner path is releasable without waiting for deferrable evidence materialization or finalization, and the next queued test may start while the prior execution remains truthfully PendingForResources or otherwise processing. Expensive materialization remains off the active path and under accepted resource admission, but accepted retained-video work is never dropped and retains its durable success, failure, and recovery rules. Acceptance must show the next test starting through the real originating runner while the prior video remains pending; a queue model or terminal label alone does not prove release.

### REQ-019

Mega outcome, objective first-observed stop or discontinuity, externally reported test verdict, evidence completeness, processing readiness, persistence result, and owner-issued projection state remain orthogonal facts; disagreement and uncertainty are preserved rather than collapsed. A layer discontinuity is evidence rather than outcome or root cause, and runner or FitSharp disappearance alone does not force interrupted when the separate Mega runtime can still establish truthful terminal state.

### REQ-020

Every supported operation declares one safe default failure classification, continuation-permitted or blocking, and a script may request an override only where that exact operation contract explicitly permits it. Mega—not the script or provider—resolves and records the effective classification, applies it, and owns the execution-wide continuation threshold. Continuation-permitted failures use one counter with global default and effective soft maximum N = 4 and an explicit per-execution integer override limited to 0 through 4; the first four such failures may continue while the Mega outcome remains failed, failure N + 1 terminates, and the effective hard maximum is 1 because blocking bypasses the counter and terminates as failed immediately. Cancellation, deadline, boundary loss, and normal teardown remain distinct terminal inputs resolved by [Mega's terminal-outcome decision].

### REQ-021

The operation polling timeout defaults to 10 seconds; a set accepts 100 milliseconds through 90 seconds inclusive and lasts for subsequent authored lines in that execution until another set or reset restores 10 seconds. Executions do not inherit settings. Each authored line receives one fresh total elapsed-time budget from [Mega's command execution rules]; appearance, lookup, clickability, internal waits, permitted retries, and remaining operation work consume that same budget without nested restart. Verification observations and comparisons repeat at the existing bounded polling interval until early satisfaction or one soft failure at expiry. An effectful action is never silently repeated; any permitted retry must be justified as idempotent or conclusively before effect and consume remaining time. The whole-execution production default is exactly 20 minutes with accepted overrides from 20 seconds through 20 minutes inclusive; its independent deadline can act while automation blocks and cannot be disabled, replaced, or extended by operation timeout. After [Mega accepts the execution-timeout terminal result], no later normal operation is admitted; through available explicitly owned or integration capabilities Mega makes a bounded attempt, where technically possible, to stop or interrupt the outstanding supported operation and originating script path. Each intervention records objective observed success, observed failure, or unknown or not-observed, and no unobserved effect is reported as successful. Intervention authorizes neither machine scans nor process killing by executable-name similarity, and the historical 20-second VS-004 proof value is not a product default. Deadline expiry is Failed, never Interrupted. The existing integration route carries the best-effort interruption attempt unless it demonstrably cannot; no dedicated intervention lane is required.

### REQ-022

For every supported authored command Mega preserves exact authored identity and order, explicit operation intent, and the original supplied target identifier exactly as authored; target-derived meaning is only a separate non-authoritative hint, and later aliasing, standardization, or enrichment never overwrites the original. Authored section or group labels remain context rather than fake commands; composite children, provider calls, attempts, waits, and polls remain correlated execution detail beneath one authored command. The record preserves effective timeout and winning source, continuation policy, objective provider result, and explicit unknown or unobservable detail. Each completed authored line retains total elapsed duration including polling and its effective timeout, result and session identity with available authored group label. The first actual core session-establishment attempt supplies the login-start fact, including slow or failed establishment, distinct from activation, setup and later encoding. A failed collection verification retains the addressed row and each observed column expected/actual value; multiple mismatching cells remain one authored-line failure.

### REQ-023

**Explicit visibility wait.** `WaitUntil | ReadySelector | LimitMs | [FailureSelector] | [RefreshMs]` has one line-local limit from 100 through 110000 ms. An optional named failure condition is observed first and rechecked before accepting readiness. The wait passes on established readiness, fails softly on an observed named failure or expiry, and records the last established visibility. It keeps the ordinary polling cadence and the independent whole-execution deadline. Its own row exchange leaves the same 30-second reply allowance as the ambient ceiling. When it fails beyond the ordinary video protection cap and the evidence policy requests video for continued failures, the clip starts up to 10 seconds before the observed failure and uses the configured failure tail. This clip omits the beginning of the wait. Unavailable footage stays visible as a gap. The shipped default does not request video for continued failures.

Refresh is optional and fixed at a minimum of 1000 ms and shorter than the wait. It requires one durable effect admission before any refresh. Each refresh explicitly navigates by GET to the page's admitted initial HTTP(S) address with its query and without its fragment. Redirects do not select a new refresh target. Refresh attempts use at most the lesser of the period and the remaining original wait. After a refresh, poll for a full period or until the original wait ends. An unconfirmed refresh is recorded separately from the named result. Exact retries of the issued command do not run its refreshes again.

Current UI automation supports session establishment and ending, navigation, viewport configuration, target activation, text entry, option selection, property and collection verification, and observable-condition waits. Verification defaults to continuation after one failed authored line at polling expiry; any soft failure makes the final test failed. REQ-020 solely owns the soft-failure count, default and overrides. Pure standalone wait expiry is neutral with an explicit expired versus condition-met fact; it does not consume the soft count or determine downstream results. Explicitly verification-only waits may fail softly. Conclusive hard action failure or exhausted action budget blocks authored work; failed session establishment or authored end-session/Logout also blocks and fails. Every terminal path performs bounded cleanup of test-owned browser resources while preserving protected stills and accepted pending encoding/recovery inputs. Sequential sessions retain distinct identities within one execution and only one active UI session. Lifecycle and use target exact typed session identity and scope; ending a session does not end the execution, and provider handles and credentials remain private mechanics.

A target activation may also declare one browser request by exact method, origin and path, with an expected status and a close point strictly inside the budget the line runs under. An activation that does not complete keeps its own result. Once it completes, the line lasts until the close point. It succeeds only if exactly one request event with that method, origin and path was admitted from that page while the window was open, and the response to that same request, admitted before the close point, had the declared status. That is an observation at the client, not causation: the window opens just before the click, an event counts when the client admits it and not when the browser sent the request, and one unrelated request that matches inside the window satisfies the declaration. No admitted match, or that one answered with another status, fails the line as an action failure. Two or more matches, one not answered by the close point, or a window that did not stay open to its close point leave the line's result unobservable, which also fails the test and stops it. Only method, origin and path are compared; a request's query, headers and body are not compared, extracted or kept. A separate status check sends at most one GET, inside its budget, to a rooted path on the page's current origin from a request context of its own, which starts with no cookies and takes none of the browser context's credentials, headers, proxy, certificates or HTTPS-error policy, follows no redirect and retries nothing, and compares only the response status. A different status fails softly like a verification, a check that completes without a status is unobservable, and a check once issued is never sent again. The driver buffers the whole response before it gives the status; the operation budget bounds the check, not a size.

A script may send an HTTP request through its active browser session. `SendRequest` takes an explicit method, one rooted HTTP path on that page's current origin, and optional JSON text. The path excludes query, fragment, user information and host changes. The send is a blocking action and needs durable issuance before transport. It submits at most once under the original budget, follows no redirect, retries nothing and uses the session's cookies. The admitted response profile decides whether the request is served locally, sent or refused. A status received in time is an answer, even if it reports HTTP failure. A denied, unsettled or withdrawn send leaves no usable answer. API response cookies admitted by the browser's request context update the same session.

A response-profile fake for these commands supplies status and body locally. It leaves session cookies unchanged.

`CheckAnswer` verifies the latest established send in that exact session. It uses the expected HTTP status and may also verify the body against a named, admitted local JSON schema. It is a continuation-permitted verification and makes no network request. The observation identifies the send it checked. A new send or session closure invalidates the previous answer. At most one bounded body is retained privately in MEGA. The driver can buffer the whole HTTP response before MEGA receives it. Browser footage may describe the surrounding UI, while the HTTP status and comparison facts establish the server check.

For a named check, use `CheckAnswer | Status | Schema`. The schema is a literal name of up to 64 ASCII letters, digits, hyphens or underscores. The runtime reads `schemas/<name>.json` under the admitted `<stage>.response-profiles` directory, including when no response profile is selected. Each check reports the digest of the schema bytes it read. The read must remain inside that directory and the check's original budget. An accepted replay returns its established facts.

The supported Draft 2020-12 subset has an explicitly typed object root and explicit types throughout. A nested node may pair one type with null. The supported keywords are `type`, `properties`, `required` for declared properties, boolean `additionalProperties`, a single schema in `items`, and a nonempty scalar `enum` on a scalar node. An enum for a nullable node must include null if null should satisfy the enum. A supplied root `$schema` must name Draft 2020-12. Other keywords and references are refused. Schema input is bounded to 64 KiB, response retention to 256 KiB, and both JSON documents to depth 24. A UTF-8 byte-order mark is accepted. Enum numbers and response numbers used in numeric enums or integer comparisons must fit exactly in 28 decimal digits with a scale of at most 28. Other response fields do not have that numeric bound. Duplicate keys make either document ambiguous. An unavailable schema or body, or a response outside the evaluation bounds, leaves the comparison unavailable. A body received in time that is invalid or ambiguous JSON fails a named check. A status mismatch is still a failure when the named comparison is unavailable.

For these two commands, REQ-022 retains identities, order and applicable public fields. The request body is a protected input and is withheld from original fields, answers and review. The response body, cookies, headers and provider or validator error text are kept out of MEGA evidence. Schema findings carry the literal schema name, the digest of any captured bytes and a bounded set of fixed comparison categories. A test author's own script and its external framework may still show the input they supplied.

### REQ-024

A script uses one UI engine throughout. A Mega-enabled script may still call external non-UI setup fixtures. Their actions remain outside Mega's detailed UI evidence. Scripts adopt Mega's UI vocabulary area by area.

Mega owns its UI execution. It does not depend on the UI classes, code, methods, drivers, locators, provider models or browser state of the framework it replaces.

### REQ-025

Observation time preserves UTC chronology, monotonic duration and deadline measurement, deterministic per-execution order, occurrence versus receipt when known, point or interval shape, source precision and uncertainty, and never substitutes temporal proximity for an observed relationship.

### REQ-026

Evidence Policy may admit or promote a source, artifact type or default disclosure only when demonstrated marginal investigation value justifies its runtime, storage, transfer and review/context cost. Existing measurements or review evidence can supply proportionate justification; no separate benchmark procedure or Contract operation is owed. Default exposure favors useful bounded evidence; other retained evidence remains discoverable. REQ-045 owns the admission priority order, REQ-029 the no-duplicate rule, and REQ-028 protection of already accepted retained video.

### REQ-027

Active browser visual capture uses lightweight JPEG frames within execution-owned, policy-bounded buffering. A failed authored operation's video uses up to 10 seconds of lead-in and covers the operation through observed failure. Bound the lead-in by the first comparable frame or reported loss known at operation start. If no frame activity has reached ingress, start the window at the operation. Preserve the full request when timing is unestablished. A video requested by an interruption or boundary loss uses the same bound when the known first activity is comparable and earlier than its observation; otherwise it keeps the full lead-in. Represent actual elapsed duration and multiple overlapping triggers. The default tail is zero. Protect active lead-in and in-progress frames before rolling eviction, disclose missing timing or capture, and keep MP4 encoding off the active automation path. Direct temporary-disk spooling is the current choice, not a requirement; alternative bounded buffering must preserve isolation, protected evidence and durable accepted-work recovery.

The frozen `failure-tail-ms` setting requests 0–10000 ms after a continued or blocking authored failure. Omission means 0. The original failure observation and window identity stay fixed, and overlapping windows still form one job. The next authored command does not wait. A live normal End may keep frames running through a pending tail after its terminal is durable. The original execution deadline, an urgent stop or an observed loss can end capture first. Preserve the full request and disclose its uncovered extent. A tail that cannot leave capacity for the next command settles available coverage immediately. A deferred window can be lost before its first durable append if its capture owner dies. Once reserved, its append retries keep that settlement attempt's original cut.

### REQ-028

Every recording that policy accepts for retained video eventually produces an integrity-verified MP4 or an explicit irrecoverable failure; accepted work is durable and recoverable, scarcity remains PendingForResources, source JPEGs remain until verified success permits removal, and separately policy-admitted important still frames may remain.

### REQ-029

The authoritative record makes applicable execution and activity attribution, source and derivation provenance, represented time, integrity, availability or readiness, and incompleteness traceable; a retained payload must not acquire a second authoritative identity across references, lifecycle transitions, review views, or bounded extraction.

### REQ-030

Capture begins before authentication for synthetic or explicitly approved QA activity. Authored command arguments may retain an authored password for explicitly approved synthetic or fake-data QA activity; apart from that retention, Mega avoids deliberate plaintext password, token, cookie, authorization-header, or equivalent access-material extraction and serialization without creating scanning, redaction, sanitization, or confidentiality machinery.

### REQ-033

Execution activation atomically freezes identity, lifecycle policy and provenance, and effective evidence-policy resolution or explicit failure; exact retries are idempotent, conflicting reuse fails, rejected activation creates no execution, and no external effect is authorized before its durable owner record. The observable idempotency, conflict, frozen-context and pre-effect guarantees are required; no particular checkpoint choreography is mandated.

### REQ-034

Each accepted execution owns one private Mega runtime-host process for live execution owners; Mega introduces no persistent supervisor service, host-wide domain, discovery scan, or machine scheduler. Live execution ownership is single-writer authority: the host holds it from activation until its accepted terminal is delivered and settled, then relinquishes it, and any later writer (exact recovery or the shared worker) acquires the same authority. Serving that already-established terminal and refusals to a still-connected runner is not ownership: after release the host writes nothing.

### REQ-035

Evidence policy is centrally governed, immutable and prospective; scripts cannot override it. Each execution freezes exactly one effective policy reference or an explicit invalid, incompatible, unavailable or no-configured-coverage result. Operators change evidence settings by deploying a reviewed settings file and undo a change by restoring an earlier one; Mega offers no trial, promotion or rollback command. Each run freezes the exact validated terms and content digest it resolved, so a later deployment or restoration never rewrites a prior execution. A replacement in progress yields one complete configuration or an explicit failure. Resolution failure stays explicit, invents no default and blocks no automation.

### REQ-036

State-changing provider effects are single-attempt unless idempotency or conclusive pre-effect evidence is established; effect-issued, completion-observed, completion-unknown, failure and diagnostic facts remain objective, and provider mechanics never decide continuation or execution outcome.

### REQ-037

Merged into [REQ-023](#req-023), which owns typed sequential-session identity, exact targeting, one active UI session and their proof; this stable ID owes no separate acceptance item.

### REQ-038

Every execution exposes a logical machine-consumable review foundation comprising an execution spine, complete supported-command timeline, and artifact or observation index over one authoritative history rather than mandated duplicate files or stores. The spine exposes applicable execution identity and external correlation, lifecycle boundary, Mega outcome, termination cause, evidence completeness, processing readiness and persistence context, and declared coverage limits; the command timeline preserves every supported authored command with authoritative order and result; the index exposes stable identity, type, represented time, provenance, integrity, availability or readiness, correlations, and applicable gaps. Stable references permit traversal among execution, command, session, trigger, and evidence wherever those relationships are known.

### REQ-039

A successful Proof Record exposes the common review foundation, complete supported-command history, and observations needed to substantiate supported verification, including applicable expected value, observed value, matcher, and comparison result; it also declares coverage limitations, Evidence Completeness and applicable degradation or gaps, and retained-evidence index entries. High-frequency rolling browser media is not retained merely because it was captured, and checkpoints or media beyond required verification evidence require explicit effective Evidence Policy admission for demonstrated investigation or comparison value. Any successful recording accepted for retained video still follows durable PendingForResources through verified MP4 or explicit irrecoverable failure.

### REQ-040

A failed or interrupted Investigation Case File exposes the common review foundation and, where applicable, a trigger ledger with stable trigger identity, observed time, command or execution context, trigger type, and resolved continuation or termination effect; available operation lead-in up to 10 seconds and evidence through the requested failure window, including any configured authored failure tail; objective provider and failure facts; composite-child, polling, attempt, cleanup, finalization, termination, and termination-attempt detail; the last successfully completed supported command and whether affected-command completion was observed; continuation and later failures; unavailable artifacts, incomplete trigger windows, capture or resource degradation, and every applicable explicit gap or unknown. Bounded Evidence Policy can distinguish applicable qualifying trigger classes for continuation-permitted supported failure, blocking supported failure, continuation-threshold termination, execution timeout, objectively observed execution, runtime, browser-control, or Chrome interruption or boundary loss, and evidence-capture or evidence-processing degradation; multiple triggers remain policy-bounded and are categories rather than diagnoses. Only when a current consumer needs it, accepted policy may add a stable comparison reference to a compatible successful Proof Record without copying its evidence. Trigger semantics remain objective and never add diagnosis, root-cause inference, or blame.

### REQ-042

The Mega outcome vocabulary is exactly succeeded, failed, or interrupted. Truthful normal completion with no supported-operation failure is succeeded; any observed supported-operation failure is failed even when continuation was permitted; blocking failure, continuation-threshold termination, and execution_timeout are failed. Runner or FitSharp disappearance alone does not force interrupted when the separate runtime can establish truthful terminal state. Interrupted applies only when loss of a required execution boundary prevents Mega from truthfully establishing succeeded or failed and surviving durable facts establish neither ordinary outcome; already durable history remains preserved, Evidence Completeness is explicitly incomplete for unavailable required boundary or coverage, and missing outcome, effect, or evidence remains Unknown rather than inferred. The external framework verdict remains separate. A normal script end while the delivery of a permitted command remains unestablished is failed, because completion could not be established; that command stays Unknown in history and is never replayed (owner decision, 2026-10-19).

### REQ-043

Finalized authoritative source and applicable retained artifacts are published idempotently to configured filesystem storage in an execution-unique namespace that prevents overlap, overwrite, or foreign adoption. Observable persistence result is completed, failed, or incomplete; staging files, partial MP4s, and incomplete writes never masquerade as finalized material, and persistence failure does not change normal automation outcome or test flow.

### REQ-044

A projection is an immutable derived view over one authoritative history and common review foundation. Outcome selects the success or failure/interruption content in REQ-039 and REQ-040, not mandatory separate pages or stores; authoritative evidence is not duplicated. Each view states its exact source and derivation provenance. Regeneration never mutates or reinterprets authoritative source. No final projection-completeness claim is allowed while required source or materialization work is pending or running. Structural projection completeness remains separate from Evidence Completeness; an explicit Unknown, limitation or gap satisfies a field only where its contract permits, without upgrading evidence truth. No conflicting finalized result is possible; REQ-043 governs idempotent publication. A dedicated projection-version identity and same-version conflict rules are not required where nothing consumes them. A newer schema exposes a limitation or refuses missing source facts, never invents them. Investigation filtering, preview or extraction creates no permanent projection implicitly. This requirement absorbs REQ-012 and owns its proof.

### REQ-045

Every execution freezes one effective immutable Evidence Policy reference or explicit resolution failure. The effective policy deterministically defines applicable admitted sources and artifacts, required or optional classification, frame and capture parameters, rolling retention and operation-interval failure windows with up to 10 seconds of lead-in, active-operation protection through the supported 90-second ambient polling maximum, the late explicit-wait failure window, the optional bounded authored failure tail, size and temporary-storage bounds, background and materialization bounds, resource-suitability or admission parameters, and evidence priority and default disclosure. Before acceptance under constrained capacity its priority is required trigger or failure evidence plus minimum authoritative investigation truth, then optional investigation depth, then optional successful-execution depth; accepted retained-video work cannot be discarded and remains governed by REQ-028. Individual tests cannot mutate policy, and exact target-VM thresholds, concurrency, and budgets remain measured configuration rather than architecture constants.

### REQ-046

Measured acceptance on representative workloads: active capture and post-test evidence processing must not materially distort supported automation behavior, outcomes or timing, or next-test start beyond explicitly accepted measured bounds. One measurement plan and owner prove this once and are cited where distortion originates: live capture, run control and video work. This is not a Contract operation or a new per-component benchmark obligation.

### REQ-047

Evidence initialization, capture, materialization, or persistence degradation alone changes neither normal automation flow nor Mega automation outcome; surviving independent evidence sources continue best-effort without making the test wait for evidence recovery. Missing required evidence makes Evidence Completeness incomplete, while missing optional evidence creates an explicit optional gap and may leave the required-evidence baseline complete. Where observable, degradation records source or stage, beginning and end or affected interval, scope, useful objective diagnostics, and recovery status; automation or provider operation failure remains automation failure rather than evidence degradation. Degradation and surviving evidence stay attributable to the same execution, and applicable gaps or limitations are visible through [progressive reviewer access]. Before evidence or materialization is accepted, policy may reduce, sample, omit, or decline optional or candidate work; after retained-video work is accepted, temporary pressure is PendingForResources and never authorizes dropping it under REQ-028.

## Process loss reporting

**Confidence: H for the required distinctions; V for exact-process attribution and timestamp comparison; I for this consolidated presentation.**

For a runner, runtime host, browser-control connection, Chrome process or relevant owned child process:

- Identify **which execution and which explicitly associated process or connection** the observation concerns.
- Distinguish a confirmed process exit from a connection loss, failed operation, missing response or unavailable observation.
- Record the **observed time**, its precision or uncertainty, and whether the event was expected cleanup or an unplanned loss where known.
- Identify the command active at the observation if that relationship is established. Include the last
  successfully completed supported command and whether the affected command’s completion was observed.
- Make the last retained evidence and any subsequent gap discoverable. “Last observed alive” and “first observed dead/disconnected”
  must not be presented as an exact physical death time unless that time was actually obtained.
- Use exact process identity, including protection against process-ID reuse. A matching executable name is insufficient.
- Report the **first observed** distinguishable event. **Decided (O23):** When host and observer die together, report every fact surviving evidence establishes;
  mark only unsupported attribution or timing as `Unknown` or `Ambiguous`. Overlapping timing uncertainty does not erase other established facts.
- Do not claim the first observed failure caused the other failures.

- For the **encoder**, additionally expose the affected accepted job, last durable processing state, known process
  identity, startup failure, interrupted attempt, retry/recovery status and whether a verified output exists. Encoder
  failure is an evidence-processing failure; it must not retroactively change the automation outcome.

- The inspected encoder diagnostics include queue/CPU waiting, pauses, processing time, attempts, recoveries, resource measurements and
  output integrity. A uniform process-death report covering every helper process is **not yet established**; see [OQ-08](#oq-08).

**How the current observations are obtained — V, without prescribing a redesign mechanism:**

| Subject | Observation available and its limit |
|---|---|
| Runner / FitSharp | The authenticated connection is associated with an exact operating-system process identity, including its start time. Process-exit notifications and observed exit state are recorded separately from transport disconnection. A disconnected connection alone is not proof of a dead runner. |
| Chrome and observed owned children | Browser-reported process membership is bound to exact process identities; exit notifications and observed exit state identify a stopped member. A child that was never observed cannot be retrospectively claimed as monitored. |
| Browser-control connection | A browser disconnection event identifies loss of control connectivity. It does not independently establish which process died. |
| Mega runtime host | Its identity and active state are recorded. An abrupt host death can also stop its evidence observer. Surviving records, external observations and exact recovery facts may establish a loss, but the inspected path does not prove a universal, durable report of the host's own exact death time. |
| Encoder and other helpers | The encoder records its own process identity and processing diagnostics; a later attempt can recognize interrupted durable work. An interrupted attempt does not by itself establish the physical cause or exact death time. Other helpers require explicit ownership and an actual observation; no universal helper-process coverage was verified. |

When the runtime observes the authenticated runner's exact process exit before the first ending close, it closes the execution through its owned shutdown path. The first closing cause and any accepted terminal stand. An already elapsed deadline remains Failed. If runner loss starts ending, an observed supported-operation failure remains Failed and otherwise the outcome is Interrupted.

- Event ordering uses a shared monotonic clock domain where comparable; otherwise UTC uncertainty intervals
  must distinguish the observations. Overlapping or indistinguishable observations stay ambiguous. A planned
  cleanup stop remains labeled as planned and must not be presented as an unexpected crash.

## Background video admission

**Confidence: V for current defaults and checks; H for durable accepted work and resource admission.**
Exact deployment values still require measurement. The shipped CPU thresholds were amended on 2026-11-13 after a loaded measurement; O23's 90 and 95 remain valid operator values.

| Admission or processing condition | Current behavior or O23 decision |
|---|---|
| **Start/resume CPU threshold** | **Amended (2026-11-13, supersedes the O23 default):** the shipped default is **100**, which never defers for CPU. An operator value below 100 admits only strictly below it; exactly that value is not admitted. |
| **Pause threshold** | **Amended (2026-11-13, supersedes the O23 default):** the shipped default is **100**, which never pauses for CPU. An operator value below 100 pauses at or above it. |
| **Encoding priority** | Native encoding asks Windows for below-normal priority on the worker process and asks for the previous priority back after each native step, so encoding yields to tests instead of waiting for an idle machine. If Windows refuses either request the video is still encoded and its outcome is unchanged; a refused return can leave the worker at below-normal priority until its next native step or its exit. Under saturation by normal-priority work a video can stay pending until the load eases. |
| **CPU measuring window** | Usage is calculated from the difference between **successive valid machine-wide CPU counter readings**. There is no verified fixed one-second, five-second or other averaging window. The first reading cannot establish utilization. |
| **Ongoing checks** | The inspected implementation limits normal admission refreshes to no more frequently than approximately **50 ms**; CPU-pause polling uses approximately **250 ms** waits. These are polling details, not a guaranteed averaging window. |
| **Unknown CPU or disk facts** | Do not assume resources are available. Defer, or report an explicitly established inability to complete when the necessary facts cannot be recovered. |
| **Disk capacity** | The observed free space must be at least the accepted maximum output-video size. This is a capacity check, not a reservation or a guarantee of disk throughput. |
| **Accepted inputs** | Work must belong to the exact execution, have a durable accepted description and valid retained inputs, and satisfy the accepted evidence bounds. Conflicting identity reuse is refused. |
| **Evidence prerequisites** | The inspected implementation also waits for a qualified conclusion of the relevant lifecycle evidence. Its current failure/wait rules need reconfirmation; they must not become an unexplained redesign constraint. |
| **Exclusive processing** | Competing processing of the same accepted work is excluded. Encoding is serialized within the shared encoder scope; the default exclusion is machine-wide, but a configured scope can separate it. Do not claim an unconditional one-encoder limit across every deployment configuration. |
| **Memory and disk-I/O thresholds** | Resource observations exist, but I did **not** verify additional numerical memory or disk-I/O admission thresholds in the inspected encoder admission decision. Do not invent them. |
| **Pausing** | Cooperative between encoding samples. Already-running native work and finalization are not guaranteed to be instantly suspended. |
| **Configuration validation** | Percentages are integers from 0 through 100, with start at most pause. Exactly 100 means no CPU hold for that threshold. Invalid values are refused rather than silently clamped. |

While a job waits:

- Its pending state and applicable reason remain visible.
- Its accepted source material remains durable.
- The active test and next-test path must not wait for encoding.
- Temporary CPU pressure, an occupied encoder or temporary storage refusal must not be relabeled as successful completion.
- Failure to launch processing leaves accepted work pending, with a startup failure recorded where possible; later activation or explicit recovery can resume it.

- **If resources never become available** (see [OQ-04](#oq-04)): no verified maximum resource-wait lifetime was found. Current behavior
  can remain pending indefinitely. The requirement promises eventual verified success or explicit irrecoverable failure, but scarcity
  alone is not permission to discard the job or declare it irrecoverable. That tension requires an explicit operational decision.

- **Other current admission and failure distinctions — V:** encoding requires access to the accepted job under exclusive ownership, successful reading/validation of its durable state and retained inputs, and authority
  to write the resulting state. Already completed or irrecoverably failed work returns its established result. A recognized interrupted encoding attempt can return to pending and be retried. Temporary storage access
  refusal leaves work pending; invalid durable records or a failed media transformation can produce an explicit irrecoverable result. Unconfirmed terminal publication remains pending rather than becoming success.

- The lifecycle-evidence prerequisite has a separate current bound: more than **120 observed unavailable passes** can terminate that work as irrecoverable; this is a pass count, not a guaranteed elapsed-time deadline. Lifecycle
  evidence that is present but not qualified can leave work pending. Missing resource facts after observation has concluded can be treated as irrecoverable only when that observation path cannot refresh them. These are current
  behaviors to reassess against the desired recovery guarantee, not new requirements to copy into the redesign. Temporary queue retries begin at **500 ms** and can back off to **30 seconds**; they do not expire accepted work.

## Bounds

**Confidence: H that each execution's bounds are explicit and fixed ([REQ-007](#req-007), [REQ-045](#req-045)). The values are selected configuration, held by the sources named here; this section adds no numeric requirement.**

The [selected evidence settings](BuildVerification/evidence.settings.default) define capture, video, retention and admission values. The capture window follows [REQ-027](#req-027); configured cadence does not guarantee independently fresh images. The [runtime command contract](ProductionRealization/TestExecution/Runs_RuntimeCommands/Contract.Interface___RuntimeCommandLine.md) states operator inputs, the private wire bound and final-wait limits, and its [deployment and resources](ProductionRealization/TestExecution/Runs_RuntimeCommands/Contract.Interface___RuntimeCommandLine.md#deployment-and-resources) section names the owner of the runtime's internal operation budgets and row, read and output capacities.

Investigation lookup uses the [selected read profile](ProductionRealization/TestExecution/Runs_RuntimeCommands/Contract.Interface___RuntimeCommandLine.md#review-selection). Its metadata byte budget bounds newly scanned Record ground; it does not charge listed payload lengths or establish physical availability. Payload retrieval is separately bounded and verifies the accepted whole content binding on the same open handle. Continuation is explicit.

Additional operational rules:

- Video must preserve actual represented elapsed time. Overlapping protected intervals must not silently duplicate authoritative evidence.
- Capture may carry an explicitly identified held frame at the sampling cadence when no new browser image is available. A held image must not be described
  as a newly observed screenshot. Source time, receipt time, uncertainty and held-frame provenance remain distinguishable; a required fresh observation
  cannot be satisfied merely by relabeling an old image. **Confidence: V for the held-frame behavior; H for honest timing and evidence.**
- Discontinuous segments and missing intervals must be visibly disclosed rather than presented as continuous footage.
- Successful runs do not retain the entire rolling visual stream by default. Required verification evidence and separately admitted useful stills may remain.
- Diagnostic overflow must preserve useful error and boundary context where possible and disclose omitted counts or known ranges.
- These bounds must not be mistaken for a verified cap on total machine memory, total disk use across all executions or accumulated pending jobs.
- Current legacy Windows-path constraints require early, explicit rejection of unsupported storage locations.
  The exact path-length cap is a deployment compatibility constraint, not a desired universal product limit.

## Survival and recovery

**Confidence: H for the durable obligations below; V that recovery refuses or reports incomplete results when required durable
facts are absent. Durability across every possible machine/storage failure has not been proven by this inspection.**

Once durably accepted, the following must remain recoverable and attributable to the same execution: activation identity and effective settings; recorded command/effect facts;
the accepted terminal result and cause when one exists; accepted remaining-work descriptions and processing state; retained video inputs still needed for completion; qualified
artifacts and integrity/provenance facts; and established publication identities. A restart must preserve uncertainty about facts that were not durably committed.

Recovery may retry evidence encoding, validation and idempotent publication from those exact facts. It must not repeat a possibly completed browser action, invent a missing command result, create a
replacement execution to hide a failed one, choose a different terminal winner, overwrite another execution's output, or present partial output as complete. Surviving peer runners must remain isolated
when one runner or its host fails. Loss of the whole VM cannot promise continuous service; what resumes afterward depends on surviving durable data and an actual restart/recovery trigger.

## Operational prerequisites

**Confidence: V from the current supported operator workflow; H for explicit ownership, truthful
refusal and capture scope. These are operating conditions, not a proposed internal design.**

- The supported environment must provide the required browser and native MP4 encoder capabilities, writable storage and valid settings.
  Missing prerequisites must be reported explicitly; merely starting the program is not proof that video encoding works.
- The current supported capture route uses approved synthetic QA data and disposable QA credentials.
  It does not justify importing production secrets or assuming screenshots have been redacted.
- Evidence storage must be local, operator-owned, and protected from unapproved modification; the supported route
  rejects redirected storage locations. Isolation of several runners is not isolation of mutually untrusted tenants.
  Separate principals/storage and explicit host authorization are required where trust differs.
- Mega does not repair host permissions or turn an integrity check into a confidentiality guarantee. If storage access or
  policy resolution fails, report the actual refusal or evidence limitation without inventing successful persistence.

## Retention

These stable identifiers point to the finalized-results non-goal, their single governing home.

### REQ-PERSIST-004

Merged into the non-goal "Automatic archival, expiry or deletion of finalized results", which owns the prohibition and its proof. This stable ID adds no retention-management service.

### REQ-PERSIST-005

Merged into the same finalized-results non-goal: external manual deletion or modification requires no Mega deletion event, expiry policy or tracked state transition. Bounded temporary-buffer eviction and verified-success input reclamation remain permitted.

## Review output

**Confidence: H for trustworthy, progressive, read-only access; V for the portable/offline workflow.**

The reviewer must be able to obtain:

- A compact execution summary with outcome, termination cause, external correlation, completeness, processing readiness and persistence status.
- The complete supported-command timeline, including results, timings and uncertainty.
- An index of retained evidence, available artifacts, unavailable material and explicit gaps.
- Relevant images, failure video, browser diagnostics, lifecycle events and resource observations.
- Bounded filtered views and selected extraction without modifying authoritative results.
- A portable local/offline result that does not depend on the original running browser or test process.
- Explicit refresh/reload behavior when viewing persisted output; no claim that an old open page automatically reflects later processing.
- A truthful distinction between “the test finished,” “the video finished,” “the evidence was persisted” and “the review result is ready.”

The current viewer supports light and dark presentation, text labels for statuses and search/filtering.
**Decided (O23):** One review foundation serves all outcomes; success and failure/interruption differ in required content.
Separate pages are a presentation choice; historical names do not require duplicated stores or authoritative evidence.

**Owner addition (October 28, 2026; acceptance still owed):** Jenkins failure investigation is part of transfer acceptance. In a specific build, an exact test name resolves directly to that run's execution occurrences and qualified evidence without browsing the artifact root. Repeated names retain runner, iteration, attempt and execution identities; one build never substitutes another build's artifacts. The external framework verdict remains distinct from Mega outcome and evidence readiness.

One versioned machine-readable fact representation supplies both bounded queries and the human failure view. Preserve exact names, identities, units, source/profile provenance, unavailable data and collection limits. Cross-run comparisons keep their actual run identities and declare which profiles are comparable. Actual observed HTTP 500 responses must be retrievable by test and endpoint; console text containing `500` is not an HTTP fact. Missing, interrupted, truncated or uncollected observations must not become a clean zero. Login/session, operation and inter-command coverage must be explicit. This adds observation and retrieval, not failure election or diagnosis.

Browser diagnostics cover the application interval from attachment of the page handlers before the first application navigation through the page's joined owned close, with browser launch, connection and context/page creation before attachment outside that coverage.

Before transfer, rehearse the ordinary Jenkins route here with 10–20 representative tests and three concurrent Mega runners. Prove real success and deliberate failure propagation, run-only archives, direct-link identity/integrity, repeated and escaped names, missing evidence and cross-run queries. A fresh-context AI investigation and the owner's human walkthrough must use the normal artifacts. Preserve normal Jenkins content security; no additional dashboard, database or plugin framework is required. Receiving-host checks and company-specific access remain separate evidence.

Operator final-wait results — V:

| Exit | Meaning |
|---|---|
| `0` | Every selected execution has accepted source and a verified local bundle, or the selection is explicitly empty. |
| `1` | Terminal failed/incomplete finalization. |
| `2` | Invalid input, a report failure, or a discovery failure: the invocation index did not list a selected execution. That is not proof that it was never produced, that nothing exists or that nothing is owed. |
| `3` | The deadline was reached with unresolved pending/missing/corrupt publication details. |

A selected execution whose source ends in an incomplete frame is reported `Unavailable` (`Incomplete`) and stays pending under the original observer cut, so an unfinished append can become readable. If it never does, exit `3` reports it unresolved. A damaged complete frame remains a source failure (`2`). Waiting neither repairs the Record nor extends any budget. Each non-lapsed read replaces the reported readiness; an incomplete read can replace an earlier Running observation with Unavailable (Incomplete) while the wait continues.

- These are finalization results, not automation verdicts: a failed test can still have a successfully completed review bundle.
- The wait report must be written to a new output location without overwriting a previous report.

## Hard rules

1. **Never fabricate success, completion, evidence or process attribution.** Missing information is not a favorable result.

2. **Keep independent facts separate.** Automation outcome, external test verdict, process discontinuity, evidence completeness, processing readiness and persistence result must not collapse into one status.

3. **One execution has one durable identity and one accepted terminal result.** Repeated requests must not create conflicting histories or overwrite the first accepted terminal cause.

4. **Never replay an uncertain browser effect during recovery.** Retrying evidence processing is different from repeating an action against the application.

5. **Fail closed where integrity or authority is uncertain.** Reject conflicting identities, foreign evidence, invalid artifacts and unconfirmed publication. Do not expose rejected raw payloads as a fallback.

6. **Failing closed on evidence must not fabricate an automation failure.** Withhold invalid evidence and report its gap while preserving the independently established test outcome.

7. **Every active wait and operation needs an explicit bound or a durable pending state that releases the caller.** An execution deadline does not imply a fixed deadline for resource-starved background work. One disclosed exception (owner, 2026-10-19): a storage call that Windows cannot cancel may wait past its bound until Windows recovers; Mega's own work, loops and waits stay bounded, no new work or effect starts after the bound, an in-flight commit that finishes late is reported Uncertain and reconciled, never as success and never replayed. If such a stall can also hold up stopping a script or releasing the next test, the owner is told before the affected box is accepted. Told and decided (owner, 2026-10-19): a timeout's stop request never waits for a stalled storage call; it asks the script and the blocked operation to stop at once and reports whether stopping was confirmed, not merely requested. The timeout is saved when storage allows; if Mega dies first, the review may lack that final fact, and a missing terminal record is never read as success. The next test waits for a saved terminal outcome and handoff, for capture to be secured or its gap durably disclosed, for fact-producing work to settle, and for both Record streams to close. A storage stall can still delay release. Foreground cleanup is also required. Decided (owner, 2026-11-13): once Windows has accepted the stop of the exact owned Chrome Job, all remaining owned browser processes are contained in that Job, and browser-control activity has ended, the existing owners can finish observing Chrome's exit, cleaning up the profile and retiring the launch after release. End carries no per-test notice for this deferred cleanup. A later cleanup failure or a retained profile may go unreported.

8. **Only explicitly owned resources may be affected.** No adoption or killing of processes based on executable-name similarity, nearby timestamps or apparent association.

9. **Keep exact time and relationship semantics.** Observation order is not causation. Receipt time is not automatically occurrence time. Uncertainty must remain visible.

10. **Protect accepted work.** Resource pressure can influence what new optional work is accepted; it cannot silently discard already accepted retained-video work.

11. **Do not change past evidence policy retroactively.** Each execution’s effective configuration and limitations remain identifiable.

12. **Do not publish partial output as finalized.** A partial MP4, staging file or merely existing file does not establish valid completion.

13. **Do not silently broaden capture or disclosure.** Approved QA scope and evidence bounds apply. Evidence qualification is not secret scanning or pixel redaction.

14. **Make degradation observable.** A failed write, missing frame, unavailable process observation or lost command completion must not become an empty successful result.

15. **Preserve useful behavior rather than historical machinery.** The redesign must satisfy these requirements without assuming any existing internal structure is necessary.

**Confidence:** High for rules 1–14 from the recorded requirements. Rule 15 is the explicit redesign instruction and the owner’s stated preference for minimum sufficient implementation.

## Non-goals

- **Automatic root-cause diagnosis or blame assignment.** Mega records objective facts and relationships;
  it does not turn “first observed stopped” into “caused the failure.” **Confidence: H.**
- **Invoking AI as part of the product’s execution or investigation workflow.** External AI reviewers may consume its output. **Confidence: H.**
- **Monitoring Jenkins or operating a general CI service.** External run identifiers provide correlation. **Confidence: H.**
- **A distributed, multi-machine scheduler or permanent machine-supervision service.** Supporting
  the originating runner’s next test does not imply such a service. **Confidence: H.**
- **Supporting alternative browsers in the current scope.** Chrome is the supported browser. **Confidence: H.**
- **Claiming detailed coverage of arbitrary external setup, application internals or unsupported activities.** Coverage limits must be stated. **Confidence: H.**
- **Replaying uncertain browser effects as recovery.** Evidence recovery does not authorize rerunning those actions. This does not forbid a separately
  requested new test execution with a new identity. **Confidence: H for the replay prohibition. Autonomous test repair/healing is not established
  as a product capability in the reviewed requirements; its exclusion is inferred, not an additional historical prohibition.**
- **Retaining every captured frame or producing full-run video for every successful test.** Extra successful-run evidence needs explicit admission and value. **Confidence: H.**
- **Automatic archival, expiry or deletion of finalized results.** Mega does not automatically archive, expire, delete, clean up or track a retention lifecycle for a written record or retained artifact. That administration is external. **Confidence: H.**
- **A general data-loss-prevention, secret-scanning, redaction or confidentiality product.** Readable pixels can
  contain sensitive content; capture must remain within the approved operational boundary. **Confidence: H.**
- **Managing Windows users, storage permissions or organizational authorization policy.** Denied access
  is reported as an operational failure. **Confidence: H, from the locked operational requirements.**
- **A hosted live dashboard or mandatory web server for review.** The accepted viewer direction is persisted
  local/offline output with explicit reload. **Confidence: H from later recorded decisions.**
- **Preserving the present internal organization, filenames, class hierarchy or project layout.** None is specified by this handover. **Confidence: explicit user instruction.**

Unsupported browser-native dialogs, new tabs/windows and cross-frame targeting are **not declared non-goals**. They are unresolved capability gaps.

## Open questions

### OQ-01
**Which historical implementation constraints remain binding for a clean redesign?**
Decided (O23): Keep the private runtime host per execution (REQ-034). Authenticated bounded isolation and bounded frame capture remain obligations;
named pipes and direct disk spooling are current choices, not requirements (REQ-002, REQ-027).

### OQ-02
**What is the required CPU averaging window?**
Decided (O23): Measurement remains required; no fixed CPU averaging window or sustained-below-threshold period is approved.
Use matched, repeated workloads under comparable controlled background load in a dedicated quiet window, separate from the Full.

### OQ-03
**Does pausing begin at 95% or only above 95%?**
Decided (O23): Pause at 95% or above; start/resume strictly below 90%. Pausing is cooperative between samples;
already-running native work and finalization need not stop instantly. This settles the contract, not implementation proof.
Amended 2026-11-13 (Claude and GPT under the owner's Nov 13 authority, after a loaded measurement): the shipped defaults are 100 and 100, meaning no CPU hold, with encoding at below-normal priority. 90 and 95 remain valid operator values with the behaviour above.

### OQ-04
**What happens to work that never gets resources?**
Out of scope. No new pending-lifetime or operator-abandonment rule is approved; scarcity does not cancel accepted work.

### OQ-05
**What are the deployment-wide backlog and storage limits?**
Out of scope. No deployment-wide historical backlog or storage cap is established by per-execution bounds.

### OQ-06
**Which memory and disk-I/O conditions actually block encoding?**
Decided (O23): Additional memory/disk-I/O gates remain an evidence question; observing a resource does not establish an admission threshold.
Measure interference with matched, repeated workloads under comparable controlled background load in a dedicated quiet window, separate from the Full.

### OQ-07
**What does “eventually produces an MP4” assume about later execution?**
Out of scope. No new restart/scheduling service or resumption guarantee is approved; durable work still needs an actual recovery trigger.

### OQ-08
**How complete must process-death detection be?**
Decided (O23): Report every fact surviving evidence establishes when host and observer die together; only unsupported attribution/timing is Unknown or Ambiguous.
Crash/recovery proof includes real process termination, fresh-process recovery and opening the reviewer result; do not claim exact unobserved death times.

### OQ-09
**Which process timing values are required versus measured deployment settings?**
Decided (O23): Lower-level connection, intervention and cleanup budgets still need bounded-return evidence; incidental values are not newly approved requirements.
Measurements use matched, repeated workloads under comparable controlled background load in a dedicated quiet window, separate from the Full.

### OQ-10
**What remains to implement for REQ-017?**
Decided (O23): REQ-017 real next-test release is in scope for the handover; durable terminal facts and attributable finite handoff release the runner before encoding finishes.
Acceptance must show test B starting through the real runner while test A video stays pending; the inspected queue gap is not delivered behavior.

### OQ-11
**How much pre-crash evidence must survive before a final checkpoint exists?**
Decided (O23): Acknowledged durable facts and accepted work must survive within the supported failure model; in-flight observations remain distinguishable.
Prove real process termination, fresh-process recovery and opening the reviewer result; no browser-effect replay. No numerical loss window or power/storage-failure proof is established.

### OQ-12
**Which external identifier uniquely locates an execution?**
Decided (O23): Every invocation has a unique Mega execution identity; external run/test/attempt ids are explicit lookup references.
Repeated attempts remain distinct and independently retrievable without result overwrite (REQ-001, REQ-013).

### OQ-13
**Are multiple simultaneous UI sessions required?**
Decided (O23): At most one active UI session per execution; sequential sessions retain distinct identities and are allowed.
REQ-037 does not authorize concurrent active UI sessions; independent runners remain separate (REQ-023, REQ-014).

### OQ-14
**What is required for dialogs, popups, tabs, windows and frames?**
Out of scope. Dialogs, popups, tabs/windows and frames remain unresolved capabilities, not newly declared permanent non-goals.

### OQ-15
**Which capture-profile values should become redesign acceptance criteria?**
Decided (O23): Capture-profile calibration remains an acceptance question; no new permanent fps, dimensions or byte limits are approved.
Use matched, repeated workloads under comparable controlled background load in a dedicated quiet window, separate from the Full; preserve held-frame provenance.

### OQ-16
**How should required evidence be checked independently of what was captured?**
Decided (O23): Required-evidence completeness still needs proof against expected obligations, independent of captured artifacts (REQ-026, REQ-045, REQ-047).
Crash/recovery proof includes real process termination, fresh-process recovery and opening the reviewer result; absence must not silently become completeness.

### OQ-17
**Which persisted formats remain readable?**
Compatibility decisions name the retained results or active consumers they protect. Owner decision, 2026-11-17: explicitly retire compatibility with Record V3 to V7, the first video qualification rule, the five suffixed authored spellings and the four empty Begin positions. The 2026-11-18 Root/TC decision also retires Jenkins canonical schema 1. This build reads, extends and writes Record V9 only, accepts the current video qualification rule only, and supports the current authored vocabulary and Begin fields. Open or recover Record V8 runs with their compatible built stage. Unsupported authenticated Record heads refuse before row access or mutation. Keep old data untouched with its pinned compatible build and use fresh roots across incompatible versions. This grants no automatic migration or deletion.

### OQ-19
**Are the historical review-type names still user-facing requirements?**
Decided (O23): One review foundation serves all outcomes; success and failure/interruption differ in content (REQ-012, REQ-038..040, REQ-044).
Separate pages are a presentation choice; authoritative history and evidence must not be duplicated to satisfy historical review-type names.

### OQ-20
**What constitutes acceptable operational overhead?**
Decided (O23): Numerical overhead budgets remain to measure and accept; existing settings and passing functional tests establish none.
Use matched, repeated workloads under comparable controlled background load in a dedicated quiet window, separate from the Full; measure next-test delay as well as execution cost.

**O23 decisions govern where stated; remaining measurement and acceptance questions are not newly approved numerical requirements.**
Recorded requirements describe intended behavior; current implementation and passing tests do not prove the entire list.
