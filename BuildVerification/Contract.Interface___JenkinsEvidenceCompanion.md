# Jenkins evidence companion

`Invoke-JenkinsEvidence.ps1` is standalone, data-only Windows PowerShell5 tooling.
Keep `mega-viewer.css` and `mega-offline-player.js` beside the script for Report.
It imports no Mega or test assembly. Report consumes public offline-review JSON,
qualified exported payloads and separately recorded case/process facts. Query
and Compare use the same projection. It does not run a browser, recover work,
elect a Mega terminal, or infer the company's FitNesse verdict.

An occurrence leads with the authored failure comparison, then any returned
`response-policy-fault` explanation from its public overview failure page.
The cause names the original lifecycle identity and session when available.
Optional denied-request text is joined only from qualified public exports of
that exact session. Missing or ambiguous detail remains disclosed; it never
decides the cause or replaces an earlier failed row. The bounded returned page
does not rule out later or unavailable causes. Raw exports remain linked.

## Runtime assets

Pass `-JsonLibraryDirectory` explicitly. It contains the existing pinned
System.Text.Json8.0.5/net462 dependency closure: Json8.0.5, Encodings.Web8.0.0,
Bcl.AsyncInterfaces8.0.0, Memory4.5.5, Buffers4.5.1, Tasks.Extensions4.5.4,
Vectors4.5.0 and Unsafe6.0.0. Pass `-UnsafeCompatibilityFile` for the separately
located Unsafe4.5.3/net461 assembly4.0.4.1 required by Memory. The script pins the
actual DLL hashes and loads both strong-named versions normally. There is no
resolver, host-config edit, cache search, download, install or test dependency.
The complete declared package variants may be copied to an owned portable
folder, with the old Unsafe variant in its own subfolder. Keep their source
nuspecs/identities/hashes in the transfer receipt. A Mega Entry's resolved folder
is not automatically this standalone profile: it may select Bcl9 via its own
binding policy. Unexpected assets fail closed.

## Commands and results

Run a fresh child `powershell.exe -NoProfile -File` with
the script's absolute path under the host's approved execution policy. All
successful commands return one UTF8 JSON object:

```json
{"schema":"mega.jenkins-evidence.operation","schemaVersion":1,"operation":"Query","status":"Completed","result":{}}
```

Require normal process completion, exit0, the exact supported schema/version,
requested operation, Completed status and a nonnull operation-specific result.
Empty/null output plus exit0 is not success. Refusals exit2 and write a reason to
stderr. They are not data. No mode follows continuations or performs a new Mega
read implicitly; the producer supplies the actual bounded public read pages.

Canonical `mega.jenkins-evidence` facts and Query/Compare result payloads use schemaVersion2. Archived canonical schemaVersion1 refuses; use its pinned reader or rerender from retained raw public inputs where available. Input, front-door and operation wrapper schemas remain schemaVersion1. There is no compatibility decoder or new Query selector.

* `-Mode Report -InputFile <manifest> -OutputDirectory <build workspace>` creates
  new reserved outputs; existing front doors/run directories are refused.
* `-Mode Query -InputFile <manifest>` validates/projects public exports read-only
  before reporting. Source paths are relative to that manifest. Dossier links
  are null because artifacts have not been published. A course can use this
  actual tool to check HTTP duties, finalize its independent oracle, then create
  one final Report.
* `-Mode Query -FactsFile <run/facts.json>` reads generated portable facts.
* `-Mode Query -BuildUrl <immutable build URL>` directly fetches fixed
  `artifact/mega-run.json`, then its exact same-build facts path/hash. It never
  lists the artifact root, follows redirects or adopts foreign links. Optional
  `-ExpectedRunId` pins a retained run across reused controller URLs.
* Query adds exact `-TestName`, or lossless `-TestNameUtf16Base64`; `-HttpStatus
  500` differs from `-Http5xx`. `-Endpoint` matches only a complete exact published
  selected endpoint key. Truncated/unavailable candidates remain visible.
* `-Mode Compare -FactsFile <current> -BaselineFactsFile <prior>` retains all
  occurrences in declared case/oracle/parameter/profile/policy/provenance groups.
  Missing/unselected/unknown occurrences never resolve a failure. Source/stimulus
  differences, typed error/evidence/readiness/cleanup changes and declared
  byte/recorded-command-elapsed deltas remain explicit. No threshold or causal
  diagnosis is introduced. Own-process facts and original resource values remain
  available even when no comparable numeric observation exists.

For a human, append `artifact/mega-index.html` to a normal build URL. The linked
run page shows the build and the test attempts. Tests with failures come first,
then tests with unknown outcomes, then tests with only passing attempts. Open
an exact attempt to see what failed and the linked video, still or recorded row.
Availability and requested footage coverage describe different facts. Missing
coverage text in an older archive leaves coverage unestablished. Technical
details preserve the original `course` facts, including `course.gates`, and
the public source exports. Producer-owned gates, the test assertion, and the
Mega terminal remain separate.
Available stills are grouped by the public index's recorded command reference,
in command sequence order and original item order within a command. Four stills
fit inline on the attempt page. Larger collections continue on static
`run/<runId>/occurrences/<occurrenceId>/stills-<nnn>.html` pages beside the attempt's
`index.html`, with previous/next and back links above and below the stills, and
the current page and total in the title. A command and all its stills are
never divided; a unit larger than four occupies its own page. Non-image stills
remain links in that unit. An authored group is a label, not a page break.
An attributed still whose row was not exported keeps its recorded row number
without a row link. Explicitly unattributed and unrecorded associations are
labelled distinctly, each in its own unit after the attributed units. Attempt
boundaries are absolute. Video, failure cards, requested-coverage statements,
unavailable/pending lines, technical details and existing recorded-row anchors
stay on the attempt page. When a failure selects exactly one exported row with
available stills, its still link names that unit's exact anchor on the attempt
or numbered page. Paged images are not repeated on the attempt page.
Relative links work after copying the complete archived subtree. Each run has one
presentation stylesheet. The four-square logo switches the current page between
light and dark. The HTML preserves its reading order and evidence links without
the stylesheet. The archived video link opens or saves the video directly.
When the copied page opens from disk, its optional script reveals the native
player after the browser loads a frame. Jenkins' default archive policy refuses
the script. The link, layout and theme control work independently of it.
A known name also has bounded deterministic path
`run/<runId>/tests/<nameKey>/index.html`: nameKey is lowercase SHA256 of the exact
original UTF16 code units, each low byte then high byte. No Unicode normalization
or UTF8 replacement is used. Facts retain the original string/tag and unique
campaign/controller/job/build/run/runner/iteration/attempt/execution identities.

Recorded rows summarize response origin and HTTP status only from the kept result's observations.
The original detail identity and stage stay visible beside the plain words; an unfamiliar stage gets no
origin label. A configured rule does not prove that a request was submitted or answered by that rule.
Status comparisons retain the recorded expected value and actual value or disposition, with the request
root's stage. A `response-profile:` provider code is printed as recorded, without further interpretation.
Uncertain fragments and console text remain raw; they do not establish provenance. Original source links,
row anchors, native outcomes and the collapsed raw values are preserved.

Two human-facing limits, stated once: the run index's Jenkins-result line is written
before the triggering build finishes and is never rewritten, so it names Jenkins' own
Build/API link as the current source rather than claiming a result itself. An
`Available` MP4 item's SHA256/length (recorded reference in `Invoke-JenkinsEvidence.ps1`,
computed once at archiving time in the Giga course's `giga-index.html`) and its
download-and-open note never claim independent MP4 container/decode qualification;
that remains the live producer's own separate fact
(`Component.Mechanism___MediaFoundationEncoder.cs`), unobserved from either page.

Archive **only** `mega-run.json`, `mega-index.html` and that build's exact
`run/<runId>/**`, including failed builds. Use fresh owned workspaces and reject
symlink/reparse traversal. Keep normal Jenkins CSP/CSRF and permissions.

## Input manifest

### Catalogue export input

`-Mode Report -InputFile <catalogue.json> -OutputDirectory <archive root>` also accepts the public
`mega.offline-review` V2 `catalogue` envelope. Keep `Catalogue-Evidence.ps1` and the existing `mega-viewer.css`
beside the command. The helper is loaded only for this input; ordinary Report, Query and Compare do not need it.
The same explicitly pinned JSON runtime assets apply. This route reads exported data only. It never launches
MEGA, a runner or a browser, reads private Record files, follows a catalogue continuation, or fetches evidence.

The operation result names `kind: Catalogue`, `humanPath: catalogue/index.html`, the captured export's SHA-256,
read status and generated HTML page count. Exit 0 means the viewer was generated, not that the read or tests passed.
An unestablished catalogue remains visibly unavailable; its original entry exit and reason stay in the export.
Jenkins can archive the `catalogue` folder unchanged, and the same relative links work offline. Existing output
is never replaced. A failed render leaves no published partial catalogue directory.

The overview shows homes and inventory limitations, observed run labels and supplied source versions. The rule
matrix derives counts from every selected test: passing siblings never hide failures or unknown results. Each
matrix page holds at most 20 whole rules; a rule's test list continues at complete test boundaries, 40 per page.
Home, rule, skeleton, unsourced, failing and multiple-level views are ordinary static links. A rule link opens all
selected tests for that rule; a filter view says that its scope is across homes. This is a map of declared tests
and selected reports, not code coverage or proof all behavior has tests.

Each declared dimension has a rule grid and linked case rows. The grid shows cases written, cases explicitly selected and distinct page outcomes. Unknown selection remains visible. Excluded cases count as written. An excluded case alone contributes no page outcome. The grid links to the existing Skeleton view. The scenario index shows each definition's source location.

Test pages show the original and projected outcome, reported FitNesse page time when supplied, Scope/Source standing, reported message and actual supported
attempt history. A level name never manufactures screenshots, video, steps, comparisons or a backend answer.
Native bindings are review pointers only; declared external links stay unverified and unsupported schemes do not
become links. Native execution evidence continues to use the existing qualified execution viewer and its offline
player/Jenkins fallback. The existing square '98 shell, CSS-only logo theme toggle and theme proportions are reused.

The viewer admits at most 10,000 tests, 20,000 HTML pages and 64 MiB of generated HTML plus the captured export;
the fixed shared stylesheet is additional. Capacity refuses before the staged directory is published. Matrix
overflow stays in its labelled keyboard-accessible scroll region, and technical details are collapsed. The source
inputs retain separate observed times and digests; neither a citation nor the export's digest certifies company
acceptance or authenticates a foreign runner's facts.

The fixed input schema is `mega.jenkins-evidence.input`, schemaVersion1. Required
members are context, course and occurrences (at most20). Unknown members at the
defined boundary objects and duplicate JSON properties are refused.

Context requires campaignId, controllerId, runId, jobFullName, decimal-text
buildNumber, immutable buildUrl, sourceCommit, profileId, policySha256,
provenance and stimulusId. Job/build URL context must agree. IDs used as paths
are bounded safe tokens; exact authored names never become path segments.
`course` retains the producer's original setup/owned-process/overlap facts and
limits. A URL/build number is not globally unique. Desktop simulation and
company provenance must be stated honestly.
Read-only Query over an unbound local source may set controllerId, jobFullName,
buildNumber and buildUrl **all null**. It yields no Jenkins links. Report and
archived run models require the actual complete build context.

Each occurrence requires occurrenceId, testName, caseProfile, runnerId,
decimal-text iteration, attemptId, invocationId, externalRun, externalAttempt,
executionId, activationId, assertion, fitSharp, process, reads and evidence.
External run and attempt may be null when omitted by the fixture. Both must
exactly match the producer's references, including the distinction between
null and empty text.
Names use the public export's JSON string or `{encoding:"utf16le-base64",data}`
tag; raw code units, null/default/empty arrays, Int64 text and measured raw values
are retained. caseProfile declares variantId, oracleSha256 and parametersSha256
for logical comparable inputs; actual stimulus differences remain in context.

Assertion is `{status:Passed|Failed|Unknown,failures:[{code,rowSequence,expected,actual}]}`.
It is separately recorded case truth. FitSharp is `{exitKnown,exitCode}`; process
requires normalCompletion, exitKnown/exitCode, timedOut, forcedCleanup,
cleanupConfirmed, decimal-text liveMembers and launcherConsoleAttached. Unknown
exits have null code. Report success means artifacts were generated; it does not
upgrade those facts or the external Jenkins result, which remains unknown until
the completed build API is retained.

Reads are `{path,sha256,completion}`. Paths are safe relative files under the
manifest directory. Completion has the same process shape. The complete
`mega.offline-review` V2 envelope and its actual entry exit must agree with the
completion; binding and external references must agree with the occurrence.
Among qualified reads of one occurrence (normal completion, known exit0, no
timeout or forced cleanup, confirmed cleanup and zero live members), request
bindings must name the same nonempty `root.identity`; evidence uses its request's
artifact binding. Locate has no binding and does not participate. Compare identities by ordinal text, without
path normalization. A resolved read preserves the Record header's original root
even when read from a physical copy. An unresolved read may instead name its
physical lookup root; keep its own refusal without joining its unavailable
content. This check establishes consistency of supplied original-root identities,
not physical provenance, authenticity or one simultaneous snapshot. It cannot
distinguish identities reused at the same path, including on different machines.
Retain all actual locate/row/series continuations, final/partial/unavailable
standing and original filters/pins. Raw public exports are copied/hash-checked.
The input and each JSON file have64MiB read limits; total supplied public-export
bytes also have64MiB admission. These are tool engineering bounds, not product
wire or process-memory guarantees. Excess refuses rather than silently truncates.

Evidence is `{role,status,readIndex,path,reason}`. Unavailable/Pending has no
path and needs an explicit reason. Available names a zero-based readIndex for
the actual V2 public evidence export. Both execution and activation identities
must be known. Its artifact binding, role, identity, representation,
qualification rule and content must agree with a qualified rows index entry.
The request and answer offsets must be zero. Require Read,
the exact byte count, a successful whole digest check and a Written output
whose path, length and SHA match the file. Only those bytes become media links.
A partial export, absent file or guessed local path is never usable evidence.
An Available item's optional `reference.command` is copied directly from the
same public index artifact entry that qualified the payload, without a content
hash join or a second artifact lookup. When present and nonnull it has exactly
`executionId`, `admissionId` and decimal-text Int64 `sequence`; its execution
must match the occurrence. Explicit null means the index recorded no command.
An absent field, including in an older schemaVersion2 archive or public export,
means that association was not recorded. This is additive in canonical version2;
Query validates the field when present and still accepts its absence. It does
not change the public export, input or operation schemas or add a Query option.

## Layers: a test assertion, a process exit, Mega readiness and cleanup are four different facts

An occurrence's own `assertion.status` is this Fact's own oracle over what it actually observed; it is
not process completion. VSTest/FitSharp `fitSharp`/`process` exit0 is only the stock runner's own
own-process truth (SlimRun/JobLaunchResult); existence of that exit0 never means the Mega record itself
reached a terminal readiness. That readiness is a separate, fresher fact: `reads[]`' own `overview.json`
export's `answer.readiness.kind` (Running/TerminalPendingWork/Published/FinalizationFailed/
ActivationAbsent/Unavailable/NotLocated) and `answer.overview.completeness`, read fresh from
`--mega-review overview`. A Passed assertion and a clean exit0 never substitute for it; a genuinely
Pending/Partial readiness is disclosed exactly as read, never forced to Published. Cleanup
(`course.gates.automationArtifactsCleanup`) is the course's own stock-runner drain/dispose truth,
unrelated to any of the three above. Each layer's structured fields -- `overview`, the ResourceSeries
`series.json` samples/gaps, and `process`/`fitSharp` -- live exactly where Contract.Format___OfflineReviewJson.md's
`overview`/`series` views place them; an unestablished or Unknown field there is a disclosed limit, never
itself a cause of anything. The deterministic `run/<runId>/tests/<nameKey>/index.html` front door and the
per-run immutable `run/<runId>/**` archive above are the only navigation this needs; no artifact-root
listing is read to find either.

Report checks the canonical serialized UTF8 length against the existing 64MiB JSON-read ceiling before writing facts or success front doors. A refusal may retain reserved diagnostic directories; it publishes no success.

## HTTP and resource meaning

The exact admitted HTTP V1 profile is owned by its current source, read fresh from this build rather
than a pinned historical byte identity: `ProductionRealization/BrowserAutomation/Operates_BrowserSessions
/Conducts_PageLifecycle/Component.State___BrowserDiagnosticWindow.cs` and `Component.Mechanism
___ChromeProvider.cs` in that same directory define the actual response/collection grammar this tool
admits. Exported-byte Query controls exercise the producer format; they do not establish shipping-entry, Jenkins or whole-run coverage.
A timeline row's diagnostics are read from either its command's own observations
or, when no command owns it, the row's own sibling unassigned-diagnostics record
(Contract.Format___OfflineReviewJson.md); both carry the identical `{kind,message,omittedBytes,observed}`
diagnostic shape and the same HTTP admission.

Each tool-report `commands[]` row retains one logical command reference and its
observed stage snapshots in `phases`; an earlier uncertainty remains available
beside a later observed result. `command` is the latest observed stage.

| V1 admission field or bound | Required value |
| --- | --- |
| Reserved kinds | `mega.http.response.v1`, `mega.http.collection.v1` |
| Payload `version`; response status | `1`; integer `500` through `599` |
| `limitResponses` | `128` per logical window |
| `limitBytes`; `byteUnit` | `131072` (128 KiB); exact `utf8` |
| `reservedMarkerBytes` | `8192` (8 KiB), reserved before response admission |
| Retained response capacity | `122880` bytes, with at most 128 responses |
| Outer diagnostic omission; message encoding | zero omitted bytes; ASCII JSON |
| Tool message byte caps | response 2048; collection marker 4096 |
| Field code-unit caps | endpoint 160, method/resourceType 16 each, requestId 32 |

The tool recomputes the end marker's `retainedBytes` exactly as
`sum(UTF8ByteCount("mega.http.response.v1") + UTF8ByteCount(diagnostic.message))`
over distinct retained response identities in that window. Begin/end markers
are excluded from this response sum and use the separate marker reservation.
`ChromeProvider.OnResponse` passes `HttpResponseKind.Length + message.Length`
to `BrowserDiagnosticWindow.Admit`; its default `Utf8JsonWriter` writes ASCII
JSON, so that source calculation equals the UTF8 kind-plus-message formula.
The producer's response and collection writers each cap a payload at 2048
bytes; the tool's existing 4096-byte collection admission cap remains bounded
inside the reservation and does not enlarge producer output. Polling does not
replenish either quota. Unknown bounds/units fail closed; this V1 tool does not
negotiate a new producer profile or infer HTTP from older diagnostic kinds.

Only exact ordinal known reserved HTTP kinds and validated V1 payloads can yield
HTTP rows. A console message with an unchanged, otherwise valid response payload
stays console. Missing/unknown versions, malformed JSON, duplicate fields,
wrong types/counts, generic omissions and conflicting occurrences keep original
source diagnostics plus rejection reasons. Exact500 and500..599 queries are
distinct. Collection is bounded and association is the producer's actual window;
server ACK, text500, timestamps or the next command do not establish admission
or causality. Missing collection/read pages, overflow, interruption, late
attachment and the final unpersisted idle/crash tail never mean whole-run zero.
Both public observation slots are distinct and retained: a Completed result's
`command.result.observations`, and an Uncertain response fragment's
`command.observations`. Each diagnostic reference names its actual slot. Only
the exact same execution/session/window/response identity and identical recorded
content may deduplicate, retaining every source reference; equal endpoint,
status, message or time never suffices. Ordinary effect observations have no
ObservedSession by contract. When present it is checked; otherwise the original
meaning.sessionId is checked when available, without inventing an occurrence or
rewriting the carrier. Payload session/window identity remains its own fact.

Command identity is the public `CommandReference` tuple: exact executionId,
exact admissionId and Int64 sequence, as defined in
`ProductionRealization/TestExecution/Keeps_ExecutionFacts/Value.Data___Commands.cs`
and exported by `Runs_RuntimeCommands/Component.Mechanism___ReviewOutput.cs`.
Repeated/overlapping pages of the same pinned state yield one logical command
with every original export path/hash/timeline locator in `commands[].sources`.
Object property order does not change content; array order and every value do.
Conflicting snapshots of the same command phase, or disagreement in a command's
shared admission or established issuance, refuse with `conflicting-command-reference`.
Distinct coherent phases retain their original snapshots; the latest observed phase
represents the command. Supply coherent same-pinned-state pages; there is no
latest-wins merge of conflicting revisions.
Diagnostics still retain every actual source locator, and distinct HTTP response
ordinals remain distinct even when endpoint/status/time coincide.

Lifecycle panels preserve PID+birth+role, boundary/session/command and own-closure
coordinates. Canonical facts retain each raw resource series once in
`reads[].envelope`. `review.resourceSeries` binds qualified series by exact source
path/hash; `aroundFailures` retains each failure's row and observation anchors
with its limits. Query resolves the raw series once alongside those anchors.
Compare retains canonical occurrences once per side and adds compact summaries
and anchors. The occurrence HTML retains the raw series and all failure anchors,
and derives locator-only sample placement for the first failure displayed in
this export. It labels that returned row sequence; this does not establish the
first failure in the whole execution. Placement uses compatible known source
domains plus precision, or disjoint observed UTC brackets; otherwise Unordered.
Receipt ticks are not occurrence time. Extrema use only finite
Observed values, with unsupported/unobserved counts visible; large byte values
are not routed through Double. These views do not establish pressure caused a
failure. Actual collection on an accessible host still needs genuine Observed
CPU-interval, physical memory, data-volume free-space and execution-Self counter
witnesses from the real course; format controls do not satisfy that obligation.
