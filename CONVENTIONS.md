# Conventions: the one marker catalogue and what each kind may do

This is the current naming and meaning document for this repository. The guards read the same catalogue (`ArchitectureChecks/ComponentGuard.cs` `KindOfMarker`, `ArchitectureChecks/BoundaryGuard.cs` `AssertionMarkers`/`HelperMarkers`). There is no per-file registry: a file's kind is its marker, and a compilation's role follows its ownership path and project category.

## Files and roots

- **Filename:** `<Marker>___<Concept>.cs`. The marker is not part of any type name. The concept names the concrete artifact the file declares, read with its full path: `TestExecutionEvidence/Encodes_EvidenceVideos/Encodes_AcceptedJobFrames/Component.State___EncodeJobSlot.cs` is that unit's job slot. A technical artifact keeps its technical name (`Wiring.Composition___UnitFactory.cs` in every unit). A role word does not stand in for a concept the file actually holds.
- **Roots:**
  - production sources live under `ProductionRealization/`;
  - tests live under `VerificationClaims/`;
  - the compiler analyzers live under `ArchitectureChecks/`;
  - build, evidence and test commands live under `BuildVerification/`;
  - development guidance lives under `DevelopmentPractice/`, with agent skills in `DevelopmentPractice/AgentSkills/`.
- **Folder grammar:** root categories and domains use PascalCase noun phrases. Every responsibility folder uses `Verb_Object`, with PascalCase on both sides of exactly one underscore: boxes, internal units, process entries, primitive operations and test facilities follow the same grammar. Provider-assumption arrangements also name the observation they make. There is no noun-only entry or helper-folder exemption. An entry owner contains its single `<Owner>.Entry.csproj` and no box or unit projects beneath it; a folder cannot serve both roles. The compiler checks the spelling/placement; semantic review checks that the verb and object describe the actual owner.
- **Member names.** Reuse one precise domain term within its boundary; different concepts take different terms where one scope holds both and only the term tells them apart. Receiver, type and path carry what they already say, so a short name in a clear scope is right and an identifier need not restate its path or protocol. A nontrivial operation normally names its action and object, with only a necessary qualifier; a value names its concept. A test states its condition and observable expectation in the established local naming order; existing test identifiers are not reformatted for this.

  A name, including an outcome value, field or private helper, claims what its reader may infer from the operation, result or context, and no more: requested, admitted, permitted, observed, committed or completed, by which owner, where confusing them changes the claim. It also covers the work it does: a name that understates a consequential effect is as wrong as one that overstates. With a status type the claim is per value. Alternatives a caller must handle live in its types and contract, not its identifier.

  A query-looking or predicate-looking name does not hide a domain transition, authorization, claim, consumption or settlement. Bounded read resources, progress, necessary owned preparation and recording actual observations may be part of its contract. A consequential acting branch is named as acting. A function that authorizes, admits, claims, records or releases says so in its name or its result type; a bare bool says nothing, so the name must. `Try` has no general meaning beyond its contract. An atomic claim-and-return is legitimate.

  A test or helper uses the vocabulary of what it tests and names nothing larger than its actual scope: a helper describes what it arranges or does and its limits, a test claims what its assertions discriminate, and a substitute does not prove the external effect, whose home is elsewhere. A substitute's default is not evidence for the value it scripts.

  Review traces the actual caller → operation → target for ownership, role, units, failure and lifetime. Necessary adapters and bookkeeping earn their place, and no hop exists for naming symmetry. A name that reaches a persisted, wire or operator-visible form changes only together with that form and its consumers. If behaviour is wrong, repair its owner or keep the explicit rewrite obligation: a rename cannot weaken a promise, legitimize a misplaced body or turn an unexecuted or controlled test into proof. The compiler and guards check spelling, kinds, ownership, capabilities and dependencies, not English meaning or behavioural coverage.
- **Test scopes:** product-owner tests mirror the production path. `SharedPrimitives` does the same for pure operations. `TestFacilities`, `ProviderAssumptions`, `CooperationGuarantees` and `ProductGoals` are scope categories, not product responsibilities; they use the same noun-phrase grammar as the other categories.
- **Project placement and identity:** project files stay beside the sources they own. API and unit projects use `<Owner>.csproj`; box composition uses `<Owner>.Composition.csproj`; process entries use `<Owner>.Entry.csproj`; test arrangements use `<Owner>.Tests.csproj`. Assemblies derive from their ownership path and category (`.Composition`, `.Entry`, or `Mega.Tests`); the shared primitive assembly is `Mega.SharedPrimitives`. Shared settings and the root build traversal are centralized, not the project files. FitNesse's pinned external assembly/type `Mega.Automation.RunnerIntegration.Mega` is preserved; its source folder still follows `Verb_Object`.
- **The one packaged asset:** `ProductionRealization/BrowserAutomation/Operates_BrowserSessions/Conducts_PageLifecycle/DriverStartupWitness.js` is the single shipped non-C# executable asset. It exists because the browser SDK publishes no identity for the driver subprocess it starts, so only that process can prove its own identity to its owner. It belongs to that unit, ships through the ordinary Content flow, is byte-pinned by `MegaPinnedSha256` and refused by `MegaPinnedAssets` if missing or mutated, and carries its purpose in its own comment syntax. It is **not** a component kind, holds no capability or permission any marker grants, and is named here individually: there is no executable-asset category, and a second such asset needs its own review rather than this entry.
- **Skill packages:** `AgentSkills/` is a category. Its individual packages use their standard kebab-case skill IDs and `SKILL.md`; they are instructions, not product responsibility nodes.
- **Production project categories:**
  - `SharedPrimitives`;
  - each box's API: its `Surface.Offered___*` and `Value.Data___*` files at the box root, and nothing else (MEGA005);
  - each box's Composition: its `Wiring.Composition___*` files at the box root;
  - each unit: every file in the unit folder;
  - two entries: `TestExecution/Runs_RuntimeCommands` and `TestRunnerIntegration/Exposes_FitSharpFixture`.

  There is no project per kind.
- **Test projects:** one per arrangement folder (below). `TestData/` specimens never compile. Exact current project/source/test counts come from the verified build inventory, not this document.

## Production markers (10)

| Marker | Kind | Meaning | May use (enforced rows in CHECKS.md) |
|---|---|---|---|
| `Component.Computation` | Computation (pure) | deterministic functions of their inputs | pure kinds; admitted corlib values and members (including exact trusted `Convert.FromBase64String(string)`); `ImmutableArray<T>` reads and `Create`; memory carriers and `SHA256Managed` as `using` locals |
| `Component.State` | State | owns process memory and its invariants; coordinates nothing | pure kinds, its own type and private nested helpers, `Interlocked`, owned `List`/`Dictionary` (dispatched keys and compared elements are pure; stored values are opaque, so it may hold and enumerate capabilities it never calls), reads of the `TimeProvider` it received, shared passive cancellation-token operations below |
| `Component.Protocol` | Protocol | orders one responsibility's steps over the surfaces it receives | pure kinds, its own component (private nested helpers only), **offered or required surfaces it receives through construction, implements, or receives as an input of an offered operation it implements (held only for that contract's declared lifetime), and those its received capabilities return or hand back through `out`** (the declared capability graph), **its own unit's State owners** (received, or owned and created while constructing itself), reads of the `TimeProvider` it received, an operation-scoped `using` timer on it, shared passive cancellation-token operations below, and the auto-implemented getters of observations its own unit's ports return; no ambient static capability (`TimeProvider.System` included) |
| `Component.Lifetime` | Lifetime | owns a running activity (thread, loop) and its join | pure kinds, its own component, its unit's State, surfaces supplied through construction or its declared operations, the received TimeProvider's instance members and its provider-aware helpers (`Delay`, `WaitAsync`, `CreateCancellationTokenSource`), `ITimer`, supplied callbacks, framework `System.Threading`/`System.Threading.Tasks` activity primitives except named operating-system objects; assessed awaiters only (CHECKS, permission rows) |
| `Component.Mechanism` | Mechanism | the only place for native/technology calls (`extern`/`DllImport` only here) | external technology (reviewed provider dependencies and real-effect tests still own its behavior), pure kinds, its own component (private nested helpers only), its unit's State and Required observations, supplied surfaces; never another first-party Protocol, Lifetime, Mechanism or factory, nor the shared ambient/activation families |
| `Component.Entry` | Entry | outside-host entry: reads host startup input, refuses bad configuration visibly | startup input (environment, command line, console), corlib primitives, `Lazy<T>`, composition factories, the offers its own assembly's composition returns and surfaces supplied as parameters, shared passive cancellation-token operations below; selects the one system clock (root); no technology I/O, monitor or asynchronous activity |
| `Surface.Offered` | Offered | interfaces a unit or box offers; **interfaces only** | — |
| `Surface.Required` | Required | a unit's own port to technology. Its observation types may carry native single-owner transfer buffers (`byte[]`) and issued capabilities (`PinnedProcess`). A port that issues a capability its holder must give back declares that exit on the same port (`IProcessHost.Release`, `IProviderPage.Close`, `IDispatchExclusion.Close`, `ITransport.Close`, which reports Closed only once no native operation acts), so its owning Protocol ends the hold through the port and never through the handle (process-ownership 72; a convention, not a guard rule) | — |
| `Value.Data` | Value (pure) | inert data: closed shapes only | as Computation |
| `Wiring.Composition` | Composition | `UnitFactory`, box factories, Options and offers; construction only. A box with a native tail offers its work contract and its retirement separately (`EvidenceBytesOffer`, `EvidenceVideosOffer`). Each process root that can reach native work hands the retirements to its entry only; the read roots reach none and hold none | owed row |

**Shared permission rules (repair 99; CHECKS has the enforcement and controls).** One process-ambient family (system clock outside a root entry, raw timers, runtime activation and reflection) is refused for every kind by resolved framework identity, save the one named self-location site CHECKS records with its controls. Naming an operating-system object is technology. A capability, or a value of a type parameter, is never manufactured by a conversion (implicit or explicit, `dynamic` included), `as`, `is` or pattern: it arrives typed through construction or an operation contract. Recovering the unit's own State from the token it issued is own memory, not authority.

The admitted inert corlib observations are shared by Computation/Value, State/Protocol, Lifetime/Entry and Composition: string/array length, reference/static string equality, Math.Min/Max and closed Nullable copies/reads (CHECKS). One passive CancellationToken predicate serves Entry and State/Protocol: static parameterless None, instance parameterless IsCancellationRequested and CanBeCanceled getters, and instance parameterless void ThrowIfCancellationRequested, all by resolved corlib identity and exact shapes. It grants no registration or wait handle; Lifetime/Mechanism retain their activity/technology permissions. Read-only buffer and named-object checks use resolved pinned signatures and parameter ordinals, never metadata parameter spelling.

A component's representation fields are private to it (private, or in a private nested representation type). Compiler visibility and the shared guard enforce this together: a separate nonprivate nested component cannot inspect the enclosing component's representation despite C# lexical access. Pure closed-value reads and own-unit Required observation descriptions remain permitted. One write judgement covers every kind: assignments, deconstruction, `++`/`--`, ref/out arguments and the taking of writable references go only to locals, parameter variables, its own representation, or fresh or own arrays. A local array is fresh only if its declaration creates it (any array-creation spelling) and its variable binding is never written again in its member. A type parameter covers what its declared constraints cover. A Mechanism may fill a supplied buffer through its port.

Activity that can outlive the operation that started it is owned by a Lifetime or a Mechanism. A Protocol that orders a separate activity receives it as an own-unit surface its unit's composition constructs; where the activity is itself the offered operation, the Lifetime implements that surface and no Protocol forwards to it. A Protocol's one-operation `using` wake timer does not outlive its operation, but disposing it does not prove an in-flight callback finished. A Lifetime that owns a timer disposes it exactly once at retirement and joins its admitted callbacks; a disabled timer is not disposed.

Private nested helpers share their nearest component's declared inputs and memory permissions; helper bodies retain that component kind. A nonprivate nested or separate top-level type is another component, even in the same file: it has its own inputs/self identity and grants none of its enclosing component's inputs. Lifetime/Mechanism/Entry operation inputs are declared interface implementations or nonprivate ordinary operations on that component root; arbitrary private/helper methods introduce no received roots. A Lifetime may retain callbacks supplied to those declared operations until its contractual retirement. All of this is type-level: no instance provenance, runtime alias or escape solver, or third-party/native effect inference.

**SharedPrimitives** holds only `Component.Computation` and `Value.Data`.

## Closed Value shapes

A Value is a sealed class over `object`, or a struct. Its instance fields are readonly. Its instance properties are non-virtual and get-only. Every member type is closed. **Closed** means:
- primitives, `string`, enums, `TimeSpan`, `DateTimeOffset` (all resolved in the framework corlib) and `Nullable<T>` of those;
- other Values;
- `System.Collections.Immutable.ImmutableArray<T>` over closed elements, admitted by the exact assembly identity `System.Collections.Immutable, Version=1.2.3.0, PublicKeyToken=b03f5f7f11d50a3a`. Nesting is allowed.

**Not closed:** a `Surface.Required` observation inside a Value (directly, through `ImmutableArray`/`Nullable`, or in a pure kind's own storage, whether an explicit field or an auto-property; it is a transient transport shape that may carry transfer buffers, admitted only as a direct input or output and inside another observation), raw arrays inside a Value, `object`, delegates, interfaces (capabilities), `IntPtr`, other collections (including `ImmutableList<T>` and `IReadOnlyList<T>`) and unsealed classes.

**Presence:** `default(ImmutableArray<T>)` (`IsDefault`) means *missing*, and `Empty` means *present and empty*. Value constructors never throw for either. The owning operation's Contract says whether missing is refused or equals empty, and checks bounds before anything is built from untrusted input.

A Value checked in its own compilation is trusted as metadata by its consumers (its sealedness and closed type arguments are rechecked). A metadata type's kind follows its producer's role: an API's interfaces are offered and its other types are Values; a unit's interfaces are offered, its static class is wiring and its other types are Values; compositions are wiring; entries are entries; SharedPrimitives's static classes are computations. `build.ps1` checks that every consumed image is this build's output of that producer.

**Pure generics:** a generic declared in a pure kind may be instantiated only with pure arguments: primitives, enums, admitted corlib values, Values, `Nullable`/`ImmutableArray` of those, or a type parameter of another pure generic. A Required observation or an interface is never a pure argument. Inside a pure generic, `new T()` and calls through `T` are therefore pure. State and Protocol never write `new T()`.

**Operators:** a user-defined operator is a call. `++`, `+=` and conversions dispatch to it, and it must be a pure target in a pure body (a Value's operators are; a Required observation's are not).

**Supported operation profile (State and Protocol, operation-admission 76):** synchronous calls to resolved, admitted targets only. No `dynamic` (no resolved target) and no `await` (asynchronous activity is Lifetime/Mechanism scope). An event subscription is a call to its `add`/`remove` accessor, checked like any call. Corlib `Nullable<T>` over an existing recursively safe value T admits its inert constructor/default copy, `HasValue`, `Value` and `GetValueOrDefault` overloads (nullable-profile191); no `Equals`/`GetHashCode`/`ToString` dispatch on T is thereby admitted, and argument operations are still checked. The inert corlib reads the pure kinds use (`string.Length`, `Array.Length`, static `string.Equals(string, string)`, `Math.Min`/`Max`) are shared, as is closed text: `value[i]` code-unit reads, `string.IsNullOrEmpty`, and `new string(char[])`, its range form and `new string(c, count)` (CHECKS MEGA012, text-profile169); another type's static field is not, unless it is a constant, the exact corlib `System.String.Empty` static readonly field (a known literal equivalent, not a grant to other readonly strings), or a static readonly closed value whose declaring type's initializer is already governed (corlib, the immutable identity, a first-party pure kind, or the reader's own type; static-initialization 78). The fixed framework exception-construction family admits exact `ArgumentException`, `ArgumentNullException` and `System.IO.InvalidDataException` constructors only when every parameter has a closed safe type; argument operations remain checked.

**Implicit calls:** string concatenation calls `ToString`, `using` calls `Dispose`, `foreach` calls `GetEnumerator`/`MoveNext`/`Current`/`Dispose`, and deconstruction calls `Deconstruct`. All are checked like explicit calls, in every constrained kind (implicit-contexts 75). Enumerating an owned collection calls nothing on its elements. Pure kinds and Lifetime refuse culture-dependent primitive formatting and numeric concatenation; `char`, `bool`, enums and checked Values retain their admitted formatting. Their integral text uses explicit `value.ToString(CultureInfo.InvariantCulture)` (CHECKS MEGA012, invariant-text159). Entry gains the inert invariant getter and retains its broader primitive startup profile; Mechanism retains its external-technology profile, so neither has the preceding blanket formatting-refusal guarantee. Protocol/State remain unchanged under MEGA016; no forwarding component is required absent an actual need.

**Observations:** a pure body, a Protocol or a State may read the fields and auto-implemented getters of a Required observation (a Protocol or State only of its own unit's). Explicit getters, constructors and operators of observations run user code and stay refused.

## Owed bodies

A production member whose **whole** body is `throw new System.NotImplementedException()` is owed. The exception type is resolved in the framework corlib, the expression has no arguments, and both block and expression bodies count. Every owed production body emits one `OWED001` Info fact (`owed=<member>|kind=<kind>|scope=Production|file=<file>`), which `build.ps1` counts in `owed.json`'s unchanged `Count`/`ByKind`/`Facts`.

Owed means not implemented and not passing. A message argument, a nested or conditional throw, a same-named local type, field initializers and constructor initializers are ordinary code and are checked as such for a production member.

A declared `[Fact]`/`[Theory]` test method (BoundaryGuard's own resolved `IsTestMethod` identity) whose whole body is the same corlib sentinel, bare or with its one prescribed string message argument resolved to the exact `NotImplementedException(string)` constructor overload (`NotImplementedException("owed: …")`; no message-text parsing), emits the same `OWED001` fact with `kind=TestFact|scope=Test`, counted separately in `owed.json`'s `TestCount`/`TestFacts`. It is an owed assertion, never an owed production body; selecting it still fails. A private helper, substitute or any non-`[Fact]`/`[Theory]` method that throws the same way, and a same-named lookalike exception type, emit no fact. Every emitted fact has exactly one of these two scopes; `build.ps1` fails the build on any other value.

## Test markers

| Arrangement (folder) | Assertion markers | Helpers |
|---|---|---|
| unit `VerificationClaims/<area>/<box>/<unit>/` and `SharedPrimitives/<x>/` | `Assertion.Unit`, `Assertion.Tool` | `Arrangement.Setup`, `Arrangement.Substitute`, `Arrangement.TestData` |
| box `VerificationClaims/<area>/<box>/` | `Assertion.Box`, `Assertion.Pair`, `Assertion.Tool` | same |
| `CooperationGuarantees/` | `Assertion.Cooperation`, `Assertion.Tool` | same |
| `ProductGoals/` | `Assertion.Product`, `Assertion.Tool` | same |
| `ProviderAssumptions/<provider>/` | `Assertion.Assumption`, `Assertion.Tool` | same |
| `TestFacilities/<facility>/` | `Assertion.Tool` | same |

`Assertion.Pair___<ProviderBox>` names the provider box of one used edge, and `build.ps1` validates that edge from the EDGE001 facts. Test methods live only in assertion files. Another test assembly may reuse an `Arrangement.Setup` export, never an assertion class (MEGA010).

## Private State representation

A State may use its own private nested helpers only within the common lexical State owner, through entirely private nested ancestry. Another top-level State or a nonprivate helper is not the same owner. Every helper body remains checked as State; a hidden native call is refused. Index-based List.RemoveAt is admitted for opaque elements because it does not dispatch element equality; List.Remove/Contains remain subject to the pure compared-element rule. This is the checked language for private representation; it adds no responsibility level or public contract.

## Source comments: specification and rationale

One rule covers every authored C# source: production, tests, TestFacilities and the guard's own sources in `ArchitectureChecks/`. The guard's sources are tooling outside the two governed code roots: the comment rule applies to them, the file-role grammar does not. TestFacilities' executable code is retained independently of comment formatting. A TestData specimen's content is test input, not commentary, but its own descriptive comments follow this rule. Build scripts, project files, legal notices and generated output are separate.

- **Two families.** Repeat `//◆` for Governs and `//◇` for Explains on every line. Explains creates no product promise. Keep whole-line comments within 120 source columns. Bare, block, documentation and trailing comments are refused. Placement attaches a block to its subject. Its explicit role states the job.
  - `◆ Scope` — Covers, optional Excludes. Bound the declared responsibility or the reach of a test.
  - `◆ Precondition` — Requires, optional By. State what must hold before proceeding and, when needed, name the responsible party or check.
  - `◆ Duty` — optional When, then Actor and Do. State the required act and who performs it.
  - `◆ Invariant` — Holds, optional While. State the property that persists and when it applies.
  - `◆ BoundInference` — From, Warrants, optional LeavesOpen. Name the observation, value or answer in From. Warrants states only what From establishes about its own subject, including established negatives. Use LeavesOpen only for a plausible conclusion that From cannot settle. Give other sources their own block unless they warrant the same inference. A required act belongs in Duty.
  - `◇ JustifyNonobviousChoice` — Choice, Because. Name the choice and the benefit or trap that makes it worth explaining.
  - `◇ CiteReliedOnFact` — Source, Fact. Cite the scoped observation, measured result or constraint this decision depends on.
  - Use `//◆ Role:` and ordered field rows for multiple fields. Put three spaces after the symbol on field rows. With one field, put its value on the role line. Values and wraps start at column 19 from the first slash. Use one block per claim.
- **Header applicability.** Every authored Component (all six kinds), Wiring.Composition, Surface.Offered/Required, Assertion (all seven scopes), Arrangement.Setup/Substitute and C# tooling source in ArchitectureChecks starts with exactly these three comment lines before its first code or directive:

  ```csharp
  //◆ Scope: <one-line purpose>
  //◆ Best-known arts: <an established approach that actually applies>
  //◇ Minimal sufficiency: <the simpler alternative or unnecessary generalization omitted>
  ```

  Use one space after each header label. Blank lines do not permit an extra leading comment. Passive Value.Data and Arrangement.TestData use one purpose line; behavior belongs in the proper role rather than in an exempt data file. Generated/vendor sources, inert specimens, configuration and documentation do not receive engineering headers; descriptive comments in inert C# specimens retain the existing symbol grammar. Authored non-C# tooling follows equivalent concise meaning in its own syntax through review, without another parser.

  Each applicable file states its actual local engineering basis and minimality reason. A bare group reference or boilerplate conformity claim is insufficient; [Engineering basis and minimal sufficiency](BUILD-PLAYBOOK.md#engineering-basis-and-minimal-sufficiency) supplies common rationale rather than repeated tutorials. Never repeat the path, kind, type list or dependency inventory. A test header names its actual proof scope; an owed skeleton states intended design, never completed conformity. Existing member-level guarantees still have one canonical home and are not deleted merely because a header names a pattern.
- **Admission.** Every comment earns its place only if it is:
  - necessary: names, types, code and assertions do not already say it;
  - nonredundant: the fact has one home;
  - grounded: in an approved requirement, a contract, a platform fact or an identified defect;
  - local: it sits on the declaration it governs.

  Ask what plausible wrong edit or false inference an agent would make without it. If there is none, omit it.
- **Specification governs the body; it does not narrate it.**
  - A step that only narrates the current body is omitted when the code shows it.
  - A step that explains a nonobvious choice becomes a `◇`.
  - Current mechanism is never promoted into a requirement.
- **Approved guarantees are high-importance specification.**
  - An offered promise keeps `//◆ <PromiseKey> [REQ-...]` immediately before its role block on the same declaration. The stable key can differ from the method name.
  - Name the responsible actor for each caller duty. Keep the qualifications that limit the guarantee in its governing block.
  - These are not algorithm narration and are never cut to save lines.
- **One home per fact.** A consumer-visible obligation lives once, on its offered or required member. An internal invariant lives on its implementing member or class, and data meaning on its Data type. Elsewhere, name the home.
- **Size.** Keep the smallest useful block. Preserve all conditions, quantifiers, order, uncertainty and lifetime of an irreducible rule, and never trim a required fact to meet a count. A reason names the specific trap or evidence that justifies it.
- **Not in comments:**
  - obvious narration;
  - round, reviewer or rehearsal history;
  - implementation diaries or pass-count/status narration;
  - copied requirement prose (cite the REQ id);
  - DEBT/TODO backlogs;
  - agent workflow;
  - trailing comments.
- **Tests.**
  - Owed case groups sit as specification on their assertion class or member. They remain intent until real assertions exist, which then replace them.
  - An owed Fact fails when selected.
  - A `nameof` subject is compile-bound intent, not coverage.
  - A test comment does not restate production specification. The reason a case discriminates stays as `◇`.
  - Composition and proof limits are stated as `◆` where they bind. Neither a stated limit nor a recorded result makes an unexecuted test coverage.
- **Changes.**
  - An equivalent rewording or wrap is ordinary review.
  - Before removing a rationale, check its causal basis. Keep a real causal trap, dependency assumption or test discriminator. Record why any obsolete or redundant rationale can go.
  - Removing or moving a fact records its disposition in the ordinary review evidence: duplicate → named home, non-promise detail, or moved → destination.
  - A change to responsibility, exclusion, guarantee or test-oracle meaning needs design review before dependents rely on it.
  - A comment is never rewritten to excuse code.
  - A comment that a build script reads is an interface. Changing it is an interface migration bound to its consumer: the old and new block, the consumer, and equal extracted settings. It is not ordinary review.

MEGA017 checks the existing envelope in every authored C# source, the guard's own sources and TestData specimens included: the two marks, whole-line form, the 120-column width and, where a file's role requires a header, its line count with its Best-known arts and Minimal sufficiency fields. It does not check role names, field rows, the header's `Scope:` label or alignment; review verifies them. Review and discriminating tests establish meaning.

## Shared runtime and native profile

Production and VerificationClaims share the supported runtime-construction/discovery and native-declaration restrictions in CHECKS; the existing production T5 catalogue/effect rules still apply only to production. Real OS tests keep independent clocks/watchdogs. Native language/declaration/bridge forms have a production Mechanism or owned test Setup or native Facility owner; ordinary sequential marshalling data remains valid. Framework object-graph serializer families include derived types and overrides, classified from their resolved base/interface identities. Construction uses declared composition or explicit checked factories; known CLR implicit factories are closed-value only. No test marker is a runtime-discovery exemption. Compiler metadata tools remain outside both governed code roots. The evaluated analyzer input is exactly the reviewed guard; other generators/analyzers require explicit architecture adoption.

**Absence.** Missing, unknown and locally released are different facts. A successful observation of absence beneath a reachable parent may establish missing or free; a failed, denied or indeterminate query never does, and the owner keeps its truthful unavailable, corrupt, foreign or refused answer. A local release comes from the owner's ledger or a confirmed close, never from a filesystem probe, and never means that no other holder exists.

**Admission.** Every native submission is preceded by a check against the same original cut and cancellation; once either has ended, nothing further is submitted. An already admitted noncancellable storage call may finish late (A32, owner-accepted for storage only; it grants no process or other native API exception). Owned cleanup, such as closing an acquired handle or deleting the call's own temporary, still runs after the cut, and one final elapsed-first answer follows cleanup. A completed durable fact stays distinct from the public answer: it is reported as established, never as not done, and an Expired or Unavailable answer never carries permission. A lost or unknown reply never counts as proof of cleanup or commit.
