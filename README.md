# Mega: full development history (public mirror)

This repository is the whole development history of [gitcountry/Mega](https://github.com/gitcountry/Mega), not just its curated `master`.

`Mega`'s `master` shows 698 commits. Development produced 3,773. Every one of them is here, with its branch, its date and its message, so the real implementation and maintenance cost is visible: the lane branches, review rounds, reverts, fix-ups, abandoned attempts and the commits that were later amended or rebased away.

## What is here

- `refs/heads/*`: the 508 work branches (worker lanes, reviews, fix-ups, release candidates).
- `refs/archive/worktree-head/*`: the tips of detached worktrees.
- `refs/archive/rewritten/*`: commits later amended or rebased away, recovered from the reflog.
- `refs/archive/stash` and `refs/archive/l18-owned-trial-20261118`.
- `refs/tags/*`: including `provenance/raw-mega-530b0b6b`, the raw line behind the Nov 8 "lean" rewrite of `master`.

Fetch everything with `git clone --mirror https://github.com/gitcountry/Mega-history.git`. Branch listings in the web view show only `refs/heads`. The `refs/archive/*` refs need the mirror clone.

## What was withheld, and how

Mega is used to test a company's product. Some earlier test fixtures carried that company's internal names: test-fixture method names, login field ids and page element ids. Versions already published in `gitcountry/Mega` are left exactly as they are. Nothing that was never published adds to them: this mirror was cleaned with three rules, and each rule was applied to every commit that was not already published, with no exceptions.

1. **Files.** Fifteen paths ever held those names. Every version of those paths that a never-published commit introduces is replaced by a short stub naming the original blob id and size. That is 447 file entries in 183 commits, covering 221 distinct original blobs. See `withheld-versions.tsv`.
2. **Messages.** In five commit messages each such name became `[withheld]`. See `scrubbed-messages.tsv`.
3. **Identities.** Every author and committer email became the GitHub noreply address.

Commits already published in `gitcountry/Mega` are unchanged, with the same hashes. Commits that inherit a withheld file version have new hashes, as git requires: 1,344 of the 2,190 unpublished commits. `commit-map.tsv` maps each original hash to its mirror hash. The unedited history is held privately as a git bundle.

## Going forward

No more curation. Lane work reaches `master` as-is, with real merge commits.
