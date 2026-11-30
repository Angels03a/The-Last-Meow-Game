using System;
using System.Collections.Generic;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class FriendsConnection : IFriendsConnection
    {
        private readonly SessionState _session;
        private readonly LobbyRoomState _roomState;
        private readonly FriendsSubscription _subscription;
        private readonly FriendsChannel _channel;
        private readonly FriendsNotifications _notifications;

        internal FriendsConnection(SessionState session, LobbyRoomState roomState, FriendsChannel channel,
            FriendsNotifications notifications, FriendsSubscription subscription)
        {
            _session = session;
            _roomState = roomState;
            _subscription = subscription;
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

        public bool HasSession { get { return _session.HasSession; } }

        public bool HasRegisteredSession { get { return _session.HasRegisteredSession; } }

        public bool HasCurrentRoom { get { return _roomState.CurrentRoom != null; } }

        public IReadOnlyList<Friend> FriendList { get { return _notifications.Friends; } }

        public IReadOnlyList<FriendRequest> PendingFriendRequests { get { return _notifications.PendingRequests; } }

        public bool RequestFriendList()
        {
            bool wasRequested = false;

            if (HasSession)
            {
                if (_channel.IsAvailable)
                {
                    wasRequested = ConnectionSender.TrySend(_subscription.SendSubscription,
                        "pedir la lista de amigos", _subscription.Close);
                }
                else
                {
                    _subscription.RequestRecovery();
                    wasRequested = true;
                }
            }

            return wasRequested;
        }

        public bool InviteFriendToRoom(int friendUserId)
        {
            void SendInvitation()
            {
                _channel.Client.InviteFriendToRoom(_session.SessionToken, friendUserId);
            }

            bool wasSent = _channel.IsAvailable && HasSession
                && ConnectionSender.TrySend(SendInvitation, "invitar a un amigo a la sala",
                    _subscription.Close);

            return wasSent;
        }

        public bool SendFriendRequest(string friendNickname)
        {
            void SendRequest()
            {
                _channel.Client.SendFriendRequest(_session.SessionToken, friendNickname);
            }

            bool wasSent = _channel.IsAvailable && HasRegisteredSession
                && ConnectionSender.TrySend(SendRequest, "enviar una solicitud de amistad",
                    _subscription.Close);

            return wasSent;
        }

        public bool AcceptFriendRequest(int friendRequestId)
        {
            void AcceptRequest()
            {
                _channel.Client.AcceptFriendRequest(_session.SessionToken, friendRequestId);
            }

            bool wasSent = _channel.IsAvailable && HasSession
                && ConnectionSender.TrySend(AcceptRequest, "aceptar una solicitud de amistad",
                    _subscription.Close);

            return wasSent;
        }

        public bool DeclineFriendRequest(int friendRequestId)
        {
            void DeclineRequest()
            {
                _channel.Client.DeclineFriendRequest(_session.SessionToken, friendRequestId);
            }

            bool wasSent = _channel.IsAvailable && HasSession
                && ConnectionSender.TrySend(DeclineRequest, "rechazar una solicitud de amistad",
                    _subscription.Close);

            return wasSent;
        }


    }
}