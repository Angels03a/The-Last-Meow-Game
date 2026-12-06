using System;
using System.Diagnostics;
using System.ServiceModel;
using System.Windows.Threading;

using Xunit;

using TLMG.Client.Communication;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Tests
{
    public class WcfResilienceTests
    {
        private const string RequestDescription = "consultar el contexto";
        private const string UnexpectedKey = "Login_DataModelError";
        private static readonly TimeSpan _temporaryTimeout = TimeSpan.FromSeconds(2);

        [Fact]
        public void TrySend_WithMissingDelegate_LeavesClientCreated()
        {
            UsersManagerClient client = CreateLocalClient();
            ICommunicationObject channel = client;
            try
            {
                Assert.False(ConnectionSender.TrySend(null, RequestDescription, channel.Abort));
                Assert.False(ConnectionSender.TrySend(channel.Open, RequestDescription, null));
                Assert.Equal(CommunicationState.Created, channel.State);
            }
            finally
            {
                ChannelCloser.Abort(channel);
            }
        }

        [Fact]
        public void TrySend_WithLocalOpenAndClosedChannel_ReturnsTransmissionOutcome()
        {
            UsersManagerClient client = CreateLocalClient();
            IClientChannel channel = client.InnerChannel;
            ICommunicationObject failureChannel = CreateLocalClient();
            try
            {
                Assert.True(ConnectionSender.TrySend(channel.Open, RequestDescription, failureChannel.Abort));
                Assert.Equal(CommunicationState.Opened, channel.State);
                Assert.Equal(CommunicationState.Created, failureChannel.State);

                ChannelCloser.Abort(channel);
                Assert.False(ConnectionSender.TrySend(channel.Open, RequestDescription, failureChannel.Abort));
                Assert.Equal(CommunicationState.Closed, failureChannel.State);
            }
            finally
            {
                ChannelCloser.Abort(client);
                ChannelCloser.Abort(failureChannel);
            }
        }

        [Fact]
        public void TrySend_WhenTheClientRejectsTheOperation_ReturnsFalseWithoutTransportFailure()
        {
            UsersManagerClient client = CreateLocalClient();
            IClientChannel channel = client.InnerChannel;
            ICommunicationObject failureChannel = CreateLocalClient();
            try
            {
                channel.Open();

                Assert.False(ConnectionSender.TrySend(channel.Open, RequestDescription, failureChannel.Abort));
                Assert.Equal(CommunicationState.Opened, channel.State);
                Assert.Equal(CommunicationState.Created, failureChannel.State);
            }
            finally
            {
                ChannelCloser.Abort(client);
                ChannelCloser.Abort(failureChannel);
            }
        }

        [Fact]
        public void Send_WithOpenedChannel_RestoresOriginalTimeoutAfterCompletionAndFailure()
        {
            UsersManagerClient client = CreateLocalClient();
            try
            {
                IClientChannel channel = client.InnerChannel;
                channel.Open();
                TimeSpan originalTimeout = channel.OperationTimeout;
                Assert.NotEqual(originalTimeout, _temporaryTimeout);

                void CheckTemporaryTimeout()
                {
                    Assert.Equal(_temporaryTimeout, channel.OperationTimeout);
                }

                Assert.True(ConnectionTimeouts.Send(channel, CheckTemporaryTimeout, _temporaryTimeout));
                Assert.Equal(originalTimeout, channel.OperationTimeout);

                Assert.Throws<InvalidOperationException>(() =>
                    ConnectionTimeouts.Send(channel, channel.Open, _temporaryTimeout));
                Assert.Equal(originalTimeout, channel.OperationTimeout);
            }
            finally
            {
                ChannelCloser.Abort(client);
            }
        }

        [Fact]
        public void Send_WithMissingDelegate_ReturnsFalseWithoutChangingTimeout()
        {
            UsersManagerClient client = CreateLocalClient();
            try
            {
                IClientChannel channel = client.InnerChannel;
                TimeSpan originalTimeout = channel.OperationTimeout;

                bool wasExecuted = ConnectionTimeouts.Send(channel, null);

                Assert.False(wasExecuted);
                Assert.Equal(originalTimeout, channel.OperationTimeout);
            }
            finally
            {
                ChannelCloser.Abort(client);
            }
        }

        [Fact]
        public void Send_WithMissingChannelOrInvalidTimeout_ReturnsFalseWithoutRunningTheOperation()
        {
            UsersManagerClient client = CreateLocalClient();
            try
            {
                IClientChannel channel = client.InnerChannel;
                TimeSpan originalTimeout = channel.OperationTimeout;
                int executionCount = 0;

                void CountExecution()
                {
                    executionCount++;
                }

                Assert.False(ConnectionTimeouts.Send(null, CountExecution));
                Assert.False(ConnectionTimeouts.Send(channel, CountExecution, TimeSpan.Zero));
                Assert.Equal(0, executionCount);
                Assert.Equal(originalTimeout, channel.OperationTimeout);
            }
            finally
            {
                ChannelCloser.Abort(client);
            }
        }

        [Fact]
        public void TrySendWithResult_WhenTheOperationWasNotExecuted_ReturnsFalseWithoutTransportFailure()
        {
            ICommunicationObject failureChannel = CreateLocalClient();
            int failureCount = 0;

            bool RejectBeforeSending()
            {
                return false;
            }

            void CountFailure()
            {
                failureCount++;
            }

            try
            {
                bool wasSent = ConnectionSender.TrySendWithResult(RejectBeforeSending, RequestDescription,
                    CountFailure);

                Assert.False(wasSent);
                Assert.Equal(0, failureCount);
                Assert.Equal(CommunicationState.Created, failureChannel.State);
            }
            finally
            {
                ChannelCloser.Abort(failureChannel);
            }
        }

        [Fact]
        public void TrySendWithResult_WithMissingDelegates_ReturnsFalse()
        {
            bool AcceptOperation()
            {
                return true;
            }

            int failureCount = 0;

            void CountFailure()
            {
                failureCount++;
            }

            Assert.False(ConnectionSender.TrySendWithResult(null, RequestDescription, CountFailure));
            Assert.False(ConnectionSender.TrySendWithResult(AcceptOperation, RequestDescription, null));
            Assert.Equal(0, failureCount);
        }

        [Fact]
        public void Close_AfterClosingOrAborting_LeavesBothClientsClosed()
        {
            ICommunicationObject closed = CreateLocalClient();
            ICommunicationObject aborted = CreateLocalClient();
            ChannelCloser.Close(closed);
            ChannelCloser.Abort(aborted);
            ChannelCloser.Abort(closed);
            ChannelCloser.Close(aborted);

            Assert.Equal(CommunicationState.Closed, closed.State);
            Assert.Equal(CommunicationState.Closed, aborted.State);
        }

        [Fact]
        public void PulseLink_WithoutAChannel_DoesNotScheduleASend()
        {
            SessionState session = new SessionState();
            HeartbeatMonitor monitor = new HeartbeatMonitor(session, new Stopwatch(), null, session.Reset);
            long initialSchedule = monitor.NextSendAt;

            Assert.False(monitor.PulseLink(default(HeartbeatLink)));
            Assert.Equal(initialSchedule, monitor.NextSendAt);
        }

        [Fact]
        public void TryAcceptEcho_OnlyConfirmsAPendingSuccessfulEchoFromTheCurrentCallback()
        {
            const int PendingSequence = 1;
            const int NoSequence = 0;
            IHeartbeatCallback current = new ChatCallback(null, null, null);
            IHeartbeatCallback obsolete = new ChatCallback(null, null, null);
            SessionState session = new SessionState();
            Stopwatch clock = new Stopwatch();
            HeartbeatMonitor monitor = new HeartbeatMonitor(session, clock,
                callback => ReferenceEquals(callback, current), session.Reset);
            current.Heartbeat.HeartbeatDue = HeartbeatMonitor.IntervalMilliseconds;
            obsolete.Heartbeat.HeartbeatDue = current.Heartbeat.HeartbeatDue;
            current.Heartbeat.PendingHeartbeat = PendingSequence;
            obsolete.Heartbeat.PendingHeartbeat = PendingSequence;
            OperationResult accepted = new OperationResult { IsSuccess = true };

            Assert.False(monitor.TryAcceptEcho(obsolete, PendingSequence, accepted));
            Assert.Equal(PendingSequence, obsolete.Heartbeat.PendingHeartbeat);
            Assert.Equal(NoSequence, obsolete.Heartbeat.ConfirmedHeartbeat);
            Assert.True(monitor.TryAcceptEcho(current, PendingSequence, accepted));
            Assert.Equal(NoSequence, current.Heartbeat.PendingHeartbeat);
            Assert.Equal(PendingSequence, current.Heartbeat.ConfirmedHeartbeat);
            Assert.False(monitor.TryAcceptEcho(current, PendingSequence, accepted));
        }

        [Fact]
        public void RequestSender_WithMissingRequest_ReturnsUnexpectedFailure()
        {
            RequestSender sender = new RequestSender(RecoveryContextConnection.RecoveryConnectionErrorKey,
                UnexpectedKey);

            OperationResult result = sender.Send<UsersManagerClient, OperationResult>(null, RequestDescription);

            Assert.False(result.IsSuccess);
            Assert.Equal(UnexpectedKey, result.ErrorKey);
        }

        [Fact]
        public void GetRecoveryContext_WithNoSession_ReturnsInvalidSession()
        {
            RecoveryContextConnection connection = new RecoveryContextConnection(
                new SessionState(), Dispatcher.CurrentDispatcher);

            SessionRecovery result = connection.GetRecoveryContext();

            Assert.False(result.IsSuccess);
            Assert.Equal(SessionState.InvalidSessionErrorKey, result.ErrorKey);
        }

        [Fact]
        public void BeginGetRecoveryContext_WithMissingCallbacks_ReturnsFalseBeforeOpening()
        {
            RecoveryContextConnection connection = new RecoveryContextConnection(
                new SessionState(), Dispatcher.CurrentDispatcher);
            SessionState session = new SessionState();

            bool wasAcceptedWithoutCallbacks = connection.BeginGetRecoveryContext(session.SessionToken, null, null);
            bool wasAcceptedWithoutCompletion = connection.BeginGetRecoveryContext(
                session.SessionToken, () => session.HasSession, null);

            Assert.False(wasAcceptedWithoutCallbacks);
            Assert.False(wasAcceptedWithoutCompletion);
        }

        [Fact]
        public void BeginGetRecoveryContext_WithObsoleteRequest_ReturnsFalseWithoutCompleting()
        {
            RecoveryContextConnection connection = new RecoveryContextConnection(
                new SessionState(), Dispatcher.CurrentDispatcher);
            bool wasCompleted = false;

            void MarkCompleted(SessionRecovery context)
            {
                wasCompleted = true;
            }

            bool wasAccepted = connection.BeginGetRecoveryContext("candidate", () => false, MarkCompleted);

            Assert.False(wasAccepted);
            Assert.False(wasCompleted);
        }

        [Theory]
        [InlineData(false, "candidate", "Player")]
        [InlineData(true, " ", "Player")]
        [InlineData(true, "candidate", " ")]
        public void TryStart_WithInvalidAuthentication_PreservesCurrentSession(bool isSuccess, string token,
            string nickname)
        {
            const int RegisteredUserId = 1;
            const string OriginalToken = "original";
            SessionState state = new SessionState();
            SessionAuthentication accepted = new SessionAuthentication
            {
                IsSuccess = true, UserId = RegisteredUserId, Nickname = "Original", SessionToken = OriginalToken
            };
            Assert.True(state.TryStart(accepted, state.Reset));
            SessionAuthentication candidate = new SessionAuthentication
            {
                IsSuccess = isSuccess, UserId = RegisteredUserId, Nickname = nickname, SessionToken = token
            };

            Assert.False(state.TryStart(null, state.Reset));
            Assert.False(state.TryStart(candidate, state.Reset));
            Assert.Equal(OriginalToken, state.SessionToken);
            Assert.Equal(accepted.Nickname, state.PlayerNickname);
            Assert.Equal(RegisteredUserId, state.PlayerUserId);
        }

        private static UsersManagerClient CreateLocalClient()
        {
            EndpointAddress address = new EndpointAddress("http://localhost/UsersManager");
            return new UsersManagerClient(new BasicHttpBinding(), address);
        }
    }
}
