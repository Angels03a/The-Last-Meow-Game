using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class ModerationConnection : IModerationConnection
    {
        private readonly SessionState _session;
        private readonly LobbyRoomState _roomState;
        private readonly IFriendsConnection _friends;
        private readonly ModerationChannel _channel;

        internal ModerationConnection(SessionState session, LobbyRoomState roomState, IFriendsConnection friends,
            ModerationChannel channel)
        {
            _session = session;
            _roomState = roomState;
            _friends = friends;
            _channel = channel;
            _channel.Completed += OnCompleted;
        }

        public event EventHandler<ServerEventArgs<OperationResult>> BlockPlayerResultReceived;
        public event EventHandler<ServerEventArgs<OperationResult>> UnblockPlayerResultReceived;
        public event EventHandler<ServerEventArgs<BlockedPlayerList>> BlockedPlayersReceived;
        public event EventHandler<ServerEventArgs<OperationResult>> ReportPlayerResultReceived;
        public event EventHandler<ServerEventArgs<OperationResult>> KickVoteResultReceived;
        public event EventHandler<ServerEventArgs<int>> PlayerExpelled;

        public bool BlockPlayer(int targetUserId)
        {
            bool wasSent = CanModerateRegisteredPlayer(targetUserId)
                && _channel.Send(ModerationOperation.Block, _session.SessionToken, SendBlock);

            void SendBlock(ModerationManagerClient client, string sessionToken)
            {
                client.BlockPlayer(sessionToken, targetUserId);
            }

            return wasSent;
        }

        public bool UnblockPlayer(int targetUserId)
        {
            bool wasSent = CanModerateRegisteredPlayer(targetUserId)
                && _channel.Send(ModerationOperation.Unblock, _session.SessionToken, SendUnblock);

            void SendUnblock(ModerationManagerClient client, string sessionToken)
            {
                client.UnblockPlayer(sessionToken, targetUserId);
            }

            return wasSent;
        }

        public bool GetBlockedPlayers()
        {
            bool wasSent = _session.HasRegisteredSession
                && _channel.Send(ModerationOperation.GetBlockedPlayers, _session.SessionToken, SendLookup);

            void SendLookup(ModerationManagerClient client, string sessionToken)
            {
                client.GetBlockedPlayers(sessionToken);
            }

            return wasSent;
        }

        public bool ReportPlayer(ReportSubmission submission)
        {
            bool wasSent = HasRoomAndSubmission(submission)
                && CanModerateRegisteredPlayer(submission.TargetUserId)
                && _channel.Send(ModerationOperation.Report, _session.SessionToken, SendReport);

            void SendReport(ModerationManagerClient client, string sessionToken)
            {
                client.ReportPlayer(sessionToken, submission);
            }

            return wasSent;
        }

        public bool VoteToKick(KickVote vote)
        {
            bool wasSent = HasActiveRoom() && IsVoteForCurrentRoom(vote) && IsVoteForAnotherPlayer(vote)
                && _channel.Send(ModerationOperation.VoteToKick, _session.SessionToken, SendVote);

            void SendVote(ModerationManagerClient client, string sessionToken)
            {
                client.VoteToKick(sessionToken, vote);
            }

            return wasSent;
        }

        internal bool NotifyPlayerExpelled(int roomId)
        {
            EventHandler<ServerEventArgs<int>> handlers = PlayerExpelled;
            bool hasSubscribers = handlers != null;

            if (hasSubscribers)
            {
                handlers(this, new ServerEventArgs<int>(roomId));
            }

            return hasSubscribers;
        }

        private bool CanModerateRegisteredPlayer(int targetUserId)
        {
            bool isOtherPlayer = targetUserId > SessionState.NoUserId && targetUserId != _session.PlayerUserId;
            bool isAllowed = _session.HasRegisteredSession && isOtherPlayer;

            return isAllowed;
        }

        private void OnCompleted(ModerationOperation operation, OperationResult result)
        {
            if (_session.HasSession)
            {
                if (result.IsSuccess && IsBlockListChange(operation))
                {
                    _friends.RequestFriendList();
                }

                if (operation == ModerationOperation.GetBlockedPlayers)
                {
                    BlockedPlayerList blockedPlayers = (BlockedPlayerList)result;
                    BlockedPlayersReceived?.Invoke(this, new ServerEventArgs<BlockedPlayerList>(blockedPlayers));
                }
                else
                {
                    NotifyPlayerOperationResult(operation, result);
                }
            }
        }

        private static bool IsBlockListChange(ModerationOperation operation)
        {
            return operation == ModerationOperation.Block || operation == ModerationOperation.Unblock;
        }

        private void NotifyPlayerOperationResult(ModerationOperation operation, OperationResult result)
        {
            EventHandler<ServerEventArgs<OperationResult>> handler = null;

            if (operation == ModerationOperation.Block)
            {
                handler = BlockPlayerResultReceived;
            }
            else if (operation == ModerationOperation.Unblock)
            {
                handler = UnblockPlayerResultReceived;
            }
            else if (operation == ModerationOperation.Report)
            {
                handler = ReportPlayerResultReceived;
            }
            else if (operation == ModerationOperation.VoteToKick)
            {
                handler = KickVoteResultReceived;
            }

            handler?.Invoke(this, new ServerEventArgs<OperationResult>(result));
        }

        private bool HasActiveRoom()
        {
            return _session.HasSession && _roomState.CurrentRoom != null;
        }

        private bool IsVoteForCurrentRoom(KickVote vote)
        {
            return vote != null && vote.RoomId == _roomState.CurrentRoom.RoomId;
        }

        private bool IsVoteForAnotherPlayer(KickVote vote)
        {
            return vote.TargetUserId != SessionState.NoUserId && vote.TargetUserId != _session.PlayerUserId;
        }

        private bool HasRoomAndSubmission(ReportSubmission submission)
        {
            return _roomState.CurrentRoom != null && submission != null;
        }
    }
}