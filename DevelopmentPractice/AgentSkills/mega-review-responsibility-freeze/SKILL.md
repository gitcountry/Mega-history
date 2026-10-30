---
name: mega-review-responsibility-freeze
description: Review a coherent Mega production-and-test freeze for architectural fit, untangled tests and honest evidence. Use at the assigned freeze or consequential contract/oracle change, not after every edit.
---

# Review a Mega responsibility freeze

Start at [the shared entry](../../START.md). Review the exact source and governing promises, not just the builder's summary. Save your own conclusion before opening another independent verdict; disclose an earlier read. This grants no implementation or merge authority.

## Core checklist

Scan all seven for changed code, tests, helpers and newly reached code; depth follows risk. When a new producer or consumer reaches an existing seam, the unchanged other side's handling of its values is in scope: trace it or label the join unproved. No mandatory N/A entries or per-test form. CONVENTIONS, TEST-STANDARDS and BUILD-PLAYBOOK retain the detailed rules.

| Check | Question to settle |
|---|---|
| **Product and owner** | Is the assigned promise preserved under its proper owner, including omitted/not-set values, overrides/resets and limits, without invented capabilities, lost facts or silently reduced requirements? The contracts themselves must satisfy PRODUCT. |
| **Names and component meaning** | Do path, names, component kind, header/specification and code agree? Trace consequential caller → operation → target against the body, its proper owner and placement, its effects, knowledge and lifetime, and the real assertions' scope, including outcome values and private helpers; report concrete misses only. Comments have one necessary source home; no private-chat history or wording bent to excuse code. |
| **Boundaries and contracts** | Do calls, data and authority follow permitted contracts/directions without bypasses? Trace producer-declared values through a reached consumer: units, clock domains, provenance, unknown/absent facts and ordering must keep their meaning. Preserve declared encoding at file/stream seams; verify reopened non-ASCII identities, since byte hashes alone do not prove decoded meaning. Use the actual producer when implemented; otherwise label the declared-shape assumption and unproved join. Shared types alone are insufficient. |
| **Sufficient, lean design** | Does each part earn its place? No catch-all, scattered ownership, speculative framework or forwarding layer. Check race/uncertainty purpose before deleting apparently redundant work. |
| **Tests and oracles** | Does the actual composition match the named scope and retained regressions? Substitutes must honor the relevant producer shape, cut, failure and ownership contract. Refusals/bounds need healthy, exactly-permitted progress to the durable result and owner exit within the appropriate budget. An unused scripted reply, permanently owed subject or weakened red proves nothing. Does each test reach its claim, and do its assertions discriminate what its name says? |
| **Test independence** | Are scenarios/substitutes local, shared mechanics neutral and mutable resources isolated? Setup/assertion failure must clean up independently; no test-order/global-state dependency or unnecessary suite blocking. |
| **Evidence and completion** | Do guarded source/artifact inputs, expected/executed/prior cases, console and owned cleanup support this claim? Preserve owed work/proof limits; counts, links or forced cleanup are insufficient. |

## Go deeper where the change can break a promise

- **State/authority/time/lifetime:** trace the changed fact/resource through origin, admission, durable acceptance, retry/recovery, consumer and owner-driven exit, including success without a later caller. Separate operation, persistence and cleanup budgets by their actual purpose: after the original cut ends, who still owns obtained facts and unfinished work, and what can progress without replay? Check relevant failed-versus-absent observations, lost/late replies, original cut before cancellation, closing admission, in-flight work and actual joins. A request, acceptance, durable handoff and completed exit are different facts. At risk-bearing blocking/admission/read-back boundaries, place lapse or cancellation where it could change the outcome, using representative shared-path cases; disclose material unexercised boundaries. No case is required per identical check or loop iteration.
- **Shared contract/representation/setup:** trace reached consumers' branches, resources and progress/exit. Would a private change unnecessarily break callers/tests? Challenge changed concurrency-sensitive setup with overlap or one instance failing while another progresses; unrelated edits need no repeat campaign.
- **Native/provider/cross-box/product claim:** use the appropriate real participants and establish the important fault/probe positively. Label simulation versus real-effects/Pair/shipping proof accurately. Check per-operation and cumulative allocation/write costs under the declared profile; repeated whole-record copies can grow quadratically as records grow. Paged I/O alone does not bound materialization. Preserve actual platform limits. Attribute a loss or process exit from its established observation/identity; distinguish a cause from a later owned shutdown, and preserve unknown rather than inferring causality from timestamp order.

## Verdict and upkeep

In the existing review report, identify the exact reviewed commit/tree or source manifest, author and nonbuilder reviewer IDs, checklist path/hash, verdict and unproved obligations/joins. Record session/model when known; never guess or backfill historical checks. For significant behavior, give the producer-to-consumer trace and a reviewer-chosen challenge (an independently justified existing case may be reused). Verifying the author's controls alone is evidence verification, not that challenge. Report findings and the traces carrying the verdict, not a heading per check. Narrow follow-ups use the playbook's criteria; a new checklist hash alone does not invalidate an unchanged accepted review basis.

Return exact scope, actionable findings, source/receipts and material unproved obligations, including on a clean verdict. Due missing proof blocks acceptance; unrelated future work does not. Resume the same reviewer for narrow fixes; escalate changed promises/owners/permissions or repeated defect classes under the playbook. Routine review is not a compulsory Codex bottleneck.

Support consequential findings with source or a focused reproducer. Fix the owner; do not rename away the problem, weaken contracts, suppress guards or retry green. Keep unrelated work moving.

Evolve from demonstrated review misses: sharpen/merge first, add only an uncovered reusable question, and remove obsolete/duplicate guidance. Case history stays in work evidence. No new framework, analyzer or review round follows automatically.
