# Native test definitions export

The guarded build writes `test-definitions.xml` beside its inventory. It contains declarations from the build's actual selected compiler inputs, including its reference closure. It declares no executed result. A catalogue home supplies it as a **definitions** input; an empty `testcase` here never means pass.

The XML has a `testsuites` root, one `testsuite` per test assembly and one `testcase` per compiler-recognized xUnit method. The suite `name` is the assembly identity. A testcase carries:

The root `scope` is `whole-root` or `project-closure`. `selectedProjects` names the selected project paths in the latter case, separated by semicolons. A project-closure input is partial definitions, even when its XML is complete. The root `sourceVersion` hashes the existing workspace snapshot's ordinal relative paths and content hashes. It can be compared with the same value on a result export; it is independent of output-folder names and does not contain its parent provenance hash. The snapshot covers the source, build and runtime-input files named by `Get-MegaWorkspaceSnapshot`, not every document in the checkout.

| Attribute | Meaning |
|---|---|
| `classname`, `name` | Runtime type identity and method name. Nested types use `+`, as the compiled listing does. Assembly plus both values identifies the declaration. |
| `file` | Source path relative to the checkout, including `VerificationClaims/`. |
| `line`, `endLine` | Inclusive physical source lines: leading method comments through the method's end. Trailing trivia cannot associate the next method's comments with this test. |
| `sourceSha256` | SHA-256 of the source bytes observed by the build. |
| `kind` | `Fact` or `Theory`; the acceptance command's support for executing these remains its own contract. Derived xUnit attributes follow the listing's unsupported-Theory classification. |
| `skeleton` | `true` only for the compiler's existing whole-body owed-test sentinel; otherwise `false`. It says nothing about whether a nonsentinel body is sufficient coverage. |

The source span can locate authored metadata. Missing Scope or Source remains missing; the export does not invent either citation. Multiple tests can share a source file. An authored TODO inside a real method does not make the method a skeleton.

`LINK001` supplies one `contribution=definition` compiler fact per method. The build keeps these facts out of the existing symbol-link aggregates, whose meaning is unchanged. The verified-build provenance binds the XML's exact bytes alongside the inventory, links, edges and owed facts. Source changes during a verified build refuse that build. An unverified copied XML file is declared input, not authenticated execution evidence.

Consumers must retain the assembly and full type/member identities, distinguish definitions from results and refuse an incomplete catalogue rather than treating a truncated definitions file as complete. Runtime catalogue reads do not need Roslyn or the large symbol-link file.
