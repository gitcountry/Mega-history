# Native test definitions export

The guarded build writes `test-definitions.xml` beside its inventory. It contains declarations from the build's actual selected compiler inputs, including its reference closure. It declares no executed result. A catalogue home supplies it as a **definitions** input; an empty `testcase` here never means pass.

The XML has a `testsuites` root, one `testsuite` per test assembly and one `testcase` per compiler-recognized xUnit method. The suite `name` is the assembly identity.

The root `scope` is `whole-root` or `project-closure`. `selectedProjects` names the selected project paths in the latter case, separated by semicolons. A project-closure input is partial definitions, even when its XML is complete. The root `sourceVersion` hashes the existing workspace snapshot's ordinal relative paths and content hashes. It can be compared with the same value on a result export; it is independent of output-folder names and does not contain its parent provenance hash. The snapshot covers the source, build and runtime-input files named by `Get-MegaWorkspaceSnapshot`, not every document in the checkout.

Each testcase carries:

| Attribute | Meaning |
|---|---|
| `classname`, `name` | Runtime type identity and method name. Nested types use `+`, as the compiled listing does. Assembly plus both values identifies the declaration. |
| `file` | Source path relative to the checkout, including `VerificationClaims/`. |
| `line`, `endLine` | Inclusive physical source lines: leading method comments through the method's end. Trailing trivia cannot associate the next method's comments with this test. |
| `declarationLine` | Optional compiler position of the method's first attribute or declaration token, excluding leading comments. Native test Scope, Source and explicit level reason may be associated only in `line` through `declarationLine - 1`. Without this boundary, only the known line-one file Scope is inherited; body comments are never guessed to be test metadata. |
| `sourceSha256` | SHA-256 of the source bytes observed by the build. |
| `kind` | `Fact` or `Theory`; the acceptance command's support for executing these remains its own contract. Derived xUnit attributes follow the listing's unsupported-Theory classification. |
| `skeleton` | `true` only for the compiler's existing whole-body owed-test sentinel; otherwise `false`. It says nothing about whether a nonsentinel body is sufficient coverage. |

The source span can locate authored metadata. Missing Scope or Source remains missing; the export does not invent either citation. Multiple tests can share a source file. An authored TODO inside a real method does not make the method a skeleton.

`LINK001` supplies one `contribution=definition` compiler fact per method. The build keeps these facts out of the existing symbol-link aggregates, whose meaning is unchanged. The verified-build provenance binds the XML's exact bytes alongside the inventory, links, edges and owed facts. Source changes during a verified build refuse that build. An unverified copied XML file is declared input, not authenticated execution evidence.

Consumers must retain the assembly and full type/member identities, distinguish definitions from results and refuse an incomplete catalogue rather than treating a truncated definitions file as complete. Runtime catalogue reads do not need Roslyn or the large symbol-link file.

## Actual native results

`Invoke-Acceptance.ps1` also writes `runs/<run>/test-results.xml` from that invocation's own fresh TRX. It joins `UnitTestResult.testId` to `TestDefinitions/UnitTest/TestMethod`, then to this build's assembly/type/member declaration. It does not split a display name or infer a method from an exception. An unknown or duplicate identity refuses the export and fails acceptance; no missing result is manufactured.

The result root has `format=mega-native-results-v1`, `scope=selected-executions`, the run name, source version, supplied finish time and SHA-256 values for the original TRX, build definitions and build provenance. Cases retain source positions and hashes from the definitions, plus the runner's raw outcome, test ID, supplied times and error message. `Passed`, `Failed` and `NotExecuted` are outer-runner words, separate from an inner MEGA execution's `Succeeded`, `Failed` and `Interrupted`.

The acceptance receipt's `nativeResults` binds the result export's exact bytes and records its lineage. An I/O or access failure while writing, hashing or publishing the derived XML leaves `nativeResults` null and records the reason in `nativeResultsFailure`. The final export name is published only after the complete sibling file is closed and hashed. Consumers that require a result export check the bound artifact separately.

Exporting results does not change a failed acceptance into a pass. All existing failure, expected-membership, source-binding and owned-process cleanup checks still decide that receipt. Hashes provide an integrity comparison; a copied XML file alone is not authenticated Record evidence or a whole-release certificate.

Run `BuildVerification/Test-NativeTestReports.ps1 -Folder <scratch>` to exercise exact output binding, a conflicting compiled identity and a refused output destination.
