# Offline review JSON V2

This is the supported offline review JSON format. Unsupported schema versions refuse.

## Document and interpretation

Each successful read produces one ASCII-safe compact JSON object and newline.
A consumer may concatenate complete bounded command results as JSONL. The envelope
has fixed order: `schema`, `schemaVersion`, `view`, `request`, `entryExit`, `answer`.
Its values are `"mega.offline-review"`, `2`, one view below, the original typed
selection, this command's exit and its typed answer. `answer:null` is missing,
never empty success. Unknown/unsupported schema versions refuse visibly.

Entry exit 0 means the requested view was established: Found or Partial for
overview, rows, series and failures; Page or Partial for locate; Read for evidence,
with the output file written when one was asked. Exit 2 means it was not: any other
answer, invalid input, a refused startup, or a report or output failure. These
views never exit 1. Exit 0 does not mean complete: a Partial answer exits 0, so read
the answer's status, fault and after fields. A complete document's entryExit is the same number. This
is not automation outcome or the FitSharp/Jenkins verdict. Final-wait exits follow
Contract.Interface___RuntimeCommandLine.md instead.

Before stdout is attempted, one direct render admits each stage growth against
the output bound, closes the stage, reads it back and verifies its complete length
and digest. There is no measurement render, second source traversal, full text
carrier, reflection serializer or second DTO graph. Plain and JSON consume the
same typed answer. A failed stdout write can publish a prefix; then exit is nonzero,
stderr names the failure and no second stdout document is attempted.
Refusal/expiry removes the owned stage when actual cleanup succeeds; unsettled
native work remains owned until retirement.

## Exact scalar rules

| Value | V2 representation |
|---|---|
| null versus empty text | `null` versus `""`, without trimming or normalization |
| Int64 and nullable Int64 | invariant decimal JSON string, or null; never a JavaScript Number |
| Int32 | JSON number, including schemaVersion and finite counts typed Int32 |
| Double | invariant G17 JSON string, preserving -0, NaN and infinities |
| TimeSpan | invariant Int64 tick string; property spelling gains `Ticks` |
| Enum | original declared name, or original integral spelling if unknown; nullable stays null |
| ImmutableArray | null for default/missing, [] for present-empty, original order/null elements retained |
| DateTimeOffset | original offset, seven fractional digits, invariant round-trip format |
| Raw UTF16 | normal ASCII-safe JSON escapes if well formed; otherwise `{encoding:"utf16le-base64",data:"..."}` |
| Measured<T> | `{disposition,unit,recordedValue}`, retaining original T even when not Observed |

Raw UTF16 fallback encodes exactly two little-endian bytes per code unit, never
replacement transcoding. A lone U+D800 is bytes00D8 and data `ANg=`.
Measured units are `byte`, `tick100ns`, or `percent-of-machine` according to the
named field. Unavailable recorded values do not become invented zero measurements.

`ObservationTime` is exactly `{clockDomain,sourceKnown,sourceTick,receiptTick,
utcDisposition,utcBefore,utcAfter,shape,precisionTicks}`. SourceKnown false retains
the raw sourceTick. Unavailable UTC retains the raw bracket. Coordinates are100ns
within their original producing domain, never converted to a reader's clock.
`ContentBinding` is `{length,sha256}`.
`ExecutionBinding` is `{root:{identity},executionId,activationId}`: original
persisted provenance, not the current physical location of a portable copy.
`RecordPrefix` is `{binding,stream,sourceId,end,lastSequence,chainDigest}`.

## Views and fields

### Catalogue

The `catalogue` view uses the same envelope and scalar rules. Its request contains `homesFile`, optional `home`,
`maximumTests`, `maximumFiles` and `maximumBytes` (Int64 text). Its answer contains `status`, `reason` and `document`.
Only Established carries a document. That document contains `homes`, `tests`, `findings` and `inputs` arrays.
This is inventory/result visibility, not code coverage or an automation outcome.

Each home names its Definitions, PartialDefinitions, ResultsOnly or Unavailable inventory and any limitation.
Each test retains identity (`home`, `container`, `className`, `member`, `file`), metadata (`rule`, `level`,
located `scope` and `source`, `skeleton`, `costReason`), result standing and integer filter flags
(1 skeleton, 2 unsourced, 4 failing, 8 multiple levels). Located text keeps its origin, standing, file and line span.

A non-null result retains `run`, nullable `observedAt`, `rawOutcome`, projected `outcome`, `message`, opaque
`attemptLabel`, optional accepted `nativeTerminal`, actual supported `attempts`, and optional `evidence` pointer.
Attempt arrays contain only supported ordered reporter facts: ordinal, raw outcome and message. Native labels never
manufacture an ordered history. Evidence holds an exact `nativeBinding` and/or an explicitly supplied `externalUri`;
neither is artifact qualification. NoResult, Unmapped, Contradictory and Incomplete stay distinct from an established
shared outcome. A sibling passing result never replaces another selected result.

Findings retain kind, home, optional test identity, file, line and message. Input provenance retains home, role, path,
nullable length, SHA-256, source version, observed-at and note. Native source entries do not fabricate file hashes,
physical read sizes or a global snapshot time. See the catalogue input contract for the exact bounds and supported
dialects. Foreign text and reported outcomes never become authenticated native Record facts.

All ordinary passive answer properties below are written once, in declaration
order, with only the initial letter lowercased; TimeSpan adds Ticks. Null members
are retained. Nested canonical command, lifecycle, resource, window, job, gap,
artifact, activation and policy values retain every declared field recursively
under these scalar rules. Writers are explicit typed methods; this rule is a
fixed wire specification, not permission for runtime reflection. Frozen capture
terms omit `failureTailTicks` when zero and emit it as a tick string when positive.

- **locate:** request is `{root,selector,maximumItems,maximumBytes,after}`.
  Answer is `{status,items,traversalComplete,after,unreadableFolders}`.
  Each item is `{binding,activation,readiness}`. Selector is
  `{executionId,externalReferences}`; external references preserve
  `{run,test,attempt}`. After is `{afterFolder,cleanSoFar}`.
  Root is the physical selection; each returned binding preserves original
  logical source provenance. Runner and iteration CI context belongs to the actual per-run manifest;
  process identity remains in the recorded participant facts. A clean traversal is not a snapshot.
  With an exact `executionId`, the selected scope is that one execution: no other
  folder is read or listed, and conditions in other folders never appear in the
  answer. `traversalComplete` then means the attempt to resolve that execution
  finished, or `after` already passes it; it does not by itself mean a folder
  exists. `Page` returns the match, or no item when no execution record has that
  ID (including a folder that holds no Commands file) or when `after` already
  passes the match. `Partial` means the selection could not be established: the
  record was unreadable or foreign, the ID is not a valid execution name, or the
  data root was unavailable (the canonical key is listed for a valid ID and the
  requested text for an invalid one; neither is proof that a folder exists); or
  the name did not fit the smaller of `maximumBytes` and the review source page
  bound, in which case nothing is read; or `after` was not clean so far.
  `Expired` or `Cancelled` means discovery of
  that record was interrupted, keeping `after` as requested. An interruption
  while deriving readiness leaves the item in place with its readiness
  unavailable. The cursor is compared with the execution's canonical key. If the
  execution's folder is displayed under another spelling, which Record itself
  never creates, a continuation issued by a whole-root traversal that had
  already passed it may repeat the match; the match is never skipped.
- **overview:** request is `{binding}`. Answer is
  `{status,fault,reason,readiness,overview,failureItems,final}`.
  Overview is `{activation,terminal,completeness,counts,source,localPublication,configuredPublication}`.
  In a completeness object, `failureVideoPolicyExclusions` lists ordinary
  `BlockingFailure` or `ContinuedFailure` classes derived from observed recorded
  command results. Frozen policy asks for no video for each listed class. It is
  null when the Commands sweep or policy is unestablished, or when a recorded
  permitted failure lacks classification and no positive exclusion is
  established. An empty array establishes no positive exclusion.
  Coverage items and aggregate completeness are independent of these exclusions.
  A FailureVideo item's `standing` considers job production and reached frame
  loss. The `reason`, when present, separately discloses recorded uncovered or
  unestablished requested footage in produced windows. The standing alone
  establishes no coverage of the window's recorded extent.
  A separate boundary-loss trigger for the same failure can still owe video.
  Counts are nullable Int64 `{timeline,index,jobs,triggers,gaps,failureItems}`.
  The first bounded failure page is formed by the same read fold, never a second
  entry-side read or an unbounded list. Its total and After disclose remaining
  items; twenty rows never imply the complete case.
- **rows:** request is `{binding,filter,maximumItems,maximumBytes,after}`.
  Answer is `{status,fault,reason,source,applied,timeline,index,jobs,triggers,gaps,
  unknownExcluded,after}`. All five row groups remain distinct and related.
  Timeline is a command aggregate or an original lifecycle/terminal/unassigned
  diagnostic row. Index contains qualified artifact or visibly unqualified
  raw-input metadata, never an authority to retrieve raw bytes. For a video,
  follow the `VideoOutput` index entry's `jobIds` to the matching `jobs[].job`.
  Its `clockDomain`, `firstTick` and `lastTick` locate the represented span on
  the execution timeline. Check related gaps for coverage. Player time is
  relative to the clip.
- **series:** request is `{binding,source,maximumItems,maximumBytes,after}`.
  Answer is `{status,fault,reason,source,samples,gaps,after}`. Samples retain all
  original machine CPU/busy/capacity/memory/disk and exact own-process readings,
  units, dispositions, identities and observation times.
- **failures:** request is `{binding,source,maximumItems,maximumBytes,after}`.
  Answer is `{status,fault,reason,source,total,items,after}`.
  Each item is `{command,lifecycleIdentity,kind,reason,observed}`.
  `response-policy-fault` explains a recorded failed response-policy End, with
  its lifecycle identity and actual observation, no fabricated command. Its
  fixed reason names the observed session when available; optional request
  diagnostics are not its authority. Earlier command items retain source order.
  These items are not an exhaustive list of lifecycle failure causes and do not
  replace the terminal outcome. Counts include these lifecycle items, not only
  failed rows. The bounded page's total and cursor disclose remaining items.
  This pages the existing failure observation, not a new query subsystem.
- **evidence:** request is `{artifact,offset,maximumBytes}`.
  Artifact is `{binding,role,identity,representation,qualificationRule,content}`.
  Answer is `{status,fault,reason,content,offset,byteCount,wholeDigestMatched,
  output:{requestedPath,writeStatus}}`. ByteCount is null for a missing byte
  array, otherwise its actual Int64 length. Bytes themselves are not written
  to the metadata JSON: a requested create-new output receives them.
  An inaccessible/non-Written output is never presented as a usable file.
  WholeDigestMatched is actual true/false/null knowledge, not inferred from a
  matching filename or a recorded expected digest. A range is not a new artifact.

Publication facts retain explicit Scope(Local/Configured) and
Standing(Verified/Pending/Failed/Unknown), source pair, destination, reason and
observed time. Fold the last fact per scope in record order, never a UTC guess.
Only typed Local Failed establishes terminal finalization failure; a failed
configured copy remains visible but cannot erase verified local readiness or
certify that destination usable. Reading a configured physical destination still
validates its actual copied sources. Missing/corrupt input is a source-read failure,
not a finalization failure inferred from an absent file or parsed reason.

Local request Cut and cancellation objects are not serialized as persisted facts.

## Selection, source and knownness

`ReviewSource` is `{commands,evidence,final,operationalCommands}`. Final chooses the
exact Commands prefix through the accepted Finalized row and that row's fixed
Evidence prefix. Later publication/operational appends do not change this identity.
A live view chooses one actual observed pair and labels itself nonfinal. Readers
validate only through those selected prefixes; growth afterward does not invalidate
them. `operationalCommands` is that same record's own current Commands prefix,
carried beside the stable pair and never replacing it: it is the bound the
operational tail facts of this answer were actually folded from, so a reader of
`localPublication`/`configuredPublication` is never left to assume they came from
the shorter stable prefix. It is wider than `commands` exactly when a finalized
record already carries that tail, and null when the selection states no separate
operational bound, which a nonfinal view never does. Null is retained like every
other member, not suppressed by comparing the two prefixes. Only the stable
`commands`/`evidence` pair binds a returned row, a continuation or a source check;
`operationalCommands` binds none of them and never widens row pagination.

A command admission's `meaning` continues
`{...,readSelection,singleObservation,match,negated}` and then carries
`expectedPatternFlags` only when the row states a pattern vector and, after it,
`expectedRequest` only when the row declares a request, and `readSelection` is
`{kind,keyColumn,rowKey,keyElement,columns,attributeName,probeValue,probeText}`.
`keyElement` is the selector text of a table row keyed by element and null for
every other selection. `expectedRequest` is
`{method,origin,path,status,closeAfterTicks,bodyFields}`: the declared method,
origin and path, the expected status, the close point in 100-nanosecond ticks
from the entry of the line's budget, and the declared body member paths in
authored order, empty when the row names none. A body path's expected value is
protected input: it appears in no review member, and the row's `originalFields`
show each body cell as `path=[value withheld]`. These name the query the row actually asked and the
comparison its verdict was reached under, so a reviewed failure is attributable
to a predicate rather than to a kind alone. Each is written always, null included,
by the retained-null rule above: null is that row's own absence of the field, and
a field a row's kind does not carry is null rather than suppressed.
`expectedPatternFlags` and `expectedRequest` are the two exceptions: a row
without a pattern vector omits the first, and a row that declares no request
omits the second. They are additive passive members and state no new schema
version.

A completed activation that declared a request carries one command detail named
`observed-request:METHOD origin/path` from the declared values, never from an
observed address. A completed status check carries one named
`api-request:GET origin/path` with the origin it was sent to, or
`api-request:GET /path` if it completed without a status. Each has one
`httpStatus` cell with the expected status and, only when a status was observed,
the observed one; for a declared request that is only a single answered match in
a window that reached its close point. An activation or a check that did not
complete carries neither detail.

A completed activation whose declared request names body paths also carries one
child detail named `observed-request-body:METHOD origin/path`, whose parent is
the `observed-request` detail. It has one `json-equals` cell per declared path,
in order, whose column is the path and whose expected and observed values are
always null. A cell is `Observed` and matched when the member equals its
expected value, `Observed` and unmatched when it differs, `Absent` when the JSON
body lacks the member, and `Unavailable` when the body was absent, over its
bound, or not one unambiguous JSON value. Its stage is `body-matches`,
`body-differs`, `body-unavailable`, or `not-compared` when the window did not
show one answered attributable match, in which case every cell is
`Unavailable`. A matching body never decides between several matches.

`ReviewFilter` is `{fromSequence,toSequence,roles,gapsOnly,representedFrom,
representedTo,availability,windowIds,triggerIds,sessionIds}`.
Constraints are conjunctive, each over the groups whose rows carry that member:
roles/availability/represented over index; triggerIds over index and triggers;
windowIds over those and a gap's own windowId; sessionIds over index and a
timeline row's own recorded session, by row kind and borrowed from no other row.
Unknown applicable members are excluded and counted in UnknownExcluded; known
nonmatches are excluded without that count; an inapplicable dimension leaves a
group untouched as related context. fromSequence/toSequence apply to every
group, and gapsOnly is the only group selector. Source
clock domains are compared only when established and equal. No UTC guess is made.

The opaque ordinary After value binds exact source prefixes, view/filter and
position. It is bounded strictly parsed data, not authority, a signed token,
cursor registry or permission to float to a newer source. A lost/changed original
prefix is non-success. Final/source integrity and every usable reference are
checked before a successful page. Metadata pages obey both item and byte bounds.
No usable partially accumulated page is returned after Capacity or I/O failure.

Count only truly needed per-entity fold metadata against MaximumFoldEntries.
Aggregate coverage categories remain constant-space. Exhaustion is
Unavailable/Capacity, not truncated success or automation failure.
An initial visible rehearsal profile uses65,536 entries; fit and allocation cost
for4,096 frames plus real commands are still an implementation acceptance duty.
At most two linear source traversals occur per command invocation; no full-prefix
scan per returned row/frame and no cache/session platform is introduced.

A valid header without Activation is no activation, not corrupt history. It can
match an exact execution selection but cannot match an unobserved external name.
Missing lazy Evidence differs from corrupt/incomplete Evidence and does not hide
a healthy Commands prefix. Missing, Partial, Unknown and known empty remain
different. No schema, renderer or CLI result invents a clean zero.

## Diagnostics, HTTP and process truth

Preserve the original diagnostic envelope `{kind,message,omittedBytes,observed}`.
An unassigned-diagnostics row additionally carries `received`,`dropped`,
`droppedBytes` (Int64 strings, the observer's own cumulative execution-wide
totals at this exact reading, never this row's own session total and never
summed across rows here), `countsExact` (whether those three are exact or a
saturated/inexact reading, preserved verbatim) and `callbacksActing` (Int32,
a live gauge at this reading, never a cumulative total). A null session and
an empty diagnostics array still render all five meaningfully; none is
invented from the other four.
Versioned provider messages `mega.http.response.v1` and
`mega.http.collection.v1` remain exact structured inner JSON, never inferred from
arbitrary console text. Response records carry session/window/response identity,
association, status, endpoint/method/resource/request id and omission fields.
Collection records retain begin/end, attachment, received/retained/dropped/
malformed/excluded counts, limits, callback-at-cut, exactness and interruption.
EndpointComplete false or interrupted/uncollected coverage cannot establish no500.
The renderer preserves these facts; ordinary CI adapters parse only supported
versioned kinds and join separately recorded run/runner/profile provenance.

Lifecycle process facts retain exact PID, birth and role/association. For a
prior video worker, follow the execution's `rows` pages and match
`lifecycle.boundary` (`SharedVideoWorker`) and the participant's PID and start
time. `ProcessNotPresent` records when that identity was found absent.
`ProcessExitObserved` records an observed exit and carries source timing when
established. Connection loss and unavailable observations have separate
standings. Attribute each observation to the recorded identity. Human output
displays failure items, pending jobs, gaps, source/final state and direct
qualified references from the same facts as JSON.
