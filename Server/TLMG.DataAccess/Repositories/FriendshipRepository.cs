using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;

using log4net;

using TLMG.DataAccess.DatabaseModel;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;

namespace TLMG.DataAccess.Repositories
{
    public class FriendshipRepository : IFriendshipRepository
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(FriendshipRepository));

        public FriendListLookup FindAcceptedFriends(int userId)
        {
            FriendListLookup friendListLookup;

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    IQueryable<int> sentFriendIds =
                        from friendship in context.Friendship.AsNoTracking()
                        where friendship.state == ValidationRules.AcceptedFriendshipState
                            && friendship.id_user_sender == userId
                        select friendship.id_user_receiver;

                    IQueryable<int> receivedFriendIds =
                        from friendship in context.Friendship.AsNoTracking()
                        where friendship.state == ValidationRules.AcceptedFriendshipState
                            && friendship.id_user_receiver == userId
                        select friendship.id_user_sender;

                    IQueryable<int> friendIds = sentFriendIds.Union(receivedFriendIds);

                    IQueryable<AcceptedFriend> friendsQuery =
                        from user in context.User.AsNoTracking()
                        where friendIds.Contains(user.id_user)
                        orderby user.nickname
                        select new AcceptedFriend
                        {
                            UserId = user.id_user,
                            Nickname = user.nickname,
                            AvatarKey = user.profile_image
                        };

                    friendListLookup = new FriendListLookup
                    {
                        WasFriendListLookupSuccessful = true,
                        Friends = friendsQuery.ToList()
                    };
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error(string.Format("Error de conexión al consultar los amigos del jugador {0}.", userId),
                    sqlException);
                friendListLookup = new FriendListLookup();
            }
            catch (DataException dataException)
            {
                _log.Error(string.Format(
                    "La base de datos falló al consultar los amigos del jugador {0}.", userId), dataException);
                friendListLookup = new FriendListLookup();
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error(
                    string.Format("Entity Framework no pudo leer los amigos del jugador {0}.", userId),
                    invalidOperationException);
                friendListLookup = new FriendListLookup();
            }

            return friendListLookup;
        }

        public FriendshipLookupStatus FindFriendshipStatus(int userId, int otherUserId)
        {
            FriendshipLookupStatus friendshipLookupStatus;

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    IQueryable<Friendship> acceptedFriendships =
                        from friendship in context.Friendship.AsNoTracking()
                        where friendship.state == ValidationRules.AcceptedFriendshipState
                            && (friendship.id_user_sender == userId
                                || friendship.id_user_sender == otherUserId)
                            && (friendship.id_user_receiver == userId
                                || friendship.id_user_receiver == otherUserId)
                        select friendship;
                    bool hasAcceptedFriendship = acceptedFriendships.Any();

                    if (hasAcceptedFriendship)
                    {
                        friendshipLookupStatus = FriendshipLookupStatus.Accepted;
                    }
                    else
                    {
                        friendshipLookupStatus = FriendshipLookupStatus.NotAccepted;
                    }
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error(string.Format(
                    "Error de conexión al comprobar la amistad entre los jugadores {0} y {1}.",
                    userId,
                    otherUserId), sqlException);
                friendshipLookupStatus = FriendshipLookupStatus.DataFailure;
            }
            catch (DataException dataException)
            {
                _log.Error(string.Format(
                    "La base de datos falló al comprobar la amistad entre los jugadores {0} y {1}.",
                    userId,
                    otherUserId), dataException);
                friendshipLookupStatus = FriendshipLookupStatus.DataFailure;
            }

            return friendshipLookupStatus;
        }

        public FriendCandidateLookup FindFriendCandidateByNickname(string nickname)
        {
            FriendCandidateLookup friendCandidateLookup = new FriendCandidateLookup
            {
                Status = FriendLookupStatus.NotFound
            };

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    IQueryable<AcceptedFriend> candidates =
                        from user in context.User.AsNoTracking()
                        where user.nickname == nickname
                        select new AcceptedFriend
                        {
                            UserId = user.id_user,
                            Nickname = user.nickname,
                            AvatarKey = user.profile_image
                        };
                    AcceptedFriend candidate = candidates.FirstOrDefault();

                    if (candidate != null)
                    {
                        friendCandidateLookup.Status = FriendLookupStatus.Found;
                        friendCandidateLookup.UserId = candidate.UserId;
                        friendCandidateLookup.Nickname = candidate.Nickname;
                        friendCandidateLookup.AvatarKey = candidate.AvatarKey;
                    }
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error("Error de conexión al buscar a un jugador por nickname.", sqlException);
                friendCandidateLookup.Status = FriendLookupStatus.DataFailure;
            }
            catch (DataException dataException)
            {
                _log.Error("La base de datos falló al buscar a un jugador por nickname.", dataException);
                friendCandidateLookup.Status = FriendLookupStatus.DataFailure;
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error("Entity Framework no pudo leer al jugador buscado por nickname.", invalidOperationException);
                friendCandidateLookup.Status = FriendLookupStatus.DataFailure;
            }

            return friendCandidateLookup;
        }

        public FriendshipRecordLookup FindFriendshipRecord(int userId, int otherUserId)
        {
            FriendshipRecordLookup friendshipRecordLookup;

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    IQueryable<FriendshipRow> rows =
                        from candidateRow in FriendshipRow.CreateQuery(context)
                        where (candidateRow.SenderUserId == userId && candidateRow.ReceiverUserId == otherUserId)
                            || (candidateRow.SenderUserId == otherUserId && candidateRow.ReceiverUserId == userId)
                        select candidateRow;
                    friendshipRecordLookup = FriendshipRow.CreateRecordLookup(rows.FirstOrDefault());
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error(string.Format(
                    "Error de conexión al buscar la amistad entre los jugadores {0} y {1}.",
                    userId,
                    otherUserId), sqlException);
                friendshipRecordLookup = new FriendshipRecordLookup();
            }
            catch (DataException dataException)
            {
                _log.Error(string.Format(
                    "La base de datos falló al buscar la amistad entre los jugadores {0} y {1}.",
                    userId,
                    otherUserId), dataException);
                friendshipRecordLookup = new FriendshipRecordLookup();
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error(
                    string.Format("Entity Framework no pudo leer la amistad entre los jugadores {0} y {1}.",
                        userId, otherUserId),
                    invalidOperationException);
                friendshipRecordLookup = new FriendshipRecordLookup();
            }

            return friendshipRecordLookup;
        }

        public FriendshipRecordLookup FindFriendshipRecordById(int friendshipId)
        {
            FriendshipRecordLookup friendshipRecordLookup;

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    IQueryable<FriendshipRow> rows =
                        from candidateRow in FriendshipRow.CreateQuery(context)
                        where candidateRow.FriendshipId == friendshipId
                        select candidateRow;
                    friendshipRecordLookup = FriendshipRow.CreateRecordLookup(rows.FirstOrDefault());
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error(string.Format(
                    "Error de conexión al buscar la solicitud de amistad {0}.", friendshipId), sqlException);
                friendshipRecordLookup = new FriendshipRecordLookup();
            }
            catch (DataException dataException)
            {
                _log.Error(string.Format(
                    "La base de datos falló al buscar la solicitud de amistad {0}.", friendshipId), dataException);
                friendshipRecordLookup = new FriendshipRecordLookup();
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error(
                    string.Format("Entity Framework no pudo leer la solicitud de amistad {0}.", friendshipId),
                    invalidOperationException);
                friendshipRecordLookup = new FriendshipRecordLookup();
            }

            return friendshipRecordLookup;
        }

        public PendingFriendRequestsLookup FindPendingFriendRequests(int userId)
        {
            PendingFriendRequestsLookup pendingFriendRequestsLookup;

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    IQueryable<FriendshipRow> pendingRows =
                        from row in FriendshipRow.CreateQuery(context)
                        where row.State == ValidationRules.PendingFriendshipState
                            && (row.SenderUserId == userId || row.ReceiverUserId == userId)
                        orderby row.RequestDate
                        select row;

                    pendingFriendRequestsLookup = new PendingFriendRequestsLookup
                    {
                        WasLookupSuccessful = true,
                        Requests = FriendshipRow.ConvertToPendingRequests(pendingRows.ToList(), userId)
                    };
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error(string.Format(
                    "Error de conexión al consultar las solicitudes pendientes del jugador {0}.", userId),
                    sqlException);
                pendingFriendRequestsLookup = new PendingFriendRequestsLookup();
            }
            catch (DataException dataException)
            {
                _log.Error(string.Format(
                    "La base de datos falló al consultar las solicitudes pendientes del jugador {0}.", userId),
                    dataException);
                pendingFriendRequestsLookup = new PendingFriendRequestsLookup();
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error(
                    string.Format("Entity Framework no pudo leer las solicitudes pendientes del jugador {0}.", userId),
                    invalidOperationException);
                pendingFriendRequestsLookup = new PendingFriendRequestsLookup();
            }

            return pendingFriendRequestsLookup;
        }

        public FriendshipWriteResult CreateFriendRequest(int senderUserId, int receiverUserId)
        {
            FriendshipWriteResult friendshipWriteResult = new FriendshipWriteResult
            {
                Status = FriendshipWriteStatus.DataFailure
            };

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    Friendship friendship = new Friendship
                    {
                        id_user_sender = senderUserId,
                        id_user_receiver = receiverUserId,
                        state = ValidationRules.PendingFriendshipState,
                        request_date = DateTime.UtcNow
                    };
                    context.Friendship.Add(friendship);
                    context.SaveChanges();

                    friendshipWriteResult.Status = FriendshipWriteStatus.Applied;
                    friendshipWriteResult.FriendshipId = friendship.id_friendship;
                }
            }
            catch (SqlException sqlException)
            {
                friendshipWriteResult = ResolveFriendRequestFailure(sqlException, senderUserId, receiverUserId);
            }
            catch (DataException dataException)
            {
                friendshipWriteResult = ResolveFriendRequestFailure(dataException, senderUserId, receiverUserId);
            }

            return friendshipWriteResult;
        }

        private static FriendshipWriteResult ResolveFriendRequestFailure(Exception writeFailure, int senderUserId,
            int receiverUserId)
        {
            FriendshipWriteResult friendshipWriteResult = new FriendshipWriteResult
            {
                Status = FriendshipWriteStatus.DataFailure
            };

            if (SqlErrorInspector.TryFindUniquenessErrorNumber(writeFailure, out _))
            {
                _log.Warn(string.Format(
                    "La pareja de jugadores {0} y {1} ya tenía una solicitud de amistad.",
                    senderUserId,
                    receiverUserId), writeFailure);
                friendshipWriteResult.Status = FriendshipWriteStatus.DuplicatePair;
            }
            else
            {
                _log.Error(string.Format(
                    "La base de datos falló al guardar la solicitud de amistad del jugador {0} al jugador {1}.",
                    senderUserId,
                    receiverUserId), writeFailure);
            }

            return friendshipWriteResult;
        }

        public FriendshipWriteStatus ReactivateFriendRequest(int friendshipId, int senderUserId, int receiverUserId)
        {
            const string Command = @"UPDATE dbo.Friendship
                                    SET state = @pendingState,
                                    id_user_sender = @senderUserId,
                                    id_user_receiver = @receiverUserId,
                                    request_date = @requestDate
                                    WHERE id_friendship = @friendshipId
                                    AND state = @rejectedState";

            SqlParameter[] parameters =
            {
                FriendshipWriteCommands.CreateStateParameter("@pendingState", ValidationRules.PendingFriendshipState),
                new SqlParameter("@senderUserId", SqlDbType.Int) { Value = senderUserId },
                new SqlParameter("@receiverUserId", SqlDbType.Int) { Value = receiverUserId },
                new SqlParameter("@requestDate", SqlDbType.DateTime2) { Value = DateTime.UtcNow },
                new SqlParameter("@friendshipId", SqlDbType.Int) { Value = friendshipId },
                FriendshipWriteCommands.CreateStateParameter("@rejectedState", ValidationRules.RejectedFriendshipState)
            };

            FriendshipWriteStatus friendshipWriteStatus = FriendshipWriteCommands.ExecuteFriendshipUpdate(
                Command,
                parameters,
                string.Format("reactivar la solicitud de amistad {0}", friendshipId));

            return friendshipWriteStatus;
        }

        public FriendshipWriteStatus AnswerFriendRequest(
            int friendshipId,
            int receiverUserId,
            FriendshipState newState)
        {
            const string Command = @"UPDATE dbo.Friendship
                                    SET state = @newState
                                    WHERE id_friendship = @friendshipId
                                    AND id_user_receiver = @receiverUserId
                                    AND state = @pendingState";

            SqlParameter[] parameters =
            {
                FriendshipWriteCommands.CreateStateParameter(
                    "@newState", FriendshipWriteCommands.ConvertToStateText(newState)),
                new SqlParameter("@friendshipId", SqlDbType.Int) { Value = friendshipId },
                new SqlParameter("@receiverUserId", SqlDbType.Int) { Value = receiverUserId },
                FriendshipWriteCommands.CreateStateParameter("@pendingState", ValidationRules.PendingFriendshipState)
            };

            FriendshipWriteStatus friendshipWriteStatus = FriendshipWriteCommands.ExecuteFriendshipUpdate(
                Command,
                parameters,
                string.Format("responder la solicitud de amistad {0}", friendshipId));

            return friendshipWriteStatus;
        }

        private sealed class FriendshipRow
        {
            public int FriendshipId { get; set; }

            public int SenderUserId { get; set; }

            public int ReceiverUserId { get; set; }

            public string SenderNickname { get; set; }

            public string ReceiverNickname { get; set; }

            public string SenderAvatarKey { get; set; }

            public string ReceiverAvatarKey { get; set; }

            public string State { get; set; }

            public DateTime RequestDate { get; set; }

            internal static IQueryable<FriendshipRow> CreateQuery(TLMG_DBEntities context)
            {
                IQueryable<FriendshipRow> friendshipRows =
                    from friendship in context.Friendship.AsNoTracking()
                    join sender in context.User.AsNoTracking() on friendship.id_user_sender equals sender.id_user
                    join receiver in context.User.AsNoTracking() on friendship.id_user_receiver equals receiver.id_user
                    select new FriendshipRow
                    {
                        FriendshipId = friendship.id_friendship,
                        SenderUserId = friendship.id_user_sender,
                        ReceiverUserId = friendship.id_user_receiver,
                        SenderNickname = sender.nickname,
                        ReceiverNickname = receiver.nickname,
                        SenderAvatarKey = sender.profile_image,
                        ReceiverAvatarKey = receiver.profile_image,
                        State = friendship.state,
                        RequestDate = friendship.request_date
                    };

                return friendshipRows;
            }

            internal static FriendshipRecordLookup CreateRecordLookup(FriendshipRow row)
            {
                FriendshipRecordLookup friendshipRecordLookup = new FriendshipRecordLookup
                {
                    Status = FriendLookupStatus.NotFound
                };

                if (row != null)
                {
                    friendshipRecordLookup.Status = FriendLookupStatus.Found;
                    friendshipRecordLookup.Record = new FriendshipRecord
                    {
                        FriendshipId = row.FriendshipId,
                        SenderUserId = row.SenderUserId,
                        ReceiverUserId = row.ReceiverUserId,
                        SenderNickname = row.SenderNickname,
                        ReceiverNickname = row.ReceiverNickname,
                        SenderAvatarKey = row.SenderAvatarKey,
                        ReceiverAvatarKey = row.ReceiverAvatarKey,
                        State = ConvertToFriendshipState(row.State)
                    };
                }

                return friendshipRecordLookup;
            }

            internal static List<PendingFriendRequest> ConvertToPendingRequests(List<FriendshipRow> rows, int userId)
            {
                List<PendingFriendRequest> pendingRequests = new List<PendingFriendRequest>();

                foreach (FriendshipRow row in rows)
                {
                    bool isIncoming = row.ReceiverUserId == userId;
                    int otherUserId = row.ReceiverUserId;
                    string otherNickname = row.ReceiverNickname;
                    string otherAvatarKey = row.ReceiverAvatarKey;

                    if (isIncoming)
                    {
                        otherUserId = row.SenderUserId;
                        otherNickname = row.SenderNickname;
                        otherAvatarKey = row.SenderAvatarKey;
                    }

                    pendingRequests.Add(new PendingFriendRequest
                    {
                        FriendshipId = row.FriendshipId,
                        OtherUserId = otherUserId,
                        OtherNickname = otherNickname,
                        OtherAvatarKey = otherAvatarKey,
                        IsIncoming = isIncoming
                    });
                }

                return pendingRequests;
            }

            private static FriendshipState ConvertToFriendshipState(string stateText)
            {
                FriendshipState friendshipState = FriendshipState.Pending;

                if (stateText == ValidationRules.AcceptedFriendshipState)
                {
                    friendshipState = FriendshipState.Accepted;
                }
                else if (stateText == ValidationRules.RejectedFriendshipState)
                {
                    friendshipState = FriendshipState.Rejected;
                }

                return friendshipState;
            }
        }

        private static class FriendshipWriteCommands
        {
            private const int StateColumnLength = 30;
            private const int SingleAffectedRow = 1;

            internal static FriendshipWriteStatus ExecuteFriendshipUpdate(
                string updateCommand,
                SqlParameter[] commandParameters,
                string operationDescription)
            {
                FriendshipWriteStatus friendshipWriteStatus;

                try
                {
                    using (TLMG_DBEntities context = new TLMG_DBEntities())
                    {
                        int affectedRows = context.Database.ExecuteSqlCommand(updateCommand, commandParameters);

                        if (affectedRows == SingleAffectedRow)
                        {
                            friendshipWriteStatus = FriendshipWriteStatus.Applied;
                        }
                        else
                        {
                            friendshipWriteStatus = FriendshipWriteStatus.StateChanged;
                        }
                    }
                }
                catch (SqlException sqlException)
                {
                    _log.Error(string.Format("Error de conexión al {0}.", operationDescription), sqlException);
                    friendshipWriteStatus = FriendshipWriteStatus.DataFailure;
                }
                catch (DataException dataException)
                {
                    _log.Error(string.Format("La base de datos falló al {0}.", operationDescription), dataException);
                    friendshipWriteStatus = FriendshipWriteStatus.DataFailure;
                }

                return friendshipWriteStatus;
            }

            internal static SqlParameter CreateStateParameter(string parameterName, string stateText)
            {
                SqlParameter stateParameter = new SqlParameter(parameterName, SqlDbType.VarChar, StateColumnLength)
                {
                    Value = stateText
                };

                return stateParameter;
            }

            internal static string ConvertToStateText(FriendshipState friendshipState)
            {
                string stateText = ValidationRules.PendingFriendshipState;

                if (friendshipState == FriendshipState.Accepted)
                {
                    stateText = ValidationRules.AcceptedFriendshipState;
                }
                else if (friendshipState == FriendshipState.Rejected)
                {
                    stateText = ValidationRules.RejectedFriendshipState;
                }

                return stateText;
            }
        }
    }
}