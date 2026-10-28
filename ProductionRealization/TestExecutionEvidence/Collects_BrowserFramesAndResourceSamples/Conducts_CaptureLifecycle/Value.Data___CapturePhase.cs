// ◆ Capture phase and start-step values read by CaptureLifecycle and held by CaptureStanding.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal enum CapturePhase { Idle, Starting, Started, Retiring, Retired, Owed }

    [Flags]
    internal enum CaptureStartSteps { None = 0, Begun = 1, Registered = 2, FramesStarted = 4, SeriesStarted = 8, SeriesClosed = 16 }
}
