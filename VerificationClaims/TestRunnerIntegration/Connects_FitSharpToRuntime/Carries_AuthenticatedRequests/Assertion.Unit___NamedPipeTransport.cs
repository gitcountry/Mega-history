//◆ Scope: Checks real pipes, exact peer identity, credentials, framing, held work and Close.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public sealed class NamedPipeTransportUnitTest
    {
        private const string Credential = CredentialVectors.Credential;
        private const string Digest = CredentialVectors.Digest;
        private const string UpperCredential = CredentialVectors.UpperCredential;

        private static readonly TimeProvider Clock = TimeProvider.System;

        private static MonotonicCut Cut(double seconds)
        {
            return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(seconds));
        }

        private static string Endpoint()
        {
            return "mega-c5-" + Guid.NewGuid().ToString("N");
        }

        private static ProcessRef Identity(PipePeerRun child, long tickOffset = 0)
        {
            return new ProcessRef(child.Pid, new DateTimeOffset(child.StartTicks + tickOffset, TimeSpan.Zero), null);
        }

        private static ProcessRef Self()
        {
            long ticks;
            Assert.True(PipePeerChild.SelfStart(out ticks));
            return new ProcessRef(Process.GetCurrentProcess().Id, new DateTimeOffset(ticks, TimeSpan.Zero), null);
        }

        private static byte[] Pattern(int length)
        {
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++) bytes[i] = (byte)(i * 7 + 3);
            return bytes;
        }

        private static void RunChild(PipePeerRun child, Action<PipePeerRun> check)
        {
            Exception primary = null;
            try
            {
                child.AwaitReady();
                check(child);
            }
            catch (Exception error) { primary = error; }
            try { child.Dispose(); }
            catch (Exception cleanup)
            {
                if (primary != null) throw new AggregateException(primary, cleanup);
                throw;
            }
            if (primary != null)
            {
                Console.Error.WriteLine("retained peer diagnostics at " + child.Control);
                ExceptionDispatchInfo.Capture(primary).Throw();
            }
            child.RemoveControl();
        }

        //◆ Scope: Owns only the supplied system-clock transports; attempt every Close and keep the original error.
        private static void RunSystemTransports(Action check, params NamedPipeTransport[] transports)
        {
            Exception primary = null;
            try { check(); }
            catch (Exception failure) { primary = failure; }
            var failures = new List<Exception>();
            foreach (NamedPipeTransport transport in transports)
            {
                if (transport == null) continue;
                try
                {
                    TransportCloseStatus closed = transport.Close(Cut(10), CancellationToken.None);
                    if (closed != TransportCloseStatus.Closed)
                        throw new InvalidOperationException("case-owned transport cleanup answered " + closed);
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (primary != null && failures.Count == 0) ExceptionDispatchInfo.Capture(primary).Throw();
            if (primary != null) failures.Insert(0, primary);
            if (failures.Count != 0) throw new AggregateException("case-owned transport cleanup failed", failures);
        }

        [Fact]
        public void CaseAssertionAfterActualAccept_PreservesItsErrorAndReleasesTheEndpointForAnotherOwner()
        {
            string endpoint = Endpoint();
            var first = new NamedPipeTransport(Clock);
            var probe = new NamedPipeTransport(Clock);
            var primary = new InvalidOperationException("induced case assertion after a real listening pipe");
            RunSystemTransports(() =>
            {
                Exception observed = Assert.Throws<InvalidOperationException>(() => RunSystemTransports(() =>
                {
                    Assert.Equal(TransportStatus.Expired,
                        first.Accept(endpoint, Self(), Digest, Cut(0.3), CancellationToken.None).Status);
                    Assert.True(PipePeerChild.Listening(endpoint));
                    throw primary;
                }, first));
                Assert.Same(primary, observed);
                Assert.False(PipePeerChild.Listening(endpoint));
                Assert.Equal(TransportStatus.Expired,
                    probe.Accept(endpoint, Self(), Digest, Cut(0.3), CancellationToken.None).Status);
            }, first, probe);
        }

        private static TransportStatus RunWriter(NamedPipeTransport transport, byte[] frame, MonotonicCut cut,
            Action<Thread, CancellationTokenSource> check)
        {
            var cancellation = new CancellationTokenSource();
            TransportStatus answer = TransportStatus.Refused;
            Exception primary = null, caller = null;
            var writer = new Thread(() =>
            {
                try { answer = transport.Write(ImmutableArray.Create(frame), cut, cancellation.Token).Status; }
                catch (Exception error) { caller = error; }
            });
            writer.Start();
            try
            {
                check(writer, cancellation);
                Assert.True(writer.Join(ScriptedTransport.Watchdog));
            }
            catch (Exception error) { primary = error; }
            cancellation.Cancel();
            if (!writer.Join(ScriptedTransport.Watchdog))
                caller = new InvalidOperationException("the native writer did not join after cancellation");
            else cancellation.Dispose();
            if (primary != null && caller != null) throw new AggregateException(primary, caller);
            if (caller != null) ExceptionDispatchInfo.Capture(caller).Throw();
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
            return answer;
        }

        [Fact]
        public void PeerSetup_JoinsTheOwnedChildAfterMalformedReadiness_AndPreservesTheFailure()
        {
            var child = new PipePeerRun("host", Endpoint(), Credential, "malformedready");
            Assert.Throws<FormatException>(() => RunChild(child,
                ready => throw new InvalidOperationException("malformed readiness reached the case")));
            Assert.True(child.Complete().CleanupConfirmed);
            child.RemoveControl();
        }

        private static void Echoes(NamedPipeTransport transport, byte[] frame)
        {
            Assert.Equal(TransportStatus.Done, transport.Write(ImmutableArray.Create(frame), Cut(10), CancellationToken.None).Status);
            TransportRead read = transport.Read(4 * 1024 * 1024, Cut(10), CancellationToken.None);
            Assert.Equal(TransportStatus.Done, read.Status);
            Assert.Equal(frame, read.Frame);
        }

        [Fact]
        public void Accept_AnswersDoneForTheExactPeerAndMatchingCredential_AndFramesCrossBothWaysUnchanged()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "echo"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                TransportOutcome accepted = transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None);
                Assert.Equal(TransportStatus.Done, accepted.Status);
                Assert.Equal(child.Pid, accepted.PeerPid);
                Assert.Equal("ack 1", child.Await("ack"));
                Echoes(transport, new byte[] { 1, 2, 3 });
                Echoes(transport, new byte[0]);
                Echoes(transport, Pattern(150000));
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                Assert.Equal("ended", child.Await("ended"));
                Assert.Equal(TransportStatus.Disconnected, transport.Read(16, Cut(1), CancellationToken.None).Status);
                child.Complete();
            });
        }

        [Fact]
        public void Accept_AnswersRefused_ForTheCredentialsUppercaseForm_AndReleasesTheEndpoint()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, UpperCredential, "silent"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                NamedPipeTransport again = null;
                child.Release = () => { RunSystemTransports(() => { }, transport, again); return TransportCloseStatus.Closed; };
                Assert.Equal(TransportStatus.Refused, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                Assert.Equal("ack 0", child.Await("ack"));
                Assert.Equal(TransportStatus.Disconnected, transport.Read(16, Cut(1), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Disconnected, transport.Write(ImmutableArray.Create<byte>(1), Cut(1), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                again = new NamedPipeTransport(Clock);
                Assert.Equal(TransportStatus.Expired, again.Accept(endpoint, Identity(child), Digest, Cut(0.3), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, again.Close(Cut(10), CancellationToken.None));
                child.Complete();
            });
        }

        [Fact]
        public void Accept_AnswersRefused_WhenThePeersStartTimeDiffersFromTheExpectedPeer()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "silent"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Refused, transport.Accept(endpoint, Identity(child, 1), Digest, Cut(30), CancellationToken.None).Status);
                Assert.Equal("ack 0", child.Await("ack"));
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                child.Complete();
            });
        }

        [Fact]
        public void Accept_AnswersRefused_WhenAnotherProcessConnectsThanTheExpectedPeer()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "silent"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Refused, transport.Accept(endpoint, Self(), Digest, Cut(30), CancellationToken.None).Status);
                Assert.Equal("ack 0", child.Await("ack"));
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                child.Complete();
            });
        }

        [Fact]
        public void Accept_AnswersDisconnected_WhenThePeerLeavesBeforeItsCredential_AndCloseReleasesTheEndpoint()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "vanish"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                NamedPipeTransport again = null;
                child.Release = () => { RunSystemTransports(() => { }, transport, again); return TransportCloseStatus.Closed; };
                Assert.Equal(TransportStatus.Disconnected, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                again = new NamedPipeTransport(Clock);
                Assert.Equal(TransportStatus.Expired, again.Accept(endpoint, Identity(child), Digest, Cut(0.3), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, again.Close(Cut(10), CancellationToken.None));
                child.Complete();
            });
        }

        [Fact]
        public void Accept_AnswersExpiredWithoutAPeer_HoldsTheOnlyInstanceUntilClose_AndAcceptsOnce()
        {
            string endpoint = Endpoint();
            var first = new NamedPipeTransport(Clock);
            var second = new NamedPipeTransport(Clock);
            var third = new NamedPipeTransport(Clock);
            RunSystemTransports(() =>
            {
                Assert.Equal(TransportStatus.Expired, first.Accept(endpoint, Self(), Digest, Cut(0.3), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Disconnected, first.Accept(endpoint, Self(), Digest, Cut(0.3), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Disconnected, second.Accept(endpoint, Self(), Digest, Cut(0.3), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, first.Close(Cut(10), CancellationToken.None));
                Assert.Equal(TransportStatus.Expired, third.Accept(endpoint, Self(), Digest, Cut(0.3), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, third.Close(Cut(10), CancellationToken.None));
                Assert.Equal(TransportCloseStatus.Closed, second.Close(Cut(10), CancellationToken.None));
            }, first, second, third);
        }

        [Fact]
        public void Accept_RefusesAMalformedDigest_WithoutHoldingThePipeName()
        {
            string endpoint = Endpoint();
            var transport = new NamedPipeTransport(Clock);
            var probe = new NamedPipeTransport(Clock);
            RunSystemTransports(() =>
            {
                Assert.Equal(TransportStatus.Refused, transport.Accept(endpoint, Self(), Digest.ToUpperInvariant(), Cut(1), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Expired, probe.Accept(endpoint, Self(), Digest, Cut(0.3), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                Assert.Equal(TransportCloseStatus.Closed, probe.Close(Cut(10), CancellationToken.None));
            }, transport, probe);
        }

        [Fact]
        public void Connect_AnswersDoneForTheExactHost_PresentsTheCredential_AndFramesCrossBothWaysUnchanged()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("host", endpoint, Credential, "echo"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                TransportOutcome connected = transport.Connect(endpoint, Identity(child), Credential, Cut(30), CancellationToken.None);
                Assert.Equal(TransportStatus.Done, connected.Status);
                Assert.Equal(child.Pid, connected.PeerPid);
                Assert.Equal("credential " + Credential, child.Await("credential"));
                Echoes(transport, new byte[] { 9, 8, 7 });
                Echoes(transport, Pattern(100000));
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                Assert.Equal("ended", child.Await("ended"));
                child.Complete();
            });
        }

        [Fact]
        public void Connect_AnswersRefusedWithoutSendingTheCredential_WhenTheHostIdentityDiffers()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("host", endpoint, Credential, "echo"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Refused, transport.Connect(endpoint, Identity(child, 1), Credential, Cut(30), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                Assert.Equal("credential none", child.Await("credential"));
                child.Complete();
            });
        }

        [Fact]
        public void Connect_AnswersRefused_WhenTheHostRefusesTheCredential()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("host", endpoint, UpperCredential, "echo"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Refused, transport.Connect(endpoint, Identity(child), Credential, Cut(30), CancellationToken.None).Status);
                Assert.Equal("credential " + Credential, child.Await("credential"));
                Assert.Equal(TransportStatus.Disconnected, transport.Read(16, Cut(1), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                child.Complete();
            });
        }

        [Fact]
        public void Connect_AnswersExpired_WhenTheLiveExpectedPeerHasNoEndpoint()
        {
            var transport = new NamedPipeTransport(Clock);
            RunSystemTransports(() =>
            {
                Assert.Equal(TransportStatus.Expired, transport.Connect(Endpoint(), Self(), Credential, Cut(0.3), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
            }, transport);
        }

        [Fact]
        public void Connect_AnswersDisconnected_WhenTheExpectedExitedPeerObjectIsStillHeld()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("host", endpoint, Credential, "delayhost"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                using (Process held = Process.GetProcessById(child.Pid))
                {
                    Assert.Equal(child.StartTicks, held.StartTime.ToUniversalTime().Ticks);
                    Assert.NotEqual(IntPtr.Zero, held.Handle);
                    Assert.False(PipePeerChild.Listening(endpoint));
                    child.Kill();
                    Assert.True(held.WaitForExit(0));
                    Assert.Equal(TransportStatus.Disconnected, transport.Connect(endpoint,
                        Identity(child), Credential, Cut(0.3), CancellationToken.None).Status);
                    Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                    child.Complete();
                }
            });
        }

        [Fact]
        public void Connect_AnswersDisconnected_AfterTheExitedExpectedPeerHasBeenJoined()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("host", endpoint, Credential, "delayhost"), child =>
            {
                ProcessRef expected = Identity(child);
                Assert.False(PipePeerChild.Listening(endpoint));
                child.Kill();
                child.Complete();
                var transport = new NamedPipeTransport(Clock);
                RunSystemTransports(() => Assert.Equal(TransportStatus.Disconnected,
                    transport.Connect(endpoint, expected, Credential, Cut(0.3), CancellationToken.None).Status),
                    transport);
            });
        }

        [Fact]
        public void Connect_AnswersDisconnected_WhenOnlyAnotherBirthIsAliveAtTheExpectedPid()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("host", endpoint, Credential, "delayhost"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () =>
                {
                    try { return transport.Close(Cut(10), CancellationToken.None); }
                    finally { child.Kill(); }
                };
                Assert.False(PipePeerChild.Listening(endpoint));
                Assert.Equal(TransportStatus.Disconnected, transport.Connect(endpoint,
                    Identity(child, 1), Credential, Cut(0.3), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                child.Complete();
            });
        }

        [Fact]
        public void Read_ResumesAHeldPartialFrameAfterExpired_LosingNoByte()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "split"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Done, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                Assert.Equal("half", child.Await("half"));
                Assert.Equal(TransportStatus.Expired, transport.Read(64, Cut(0.3), CancellationToken.None).Status);
                child.Order("rest");
                TransportRead whole = transport.Read(64, Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Done, whole.Status);
                Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, whole.Frame);
                Echoes(transport, new byte[] { 42 });
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                child.Complete();
            });
        }

        [Fact]
        public void Read_AnswersOverBoundForAFrameBeyondTheBound_AndEndsAdmission()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "oversize"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Done, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.OverBound, transport.Read(99999, Cut(10), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Disconnected, transport.Read(200000, Cut(1), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Disconnected, transport.Write(ImmutableArray.Create<byte>(1), Cut(1), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                child.Complete();
            });
        }

        [Fact]
        public void Read_AnswersDisconnectedBeforeItsCut_WhenThePeerProcessIsKilled()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "echo"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Done, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                Echoes(transport, new byte[] { 5 });
                child.Kill();
                Stopwatch took = Stopwatch.StartNew();
                Assert.Equal(TransportStatus.Disconnected, transport.Read(16, Cut(20), CancellationToken.None).Status);
                Assert.True(took.Elapsed < TimeSpan.FromSeconds(15));
                Assert.Equal(TransportStatus.Disconnected, transport.Write(ImmutableArray.Create<byte>(1), Cut(1), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                child.Complete();
            });
        }

        [Fact]
        public void Write_AnswersExpiredWhileThePeerReadsNothing_AndCloseEndsTheHeldWrite()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "silent"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Done, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Expired, transport.Write(ImmutableArray.Create(Pattern(1024 * 1024)), Cut(0.5), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Expired, transport.Write(ImmutableArray.Create<byte>(1), Cut(0.3), CancellationToken.None).Status);
                Stopwatch took = Stopwatch.StartNew();
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                Assert.True(took.Elapsed < TimeSpan.FromSeconds(10));
                Assert.Equal(TransportStatus.Disconnected, transport.Write(ImmutableArray.Create<byte>(1), Cut(1), CancellationToken.None).Status);
                child.Complete();
            });
        }

        [Fact]
        public void Write_DeliversBothFramesWholeAndInOrder_AfterTheFirstWriteWasHeld()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "lazyecho"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Done, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                byte[] first = Pattern(1024 * 1024);
                byte[] second = new byte[70001];
                for (int i = 0; i < second.Length; i++) second[i] = (byte)(i * 13 + 5);
                Assert.Equal(TransportStatus.Expired, transport.Write(ImmutableArray.Create(first), Cut(0.5), CancellationToken.None).Status);
                TransportStatus secondWrite = RunWriter(transport, second, Cut(20), (writer, cancellation) =>
                {
                    child.Order("read");
                    TransportRead echoedFirst = transport.Read(4 * 1024 * 1024, Cut(20), CancellationToken.None);
                    Assert.Equal(TransportStatus.Done, echoedFirst.Status);
                    Assert.Equal(first, echoedFirst.Frame);
                    TransportRead echoedSecond = transport.Read(4 * 1024 * 1024, Cut(20), CancellationToken.None);
                    Assert.Equal(TransportStatus.Done, echoedSecond.Status);
                    Assert.Equal(second, echoedSecond.Frame);
                });
                Assert.Equal(TransportStatus.Done, secondWrite);
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                Assert.Equal("ended", child.Await("ended"));
                child.Complete();
            });
        }

        [Fact]
        public void Write_ThatExpiresBehindAHeldWrite_IsNeverSubmitted()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "lazyecho"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Done, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                byte[] first = Pattern(1024 * 1024);
                Assert.Equal(TransportStatus.Expired, transport.Write(ImmutableArray.Create(first), Cut(0.5), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Expired, transport.Write(ImmutableArray.Create<byte>(7, 7, 7), Cut(0.3), CancellationToken.None).Status);
                child.Order("read");
                TransportRead echoedFirst = transport.Read(4 * 1024 * 1024, Cut(20), CancellationToken.None);
                Assert.Equal(TransportStatus.Done, echoedFirst.Status);
                Assert.Equal(first, echoedFirst.Frame);
                Echoes(transport, new byte[] { 9 });
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                child.Complete();
            });
        }

        [Fact]
        public void Close_Alone_RetiresAHeldReadAndAHeldWrite_EndsThePipeForThePeer_AndFreesTheEndpoint()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "lazydrain"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                NamedPipeTransport again = null;
                child.Release = () => { RunSystemTransports(() => { }, transport, again); return TransportCloseStatus.Closed; };
                Assert.Equal(TransportStatus.Done, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Expired, transport.Write(ImmutableArray.Create(Pattern(1024 * 1024)), Cut(0.5), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Expired, transport.Read(16, Cut(0.3), CancellationToken.None).Status);
                Stopwatch took = Stopwatch.StartNew();
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                Assert.True(took.Elapsed < TimeSpan.FromSeconds(10));
                child.Order("read");
                Assert.Equal("ended", child.Await("ended"));
                again = new NamedPipeTransport(Clock);
                Assert.Equal(TransportStatus.Expired, again.Accept(endpoint, Identity(child), Digest, Cut(0.3), CancellationToken.None).Status);
                Assert.Equal(TransportCloseStatus.Closed, again.Close(Cut(10), CancellationToken.None));
                child.Complete();
            });
        }

        [Fact]
        public void Write_HeldPastItsCut_CompletesLateWithNoCallerWaiting_AndTheNextWriteAndCloseProceed()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "lazydrain"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Done, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Expired, transport.Write(ImmutableArray.Create(Pattern(1024 * 1024)), Cut(0.5), CancellationToken.None).Status);
                child.Order("read");
                Assert.Equal("got 1048576", child.Await("got1"));
                Assert.Equal(TransportStatus.Done, transport.Write(ImmutableArray.Create<byte>(5, 6), Cut(0.2), CancellationToken.None).Status);
                Assert.Equal("got 2", child.Await("got2"));
                Stopwatch took = Stopwatch.StartNew();
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                Assert.True(took.Elapsed < TimeSpan.FromSeconds(10));
                Assert.Equal("ended", child.Await("ended"));
                Assert.False(child.Published("got3"));
                child.Complete();
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the caller in timer installation, then use Closed to witness native callback retirement
        //◇               before allowing it to observe completion. Advance only the late arm's original cut.
        //◇   Because:    Completed publishes its result before dropping native custody, and Closed joins that custody.
        //◇               Peer consumption alone would not establish callback publication. The timely arm calibrates
        //◇               the same drain/Close course without a spent cut. A third arm withdraws only after completion
        //◇               under a live cut; that late withdrawal must not replace the published outcome.
        [Fact]
        public void Write_AnswersExpiredAfterLateNativeCompletion_WhileATimelyCompletionStillAnswersDone()
        {
            foreach (var observation in new[] { (Elapsed: false, Withdrawn: false), (Elapsed: true, Withdrawn: false), (Elapsed: false, Withdrawn: true) })
            {
                var clock = new HeldWaitTimerClock();
                Thread caller = null;
                Exception primary = null;
                try
                {
                    string endpoint = Endpoint();
                    RunChild(new PipePeerRun("fixture", endpoint, Credential, "lazydrain"), child =>
                    {
                        var transport = new NamedPipeTransport(clock);
                        child.Release = () =>
                        {
                            using (var watchdog = new CancellationTokenSource(ScriptedTransport.Watchdog))
                                return transport.Close(new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30)), watchdog.Token);
                        };
                        using (var watchdog = new CancellationTokenSource(ScriptedTransport.Watchdog))
                            Assert.Equal(TransportStatus.Done, transport.Accept(endpoint, Identity(child), Digest,
                                new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30)), watchdog.Token).Status);
                        byte[] frame = Pattern(1024 * 1024);
                        var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
                        clock.HoldNextTimer();
                        TransportStatus answer = RunWriter(transport, frame, cut, (writer, cancellation) =>
                        {
                            caller = writer;
                            try
                            {
                                Assert.True(clock.Installing.Wait(ScriptedTransport.Watchdog));
                                Assert.True(writer.IsAlive);
                                if (observation.Elapsed) clock.Advance(cut.Bound);
                                child.Order("read");
                                Assert.Equal("got " + frame.Length, child.Await("got1"));
                                using (var watchdog = new CancellationTokenSource(ScriptedTransport.Watchdog))
                                    Assert.Equal(TransportCloseStatus.Closed, transport.Close(
                                        new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30)), watchdog.Token));
                                Assert.Equal(TransportCloseStatus.Closed, transport.Close(
                                    new MonotonicCut(clock.GetTimestamp(), TimeSpan.Zero), CancellationToken.None));
                                Assert.True(writer.IsAlive);
                                if (observation.Withdrawn) cancellation.Cancel();
                            }
                            finally { clock.Resume.Set(); }
                        });
                        Assert.Equal(observation.Elapsed ? TransportStatus.Expired : TransportStatus.Done, answer);
                        Assert.Equal("ended", child.Await("ended"));
                        child.Complete();
                    });
                }
                catch (Exception error) { primary = error; }
                clock.Resume.Set();
                Exception cleanup = null;
                if (caller != null && !caller.Join(ScriptedTransport.Watchdog))
                    cleanup = new InvalidOperationException("the completion-cut caller did not retire");
                else
                {
                    clock.Installing.Dispose();
                    clock.Resume.Dispose();
                }
                if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
                if (cleanup != null) ExceptionDispatchInfo.Capture(cleanup).Throw();
                if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
            }
        }

        private sealed class HeldWaitTimerClock : Microsoft.Extensions.Time.Testing.FakeTimeProvider
        {
            private int _holdNext;
            internal readonly ManualResetEventSlim Installing = new ManualResetEventSlim(false);
            internal readonly ManualResetEventSlim Resume = new ManualResetEventSlim(false);

            internal void HoldNextTimer() { Interlocked.Exchange(ref _holdNext, 1); }

            public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
            {
                ITimer timer = base.CreateTimer(callback, state, dueTime, period);
                if (Interlocked.Exchange(ref _holdNext, 0) == 0) return timer;
                Installing.Set();
                if (Resume.Wait(ScriptedTransport.Watchdog)) return timer;
                timer.Dispose();
                throw new TimeoutException("the native-wait timer installer was not released");
            }
        }

        [Fact]
        public void Write_AfterTheExactPeerDied_AnswersDisconnected_AndCloseConfirmsNothingRemainsActing()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "silent"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Done, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                Assert.False(transport.TryReadPeerExit(out _));
                child.Kill();
                Assert.True(transport.TryReadPeerExit(out DateTimeOffset? exit));
                Assert.NotNull(exit);
                Assert.Equal(TransportStatus.Disconnected, transport.Write(ImmutableArray.Create<byte>(1, 2, 3), Cut(5), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Disconnected, transport.Write(ImmutableArray.Create<byte>(4), Cut(1), CancellationToken.None).Status);
                Stopwatch took = Stopwatch.StartNew();
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(2), CancellationToken.None));
                Assert.True(took.Elapsed < TimeSpan.FromSeconds(2));
                Assert.False(transport.TryReadPeerExit(out _));
                child.Complete();
            });
        }

        [Fact]
        public void Close_AnswersActingWhileAConnectSetupStillActs_ThenClosedOnceThatSetupEndsByItself()
        {
            var clock = new TimerSignallingClock();
            var transport = new NamedPipeTransport(clock);
            string endpoint = Endpoint();
            TransportStatus connected = TransportStatus.Done;
            Exception caller = null;
            var connector = new Thread(() =>
            {
                try { connected = transport.Connect(endpoint, Self(), Credential, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None).Status; }
                catch (Exception failure) { caller = failure; }
            }) { IsBackground = true };
            connector.Start();
            var failures = new List<Exception>();
            using (var cancelled = new CancellationTokenSource())
            {
                cancelled.Cancel();
                try
                {
                    Assert.True(clock.TimerArmed.Wait(TimeSpan.FromSeconds(10)));
                    Assert.Equal(TransportCloseStatus.Acting, transport.Close(new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10)), cancelled.Token));
                    Assert.True(connector.IsAlive);
                    clock.Advance(TimeSpan.FromMilliseconds(10));
                    Assert.True(connector.Join(TimeSpan.FromSeconds(10)));
                    Assert.Equal(TransportStatus.Disconnected, connected);
                    Assert.Equal(TransportCloseStatus.Closed, transport.Close(new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10)), cancelled.Token));
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            SettleRetryingConnect(clock, transport, connector, () => caller, failures);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Signal when the clock creates a timer during Connect.
        //◇   Because:    This case reaches the framework delay in Connect's retry pause, which witnesses that setup is
        //◇               still waiting.
        private sealed class TimerSignallingClock : Microsoft.Extensions.Time.Testing.FakeTimeProvider
        {
            internal readonly ManualResetEventSlim TimerArmed = new ManualResetEventSlim(false);

            public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
            {
                ITimer timer = base.CreateTimer(callback, state, dueTime, period);
                TimerArmed.Set();
                return timer;
            }
        }

        //◆ Scope: Ends the two retrying-connect cases on their own fake clock and existing cleanup bounds.
        private static void SettleRetryingConnect(TimerSignallingClock clock, NamedPipeTransport transport,
            Thread connector, Func<Exception> readCallerFailure, List<Exception> failures)
        {
            try { clock.Advance(TimeSpan.FromSeconds(60)); }
            catch (Exception failure) { failures.Add(failure); }
            bool joined = false;
            try
            {
                joined = connector.Join(TimeSpan.FromSeconds(20));
                if (!joined) failures.Add(new InvalidOperationException("the case-owned connector did not join"));
            }
            catch (Exception failure) { failures.Add(failure); }
            try
            {
                using (var watchdog = new CancellationTokenSource(ScriptedTransport.Watchdog))
                    if (transport.Close(new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10)), watchdog.Token)
                        != TransportCloseStatus.Closed)
                        failures.Add(new InvalidOperationException("the case-owned connect transport did not close"));
            }
            catch (Exception failure) { failures.Add(failure); }
            if (joined)
            {
                clock.TimerArmed.Dispose();
                Exception caller = readCallerFailure();
                if (caller != null) failures.Add(caller);
            }
            if (failures.Count == 1) ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1) throw new AggregateException("connect case and cleanup failed", failures);
        }

        [Fact]
        public void Connect_ThatWaitedInItsRetryPause_CompletesWhenTheHostAppears_AndCloseThenAnswersClosed()
        {
            var clock = new TimerSignallingClock();
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("host", endpoint, Credential, "delayhost"), child =>
            {
                var transport = new NamedPipeTransport(clock);
                child.Release = () => transport.Close(new MonotonicCut(clock.GetTimestamp(), TimeSpan.Zero), CancellationToken.None);
                TransportStatus connected = TransportStatus.Expired;
                Exception caller = null;
                var connector = new Thread(() =>
                {
                    try { connected = transport.Connect(endpoint, Identity(child), Credential, new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None).Status; }
                    catch (Exception failure) { caller = failure; }
                }) { IsBackground = true };
                connector.Start();
                var failures = new List<Exception>();
                try
                {
                    Assert.True(clock.TimerArmed.Wait(TimeSpan.FromSeconds(10)));
                    child.Order("listen");
                    Stopwatch waited = Stopwatch.StartNew();
                    while (!PipePeerChild.Listening(endpoint) && waited.Elapsed < TimeSpan.FromSeconds(10)) Thread.Sleep(5);
                    Assert.True(PipePeerChild.Listening(endpoint));
                    clock.Advance(TimeSpan.FromMilliseconds(10));
                    Assert.True(connector.Join(TimeSpan.FromSeconds(10)));
                    Assert.Equal(TransportStatus.Done, connected);
                    Assert.Equal("credential " + Credential, child.Await("credential"));
                    using (var cancelled = new CancellationTokenSource())
                    {
                        cancelled.Cancel();
                        Assert.Equal(TransportCloseStatus.Closed, transport.Close(new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10)), cancelled.Token));
                    }
                    Assert.Equal("ended", child.Await("ended"));
                    child.Complete();
                }
                catch (Exception failure) { failures.Add(failure); }
                SettleRetryingConnect(clock, transport, connector, () => caller, failures);
            });
        }

        [Fact]
        public void Close_EndsAHeldRead_AndAnswersClosed()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "silent"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Done, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                Assert.Equal(TransportStatus.Expired, transport.Read(16, Cut(0.3), CancellationToken.None).Status);
                Stopwatch took = Stopwatch.StartNew();
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                Assert.True(took.Elapsed < TimeSpan.FromSeconds(10));
                Assert.Equal(TransportStatus.Disconnected, transport.Read(16, Cut(1), CancellationToken.None).Status);
                child.Complete();
            });
        }

        [Fact]
        public void Close_FromAnotherThreadWhileAcceptWaits_EndsAcceptPromptly_AndAnswersClosed()
        {
            string endpoint = Endpoint();
            var transport = new NamedPipeTransport(Clock);
            TransportStatus accepted = TransportStatus.Done;
            Exception caller = null;
            var acceptor = new Thread(() =>
            {
                try { accepted = transport.Accept(endpoint, Self(), Digest, Cut(30), CancellationToken.None).Status; }
                catch (Exception failure) { caller = failure; }
            }) { IsBackground = true };
            acceptor.Start();
            var failures = new List<Exception>();
            try
            {
                Stopwatch waited = Stopwatch.StartNew();
                while (!PipePeerChild.Listening(endpoint) && waited.Elapsed < TimeSpan.FromSeconds(10)) Thread.Sleep(5);
                Assert.True(PipePeerChild.Listening(endpoint));
                Stopwatch took = Stopwatch.StartNew();
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                Assert.True(acceptor.Join(TimeSpan.FromSeconds(10)));
                Assert.True(took.Elapsed < TimeSpan.FromSeconds(10));
                Assert.Equal(TransportStatus.Disconnected, accepted);
                Assert.False(PipePeerChild.Listening(endpoint));
            }
            catch (Exception failure) { failures.Add(failure); }
            try
            {
                if (transport.Close(Cut(10), CancellationToken.None) != TransportCloseStatus.Closed)
                    failures.Add(new InvalidOperationException("the case-owned accept transport did not close"));
            }
            catch (Exception failure) { failures.Add(failure); }
            bool joined = false;
            try
            {
                joined = acceptor.Join(TimeSpan.FromSeconds(40));
                if (!joined) failures.Add(new InvalidOperationException("the case-owned acceptor did not join"));
            }
            catch (Exception failure) { failures.Add(failure); }
            if (joined && caller != null) failures.Add(caller);
            if (failures.Count == 1) ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1) throw new AggregateException("accept case and cleanup failed", failures);
        }

        [Fact]
        public void Accept_AnswersRefused_ForAnOddLengthCredentialFrame()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "oddcred"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Refused, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                Assert.Equal("ack 0", child.Await("ack"));
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                child.Complete();
            });
        }

        [Fact]
        public void Accept_AnswersRefused_ForACredentialFrameOverTheHandshakeBound()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "hugecred"), child =>
            {
                var transport = new NamedPipeTransport(Clock);
                child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                Assert.Equal(TransportStatus.Refused, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                Assert.Equal("ack 0", child.Await("ack"));
                Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                child.Complete();
            });
        }

        [Fact]
        public void Connect_AnswersDisconnected_ForAnAnswerFrameThatIsNotOneByte()
        {
            foreach (string script in new[] { "answer2", "answer0" })
            {
                string endpoint = Endpoint();
                RunChild(new PipePeerRun("host", endpoint, Credential, script), child =>
                {
                    var transport = new NamedPipeTransport(Clock);
                    child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                    Assert.Equal(TransportStatus.Disconnected, transport.Connect(endpoint, Identity(child), Credential, Cut(30), CancellationToken.None).Status);
                    Assert.Equal("credential " + Credential, child.Await("credential"));
                    Assert.Equal(TransportStatus.Disconnected, transport.Read(16, Cut(1), CancellationToken.None).Status);
                    Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                    child.Complete();
                });
            }
        }

        [Fact]
        public void Read_AnswersDisconnectedWhenItsTokenEndsTheWait_AndAdmissionStaysEnded()
        {
            string endpoint = Endpoint();
            RunChild(new PipePeerRun("fixture", endpoint, Credential, "silent"), child =>
            {
                using (var source = new CancellationTokenSource())
                {
                    var transport = new NamedPipeTransport(Clock);
                    child.Release = () => transport.Close(Cut(10), CancellationToken.None);
                    Assert.Equal(TransportStatus.Done, transport.Accept(endpoint, Identity(child), Digest, Cut(30), CancellationToken.None).Status);
                    source.CancelAfter(TimeSpan.FromMilliseconds(200));
                    Stopwatch took = Stopwatch.StartNew();
                    Assert.Equal(TransportStatus.Disconnected, transport.Read(16, Cut(20), source.Token).Status);
                    Assert.True(took.Elapsed < TimeSpan.FromSeconds(15));
                    Assert.Equal(TransportStatus.Disconnected, transport.Read(16, Cut(1), CancellationToken.None).Status);
                    Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(10), CancellationToken.None));
                    child.Complete();
                }
            });
        }

        [Fact]
        public void Close_AnswersClosedWithoutAConnection_AndRefusesLaterIo()
        {
            var transport = new NamedPipeTransport(Clock);
            Assert.Equal(TransportStatus.Disconnected, transport.Read(16, Cut(1), CancellationToken.None).Status);
            Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(1), CancellationToken.None));
            Assert.Equal(TransportCloseStatus.Closed, transport.Close(Cut(1), CancellationToken.None));
            Assert.Equal(TransportStatus.Disconnected, transport.Accept(Endpoint(), Self(), Digest, Cut(1), CancellationToken.None).Status);
            Assert.Equal(TransportStatus.Disconnected, transport.Write(ImmutableArray.Create<byte>(1), Cut(1), CancellationToken.None).Status);
        }
    }
}
