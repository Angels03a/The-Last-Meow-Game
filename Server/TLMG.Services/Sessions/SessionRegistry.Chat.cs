using System;
using System.Collections.Generic;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;

namespace TLMG.Services.Sessions
{
    public partial class SessionRegistry
    {
        private const int MinimumChatMessageIntervalSeconds = 1;

        private readonly Dictionary<int, ChatChannel> _chatChannelsByUserId = new Dictionary<int, ChatChannel>();
        private readonly Dictionary<string, int> _chatUserIdsByChannelId = new Dictionary<string, int>();
        private readonly Dictionary<int, DateTime> _lastChatSentAtUtcByUserId = new Dictionary<int, DateTime>();

        public OperationResult SubscribeToChat(SessionChannelCaller caller, IChatManagerCallback callback)
        {
            OperationResult result = new OperationResult { ErrorKey = ErrorKeys.Common.InvalidSession };

            lock (_sessionsLock)
            {
                PurgeExpiredChatSendTimesInLock(_readUtcNow());
                PlayerSession playerSession;

                if (TryValidateChatIdentityInLock(caller, out playerSession))
                {
                    if (!_roomIdsByUserId.ContainsKey(playerSession.UserId))
                    {
                        result.ErrorKey = ErrorKeys.Lobby.NotInRoom;
                    }
                    else if (callback != null)
                    {
                        RemoveChatChannelOfUserInLock(playerSession.UserId);
                        _chatChannelsByUserId[playerSession.UserId] =
                            new ChatChannel(caller.SessionToken, caller.ChannelId, callback);
                        _chatUserIdsByChannelId[caller.ChannelId] = playerSession.UserId;
                        TrackLinkInLock(playerSession, HeartbeatChannel.Chat, caller.ChannelId);
                        result.IsSuccess = true;
                        result.ErrorKey = string.Empty;
                    }
                }
            }

            return result;
        }

        public OperationResult AcceptChatMessage(
            SessionChannelCaller caller, ChatSubmission submission, out ChatDelivery chatDelivery)
        {
            OperationResult result = new OperationResult { ErrorKey = ErrorKeys.Common.InvalidSession };
            chatDelivery = null;

            lock (_sessionsLock)
            {
                DateTime sentAtUtc = _readUtcNow();
                PurgeExpiredChatSendTimesInLock(sentAtUtc);
                PlayerSession playerSession;

                if (TryValidateChatIdentityInLock(caller, out playerSession))
                {
                    result = ValidateChatSubmissionInLock(caller, playerSession.UserId, submission);

                    if (result.IsSuccess)
                    {
                        ChatReservation chatReservation =
                            new ChatReservation(sentAtUtc, CopyChatRecipientsInLock(submission.RoomId));
                        chatDelivery = new ChatDelivery(submission, playerSession, chatReservation);
                        _lastChatSentAtUtcByUserId[playerSession.UserId] = sentAtUtc;
                    }
                }
            }

            return result;
        }

        public void RemoveChatChannel(string channelId)
        {
            lock (_sessionsLock)
            {
                PurgeExpiredChatSendTimesInLock(_readUtcNow());
                int userId;

                if (!string.IsNullOrEmpty(channelId) && _chatUserIdsByChannelId.TryGetValue(channelId, out userId))
                {
                    ChatChannel chatChannel = _chatChannelsByUserId[userId];

                    if (chatChannel.ChannelId == channelId)
                    {
                        RemoveChatChannelOfUserInLock(userId);
                    }
                }
            }
        }

        private bool TryValidateChatIdentityInLock(SessionChannelCaller caller, out PlayerSession playerSession)
        {
            playerSession = null;
            int channelUserId;
            bool isValid = false;

            bool hasChannelIdentity = caller != null && caller.HasSessionAndChannel;

            if (hasChannelIdentity
                && _sessionsByToken.TryGetValue(caller.SessionToken, out playerSession)
                && playerSession.UserId > LobbyMembershipChange.NoUserId)
            {
                isValid = !_chatUserIdsByChannelId.TryGetValue(caller.ChannelId, out channelUserId)
                    || channelUserId == playerSession.UserId;
            }

            return isValid;
        }

        private OperationResult ValidateChatSubmissionInLock(
            SessionChannelCaller caller, int userId, ChatSubmission submission)
        {
            OperationResult result = new OperationResult { ErrorKey = ErrorKeys.Common.Unexpected };

            if (submission != null)
            {
                result = ValidateChatMembershipInLock(caller, userId, submission.RoomId);

                if (result.IsSuccess && !submission.IsTextValid)
                {
                    result.IsSuccess = false;
                    result.ErrorKey = submission.ValidationErrorKey;

                    if (string.IsNullOrWhiteSpace(result.ErrorKey))
                    {
                        result.ErrorKey = ErrorKeys.Common.Unexpected;
                    }
                }

                if (result.IsSuccess && _lastChatSentAtUtcByUserId.ContainsKey(userId))
                {
                    result.IsSuccess = false;
                    result.ErrorKey = ErrorKeys.Lobby.ChatRateLimit;
                }
            }

            return result;
        }

        private OperationResult ValidateChatMembershipInLock(SessionChannelCaller caller, int userId, int roomId)
        {
            OperationResult result = new OperationResult { ErrorKey = ErrorKeys.Lobby.ChatNotSubscribed };
            ChatChannel chatChannel;
            int currentRoomId;

            if (_chatChannelsByUserId.TryGetValue(userId, out chatChannel))
            {
                if (chatChannel.SessionToken != caller.SessionToken || chatChannel.ChannelId != caller.ChannelId)
                {
                    result.ErrorKey = ErrorKeys.Common.InvalidSession;
                }
                else if (!_roomIdsByUserId.TryGetValue(userId, out currentRoomId) || currentRoomId != roomId)
                {
                    result.ErrorKey = ErrorKeys.Lobby.NotInRoom;
                }
                else
                {
                    result.IsSuccess = true;
                    result.ErrorKey = string.Empty;
                }
            }

            return result;
        }

        private IReadOnlyList<IChatManagerCallback> CopyChatRecipientsInLock(int roomId)
        {
            List<IChatManagerCallback> recipients = new List<IChatManagerCallback>();

            foreach (LobbyMember lobbyMember in _membersByRoomId[roomId])
            {
                ChatChannel chatChannel;

                if (_chatChannelsByUserId.TryGetValue(lobbyMember.UserId, out chatChannel))
                {
                    recipients.Add(chatChannel.Callback);
                }
            }

            IReadOnlyList<IChatManagerCallback> readOnlyRecipients = recipients.AsReadOnly();

            return readOnlyRecipients;
        }

        private void RemoveChatChannelOfUserInLock(int userId)
        {
            ChatChannel chatChannel;

            if (_chatChannelsByUserId.TryGetValue(userId, out chatChannel))
            {
                _chatUserIdsByChannelId.Remove(chatChannel.ChannelId);
                _chatChannelsByUserId.Remove(userId);
            }
        }

        private void PurgeExpiredChatSendTimesInLock(DateTime nowUtc)
        {
            List<int> expiredUserIds = new List<int>();

            foreach (KeyValuePair<int, DateTime> lastSend in _lastChatSentAtUtcByUserId)
            {
                if ((nowUtc - lastSend.Value).TotalSeconds >= MinimumChatMessageIntervalSeconds)
                {
                    expiredUserIds.Add(lastSend.Key);
                }
            }

            foreach (int userId in expiredUserIds)
            {
                _lastChatSentAtUtcByUserId.Remove(userId);
            }
        }
    }
}