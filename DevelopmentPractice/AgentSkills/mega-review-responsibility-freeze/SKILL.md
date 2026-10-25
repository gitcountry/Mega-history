---
name: mega-review-responsibility-freeze
description: Review a coherent Mega production-and-test freeze for architectural fit, untangled tests and honest evidence. Use at the assigned freeze or consequential contract/oracle change, not after every edit.
---

# Review a Mega responsibility freeze

Start at [the shared entry](../../START.md). Review the exact source and governing promises, not just the builder's summary. Save your own conclusion before opening another independent verdict; disclose an earlier read. This grants no implementation or merge authority.

## Core checklist

Scan all seven for changed code, tests and affected helpers; depth follows the change. No mandatory N/A entries or per-test form. CONVENTIONS, TEST-STANDARDS and BUILD-PLAYBOOK retain the detailed rules.

| Check | Question to settle |
|---|---|
| **Product and owner** | Is the assigned promise preserved under its proper owner, without invented capabilities, lost facts or silently reduced requirements? |
| **Names and component meaning** | Do path, names, component kind, header/Constraints and code agree? Comments have one necessary source home; no private-chat history or wording bent to excuse code. |
| **Boundaries and contracts** | Do calls, data and authority follow permitted contracts/directions, without helper/friend/reference bypasses? Are changed producers and consumers reconciled before reliance? |
| **Sufficient, lean design** | Does each part earn its place? No catch-all, scattered ownership, speculative framework or forwarding layer. Check race/uncertainty purpose before deleting apparently redundant work. |
| **Tests and oracles** | Are the named principal/scope real, expectations independent and important regressions retained? Do relevant healthy progress and plausible wrong behavior differ? Each refusal has an exactly-sufficient success twin, so an over-broad grant fails too. Challenge the riskiest claim with a wrong body you chose yourself; the author's mutants are not your verdict. A configured fake or always-refusing implementation proves insufficient; a red reproduction is not weakened to turn green. |
| **Test independence** | Are scenarios/substitutes local, shared mechanics neutral and mutable resources isolated? Setup/assertion failure must clean up independently; no test-order/global-state dependency or unnecessary suite blocking. |
| **Evidence and completion** | Do guarded source/artifact inputs, expected/executed/prior cases, console and owned cleanup support this claim? Preserve owed work/proof limits; counts, links or forced cleanup are insufficient. |

## Go deeper where the change can break a promise

- **State/authority/time/lifetime:** trace the changed fact/resource through origin, admission, durable acceptance, retry/recovery, consumer and owner-driven exit, including success without a later caller. Check relevant failed-versus-absent observations, lost/late replies, original cut before cancellation, closing admission, in-flight work and joins. Each elapsed/cancellation check after a blocking step (native call, wait, admission, read-back) needs a case that lapses exactly there.
- **Shared contract/representation/setup:** trace reached consumers' branches, resources and progress/exit. Would a private change unnecessarily break callers/tests? Challenge changed concurrency-sensitive setup with overlap or one instance failing while another progresses; unrelated edits need no repeat campaign.
- **Native/provider/cross-box/product claim:** use the appropriate real participants and establish the important fault/probe positively. Label simulation versus real-effects/Pair/shipping proof accurately. Check per-operation and cumulative size/allocation/write cost over the declared profile (a whole-record rewrite per commit is quadratic) and platform limits; paged I/O alone does not bound materialization.

## Verdict and upkeep

Return exact scope, actionable findings, source/receipts and material unproved obligations, including on a clean verdict. Due missing proof blocks acceptance; unrelated future work does not. Resume the same reviewer for narrow fixes; escalate changed promises/owners/permissions or repeated defect classes under the playbook. Routine review is not a compulsory Codex bottleneck.

Support consequential findings with source or a focused reproducer. Fix the owner; do not rename away the problem, weaken contracts, suppress guards or retry green. Keep unrelated work moving.

Evolve from demonstrated review misses: sharpen/merge first, add only an uncovered reusable question, and remove obsolete/duplicate guidance. Case history stays in work evidence. No new framework, analyzer or review round follows automatically.
