using System.Collections.Generic;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed partial class ServerConnectionManager : IFriendsConnection
    {
        public IReadOnlyList<FriendRequest> PendingFriendRequests
        {
            get { return _friendsState.PendingRequests; }
        }

        public bool HasCurrentRoom => CurrentRoom != null;

        public bool SendFriendRequest(string friendNickname)
        {
            void SendRequest()
            {
                _friendsChannel.Client.SendFriendRequest(_sessionToken, friendNickname);
            }

            bool wasSent = false;

            if (_friendsChannel.Client != null && HasRegisteredSession)
            {
                wasSent = TrySend(SendRequest,
                    "enviar una solicitud de amistad", CloseFriendsChannel);
            }

            return wasSent;
        }

        public bool AcceptFriendRequest(int friendRequestId)
        {
            void AcceptRequest()
            {
                _friendsChannel.Client.AcceptFriendRequest(_sessionToken, friendRequestId);
            }

            bool wasSent = false;

            if (_friendsChannel.Client != null && HasSession)
            {
                wasSent = TrySend(AcceptRequest,
                    "aceptar una solicitud de amistad", CloseFriendsChannel);
            }

            return wasSent;
        }

        public bool DeclineFriendRequest(int friendRequestId)
        {
            void DeclineRequest()
            {
                _friendsChannel.Client.DeclineFriendRequest(_sessionToken, friendRequestId);
            }

            bool wasSent = false;

            if (_friendsChannel.Client != null && HasSession)
            {
                wasSent = TrySend(DeclineRequest,
                    "rechazar una solicitud de amistad", CloseFriendsChannel);
            }

            return wasSent;
        }
    }
}