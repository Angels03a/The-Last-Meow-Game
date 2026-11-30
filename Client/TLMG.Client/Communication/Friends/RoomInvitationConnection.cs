using System;
using System.Diagnostics;

using log4net;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class RoomInvitationConnection
    {
        private const int NoInvitationId = 0;
        private const int ConfirmationMilliseconds = 10000;
        private const string UnexpectedErrorKey = "Common_UnexpectedError";
        private static readonly ILog _log = LogManager.GetLogger(typeof(RoomInvitationConnection));

        private readonly object _eventSender;
        private readonly SessionState _session;
        private readonly FriendsChannel _channel;
        private readonly LobbyRoomState _roomState;
        private readonly MatchRecoveryState _recoveryState;
        private readonly Stopwatch _clock;
        private readonly Action _closeFriends;
        private long? _acceptanceUntil;

        internal RoomInvitationConnection(object eventSender, SessionState session, FriendsChannel channel,
            LobbyRoomState roomState, MatchRecoveryState recoveryState, Stopwatch clock,
            Action closeFriends)
        {
            _eventSender = eventSender;
            _session = session;
            _channel = channel;
            _roomState = roomState;
            _recoveryState = recoveryState;
            _clock = clock;
            _closeFriends = closeFriends;
        }

        internal event EventHandler<ServerEventArgs<RoomInvitation>> RoomInvitationReceived;

        internal event EventHandler<ServerEventArgs<OperationAcceptRoomInvitationResult>>
            AcceptInvitationResultReceived;

        internal bool IsAcceptancePending { get { return _acceptanceUntil.HasValue; } }

        internal bool CanReceive
        {
            get
            {
                return _session.HasSession && _channel.IsAvailable && _roomState.CanRequestRoomEntry
                    && !IsAcceptancePending && !_recoveryState.IsPending && !_recoveryState.IsExhausted;
            }
        }

        internal bool Accept(int invitationId)
        {
            bool wasSent = false;

            if (CanReceive && invitationId > NoInvitationId)
            {
                void SendAcceptance()
                {
                    _channel.Client.AcceptRoomInvitation(_session.SessionToken, invitationId);
                }

                wasSent = ConnectionSender.TrySend(SendAcceptance, "aceptar una invitación a la sala", _closeFriends);

                if (wasSent)
                {
                    _acceptanceUntil = _clock.ElapsedMilliseconds + ConfirmationMilliseconds;
                }
            }

            return wasSent;
        }

        internal void NotifyReceived(RoomInvitation invitation)
        {
            RoomInvitationReceived?.Invoke(_eventSender, new ServerEventArgs<RoomInvitation>(invitation));
        }

        internal void NotifyAcceptance(OperationAcceptRoomInvitationResult result)
        {
            if (IsAcceptancePending && _session.HasSession)
            {
                if (_clock.ElapsedMilliseconds >= _acceptanceUntil.Value)
                {
                    _closeFriends();
                }
                else
                {
                    _acceptanceUntil = null;
                    result = OperationResultNormalizer.Normalize(result, UnexpectedErrorKey);
                    AcceptInvitationResultReceived?.Invoke(_eventSender,
                        new ServerEventArgs<OperationAcceptRoomInvitationResult>(result));
                }
            }
            else
            {
                _log.Warn("Se ignoró una confirmación de invitación sin una aceptación pendiente.");
            }
        }

        internal bool ClearAcceptance()
        {
            bool wasPending = IsAcceptancePending;
            _acceptanceUntil = null;

            return wasPending;
        }

        internal void NotifyChannelClosed(bool wasAcceptancePending)
        {
            if (wasAcceptancePending && _session.HasSession)
            {
                OperationAcceptRoomInvitationResult failure =
                    OperationResultNormalizer.CreateFailure<OperationAcceptRoomInvitationResult>(UnexpectedErrorKey);
                AcceptInvitationResultReceived?.Invoke(_eventSender,
                    new ServerEventArgs<OperationAcceptRoomInvitationResult>(failure));
            }
        }

        internal void CloseIfExpired(long now)
        {
            if (IsAcceptancePending && now >= _acceptanceUntil.Value)
            {
                _closeFriends();
            }
        }
    }
}