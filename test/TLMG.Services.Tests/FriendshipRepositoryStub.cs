using System;
using System.Collections.Generic;

using TLMG.Domain.Repositories;

namespace TLMG.Services.Tests
{
    internal sealed class FriendshipRepositoryStub : IFriendshipRepository
    {
        private readonly Dictionary<int, string> _nicknamesByUserId = new Dictionary<int, string>();

        private int _lastFriendshipId;

        internal List<StoredFriendship> Rows { get; } = new List<StoredFriendship>();

        internal bool IsExceptionEnabled { get; set; }

        internal bool IsPendingLookupFailureEnabled { get; set; }

        internal bool IsCandidateLookupFailureEnabled { get; set; }

        internal bool IsRecordLookupFailureEnabled { get; set; }
        internal FriendLookupStatus? CandidateStatusOverride { get; set; }
        internal FriendLookupStatus? RecordStatusOverride { get; set; }

        internal bool IsFriendListLookupFailureEnabled { get; set; }

        internal int AnswerWriteCount { get; private set; }

        internal bool IsDuplicateForcedOnCreate { get; set; }

        internal bool IsStateChangeForcedOnWrite { get; set; }

        internal void AddUser(int userId, string nickname)
        {
            _nicknamesByUserId[userId] = nickname;
        }

        internal int Seed(int senderUserId, int receiverUserId, FriendshipState state)
        {
            _lastFriendshipId++;
            Rows.Add(new StoredFriendship
            {
                FriendshipId = _lastFriendshipId,
                SenderUserId = senderUserId,
                ReceiverUserId = receiverUserId,
                State = state
            });

            return _lastFriendshipId;
        }

        internal StoredFriendship Find(int friendshipId)
        {
            StoredFriendship found = Rows.Find(row => row.FriendshipId == friendshipId);

            return found;
        }

        public FriendListLookup FindAcceptedFriends(int userId)
        {
            CheckForSimulatedFailure();
            List<AcceptedFriend> friends = new List<AcceptedFriend>();

            foreach (StoredFriendship row in Rows)
            {
                bool isOfUser = row.SenderUserId == userId || row.ReceiverUserId == userId;

                if (isOfUser && row.State == FriendshipState.Accepted)
                {
                    int friendUserId = row.SenderUserId;

                    if (row.SenderUserId == userId)
                    {
                        friendUserId = row.ReceiverUserId;
                    }

                    friends.Add(new AcceptedFriend
                    {
                        UserId = friendUserId,
                        Nickname = _nicknamesByUserId[friendUserId]
                    });
                }
            }

            return new FriendListLookup { WasFriendListLookupSuccessful = !IsFriendListLookupFailureEnabled,
                Friends = friends };
        }

        public FriendshipLookupStatus FindFriendshipStatus(int userId, int otherUserId)
        {
            CheckForSimulatedFailure();
            FriendshipRecordLookup lookup = FindFriendshipRecord(userId, otherUserId);
            FriendshipLookupStatus status = FriendshipLookupStatus.NotAccepted;

            if (lookup.Status == FriendLookupStatus.Found && lookup.Record.State == FriendshipState.Accepted)
            {
                status = FriendshipLookupStatus.Accepted;
            }

            return status;
        }

        public FriendCandidateLookup FindFriendCandidateByNickname(string nickname)
        {
            CheckForSimulatedFailure();
            FriendCandidateLookup lookup = new FriendCandidateLookup { Status = FriendLookupStatus.NotFound };

            if (CandidateStatusOverride.HasValue)
            {
                lookup.Status = CandidateStatusOverride.Value;
            }
            else if (IsCandidateLookupFailureEnabled)
            {
                lookup.Status = FriendLookupStatus.DataFailure;
            }
            else
            {
                foreach (KeyValuePair<int, string> user in _nicknamesByUserId)
                {
                    if (string.Equals(user.Value, nickname, StringComparison.OrdinalIgnoreCase))
                    {
                        lookup.Status = FriendLookupStatus.Found;
                        lookup.UserId = user.Key;
                        lookup.Nickname = user.Value;
                    }
                }
            }

            return lookup;
        }

        public FriendshipRecordLookup FindFriendshipRecord(int userId, int otherUserId)
        {
            CheckForSimulatedFailure();
            FriendshipRecordLookup lookup;

            if (RecordStatusOverride.HasValue)
            {
                lookup = new FriendshipRecordLookup { Status = RecordStatusOverride.Value };
            }
            else if (IsRecordLookupFailureEnabled)
            {
                lookup = new FriendshipRecordLookup { Status = FriendLookupStatus.DataFailure };
            }
            else
            {
                StoredFriendship row = Rows.Find(candidate =>
                    IsDirection(candidate, userId, otherUserId) || IsDirection(candidate, otherUserId, userId));

                lookup = CreateRecordLookup(row);
            }

            return lookup;
        }

        public FriendshipRecordLookup FindFriendshipRecordById(int friendshipId)
        {
            CheckForSimulatedFailure();

            FriendshipRecordLookup lookup;

            if (IsRecordLookupFailureEnabled)
            {
                lookup = new FriendshipRecordLookup { Status = FriendLookupStatus.DataFailure };
            }
            else
            {
                lookup = CreateRecordLookup(Find(friendshipId));
            }

            return lookup;
        }

        public PendingFriendRequestsLookup FindPendingFriendRequests(int userId)
        {
            CheckForSimulatedFailure();
            PendingFriendRequestsLookup lookup = new PendingFriendRequestsLookup
            {
                WasLookupSuccessful = !IsPendingLookupFailureEnabled,
                Requests = new List<PendingFriendRequest>()
            };

            foreach (StoredFriendship row in Rows)
            {
                bool isIncoming = row.ReceiverUserId == userId;
                bool isOfUser = isIncoming || row.SenderUserId == userId;

                bool isPendingForUser = isOfUser && row.State == FriendshipState.Pending;

                if (isPendingForUser && !IsPendingLookupFailureEnabled)
                {
                    int otherUserId = row.ReceiverUserId;

                    if (isIncoming)
                    {
                        otherUserId = row.SenderUserId;
                    }

                    lookup.Requests.Add(new PendingFriendRequest
                    {
                        FriendshipId = row.FriendshipId,
                        OtherUserId = otherUserId,
                        OtherNickname = _nicknamesByUserId[otherUserId],
                        IsIncoming = isIncoming
                    });
                }
            }

            return lookup;
        }

        public FriendshipWriteResult CreateFriendRequest(int senderUserId, int receiverUserId)
        {
            CheckForSimulatedFailure();
            FriendshipWriteResult result = new FriendshipWriteResult { Status = FriendshipWriteStatus.DuplicatePair };
            bool hasExistingPair = FindFriendshipRecord(
                senderUserId, receiverUserId).Status == FriendLookupStatus.Found;

            if (!hasExistingPair && !IsDuplicateForcedOnCreate)
            {
                result.Status = FriendshipWriteStatus.Applied;
                result.FriendshipId = Seed(senderUserId, receiverUserId, FriendshipState.Pending);
            }

            return result;
        }

        public FriendshipWriteStatus ReactivateFriendRequest(int friendshipId, int senderUserId, int receiverUserId)
        {
            CheckForSimulatedFailure();
            StoredFriendship row = Find(friendshipId);
            FriendshipWriteStatus status = FriendshipWriteStatus.StateChanged;

            bool hasRejectedRequest = row != null && row.State == FriendshipState.Rejected;

            if (hasRejectedRequest && !IsStateChangeForcedOnWrite)
            {
                row.State = FriendshipState.Pending;
                row.SenderUserId = senderUserId;
                row.ReceiverUserId = receiverUserId;
                status = FriendshipWriteStatus.Applied;
            }

            return status;
        }

        public FriendshipWriteStatus AnswerFriendRequest(int friendshipId, int receiverUserId, FriendshipState newState)
        {
            AnswerWriteCount++;
            CheckForSimulatedFailure();
            StoredFriendship row = Find(friendshipId);
            FriendshipWriteStatus status = FriendshipWriteStatus.StateChanged;

            bool hasMatchingReceiver = row != null && row.ReceiverUserId == receiverUserId;
            bool isPendingForReceiver = hasMatchingReceiver && row.State == FriendshipState.Pending;

            if (isPendingForReceiver && !IsStateChangeForcedOnWrite)
            {
                row.State = newState;
                status = FriendshipWriteStatus.Applied;
            }

            return status;
        }

        private void CheckForSimulatedFailure()
        {
            if (IsExceptionEnabled)
            {
                throw new InvalidOperationException("Fallo simulado del repositorio de amistades.");
            }
        }

        private FriendshipRecordLookup CreateRecordLookup(StoredFriendship row)
        {
            FriendshipRecordLookup lookup = new FriendshipRecordLookup { Status = FriendLookupStatus.NotFound };

            if (row != null)
            {
                lookup.Status = FriendLookupStatus.Found;
                lookup.Record = new FriendshipRecord
                {
                    FriendshipId = row.FriendshipId,
                    SenderUserId = row.SenderUserId,
                    ReceiverUserId = row.ReceiverUserId,
                    SenderNickname = _nicknamesByUserId[row.SenderUserId],
                    ReceiverNickname = _nicknamesByUserId[row.ReceiverUserId],
                    State = row.State
                };
            }

            return lookup;
        }

        internal sealed class StoredFriendship
        {
            internal int FriendshipId { get; set; }

            internal int SenderUserId { get; set; }

            internal int ReceiverUserId { get; set; }

            internal FriendshipState State { get; set; }
        }

        private static bool IsDirection(StoredFriendship candidate, int senderUserId, int receiverUserId)
        {
            return candidate.SenderUserId == senderUserId && candidate.ReceiverUserId == receiverUserId;
        }
    }
}
