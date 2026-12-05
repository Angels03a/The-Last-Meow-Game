using System;
using System.ServiceModel;
using System.Windows.Threading;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class LeaderboardConnection : ILeaderboardConnection
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(LeaderboardConnection));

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
            bool wasLeaderboardRequestSent = false;
            CloseLeaderboardChannel();

            try
            {
                _callback = new LeaderboardCallback(_interfaceDispatcher, NotifyLeaderboardResultReceived);
                _client = new LeaderboardManagerClient(new InstanceContext(_callback));
                _client.GetLeaderboard(_session.SessionToken);
                wasLeaderboardRequestSent = true;
            }
            catch (FaultException faultException)
            {
                _log.Error("El servidor rechazó la consulta de clasificación.", faultException);
                CloseLeaderboardChannel();
            }
            catch (TimeoutException timeoutException)
            {
                _log.Error("Se agotó el tiempo al consultar la tabla de posiciones.", timeoutException);
                _notifyTransportFailure();
                CloseLeaderboardChannel();
            }
            catch (CommunicationException communicationException)
            {
                _log.Error("Error de comunicación al consultar la tabla de posiciones.", communicationException);
                _notifyTransportFailure();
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