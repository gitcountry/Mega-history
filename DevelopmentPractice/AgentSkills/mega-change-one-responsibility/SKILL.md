---
name: mega-change-one-responsibility
description: Implement or revise an assigned Mega responsibility with owner-local tests and bound build evidence. Use for an authorized Mega code or regression change; it grants no implementation start or adoption.
---

# Change one Mega responsibility

Start at [the shared entry](../../START.md). The assignment supplies the writable root and change; this skill grants neither scope nor production permission.

Read the owning offered/required contracts, guarantees and component exclusions before choosing the implementation. Use the actual project references and source declarations as the structural truth. `links.json`/`edges.json` are generated navigation, not coverage. Read the linked conventions when placing a new file or changing access.

Put the change under the responsibility that owns the invariant, not whichever caller already has the needed data. Carry a promised fact through its actual durable consumers, and give resources an owner-driven exit after successful returns as well as failed setup; do not assume another call or Dispose will arrive. A private helper may simplify that owner; don't invent another responsibility layer, generic transaction framework or forwarding interface to make a file look small. If a required change crosses an offered boundary or changes a promise, describe that design delta before hiding it in a caller or fixture. Reuse cases/knowledge that fit; replace private wiring that imposes friction.

Production files use `<Marker>___<ConcreteConcept>.cs`; test files use the distinct assertion/arrangement markers. Keep full domain/box/unit context in their placement. An own-unit test may access its unit's internals through the one generated friend. Box/Pair/Cooperation/Product claims go through offered surfaces; adding a reference or a friend to reach another unit is not a test fix. Neutral clocks, owned roots and process cleanup may be shared as TestFacilities; scripted product behavior and assertions remain with their owner. Share fresh mechanics, never mutable test state or test-to-test dependencies.

When a change adds or alters a function, field, outcome value, helper or test name, apply CONVENTIONS `Member names`: check the name against the intended contract, the actual behaviour and the proper owner, and resolve a mismatch without blessing a wrong body.

Write a discriminating observable assertion before its new body, including the needed healthy progression. Use controlled readings and test-owned rendezvous for logical timing/interleavings; real processes/files/providers for native claims. A refused/Unknown answer alone can conceal a permanently stalled implementation. Keep local watchdogs separate from the product's deadline. Where a relevant past defect exists, use its causal condition, not its obsolete fixture or private serialization layout.

When a result or state variant changes, trace every reached consumer's branch, retained resource and progress or exit course, in production and tests. Use actual producer values at the seam; a convenient fixture default or a substitute that ignores a cut can hide the promised failure. If the producer is not implemented, record the assumed input shape, including omitted/not-set values, in the freeze and leave the join unproved. Keep operation work separate from the owned recording/cleanup that remains after its budget ends, without restarting an effect. Predict a private change's footprint, make it in isolated work and inspect that only its owner/own tests change while public assertions remain intact.

Use [the observed command route](../../COMMAND-ROUTE.md). Build a fresh output through `Invoke-VerifiedBuild.ps1`, then run the affected assembly scope through `Invoke-Acceptance.ps1`. Inspect its actual receipt, selected/executed identities and cleanup, not just the child exit or console word PASS. A changed source with an old mtime still requires rebuild. Derive affected tests from actual source/contracts/references plus the change's semantics; a removed assertion is reviewed against the prior receipt. Reached owed work, skipped/partial runs and forced cleanup are failures. For a seeded fault, verify the intended changed bytes reached the compiler provenance; a rejected compilation is not a behavioral kill.

Keep one writer to a source/build scope. Independent owned roots/processes can overlap; don't serialize unrelated edits behind a heavy run or assume spare credits make more concurrent runs faster. Measure verified wall time and actual overlap before making a throughput claim.

At a coherent production-plus-test freeze, use the existing playbook's independent review/second-eye events. Report changed owners/surfaces, exact build/test commands, receipt/hash, actual proof level and limitations. A private change doesn't need a new whole-architecture ceremony; a changed foundation does not inherit its old acceptance. If the guard rejects an ordinary legitimate representation, capture a minimal positive/negative case and propose a narrow guard amendment separately—don't distort the code or suppress the check.
