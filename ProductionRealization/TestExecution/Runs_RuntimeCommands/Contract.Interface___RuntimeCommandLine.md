# Runtime and operator command line

This fixes the public contract. It is implemented, not owed: every rule below is
read from the current source (`RuntimeArguments`, `RuntimeCommandEntry`,
`ReviewOutput`), not restated from any example run. This page is the spec, not
an execution receipt; a staged `-Prove` run or a Product Fact against the real
EXE is the separate evidence that an implementation still meets it.

## Modes

- Private live host: exactly the four positions declared by
  `LaunchBootstrap` in
  `TestRunnerIntegration/Connects_FitSharpToRuntime/Value.Data___ScriptExecution.cs`:
  endpoint, positive runner PID, runner birth UTC ticks, authentication digest.
  Invariant unsigned decimals are required for identities; digest is64 lowercase
  hex characters. The credential itself is never a command argument or output.
- Shared worker: `--mega-shared-worker ROOT EXECUTION ACTIVATION [IDLE_MS]`.
  ROOT must equal the configured canonical origin root before dispatch.
  A present finite nonnegative IDLE_MS is the frozen kick value; absence uses the
  product operational60-second idle default. No pending-job expiry follows.
  A live host's kick requests the handed-over execution's own already resolved
  `admission-worker-idle-bound-ms` and writes it here as invariant decimal
  milliseconds; an execution whose policy resolved no terms, and the direct
  `--mega-recover` kick, which freezes none, omit the argument and so select that
  default. A kick never resolves settings again and never substitutes a zero or
  another budget for an absent value, and a bound the grammar below cannot carry
  exactly refuses the launch without spending it. A running shared worker keeps
  its own frozen idle bound; a later kick does not reconfigure it.
  IDLE_MS is an inactivity clock, not a lifetime: it is measured only across whole
  traversals of the root that were positively complete and trustworthy and reached
  nothing still owed, it restarts whenever such a census differs from the previous
  one, and reached pending work, an untrusted read or holding the queued successor
  place all close it. Zero means census once more and stop.
  A missing kicked target or extra argument is refusal, not census-only fallback.
  Worker exit 3 reports a confirmed shutdown failure after independent cleanup has finished.
- Exact recovery request: `--mega-recover EXECUTION ACTIVATION`.
  This requests one independent worker launch through IWorkKick. Admitted never
  means recovered, encoded, finalized or published; actual readiness remains the
  observation route. Busy admits nothing. No browser effect is replayed.
- Review: `--mega-review VIEW OPTIONS`, where VIEW is locate, overview, rows,
  series, failures or evidence.
- Final wait: `--mega-final-wait --report-file ABS
  (--empty | --execution EXECUTION ACTIVATION repeated)
  [--timeout-seconds N] [--poll-ms N]`.

One selected mode per invocation. Unknown reserved modes, missing/extra values,
duplicate singleton flags, empty required values, NUL and malformed/overflowing
numbers refuse visibly with exit2 before native admission. No CLI override of
deployment paths, credentials, policy or producing clock is accepted.

A refusal decided before root construction also writes one bounded line to
STANDARD ERROR: a fixed category, either `invalid invocation` (the command line
this program does not accept) or `deployment refused` (a location it will not
admit), then that boundary's own reason. Standard output is not written at all,
so every machine-readable answer and every exit code stay exactly as specified
here. The line carries no argument vector, live bootstrap value, credential,
configured or canonical path, and no exception stack: each reason is either
composed from this program's own constants, or echoes a token an upstream
validator already constrained to one of this program's own literals, and is
bounded in length. A standard error that is closed, redirected or broken
cannot change the refusal already decided. This is a presentation of that
decision, not a log, status channel or options surface, and there is no flag
that turns it on, off or into another format.
Main selects TimeProvider.System once and supplies it to all owned roots.
A producing mode acquires its clock namespace once through the existing native
clock-context source before root construction, then passes that Guid unchanged.
It is never read from configuration, inherited input or a caller-supplied label.
Read-only modes construct no producing clock context.

## Review selection

`--mega-review catalogue --homes ABSOLUTE-HOMES-FILE` reads the declared test catalogue, without an execution binding.
It accepts `--home NAME`, `--format text|json`, `--max-tests N`, `--max-files N` and `--max-bytes N` only.
Defaults are 10,000 retained tests, 50,000 input entries and 23,592,960 captured file bytes. Bounds are positive invariant
decimals. An over-bound catalogue returns no partial document. Definitions, selected outcomes and authoring findings
remain distinct; an established catalogue exits 0 even when its data contains failures or findings. A refused,
unavailable, expired or cancelled read exits 2. Output retains the normal verified-stage and retirement authority.
See [catalogue inputs](../../TestExecutionReview/Serves_ReviewReads/Reads_TestCatalogue/Contract.Format___CatalogueInputs.md).

All review views accept `--format text|json`; omission selects text. The following selection options apply to execution views.
Exact views use `--execution EXECUTION --activation ACTIVATION`.
Locate accepts exact execution or any conjunction of
`--run`, `--test`, `--attempt`.
No first same-name test substitutes for the requested occurrence.

Bounded metadata views accept `--max-items N`, `--max-bytes N` and `--after TOKEN`.
Defaults are the selected positive read profile, initially20items and23,592,960
bytes for the inspected rehearsal. These are resource allowances, not an
unsupported-data or test-length cap. The token retains exact source/filter/
position. No token authorizes writes or requests a future source.

Locate's `--after` token is exactly `1:AFTERFOLDER` (clean so far) or
`0:AFTERFOLDER` (not clean so far), split after the first two code units only;
AFTERFOLDER is kept exactly, code-unit for code-unit, including a non-ASCII or
colon character. Any other prefix, or an empty AFTERFOLDER, refuses with exit2
before any read; CleanSoFar is never forced to either value. Locate's own
printed `after:` line is this same copyable token; JSON's `after` object keeps
its existing two typed fields unchanged.

Rows additionally accept `--from-sequence`, `--to-sequence`, repeated `--role`,
`--gaps-only`, repeated `--availability`, `--window`, `--trigger`, `--session`,
and `--represented-from`/`--represented-to`.
Represented coordinates use `DOMAIN:TICK`, where TICK is invariant signed Int64;
split on the last colon and retain the original nonempty domain. They name stored
source coordinates, not the reading process clock. No producer, generation,
inventory revision, from-start or manual source end/chain flags are accepted.

Exact review reads return exit 2 with `Corrupt` when the Commands record is
damaged or its intact head declares an unsupported Record format. The latter
message directs the operator to a fresh data root.

Evidence additionally requires `--artifact`, `--role AdmittedStill|VideoOutput`,
`--representation`, `--rule`, `--length`, `--sha256`, `--offset`,
`--max-bytes` and `--out-file ABS`.
Evidence's `--role` is singleton; only rows use it as a repeated filter.
The selected reference must match an accepted binding, representation and rule;
raw VideoInput bytes never become a fallback. Output uses CreateNew, preserves
existing files and is advertised only after actual Written and retirement.
It does not create the selected output directory or repair unsafe paths.

To find the exact reference for a video, use `--mega-review rows` with the
same execution and activation, `--role VideoOutput` and `--format json`.
Follow `after` if the answer is partial. In the matching `answer.index`
entry, take `--artifact` from `identity`, `--role` from `role`,
`--representation` from `artifact.representation`, and `--rule` from
`artifact.qualificationRule`. Take `--length` and `--sha256` from
`artifact.content.length` and `artifact.content.sha256`.

Read DataRoot is a physical location. Record discovers and validates the original
logical binding from its own header, then checks requested execution/activation.
Portable-copy reads retain original source identity/digests without rewriting
headers, copying back or requiring the original physical path. A copy never
proves origin writer release and never authorizes recovery, repair or writing.
On Windows, extract the archive under a short local path. If a deeply nested
copy cannot resolve a known binding, copy the complete data tree to a short
path, point `MEGA_DATA_ROOT` at that copy and retry with the same execution
and activation IDs. Preserve the execution directories and their contents.

## Final waiting

Defaults are600seconds and1,000ms poll. Accepted timeout is0..86,400 seconds;
poll50..10,000ms. The original observer cut governs the whole selection.
Wait expiry does not mutate outcome or expire durable pending work.

A selected execution whose source ends in an incomplete frame is reported
`Unavailable` (`Incomplete`) and stays pending under the original observer cut,
so an unfinished append can become readable. If it never does, exit `3` reports
it unresolved. A damaged complete frame remains a source failure (`2`). Waiting
neither repairs the Record nor extends any budget. Each non-lapsed read replaces
the reported readiness; an incomplete read can replace an earlier Running
observation with Unavailable (Incomplete) while the wait continues.

| Exit | Meaning |
|---|---|
| 0 | Every selected execution has accepted source and verified local final review, or explicit empty selection |
| 1 | At least one terminal finalization failure, not failed automation or degraded evidence by itself |
| 2 | Invalid selection, discovery/source or report-output failure |
| 3 | Unresolved deadline/cancellation; zero-budget nonempty selection is unresolved |

Mixed selection precedence is2,1,3,0. A failed/interrupted test may correctly
return0 once its local final result is verified and honestly reports that outcome.
A verified local final bundle can return `Ready (0)` with `TerminalPendingWork`
when only `CleanupOwed`, `HandoffOwed` or both remain. Read the report's pending
list for each execution. `CleanupOwed` means the record has no established
foreground cleanup result. Use separately retained producer evidence for
complete owned-process drain. Offline review exposes individual participant
observations. Browser-profile cleanup is observed by the live owner. A confirmed
reclaim of temporary video inputs covers the identified frames after verified
video completion.

No normal process exit occurs while owned native/read/output/pause work is Owed.

## Deployment and resources

Read selected-mode environment once. Missing required input refuses before root
construction. Fields unused by a mode are not mandatory and never become
invented defaults.

**The three deployment inputs are below.** They are the two
storage destinations and this host's pinned browser. Run, test and scenario
identity stay in normal runner input, not here.

| Field | Required modes |
|---|---|
| MEGA_DATA_ROOT | all execution views and producing modes; optional for catalogue, canonical physical existing root if supplied |
| MEGA_PUBLICATION_ROOT | producing modes; configured distinct destination, optional for read-only review |
| MEGA_BROWSER_EXECUTABLE | Live; the pinned browser provided on this host |

Catalogue reads only the optional data root from these three inputs. A supplied invalid data root refuses startup;
an absent root permits foreign-only input and explicitly unavailable native results. It needs neither a browser,
publication root nor active evidence policy. Standard TEMP remains required for its verified output stage.

**Storage root lengths.** In producing modes the canonical data root may be at most 118 characters and the canonical publication root at most 44, counted on the fully qualified path without a trailing separator. The limits follow from the 259-character file path limit of the ordinary Windows profile: local video work adds 141 characters to the data root, and staged video publication adds 215 to the publication root. A longer root is refused at startup with exit 2. The diagnostic names the setting, the maximum and the observed length, and no path text. Read-only review and final wait are not bound by these limits.

`TEMP` is also required in every mode: the standard process value the launcher
supplies, used for operator report stages and Live browser profiles. It is a
normal Windows value, not a Mega setting.

Two locations are DERIVED from the supported deployment layout, so no value can
name another stage's build:

- The image a worker runs: a worker runs this same program, so Live and Recovery
  name this program's own file in its own deployment directory.
- The one active evidence policy: `<stage>.evidence.settings`, where the stage is
  this program's package's own parent in the admitted layout — never an image leaf
  and never a per-run root. The startup port owns both derivations and the actual
  path admission. The Entry never creates the file, never repairs it and never
  falls back: in Live an absent file refuses exactly as a missing configured file
  did. Policy resolution still owns invalid content and defaults; Entry never
  fabricates a valid policy.

Every other finite value this program needs is **internal**: selected together
with the supported setup at `RuntimeDeployment` (the named desktop profile) and
at the FitSharp fixture entry, and no longer read from an operator environment
variable. Removing that exposure removed no bound: each retained its range check,
its refusal semantics and its owner. The 24 retired names are
MEGA_BROWSER_VIEWPORT_WIDTH/HEIGHT, MEGA_CHANNEL_MAX_FRAME_BYTES,
MEGA_EXCHANGE_TIMEOUT_MS, MEGA_WORKER_LAUNCH_TIMEOUT_MS,
MEGA_RECONCILIATION_TIMEOUT_MS, MEGA_RETIRE_ATTEMPT_TIMEOUT_MS,
MEGA_OPERATOR_READ_TIMEOUT_MS, MEGA_REPORT_WRITE_TIMEOUT_MS,
MEGA_RECORD_MAX_ROW_BYTES, MEGA_DISPATCH_WINDOW_ITEMS,
MEGA_REVIEW_MAX_CONCURRENT_READS, MEGA_REVIEW_MAX_FOLD_ENTRIES,
MEGA_REVIEW_PAGE_ITEMS, MEGA_REVIEW_PAGE_BYTES, MEGA_REVIEW_SOURCE_PAGE_FACTS,
MEGA_REVIEW_SOURCE_PAGE_BYTES, MEGA_REVIEW_OUTPUT_BUFFER_BYTES,
MEGA_REVIEW_MAX_OUTPUT_BYTES, MEGA_EVIDENCE_SETTINGS, MEGA_RUNTIME_EXECUTABLE and
the five MEGA_FIXTURE_*_TIMEOUT_MS. Together with the already retired
MEGA_WORKER_WAITER_TIMEOUT_MS they are read by no mode. An external environment
may still set any of these names; every one is ignored, never aliased, translated
or repurposed as another budget, and no mode requires it. There is no legacy
override, hidden profile menu, expert settings route or compatibility alias by
which a retired name can reach a reader again, and no PATH lookup, install or
runtime account selection.

The supported 65,536-byte whole-frame wire bound is published once, on the
`Connects_FitSharpToRuntime` box-level value surface both entries already
construct from (`ChannelFraming.MaximumFrameBytes`). Because one value serves the
runner-side client and the host-side server, the two sides can no longer be
configured apart; no entry references the private codec unit for it.

The queued worker keeps its one successor place until it actually takes Run, so
that role has no duration: a bound on it would strand work accepted after the
holder's last sweep. The record/page/count capacities replace ER/EI/SRB
scan/census, retained-graph charging, unsettled binding, publication-run and
encoder-memory-ledger settings.

The review source page bound is at least the Record's own maximum row, and for
one reason: a source page that cannot hold one stored row stops with `Corrupt`'s
sibling `Capacity` and is never retried wider, so a row the Record legally admits
would otherwise be unreadable. The internal profile expresses that as a
dependency, not as two independently chosen numbers.

### Changing Mega versions

Change builds between executions, after the old run has stopped and its
writers have drained. The [Record format contract](../Keeps_ExecutionFacts/Appends_ExecutionRecord/Component.Computation___RecordFactPayloads.cs)
names the one format this build reads, extends and writes: V8.

An authenticated head naming another version of this family is refused before
any row is read or any byte changed. Live open answers the incompatible-format
refusal. Exact review reads return exit 2 with `Corrupt` and the unsupported-format
message. Recover an incomplete older execution with its pinned build.

Across format changes, use a fresh compatible data root in either direction.
Keep each old root for the build that supports it; there is no migration.

## Root and exit ownership

Live receives Host run control and the authenticated script server; native
browser/capture/process/record/kick retirements remain the process root's.
SharedWorker receives dispatch plus its actual native/record retirements; shutdown also observes Recovery.Retire for every retained Record course.
Recovery receives a kick, not an in-process reconciliation/encoder lane.
Review invocation receives Record read, locate/read/final-wait and output capabilities.
Process exit receives the three Review retirements for payload, directory enumeration and pause
through three separate parameters. It receives the same Record's control to close retained read probes.

Shutdown stops admission, preserves primary answers, joins actual native/activity
owners and closes Record only after dependent work can no longer write.
Commands ownership closes last after Evidence. A fresh observation cut does not
restart an already acting operation. Exceptions do not establish retirement;
paced observations retain custody instead of spinning, forced healthy-host killing
or falsely returning normal completion.
