# Jenkins evidence companion V1

`Invoke-JenkinsEvidence.ps1` is standalone, data-only Windows PowerShell5 tooling.
It imports no Mega or test assembly. Report consumes public offline-review JSON,
qualified exported payloads and separately recorded case/process facts. Query
and Compare use the same projection. It does not run a browser, recover work,
elect a Mega terminal, or infer the company's FitNesse verdict.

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

Run a fresh child `powershell.exe -NoProfile -ExecutionPolicy Bypass -File` with
the script's absolute path. All successful commands return one UTF8 JSON object:

```json
{"schema":"mega.jenkins-evidence.operation","schemaVersion":1,"operation":"Query","status":"Completed","result":{}}
```

Require normal process completion, exit0, the exact supported schema/version,
requested operation, Completed status and a nonnull operation-specific result.
Empty/null output plus exit0 is not success. Refusals exit2 and write a reason to
stderr. They are not data. No mode follows continuations or performs a new Mega
read implicitly; the producer supplies the actual bounded public read pages.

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

For a human, append `artifact/mega-index.html` to a normal build URL. It links to
the run index and every exact name/occurrence. The run index displays the original
`course` facts, including `course.gates`, from the canonical facts file; these
producer-owned gates remain separate from the test assertion and Mega terminal.
Relative links work after copying
the complete archived subtree. A known name also has bounded deterministic path
`run/<runId>/tests/<nameKey>/index.html`: nameKey is lowercase SHA256 of the exact
original UTF16 code units, each low byte then high byte. No Unicode normalization
or UTF8 replacement is used. Facts retain the original string/tag and unique
campaign/controller/job/build/run/runner/iteration/attempt/execution identities.

Archive **only** `mega-run.json`, `mega-index.html` and that build's exact
`run/<runId>/**`, including failed builds. Use fresh owned workspaces and reject
symlink/reparse traversal. Keep normal Jenkins CSP/CSRF and permissions.

## Input manifest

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
`mega.offline-review` V1 envelope and its actual entry exit must agree with the
completion; binding and external references must agree with the occurrence.
Retain all actual locate/row/series continuations, final/partial/unavailable
standing and original filters/pins. Raw public exports are copied/hash-checked.
The input and each JSON file have64MiB read limits; total supplied public-export
bytes also have64MiB admission. These are tool engineering bounds, not product
wire or process-memory guarantees. Excess refuses rather than silently truncates.

Evidence is `{role,status,readIndex,path,reason}`. Unavailable/Pending has no
path and needs an explicit reason. Available names a zero-based readIndex for
the actual public evidence export: matching binding and indexed reference,
offset0, Bytes status, successful full-item digest check/CreateNew write,
exact output path/length/SHA. Only those qualified bytes become media links.
A partial export, absent file or guessed local path is never usable evidence.

## HTTP and resource meaning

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

Lifecycle panels preserve PID+birth+role, boundary/session/command and own-closure
coordinates. Resource panels retain full original samples, own identities and
units/dispositions/raw values/gaps. Around-failure placement uses compatible
known source domains plus precision, or disjoint observed UTC brackets; otherwise
Unordered. Receipt ticks are not occurrence time. Extrema use only finite
Observed values, with unsupported/unobserved counts visible; large byte values
are not routed through Double. These views do not establish pressure caused a
failure. Actual collection on an accessible host still needs genuine Observed
CPU-interval, physical memory, data-volume free-space and execution-Self counter
witnesses from the real course; format controls do not satisfy that obligation.
