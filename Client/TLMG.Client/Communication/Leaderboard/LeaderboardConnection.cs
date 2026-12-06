using System;
using System.ServiceModel;
using System.Windows.Threading;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LeaderboardConnection : ILeaderboardConnection
    {
        private readonly IRegisteredSessionContext _session;
        private readonly Dispatcher _interfaceDispatcher;
        private readonly Action _notifyTransportFailure;
        private LeaderboardManagerClient _client;
        private LeaderboardCallback _callback;

        internal LeaderboardConnection(IRegisteredSessionContext session, Dispatcher interfaceDispatcher,
            Action notifyTransportFailure)
        {
            _session = session;
            _interfaceDispatcher = interfaceDispatcher;
            _notifyTransportFailure = notifyTransportFailure;
        }

        public event EventHandler<ServerEventArgs<LeaderboardStandings>> LeaderboardResultReceived;

        public bool RequestLeaderboard()
        {
            CloseLeaderboardChannel();

            void SendRequest()
            {
                _callback = new LeaderboardCallback(_interfaceDispatcher, NotifyLeaderboardResultReceived);
                _client = new LeaderboardManagerClient(new InstanceContext(_callback));
                _client.GetLeaderboard(_session.SessionToken);
            }

            bool wasLeaderboardRequestSent = ConnectionSender.TrySend(SendRequest,
                "consultar la tabla de posiciones", _notifyTransportFailure);
            if (!wasLeaderboardRequestSent)
            {
                CloseLeaderboardChannel();
            }

            return wasLeaderboardRequestSent;
        }

        public void CloseLeaderboardChannel()
        {
            LeaderboardManagerClient previousClient = _client;
            _client = null;
            _callback = null;
            ChannelCloser.Close(previousClient);
        }

        private void NotifyLeaderboardResultReceived(
            LeaderboardCallback callback, LeaderboardStandings leaderboardResponse)
        {
            bool isCurrentCallback = callback != null && ReferenceEquals(callback, _callback);

            if (isCurrentCallback)
            {
                leaderboardResponse = OperationResultNormalizer.Normalize(
                    leaderboardResponse, ErrorMessageHelper.UnexpectedErrorKey);
                CloseLeaderboardChannel();
                LeaderboardResultReceived?.Invoke(
                    this, new ServerEventArgs<LeaderboardStandings>(leaderboardResponse));
            }
        }
    }
}