# Build, navigate and run the assigned scope

The local route uses pinned SDK10.0.302, net472/C#7.3, the installed Framework4.7.2 targeting pack and existing cached packages. It does not require the Visual Studio IDE or prove a portable shipping installation. `global.json`, shared targets and the tools are the executable authority; an install is not authorized by this guide.

From the assigned root in a console-attached PowerShell session:

```powershell
& ./BuildVerification/Invoke-VerifiedBuild.ps1 -OutName out-local1 -Project VerificationClaims/<domain>/<box>/<unit>/<unit>.Tests.csproj
& ./BuildVerification/Invoke-Acceptance.ps1 -BuildName out-local1 -Assemblies '<actual-AssemblyName>' -RunName local1
```

The calibrated route shares that existing console with the tool roots and sets VSTest's standard `RunConfiguration.CreateNoNewWindow=false` for its hosts. The receipt records the launcher's actual pre-launch console observation; a non-console runspace takes the windowless fallback and is outside this calibrated composition. This is a tool-route limit, not a product or CI installation claim. The owned test launcher uses the standard creation-time Job-list attribute (Windows10/Server2016+), so a created child is contained before fallible identity reads. Unsupported hosts refuse before creation. This local floor does not establish company VM/CI compatibility; that remains a commissioning check.

Use the actual csproj/AssemblyName, not the illustrative placeholders. The test project's ProjectReference closure includes the reached production. A product-only build cannot run its tests. Omit `-Project` for the whole-root checkpoint. A scoped build is explicitly a closure, not whole-foundation acceptance. Fresh output/run names are mandatory.

If explicitly launching Windows PowerShell as a child, use its exercised per-process `-NoProfile -ExecutionPolicy Bypass -File` invocation; do not change machine policy. Run in one-writer roots with stable sources and outputs. Current provenance is deliberately coarse over the workspace: editing an unrelated file during collection can invalidate a scoped run. Independent roots can overlap; one root is not a general shared build cache.

Read the actual `runs/<name>/receipt.json`, original logs and the build's `inventory.json`/`provenance.json`. Acceptance binds source/configuration/checker/producers/artifacts and exact expected versus executed Fact identities. Missing, changed, empty, skipped, partial, owed, timeout or forced/unconfirmed cleanup does not pass. Theory/custom discovery is currently unsupported and fails closed. Use ordinary Facts for the initial supported scopes; broaden discovery only with actual calibration.

Metadata discovery uses one fresh owned child per selected assembly's exact manifest output. Every child shares the operation's remaining budget, and any failed, invalid, duplicate or out-of-scope listing fails the run. The receipt's additive `listingHosts` array retains each attempted child's assembly/path, exact command and raw output/error paths, remaining budget and actual completion (or a launch error without an invented completion). For a single assembly, `listing` and `listing.json`/`listing.stderr.txt` retain their existing meanings. With multiple assemblies `listing` is null; the numbered `listing-001.*` files and each `listingHosts[].completion` are the process records. A multi-assembly `listing.json` is derived merged metadata, never an aggregate PID or cleanup observation. Inspect every host; `expected` and `executed` still establish the test claim.

`-Prior <passing-run-in-this-root>` compares the same assembly/exclusion scope's stable identities. A failed red receipt cannot be a passing prior. Intentional case replacement/removal needs review; adding a test does not justify deleting another unnoticed. A new scope starts from its assigned promises/regressions and actual assertions, not a discovered count. Exclusions describe an explicitly limited claim; they do not skip unexpected owed/failing work to make it green.

The fresh build's `inventory.json` lists actual projects/roles/references; `edges.json` and `links.json` hold resolved compiler facts. Start with the changed owner and its contracts, then use the graph for conservative affected-consumer selection. A direct symbol link can miss a subject reached through setup; it is navigation, not a complete test selector. Do not create a permanent mapping ledger or run every Product/GIGA campaign after every edit.

`-Parallel` overlaps selected assembly hosts. It does not itself establish body overlap or a speedup. Isolate mutable resources and named output paths; measure total verified time and cleanup under ordinary competing work before increasing load. Do not overlap build/test execution against mutating outputs in one root.

Local logical time/interleavings use the supplied TimeProvider and controlled delivery. Native/provider promises need their actual effects at the owning scope; shipping next-test/queue/kill claims need the real entry and principals. A watchdog contains a run; it is not proof that a product call honored its cut. Test hosts may shadow-copy: resolve owned assets/cleanup roots from actual configuration, not a guessed Assembly.Location cache.

Earlier stock2022.11.13 provider research, outside this repository, supports a same-session fixture/static-context and dependency-load claim. It does not prove the company's FitNesse suite policy, full Mega fixture deployment or actual next-test release. Preserve those first-real-path obligations. Runtime dependency deployment uses ordinary resolved SDK outputs; never hand-pick top-level DLLs or silently depend on the developer cache/custom resolver.