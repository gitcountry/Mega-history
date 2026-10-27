# Mega

Mega is a Windows browser automation and evidence system for supported Chrome test instructions. [PRODUCT.md](PRODUCT.md) is the approved behavior.

**Current state: accepted local implementation baseline, 131 guarded projects.** The repository
builds 131 projects through the reproducible guarded route in `BuildVerification/`, against pinned
Windows prerequisites (SDK 10.0.302, .NET Framework 4.7.2, Windows 10/Server 2016 or later); this
accepted candidate carries no production `NotImplemented` stubs. A project building and a test
compiling are not the same as a test executing and passing: the original broad selection — 1924
distinct cases drawn from several partitions, not one combined execution — recorded 1922 passes
and 2 failures, and the corrected cases for those two have their own, separately and independently
reviewed accepted proof, scoped to those two cases — the original selection itself is not
relabelled green. Demonstrated so far, each only at its own disclosed scope: a real stock FitSharp test
runner against a real Chrome session; writer-handoff, before-bind retirement and stock test-child
environment controls; one full portable review case (still/video capture and export, decoder
courses, cleanup); and the shipping stage/verify/prove packaging mechanics. Not yet proved:
channel-loss and worker/encoder-loss product behavior, concurrent and shared-resource coverage
including a representative concurrent test runner, controlled GIGA measurement campaigns, and
company/laptop/CI (Jenkins) commissioning. [ORIGIN.md](ORIGIN.md) records what came from where and
what was deliberately left out.

Start at [DevelopmentPractice/START.md](DevelopmentPractice/START.md). The task in hand supplies the authorization, writable root and exact freeze; nothing in this repository starts implementation by itself.
