# Offline review JSON V1

--mega-review locate|overview|rows|series|evidence accepts one optional
--format text|json. Omission preserves text. JSON is one compact object followed
by a newline; concatenated complete page objects are JSONL. The caller selects
and resumes each bounded result page. The entry completes the original nested
coverage, failure-item and item-use fields through their qualified source pages;
it never follows the catalog or rows result's continuation itself.
The writer keeps the BCL default JavaScript encoder's ASCII escaping, including well-formed
Unicode text. This is load-bearing: stdout uses the inherited console encoding,
so the ASCII wire remains exact under supported Windows OEM output encodings.

The envelope is {schema:"mega.offline-review",schemaVersion:1,view,request,entryExit,answer}.
Field meanings and units are fixed by this version. Unsupported versions must be
rejected, not silently adapted. entryExit describes this read/output command:
0 observed success, 1 completed non-success, 2 invalid input/startup/output.
It is neither Mega's terminal nor an external runner verdict.

answer:null preserves a missing answer and never means empty success.
After format selection, a throwing read or encoding/output operation may answer
error:{stage,reason} with a fixed code, null answer and nonzero exit. Input and
startup refusals can retain the existing human diagnostic and exit2; they are
never a data page. A consumer requires a complete supported envelope and the
expected normal process completion/exit. Truncated or missing JSON is failure,
even if another line or an earlier read looked successful.
The command finishes its owned document stage and checks its actual read-back
length and digest before attempting stdout. If a
stdout write may have published a prefix, failure returns nonzero and never
appends a second error object or a human stdout diagnostic. Output-failure
diagnostics use stderr. A complete error object can precede that boundary;
output/storage failure may prevent its delivery too.

## Values and units

The explicit concrete methods in Component.Mechanism___ReviewOutput.cs declare
V1's known members and fixed spelling/order over the original public read
values. Members use lower camel case; a non-measured TimeSpan member gains
Ticks. Arrays retain received order, and union members are retained separately.
No property is discovered through reflection and no second DTO graph is built.

- A null object/string is null; empty text is "". No trim or normalization.
  Well-formed UTF16 uses the default JavaScript encoder. A string containing an
  unpaired surrogate is instead {encoding:"utf16le-base64",data:"..."}:
  exactly two little-endian bytes for each original char code unit, then base64.
  This never uses a replacement-fallback Unicode transcoder. A lone U+D800 is
  bytes00D8 and data ANg=. Decode the tag to original code units.
- Int64 is an invariant signed decimal JSON string, including counts, revisions,
  epochs, sequence/index coordinates and byte lengths. Do not pass it through a
  JavaScript Number. Int32 values and schemaVersion are JSON numbers.
- TimeSpan and persisted monotonic coordinates use100ns units. Nullable elapsed
  time is null only when originally absent; "0" is a recorded zero.
- Every Measured<T> is {disposition,unit,recordedValue}. Its original raw T
  is always retained, even for Absent/Unavailable and a nondefault value.
  Consumers treat it as a measurement only when disposition is Observed.
  Units are byte, tick100ns, or percent-of-machine (0..100).
  No second semantic-value/null substitution is made.
- Double uses an invariant G17 JSON string, including explicit -0, NaN,
  Infinity and -Infinity. Raw CPU percentages are not cast to integer display
  permille. Machine busy/capacity times and all own-process raw counters remain.
- An original default/missing ImmutableArray is null, a present empty array is
  [], and a null element stays null. Nullable enums remain null when absent;
  explicit None/zero remains its recorded name. An unrecognized integral enum
  spelling is retained, never changed to the default.
- ObservationTime retains clockDomain, sourceKnown, sourceTick, receiptTick,
  utcDisposition, utcBefore, utcAfter, shape and precisionTicks. Raw source ticks
  remain even when sourceKnown is false; raw UTC brackets remain even when
  unavailable. Empty/null original domains remain distinct. Instants retain the
  exact offset and seven fractional digits. The reader's clock is never source
  timing, and UTC is not converted to guessed monotonic coordinates.

## Read scope and references

Locate writes status, items, each binding/external reference/readiness,
TraversalComplete and the full typed continuation: root, selector, afterKey,
maxItems, maxBytes, fromStart, cleanSoFar. Its answer also carries
damagedKeys: each catalog key of that page that could not be read as an
execution, in listing order (a Partial page names at least one; [] otherwise).
Partial and clean traversal remain different facts; no page claims
simultaneous catalog membership.

Overview retains readiness, final, published overview or live summary, spine,
terminal and typed basis, all frozen policy terms, counts and source/foundation
digests. Live trigger count0 is the existing not-yet-derived ledger count,
not proof that no trigger occurred.
Qualified list counts that legacy data leaves missing or unestablished are JSON
null; known Int64 counts remain decimal strings, including the known value "0".

Rows retain the requested filter and actual Applied filter, Final,
UnknownExcluded, continuation and every returned timeline/index/job/trigger/gap
member. Source occurrences, held flags/content bindings, producer generation,
protected authored/result text, diagnostics collection/omission, command
uncertainty, closure timing, attempt summaries and all related references remain.
FoundAt records a later opener's finding, never an exit or cause.
For process interpretation, use the recorded [PID and birth identity and lifecycle
observation meanings](../Maintains_ExecutionRecord/Value.Data___Lifecycle.cs):
`kind=BoundaryObservation` with `observation=ProcessExitObserved` establishes a
positive OS exit. `ProcessNotPresent` is distinct and establishes no exit time,
exit code or cause. An attempt's
[`FoundUnclosed`](../../TestExecutionEvidence/Maintains_EvidenceInventory/Value.Data___EvidenceRead.cs)
means its durable attempt was still open when a later opener found it; that can
coexist with an already observed OS process death.

Series retains the exact expected count/SHA/revision pin or explicit live/null
selection, fromIndex/maxItems, status/unavailable/total/exhausted and every
MachineSample/OwnProcessSample member. The array ordinal plus request.fromIndex
locates a sample. No interpolation or rate is invented. A gap is not an empty
series, and unobserved raw counters are not measured zero.

Source row/scan bounds remain their original bounds, not a JSON-byte limit.
Serialization is proportional to the actual returned page and starts no new
source scan. Default/unknown/empty and collection limits are not upgraded.

## Three explicit boundaries

1. Caller request cuts and their in-process coordinates are not emitted as
   persisted source timing. Logical identities, selection, pins and bounds are.
2. ProtectedCommandMeaning.ProtectedInputDigest retains the existing operator
   non-disclosure rule. Protected authored fields remain exact. V1 therefore
   does not claim binary whole-object serialization of the read model.
3. Evidence bytes use the existing bounded, qualified, checked --out-file
   transfer and are not duplicated inline as another evidence identity.
   answer.bytes is null for a default buffer, otherwise {length,file}:
   length is its exact byte count and file is the requested destination only
   when actual CreateNew answered Written. It may be present-empty.
   output retains requestedPath, referenceMatched, wholeItemDigestMatched and
   actual write status. Null check/write fields mean not performed/applicable;
   false means an actual failed comparison. Full-item digest check is made only
   at offset0 with the whole declared item. The digest, original reference,
   offset/bounds and unavailable reason remain unchanged. Non-Written is not an
   accessible-file or empty-payload claim. Successful JSON metadata follows the
   actual write decision and physical output retirement.

The renderer adds no HTTP fact authority: it faithfully carries the generic
diagnostic envelope and never parses a message into HTTP telemetry. External
runner/build/profile provenance and derived HTTP queries belong to their own
producer/adapter. CI may derive its human view and machine index from these
facts plus its separately recorded runner verdict, using immutable build and
qualified artifact links; a local locator is not invented as a public URL.

