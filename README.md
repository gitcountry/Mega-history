# Mega

> Development implementation — published milestone A, November 2, 2026. Not release or laptop-ready acceptance.

Mega is a Windows browser automation and evidence system. It uses Playwright for browser control, per-execution Commands/Evidence streams, queued background videos and source-bound review. [PRODUCT.md](PRODUCT.md) defines the promised behavior.

## Current status

The first real shipping path is implemented: stock runner, private runtime host, Playwright browser operations, release and next-test admission. Two Product cases passed on this checkpoint (28.0 s and 28.7 s), including a real predecessor-unsettled refusal followed by healthy successor progress.

This is a development milestone. Background media, broader fault recovery, workload cost, Jenkins and laptop acceptance are not established by these two cases.

## Build, tests and engineering rules

Start with [DevelopmentPractice/START.md](DevelopmentPractice/START.md) and [the actual command route](DevelopmentPractice/COMMAND-ROUTE.md). Source roles and contracts govern ownership and dependency direction; applicable headers state purpose, established engineering and minimal sufficiency. Tests belong to their actual Unit, Box or join scope and must retain meaningful failure controls and owned cleanup. Compilation, executed behavior, whole-candidate acceptance and receiving checks are separate claims.

## Publication provenance

This milestone assembles the exact source checkpoint 6a174182b960fe8d550b4b6e7651fcb08ca4e1d2, with only this README updated to describe its actual status. Publication commits group real development checkpoints at publication time; they do not invent historical intermediate passes. Detailed authoring history, independent reviews, failed runs and source-bound local receipts are retained outside this publication history. The command route provides reproduction instructions; the local results above are not claimed as GitHub CI results.

The original seed and earlier published history are preserved. Main publication is authorized; release acceptance remains open.