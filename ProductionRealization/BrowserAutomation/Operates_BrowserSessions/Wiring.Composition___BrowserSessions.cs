//◆ Construct browser lifecycle, native provider and bounded frame delivery.
//◆ Best-known arts: composition root; explicit capabilities.
//◇ Minimal sufficiency: one session owner and one frame stream need no outcome policy.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    //◆ Does not admit commands, decide outcomes or keep frames. Construction is inert.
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
