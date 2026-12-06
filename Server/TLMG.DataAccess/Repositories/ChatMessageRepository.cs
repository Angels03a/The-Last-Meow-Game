using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;

using log4net;

using TLMG.DataAccess.DatabaseModel;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;

namespace TLMG.DataAccess.Repositories
{
    public class ChatMessageRepository : IChatMessageRepository
    {
        private const string InsertChatMessageCommand =
            "EXEC dbo.InsertChatMessage @id_user, @scope, @id_game, @room_number, @text_message, @sent_at_utc";

        private const string UserIdParameterName = "@id_user";
        private const string ScopeParameterName = "@scope";
        private const string GameIdParameterName = "@id_game";
        private const string RoomNumberParameterName = "@room_number";
        private const string TextParameterName = "@text_message";
        private const string SentAtParameterName = "@sent_at_utc";

        private const int ScopeMaximumLength = 10;
        private const string LobbyScopeText = "LOBBY";
        private const string MatchScopeText = "MATCH";

        private const string SavedStatusText = "Saved";
        private const string InvalidTextStatusText = "InvalidText";
        private const string UserNotFoundStatusText = "UserNotFound";
        private const string InvalidContextStatusText = "InvalidContext";

        private const string SaveFailureFormat =
            "Falló el guardado del mensaje de chat del jugador {0} o la lectura de su estado; resultado devuelto: {1}.";

        private static readonly ILog _log = LogManager.GetLogger(typeof(ChatMessageRepository));

        public ChatMessageSaveStatus SaveChatMessage(ChatMessageRecord chatMessageRecord)
        {
            ChatMessageSaveStatus chatMessageSaveStatus = ChatMessageSaveStatus.DataFailure;

            try
            {
                using (TLMG_DBEntities context = new TLMG_DBEntities())
                {
                    chatMessageSaveStatus = ExecuteInsert(context, chatMessageRecord);
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error(string.Format(SaveFailureFormat, chatMessageRecord.UserId, chatMessageSaveStatus),
                    sqlException);
            }
            catch (DataException dataException)
            {
                _log.Error(string.Format(SaveFailureFormat, chatMessageRecord.UserId, chatMessageSaveStatus),
                    dataException);
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Error(string.Format(SaveFailureFormat, chatMessageRecord.UserId, chatMessageSaveStatus),
                    invalidOperationException);
            }

            return chatMessageSaveStatus;
        }

        private static ChatMessageSaveStatus ExecuteInsert(TLMG_DBEntities context,
            ChatMessageRecord chatMessageRecord)
        {
            string chatMessageInsertStatus = null;
            InsertChatMessageResult insertChatMessageResult = context.Database
                .SqlQuery<InsertChatMessageResult>(InsertChatMessageCommand, CreateInsertParameters(chatMessageRecord))
                .FirstOrDefault();

            if (insertChatMessageResult != null)
            {
                chatMessageInsertStatus = insertChatMessageResult.Status;
            }

            ChatMessageSaveStatus chatMessageSaveStatus = ConvertToSaveStatus(chatMessageInsertStatus);

            return chatMessageSaveStatus;
        }

        private static SqlParameter[] CreateInsertParameters(ChatMessageRecord chatMessageRecord)
        {
            SqlParameter scopeParameter = CreateParameter(
                ScopeParameterName, SqlDbType.VarChar, ConvertToScopeText(chatMessageRecord.Scope));
            scopeParameter.Size = ScopeMaximumLength;

            SqlParameter textParameter = CreateParameter(
                TextParameterName, SqlDbType.NVarChar, chatMessageRecord.Text);
            textParameter.Size = ValidationRules.ChatMaximumMessageLengthCharacters;

            SqlParameter[] insertParameters = new SqlParameter[]
            {
                CreateParameter(UserIdParameterName, SqlDbType.Int, chatMessageRecord.UserId),
                scopeParameter,
                CreateParameter(GameIdParameterName, SqlDbType.Int, ToDatabaseValue(chatMessageRecord.GameId)),
                CreateParameter(
                    RoomNumberParameterName, SqlDbType.Int, ToDatabaseValue(chatMessageRecord.RoomNumber)),
                textParameter,
                CreateParameter(SentAtParameterName, SqlDbType.DateTime2, chatMessageRecord.SentAtUtc)
            };

            return insertParameters;
        }

        private static SqlParameter CreateParameter(string parameterName, SqlDbType parameterType, object value)
        {
            SqlParameter sqlParameter = new SqlParameter(parameterName, parameterType)
            {
                Value = value
            };

            return sqlParameter;
        }

        private static object ToDatabaseValue(int? value)
        {
            object databaseValue = DBNull.Value;

            if (value.HasValue)
            {
                databaseValue = value.Value;
            }

            return databaseValue;
        }

        private static string ConvertToScopeText(ChatMessageScope chatMessageScope)
        {
            string scopeText = LobbyScopeText;

            if (chatMessageScope == ChatMessageScope.Match)
            {
                scopeText = MatchScopeText;
            }

            return scopeText;
        }

        private static ChatMessageSaveStatus ConvertToSaveStatus(string chatMessageInsertStatus)
        {
            ChatMessageSaveStatus chatMessageSaveStatus = ChatMessageSaveStatus.DataFailure;

            if (chatMessageInsertStatus == SavedStatusText)
            {
                chatMessageSaveStatus = ChatMessageSaveStatus.Saved;
            }
            else if (chatMessageInsertStatus == InvalidTextStatusText)
            {
                chatMessageSaveStatus = ChatMessageSaveStatus.InvalidText;
            }
            else if (chatMessageInsertStatus == UserNotFoundStatusText)
            {
                chatMessageSaveStatus = ChatMessageSaveStatus.UserNotFound;
            }
            else if (chatMessageInsertStatus == InvalidContextStatusText)
            {
                chatMessageSaveStatus = ChatMessageSaveStatus.InvalidContext;
            }
            else
            {
                _log.WarnFormat(
                    "El procedimiento InsertChatMessage devolvió un estado no reconocido: {0}.",
                    chatMessageInsertStatus);
            }

            return chatMessageSaveStatus;
        }

        private sealed class InsertChatMessageResult
        {
            public string Status { get; set; }
        }
    }
}