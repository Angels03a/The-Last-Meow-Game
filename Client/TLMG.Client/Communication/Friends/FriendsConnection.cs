using System;
using System.Collections.Generic;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class FriendsConnection : IFriendsConnection
    {
        private readonly ServerConnectionManager _connection;
        private readonly FriendsChannel _channel;
        private readonly FriendsNotifications _notifications;

        internal FriendsConnection(ServerConnectionManager connection, FriendsChannel channel,
            FriendsNotifications notifications)
        {
            _connection = connection;
            _channel = channel;
            _notifications = notifications;
        }

        public event EventHandler<ServerEventArgs<OperationSubscribeToFriendsResult>> FriendListReceived
        {
            add { _notifications.FriendListReceived += value; }
            remove { _notifications.FriendListReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<Friend>> FriendPresenceChanged
        {
            add { _notifications.FriendPresenceChanged += value; }
            remove { _notifications.FriendPresenceChanged -= value; }
        }

        public event EventHandler<ServerEventArgs<FriendRequest>> FriendRequestReceived
        {
            add { _notifications.FriendRequestReceived += value; }
            remove { _notifications.FriendRequestReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<Friend>> FriendAdded
        {
            add { _notifications.FriendAdded += value; }
            remove { _notifications.FriendAdded -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationSendFriendRequestResult>> SendFriendRequestResultReceived
        {
            add { _notifications.SendFriendRequestResultReceived += value; }
            remove { _notifications.SendFriendRequestResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationAcceptFriendRequestResult>> AcceptFriendRequestResultReceived
        {
            add { _notifications.AcceptFriendRequestResultReceived += value; }
            remove { _notifications.AcceptFriendRequestResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationDeclineFriendRequestResult>>
            DeclineFriendRequestResultReceived
        {
            add { _notifications.DeclineFriendRequestResultReceived += value; }
            remove { _notifications.DeclineFriendRequestResultReceived -= value; }
        }

        public event EventHandler<ServerEventArgs<OperationResult>> InviteFriendResultReceived
        {
            add { _notifications.InviteFriendResultReceived += value; }
            remove { _notifications.InviteFriendResultReceived -= value; }
        }

        public bool HasSession { get { return _connection.HasSession; } }

        public bool HasRegisteredSession { get { return _connection.HasRegisteredSession; } }

        public bool HasCurrentRoom { get { return _connection.HasCurrentRoom; } }

        public IReadOnlyList<Friend> FriendList { get { return _notifications.Friends; } }

        public IReadOnlyList<FriendRequest> PendingFriendRequests { get { return _notifications.PendingRequests; } }

        public bool RequestFriendList()
        {
            bool wasRequested = false;

            if (HasSession)
            {
                if (_channel.IsAvailable)
                {
                    wasRequested = ConnectionSender.TrySend(SendSubscription,
                        "pedir la lista de amigos", _connection.CloseFriendsChannel);
                }
                else
                {
                    _connection.RequestFriendsRecovery();
                    wasRequested = true;
                }
            }

            return wasRequested;
        }

        public bool InviteFriendToRoom(int friendUserId)
        {
            void SendInvitation()
            {
                _channel.Client.InviteFriendToRoom(_connection.SessionToken, friendUserId);
            }

            bool wasSent = _channel.IsAvailable && HasSession
                && ConnectionSender.TrySend(SendInvitation, "invitar a un amigo a la sala",
                    _connection.CloseFriendsChannel);

            return wasSent;
        }

        public bool SendFriendRequest(string friendNickname)
        {
            void SendRequest()
            {
                _channel.Client.SendFriendRequest(_connection.SessionToken, friendNickname);
            }

            bool wasSent = _channel.IsAvailable && HasRegisteredSession
                && ConnectionSender.TrySend(SendRequest, "enviar una solicitud de amistad",
                    _connection.CloseFriendsChannel);

            return wasSent;
        }

        public bool AcceptFriendRequest(int friendRequestId)
        {
            void AcceptRequest()
            {
                _channel.Client.AcceptFriendRequest(_connection.SessionToken, friendRequestId);
            }

            bool wasSent = _channel.IsAvailable && HasSession
                && ConnectionSender.TrySend(AcceptRequest, "aceptar una solicitud de amistad",
                    _connection.CloseFriendsChannel);

            return wasSent;
        }

        public bool DeclineFriendRequest(int friendRequestId)
        {
            void DeclineRequest()
            {
                _channel.Client.DeclineFriendRequest(_connection.SessionToken, friendRequestId);
            }

            bool wasSent = _channel.IsAvailable && HasSession
                && ConnectionSender.TrySend(DeclineRequest, "rechazar una solicitud de amistad",
                    _connection.CloseFriendsChannel);

            return wasSent;
        }

        internal bool SendRoomAcceptance(int invitationId)
        {
            void AcceptInvitation()
            {
                _channel.Client.AcceptRoomInvitation(_connection.SessionToken, invitationId);
            }

            bool wasSent = ConnectionSender.TrySend(AcceptInvitation, "aceptar una invitación a la sala",
                _connection.CloseFriendsChannel);

            return wasSent;
        }

        internal void SendSubscription()
        {
            _channel.Client.SubscribeToFriends(_connection.SessionToken);
        }
    }
}