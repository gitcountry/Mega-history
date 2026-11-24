# Catalogue inputs, version 1

The homes file declares inventories and one selected result input per home. Reading it does not run a test, import foreign evidence into the Record, or certify coverage of product behaviour. A report's facts and authoring findings remain separate.

## Homes file

Strict UTF-8 JSON has `version: 1` and one to 64 `homes`. Unknown or repeated fields, duplicate ordinal home names, wrong types and unsupported versions refuse the declaration without partial homes.

```json
{
  "version": 1,
  "homes": [{
    "name": "portable",
    "root": "../tests",
    "kind": "junit",
    "prefix": ["Checks"],
    "nameSeparator": "",
    "parts": [0, 1, -1],
    "markers": {
      "prefix": "//",
      "scope": "Scope:",
      "source": "Source:",
      "costReason": "Because:"
    },
    "levels": [
      {"prefix": "unit/", "name": "unit", "cost": 0},
      {"prefix": "browser/", "name": "browser", "cost": 1}
    ],
    "definitions": ["inventory.xml"],
    "definitionsKind": "junit",
    "result": {"path": "results", "kind": "surefire", "run": "selected-run"},
    "sourcePrefix": "src",
    "sourceExtension": ".java"
  }]
}
```

`root` is relative to the homes file's directory. Explicit definition and result locations are relative to that home, or fully qualified. They may name operator-authorized inputs outside the home. Windows drive-relative (`C:name`) and current-drive (`\name`) forms refuse. File locations discovered in report content do not grant access outside the home.

`kind` is `fitnesse` or `junit`. `definitions` is optional for a JUnit-shaped home; no definitions means its inventory is results only. `definitionsKind` defaults to `junit`; `mega` selects MEGA's native declarations/export dialect. A FitNesse home enumerates its actual `.wiki` and legacy `content.txt`/`properties.xml` test pages; it refuses explicit definition files. It uses the supported pinned page-property forms, not an arbitrary YAML parser. Suite Scope may be inherited; a Source citation is never inherited.

`result` is optional. A file result has exactly one `path` and `kind`, with optional `run` and `sourceVersion`. File result kinds are `junit`, `surefire`, `mega` and `fitnesse`. The selected result location may be a file or an immediate folder of XML reports. It is not an arbitrary history search or a latest-run election. The `record` variant below uses native capabilities instead of a file.

`prefix` is an ordinal token prefix. Remove it, then select exactly three `parts`; negative indexes count from the end of the remaining tokens. Each selected rule segment must match ASCII `[A-Z][A-Za-z0-9]*`. No aliases, guessed naming repairs or regular-expression language are supported. `nameSeparator` is a literal optional separator, at most eight characters. Level prefixes are relative paths, normalized to `/`; names and nonnegative cost order are declared by the home.

A FitNesse home that uses the dot hierarchy may declare `leafSeparator`, a nonempty ordinal literal of up to eight non-dot characters. It applies to the final page-name token after prefix matching. A leaf containing it needs one separator between a nonempty role and the rule segment. The suffix supplies the rule token, subject to the same PascalCase check. The full page path remains the test identity and result key. Undecorated leaves use the usual rule selection.

A home may supply `rulesFile` in place of both inline `markers` and `levels`. The relative file must resolve inside the admitted home. Its strict UTF-8 JSON has exactly `version: 1`, `markers` and `levels`, with the same fields and bounds as the inline form and at most 256 KiB. The catalogue captures it as a Rules input and discloses its hash. A missing, unreadable or invalid selected file stops the read with its reason.

Non-native homes may opt into per-test levels by declaring one nonoverlapping literal `markers.level` label and unique, case-sensitive `levels` entries with `name` and `cost`. In this form a test needs exactly one readable, located marker naming a declared level. Missing, duplicate, unknown and unavailable levels leave the test unassigned and produce findings without changing its result. There is no path fallback for opted-in homes. Native MEGA definitions and existing homes using path levels keep their folder rules. A FitNesse test containing only blank lines, placeholders, unindented `#` comments or declared literal marker lines is a skeleton. Table rows and `!include` or `!define` directives remain executable content even if the configured prefix matches them.

`sourcePrefix` and `sourceExtension` are optional together. They provide a declared locator where the report supplies no file. They do not install or imply a Java, C# or other language parser. Foreign line positions are reported associations, not compiler-verified positions. Native definitions carry exact captured source hashes; changed source cannot retain a verified association to its old span.

In native `mega` mode, file Scope is the actual line-1 header. A test-span Scope can override it; later class/helper
Scopes do not compete with the file header. Native `declarationLine` from the compiler export bounds leading test
comments: Scope, `CiteReliedOnFact.Source` and explicit level reasons must lie before the first declaration token.
Body comments do not describe the whole test. Without that optional boundary, only the line-one file Scope is
inherited; test Source and level reason stay missing. Competing leading declarations remain ambiguous.
General native comment fields outside test spans are not catalogue markers and never produce unmatched-marker
findings. For an explicit native level reason, configure a literal such as `costReason: "Required test level:"` and
write `JustifyNonobviousChoice` with `Choice: Required test level: browser.` followed by its `Because:` reason.
A general design-choice `Because:` does not establish that the test requires its assigned level. Existing tests
without an explicit matching choice have no recorded level reason in this catalogue. Foreign literal markers
retain their configured meaning and can produce unmatched-marker findings. No new comment role or field is added.

## Supported XML reports

A non-namespaced `testsuite`, or `testsuites` containing suites, holds `testcase` elements. A testcase needs a nonempty `name`; `classname`, `file`, positive `line` and `endLine` can supply identity and location. A supplied end line cannot precede its start. Unused attributes are tolerated. DTDs and external XML resolution are prohibited. Input byte, traversal and testcase bounds refuse before publishing a partial matrix.

An empty **definition** testcase has no executed result. An empty valid ordinary JUnit **result** testcase is the runner's reported pass. `failure`, `error` and `skipped` project to fail, broken and skip respectively. These describe the reporter's classifications. Mixed terminal elements are contradictory and never green.

The explicit Surefire dialect retains `flakyFailure`/`flakyError` attempts followed by the format's reported final pass. A `failure`/`error` followed by `rerunFailure`/`rerunError` retains the original failure classification and all those failed attempts. Contradictory combinations have no projected outcome. The reader never retries tests or infers retries from neighbouring files. See [Surefire's report semantics](https://maven.apache.org/components/surefire/maven-surefire-plugin/examples/rerun-failing-tests.html).

Raw words identify the elements the report actually supplies; `testcase` is the empty ordinary result shape, not a word claimed to be present as an outcome attribute. Messages retain the `message` attribute, or bounded direct text/CDATA, up to 4,096 characters. Arbitrary nested markup is not flattened recursively.

The native `mega` **outer test report** uses an `outcome` attribute: `Passed`, `Failed` and `NotExecuted` project to pass, fail and skip. Missing or unfamiliar words remain unmapped. Its original word is preserved; it is not rewritten into an inner execution's vocabulary. MEGA Record outcomes belong to the separate typed native review join: `Succeeded`/`Failed`, with `Interrupted` retained unmapped. An outer passing Fact does not establish that a deliberately failed inner browser test succeeded.

The explicit `fitnesse` result dialect supports the pinned native FitNesse 20260313 JUnit form. The testcase's name is its full page path; classname is absent and the selected suite name is scope, not page identity. A page may legitimately have both `error` and `failure`; failure projects to fail and both messages stay in file order. Error alone projects to broken. A pass needs a positive `assertions` count and no error or failure. Zero, absent or malformed right counts remain unmapped, with their basis shown. The suite's `disabled` total never assigns a per-page skip. Setup and teardown results are retained even when not ordinary test definitions. The `system-out` history address is not interpreted as an evidence link without an admitted base address.

## Source and ownership limits

A FitNesse fixture may report a failed check by throwing; FitNesse counts it as an exception, so that page
arrives as an error and projects to Broken. The catalogue does not classify exception text or treat this
file result as establishing a native terminal. Its test page explains the reported-error classification.

### Selected native MEGA results

Use `"result": {"kind":"record","run":"literal-run","attempt":"optional literal label"}`. A run is required; an optional attempt must be nonempty. A path is prohibited. `MEGA_DATA_ROOT`, when supplied to the catalogue command, admits the native read root. Without it, foreign inventory remains readable and that home's native results are explicitly unavailable.

Native test references must equal the full FitNesse page path, or the declared `classname.member` identity. These are author-supplied lookup labels, not proof that an outer Fact creates a native execution. Company mappings remain outside MEGA. The catalogue locates one bounded selection by run and optional attempt, then obtains accepted terminals from native overview reads. It retains the original terminal and basis, exact binding and opaque attempt label. It does not infer chronological order, attempt ordinals, a latest occurrence or Flaky from native labels. Surefire is the supported ordered retry source in this version.

`Succeeded` projects to pass and `Failed` to fail. `Interrupted` remains unmapped. A proved absence of a terminal is Incomplete; a partial fold that has not reached a terminal is unknown. Unreadable or capacity-limited overviews leave only that execution's outcome unknown. Duplicate native test labels retain every selected result as contradictory. A binding points to native review, not to artifact availability or qualification.

`MaximumBytes` measures captured input-file bytes. Native selection instead uses the request's execution-entry and kept-test bounds, the original cut, each locate call's traversal allowance, and existing configured review page/fold limits. Physical Record I/O is not measured by this API. Caller catalogue bounds refuse the whole document; unreadable native folders and per-execution overview limits are disclosed, never converted into an empty success or a complete traversal. Inputs were not observed at one global instant.

### Captured files

Only an operator-declared input can bypass home containment. For content-located source, the reader checks the actual opened Windows handle's final location before reading bytes. The home root must be written as its real location; a junction, mapped or substituted spelling may fail that check even when it denotes the same home. That refusal is not a claim the source escaped it.

The digest binds the bytes actually captured. Reads permit other writers and do not claim an atomic filesystem snapshot. Strict UTF-8 decoding, the original operation cut and cancellation are checked around bounded reads. Native storage can return late; a late read is not established. Retire closes admission and reports retired only when active native reads and retained file/enumeration closes have ended. A normal successful file-close proof does not simulate every possible native close failure.

Each path spelling and admission is captured once per read. A source read and an explicit operator-input read are separate admissions: cached report bytes cannot bypass the source handle check. In that uncommon overlap, or with differently cased path spellings, separate reads are counted and listed. Failed returned bytes and traversed non-test entries also consume the request bounds. Retirement covers native activity; a read with all inputs already captured may finish managed assembly after retirement.

## FitNesse authoring inventory and slices

A native test page can opt in with an explicit Decision Table comment header such as `#@report` or `#@view`. Ordinary input and output columns still go to Slim. Plain `@` labels have no dimension meaning. A stock v20260313 probe found that `@` reached the fixture setter but did not bind the equivalent scenario input. One plain case table is supported per sliceable page. Each marked cell is a nonempty literal up to 128 characters. Page-level script setup, scenario definitions, imports and libraries remain in the page. Additional case tables, explicit wiki includes, repeated dimension names, multiline markup and unsupported cells make a marked page ineligible. An ineligible marked page refuses preparation and receipt joining for the whole home. Parent and child ScenarioLibrary pages are retained in the copy. Pruned pages do not enter selection. The request's test bound also caps the combined authoring entries across the read.

`BuildVerification/New-FitNesseSlice.ps1` prepares this input for the existing launcher. Supply the runtime entry, homes file, selected home, its actual wiki root, unique run label, one case-sensitive `-Where 'report=ExampleReport'` filter and a fresh destination outside the source. Preparation checks the catalogue's captured page hashes, keeps the original page names and removes excluded rows from a separate wiki tree. Run only the returned exact pages with FitNesse `?test&format=xml`. The `?suite` responder also runs test descendants, and the pinned `?test&format=junit` route emits no page result. Exit 3 with `NoTestsRun` means a declared dimension had no matches. An unknown dimension is refused. Selection and publication are separate facts.

Keep the emitted `selection.json` with the original sources and the exact native FitNesse results from this launch. Declare it as `result.selection` together with `kind: "fitnesse"` and the exact `run`. `result.path` points to one page XML file or a folder of them. Use the command output from this launch, outside accumulated page history. The pinned v20260313 shape carries one named page and its assertion counts. The final page totals, rendered content, instructions and execution log do not feed the verdict. The nullable reported page elapsed time comes from exactly one direct `result/runTimeInMillis` element without attributes or a namespace. It must contain a decimal integer from 0 through 2,147,483,647. Missing or malformed time leaves it unknown without changing the page verdict. Established or unmapped results and reported pages without a definition can retain the time. Conflicting reports leave it unknown, even when they agree on verdict. This is FitNesse's elapsed time for this page in the declared file. Page history may differ. Suite totals, other report dialects and native MEGA Record results supply no page elapsed time. These reports count against the same byte and file bounds as other inputs. Other native JUnit inputs remain supported. The launcher supplies the run association. The catalogue verifies home, run label, all marked original page hashes and the selected row numbers against the declared selector. A reported result from any page outside the selection conflicts with the receipt. A missing, malformed or mismatched declared receipt leaves selection unset and supplies a finding. A full run has no selection label. For one dimension at a time, the viewer groups written cases by rule and dimension value, counts explicitly selected rows and labels unestablished selection. Each cell counts a page outcome at most once, when at least one row on the page in that cell is selected or has unestablished selection. Explicitly excluded rows appear in the written count and case list. Dimensionless skeletons appear under their rules as unassigned. All outcomes describe pages.

FitNesse scenario definitions are indexed once at their authored location, including non-test libraries. The pinned interposed and parameterized declaration forms supply the name and input/output labels. SHA-256 fingerprints frame canonical body cells and preserve their order. Authoring findings report a repeated authored name across pages, an equal body under another name or a proved literal-only body variant. The literal comparison preserves command words and symbolic references. Unsupported grammar is disclosed. Findings carry no raw literal values and do not decide whether a native library override is permissible.
