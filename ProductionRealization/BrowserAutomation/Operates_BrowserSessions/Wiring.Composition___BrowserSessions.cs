// ◆ Box Operates_BrowserSessions. Owns the execution's browser sessions: page lifecycle (creation, effects, loss
//   observation, retirement) and bounded screencast frame delivery. Hides CDP and the PuppeteerSharp SDK, page
//   lifetime and screencast ingress. Changes for provider behaviour or the REQ-023 vocabulary.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    // [Constraint] Does not admit commands, decide outcomes or keep frames. Construction is inert.
    public sealed class BrowserSessionsOptions
    {
        public BrowserSessionsOptions(BrowserLaunchTerms launch, TimeProvider time) { Launch = launch; Time = time; }
        public BrowserLaunchTerms Launch { get; }
        public TimeProvider Time { get; }
    }

    public sealed class BrowserSessionsOffer
    {
        public BrowserSessionsOffer(IBrowserSessions sessions, IBrowserEffects effects, IFrameStreamControl frames, IBrowserRetirement retirement) { Sessions = sessions; Effects = effects; Frames = frames; Retirement = retirement; }
        public IBrowserSessions Sessions { get; }
        public IBrowserEffects Effects { get; }
        public IFrameStreamControl Frames { get; }
        public IBrowserRetirement Retirement { get; }
    }

    public static class BrowserSessionsBox
    {
        public static BrowserSessionsOffer Create(BrowserSessionsOptions options, IOwnedProcessControl processes, IHostObservation observation, IEffectAuthorization effects)
        {
            TimeProvider time = options.Time;
            Delivers_ScreencastFrames.UnitFactory.Create(time, out Delivers_ScreencastFrames.IFrameIngress ingress, out Delivers_ScreencastFrames.IFrameSubscription subscription, out IFrameStreamControl frames);
            Conducts_PageLifecycle.UnitFactory.Create(processes, observation, ingress, subscription, effects, options.Launch, time, out IBrowserSessions sessions, out IBrowserEffects browserEffects, out IBrowserRetirement retirement);
            return new BrowserSessionsOffer(sessions, browserEffects, frames, retirement);
        }
    }
}
