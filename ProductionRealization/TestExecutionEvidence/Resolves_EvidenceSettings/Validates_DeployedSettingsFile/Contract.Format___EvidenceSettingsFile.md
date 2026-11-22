# Evidence settings file, version 1

Operators change evidence settings by deploying one reviewed file at the configured location and undo a change by restoring an earlier file. Each run freezes the exact terms and the SHA-256 of the exact bytes it read; a later deployment never changes an earlier run. The implementation's authority is `Component.Computation___PolicyTermsGrammar.cs` beside this file; this page explains it for the people who write the file.

## Layout

- **Encoding:** UTF-8. One byte-order mark is accepted at the very start; malformed UTF-8 is refused, never repaired.
- **Lines:** each line ends with LF or CRLF. A carriage return anywhere else is refused, and so is an empty line. The final `end` line may have its newline or not.
- **First line:** exactly `MEGA-EVIDENCE-SETTINGS-V1`. A file that starts with the retired `MEGA-EVIDENCE-POLICY-V1` is refused as an old format and is not converted.
- **Settings:** one `key=value` per line, no spaces around `=`. Every key below appears exactly once, in any order. `sample-cadence-ms` and `failure-tail-ms` are optional. They mean 1000 and 0 respectively when omitted. Unknown, repeated or missing keys are refused.
- **Obligations:** zero or more `obligation=Source,Requirement,ClassOrRun` lines. They may stand anywhere after the first line and before `end`, among the settings lines too, and are kept in the order written.
- **Last line:** `end`. Nothing may follow it.
- **Size:** at most 64 KiB. A larger file cannot be read and resolves as unavailable.

## Values

Numbers are plain decimal digits: no sign, exponent, separator or unit. `-ms` keys are whole milliseconds. A number too large for its field is refused, never wrapped or clamped.

| Key | Meaning | Allowed |
|---|---|---|
| `schema` | the typed terms version | text; must equal what the running Mega requires (`mega-evidence-terms/v1`), else the file is incompatible |
| `frame-cadence-ms` | browser frame sampling interval | at least 1 |
| `frame-width`, `frame-height` | JPEG frame size in pixels | at least 1 |
| `jpeg-quality` | JPEG encoder quality | 1 to 100 |
| `max-jpeg-bytes` | largest single JPEG frame | at least 1 |
| `lead-in-ms` | maximum video lead-in before an operation | exactly 10000 |
| `active-protection-maximum-ms` | protected active part of an operation, after the lead-in | at least 90000 |
| `max-frames-per-window`, `max-windows`, `max-execution-frames` | frame and window counts | at least 1 |
| `evidence-byte-bound` | evidence bytes for one execution | at least 1 |
| `required-reserve-bytes` | headroom before optional footage or stills pin new frames | at least 0 (0: no reserve) |
| `sample-cadence-ms` | resource sample interval (optional, 1000 when absent) | at least 1 |
| `failure-tail-ms` | requested footage after a qualifying authored failure (optional, 0 when absent) | 0 to 10000 |
| `max-owed-records` | window, still and sample records held at once | at least 1 |
| `video-width`, `video-height`, `video-fps`, `video-target-bits-per-second` | MP4 encoding | at least 1 |
| `max-video-bytes` | video bounds | at least 1 |
| `admission-start-below-cpu-percent`, `admission-pause-at-cpu-percent` | background encoding admission; exactly 100 never holds encoding for CPU | 0 to 100, start at most pause |
| `admission-exclusion-scope` | encoder exclusion scope | text |
| `admission-worker-idle-bound-ms` | how long the background worker lingers after finding nothing owed, before it checks once more and exits | at least 0 (0: no linger) |

Text values are nonempty and contain no control characters.

A positive required reserve holds byte headroom and a corresponding number of frame slots before
an optional window or verification still pins new frames. The slot count rounds the reserve divided by
max-jpeg-bytes up, capped at max-execution-frames. The entire optional frame group must fit. Shared pins count once. A reserve
at or above the byte bound admits no new optional pin while frame offers can still arrive. The configured headroom can be smaller than
a complete failure window. Zero leaves admission subject to the ordinary pool bounds.

Capture decides whether to offer a new optional success still before it claims the frame. A boundary
window already registered with capture whose frame custody is undecided takes priority. The still may
be omitted even if the window would later share its frame or fit alongside it. The omission is disclosed.
Previously owed and accepted evidence keeps its custody.

## Obligations

- **Source:** `BrowserDiagnostics`, `LifecycleObservations`, `ResourceSeries`, `VerificationStills` or `FailureVideo`. `BrowserFrames` is refused: raw full-run frames are not supported.
- **Requirement:** `Required` or `Optional`.
- **ClassOrRun:** `run` for the whole run, or a trigger class: `ContinuedFailure`, `BlockingFailure`, `ContinuationThreshold`, `ExecutionTimeout`, `InterruptionOrBoundaryLoss`, `EvidenceDegradation`.
- `ResourceSeries` must be `Required,run`; every run records the series anyway.
- `FailureVideo` is chosen per trigger class, each class with its own requirement: `FailureVideo` with `run` is refused, and so is `FailureVideo` for `EvidenceDegradation`. A class that asks only for diagnostics or lifecycle evidence gets no footage.
- `FailureVideo` for `BlockingFailure` also covers a response-policy fault confirmed when the execution ends. Its window ends at that ending observation, which does not establish when the denied request occurred. It takes no authored failure tail. An unconfirmed policy closure supplies no footage trigger; its uncertainty remains in the outcome and timeline.
- `FailureVideo` for `InterruptionOrBoundaryLoss` covers a command that ended with an observed browser, page or driver-transport loss, and an execution-level browser, page, driver-transport or runner loss that Mega's own closure did not begin. It takes no failure tail. An execution-level window ends where the loss was observed; a command's window ends where the command's ending was observed, which can follow the loss observation, within the protection cap. Neither point establishes the moment the process died. A runtime-host death opens no new window; footage already accepted before it stays recoverable. Known gap: a browser or driver loss observed during ending after the boundary read and before Capture finishes closing can be absent from the Record. In that case it opens no loss window, and the review may not disclose the missing video.
- `run` is meaningful for `BrowserDiagnostics`, `LifecycleObservations`, `VerificationStills` and `ResourceSeries`.
- Two lines for the same source and the same class (or both `run`) are refused, whatever their requirements.

## Example

This complete file is the shipped `evidence.settings.default`, byte for byte, and is checked by the unit tests: it must resolve.

```text
MEGA-EVIDENCE-SETTINGS-V1
schema=mega-evidence-terms/v1
frame-cadence-ms=250
frame-width=960
frame-height=600
jpeg-quality=55
max-jpeg-bytes=196608
lead-in-ms=10000
active-protection-maximum-ms=90000
max-frames-per-window=404
max-windows=8
max-execution-frames=4096
evidence-byte-bound=805306368
required-reserve-bytes=2097152
max-owed-records=256
video-width=960
video-height=600
video-fps=4
video-target-bits-per-second=700000
max-video-bytes=100663296
admission-start-below-cpu-percent=100
admission-pause-at-cpu-percent=100
admission-exclusion-scope=machine
admission-worker-idle-bound-ms=30000
obligation=ResourceSeries,Required,run
obligation=BrowserDiagnostics,Required,run
obligation=LifecycleObservations,Required,run
obligation=VerificationStills,Optional,run
obligation=FailureVideo,Required,BlockingFailure
obligation=FailureVideo,Required,InterruptionOrBoundaryLoss
end
```

The numbers are an example profile, not product constants; set the values your deployment needs within the rules above.

A CPU threshold of exactly 100 never holds encoding for CPU: the start threshold then never defers and the pause threshold never pauses. An unknown CPU or disk reading and low disk still defer. A lower threshold works as before: encoding starts only strictly below the start value and pauses at or above the pause value. Encoding asks for below-normal process priority while it runs, so with 100 it yields to tests instead of waiting for an idle machine; if Windows refuses that request the encode still runs. Before this rule a threshold of 100 still held at a reading of exactly 100; a Record frozen with 100 by an earlier build is now processed without that boundary. Records frozen with lower thresholds, 60 and 85 included, keep their behaviour. An existing active settings file is never overwritten: to adopt 100 for new executions, edit its two admission lines.
