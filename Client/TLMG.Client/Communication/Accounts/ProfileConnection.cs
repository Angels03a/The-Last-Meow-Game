using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class ProfileConnection : IProfileConnection
    {
        private const string ProfileConnectionErrorKey = "Profile_NetworkError";
        private const string ProfileUnexpectedErrorKey = "Profile_DataModelError";
        private const string InvalidSessionErrorKey = "Common_InvalidSessionError";

        private readonly IProfileSessionContext _session;
        private readonly RequestSender _requestSender;

        internal ProfileConnection(IProfileSessionContext session, Action notifyTransportFailure)
        {
            _session = session;
            _requestSender = new RequestSender(ProfileConnectionErrorKey, ProfileUnexpectedErrorKey,
                notifyTransportFailure);
        }

        public bool IsGuestSession { get { return _session.IsGuestSession; } }

        public int PlayerUserId { get { return _session.PlayerUserId; } }

        public string PlayerNickname { get { return _session.PlayerNickname; } }

        public PlayerProfile GetPlayerProfile()
        {
            PlayerProfile profileResult;

            if (_session.HasRegisteredSession)
            {
                PlayerProfile SendProfileQuery(UsersManagerClient usersClient)
                {
                    PlayerProfile result = usersClient.GetPlayerProfile(_session.SessionToken);

                    return result;
                }

                profileResult = _requestSender.Send<UsersManagerClient, PlayerProfile>(
                    SendProfileQuery, "obtener el perfil del jugador");
            }
            else
            {
                profileResult = OperationResultNormalizer.CreateFailure<PlayerProfile>(
                    InvalidSessionErrorKey);
            }

            return profileResult;
        }

        public OperationResult UpdatePlayerProfile(string nickname, string avatarKey)
        {
            OperationResult updateResult;

            if (_session.HasRegisteredSession)
            {
                PlayerProfileChanges updateProfileRequest = new PlayerProfileChanges
                {
                    SessionToken = _session.SessionToken,
                    Nickname = nickname,
                    AvatarKey = avatarKey
                };

                OperationResult SendProfileUpdate(UsersManagerClient usersClient)
                {
                    OperationResult result = usersClient.UpdatePlayerProfile(updateProfileRequest);

                    return result;
                }

                updateResult = _requestSender.Send<UsersManagerClient, OperationResult>(
                    SendProfileUpdate, "actualizar el perfil del jugador");

                if (updateResult.IsSuccess)
                {
                    _session.UpdateNickname(nickname);
                }
            }
            else
            {
                updateResult = OperationResultNormalizer.CreateFailure<OperationResult>(InvalidSessionErrorKey);
            }

            return updateResult;
        }
    }
}