using System;
using System.Collections.Generic;
using System.ServiceModel;

using log4net;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Services.Accounts;
using TLMG.Services.Chat;
using TLMG.Services.Friends;
using TLMG.Services.Leaderboard;
using TLMG.Services.Lobby;
using TLMG.Services.Match;
using TLMG.Services.Moderation;
using TLMG.Services.Sessions;

namespace TLMG.Services
{
    [ServiceBehavior(
        InstanceContextMode = InstanceContextMode.PerSession,
        ConcurrencyMode = ConcurrencyMode.Single)]
    public partial class ServiceImplementation
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(ServiceImplementation));

        private static ISessionRegistry _sessionRegistry;
        private static PlayerAccountRegistrationService _playerAccountRegistrationService;
        private static PlayerLogInService _playerLogInService;
        private static PlayerProfileService _playerProfileService;
        private static ChatService _chatService;
        private static RoomInvitationService _roomInvitationService;
        private static FriendsService _friendsService;
        private static LeaderboardService _leaderboardService;
        private static LobbyService _lobbyService;
        private static MatchService _matchService;
        private static PasswordChangeService _passwordChangeService;
        private static PasswordRecoveryService _passwordRecoveryService;
        private static GuestSessionService _guestSessionService;
        private static ModerationService _moderationService;
        private static ReportService _reportService;
        private static KickVotingService _kickVotingService;

        public static void ConfigureDependencies(ServiceDependencies serviceDependencies)
        {
            _sessionRegistry = serviceDependencies.SessionRegistry;
            _playerAccountRegistrationService = serviceDependencies.RegistrationService;
            _playerLogInService = serviceDependencies.LogInService;
            _playerProfileService = serviceDependencies.ProfileService;
            _chatService = serviceDependencies.ChatService;
            _roomInvitationService = serviceDependencies.RoomInvitationService;
            _friendsService = serviceDependencies.FriendsService;
            _leaderboardService = serviceDependencies.LeaderboardService;
            _lobbyService = serviceDependencies.LobbyService;
            _matchService = serviceDependencies.MatchService;
            _passwordChangeService = serviceDependencies.PasswordChangeService;
            _passwordRecoveryService = serviceDependencies.PasswordRecoveryService;
            _guestSessionService = serviceDependencies.GuestSessionService;
            _moderationService = serviceDependencies.ModerationService;
            _reportService = serviceDependencies.ReportService;
            _kickVotingService = serviceDependencies.KickVotingService;
        }

        private static TResult ExecuteWithSystemFault<TResult>(Func<TResult> operation, string fatalMessage)
        {
            TResult result;

            try
            {
                result = operation();
            }
            catch (OutOfMemoryException outOfMemoryException)
            {
                _log.Fatal(fatalMessage, outOfMemoryException);
                throw CreateOutOfMemoryFault();
            }

            return result;
        }

        private static FaultException<SystemFault> CreateOutOfMemoryFault()
        {
            SystemFault fault = new SystemFault { SystemErrorMessage = ErrorKeys.Common.OutOfMemory };
            return new FaultException<SystemFault>(fault, new FaultReason("Memoria insuficiente en el servidor."));
        }

        private readonly Guid _diagnosticChannelId = Guid.NewGuid();

        private void LogChannelOperation(string channelType, string operation, string sessionToken)
        {
            SafeNotifyAll(_sessionRegistry.EvaluateConnectionDeadlines(false));
            PlayerSession session;
            bool hasSession = _sessionRegistry.TryFindSessionByToken(sessionToken, out session);
            string sessionDiagnostic = "no reconocida";

            if (hasSession && session != null)
            {
                sessionDiagnostic = session.DiagnosticId.ToString();
            }

            _log.InfoFormat("WCF operación UTC={0:O} canal={1} correlación={2} operación={3} sesión={4}",
                DateTime.UtcNow, channelType, _diagnosticChannelId, operation, sessionDiagnostic);
        }

        private void LogChannelEnd(string channelType, string eventName, object sender)
        {
            ICommunicationObject channel = sender as ICommunicationObject;
            _log.WarnFormat("WCF fin UTC={0:O} canal={1} correlación={2} evento={3} estado={4}",
                DateTime.UtcNow, channelType, _diagnosticChannelId, eventName, channel?.State);
        }

        private void SafeNotifyAll(IReadOnlyList<Action> notifications)
        {
            foreach (Action notification in notifications)
            {
                SafeNotify(notification);
            }
        }

        private void SafeNotify(Action notificationOfResult)
        {
            try
            {
                notificationOfResult();
            }
            catch (CommunicationException communicationException)
            {
                _log.Warn("Error de comunicación al notificar al cliente.", communicationException);
            }
            catch (TimeoutException timeoutException)
            {
                _log.Warn("El cliente tardó demasiado en recibir la notificación.", timeoutException);
            }
            catch (OutOfMemoryException outOfMemoryException)
            {
                _log.Fatal("Memoria insuficiente en el servidor al enviar respuesta.", outOfMemoryException);
            }
            catch (ObjectDisposedException disposedException)
            {
                _log.Warn("El canal del cliente fue liberado antes de llegar la respuesta.", disposedException);
            }
        }
    }
}