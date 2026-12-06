using log4net;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Authorization;
using TLMG.Domain.Constants;
using TLMG.Domain.Entities;
using TLMG.Domain.Repositories;
using TLMG.Domain.Validators;
using TLMG.Services.Sessions;

namespace TLMG.Services.Accounts
{
    public class PlayerProfileService
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(PlayerProfileService));

        private readonly IPlayerProfileRepository _playerProfileRepository;
        private readonly ISessionIdentityProvider _sessionIdentityProvider;
        private readonly ISessionAuthorizer _sessionAuthorizer;

        public PlayerProfileService(
            IPlayerProfileRepository playerProfileRepository,
            ISessionIdentityProvider sessionIdentityProvider,
            ISessionAuthorizer sessionAuthorizer)
        {
            _playerProfileRepository = playerProfileRepository;
            _sessionIdentityProvider = sessionIdentityProvider;
            _sessionAuthorizer = sessionAuthorizer;
        }

        public PlayerProfile GetProfile(string sessionToken)
        {
            PlayerProfile profileResult = new PlayerProfile
            {
                ErrorKey = ErrorKeys.Common.Unexpected
            };
            SessionAuthorization authorization = _sessionAuthorizer.Authorize(
                sessionToken, SystemPermission.ManageProfile);

            if (authorization.Status != AuthorizationStatus.Granted)
            {
                profileResult.ErrorKey = authorization.ErrorKey;
            }
            else
            {
                PlayerProfileLookup profileLookup = _playerProfileRepository.FindProfileByUserId(authorization.UserId);

                if (profileLookup == null)
                {
                    _log.Warn("La consulta del perfil no devolvió un resultado.");
                    profileResult.ErrorKey = ErrorKeys.Profile.DataModel;
                }
                else if (profileLookup.Status == PlayerProfileLookupStatus.Found)
                {
                    ApplyProfileLookup(profileLookup, profileResult);
                }
                else if (profileLookup.Status == PlayerProfileLookupStatus.NotFound)
                {
                    profileResult.ErrorKey = ErrorKeys.Common.InvalidSession;
                }
                else if (profileLookup.Status == PlayerProfileLookupStatus.DataFailure)
                {
                    profileResult.ErrorKey = ErrorKeys.Profile.DataModel;
                }
            }

            return profileResult;
        }

        public OperationResult UpdateProfile(PlayerProfileChanges updateProfileRequest)
        {
            OperationResult updateResult = new OperationResult { ErrorKey = ErrorKeys.Common.Unexpected };
            PlayerProfileUpdate profileUpdate = CreateProfileUpdate(updateProfileRequest);
            string validationErrorKey;

            if (PlayerProfileValidator.TryValidateProfileUpdate(profileUpdate, out validationErrorKey))
            {
                updateResult = SaveProfileUpdate(updateProfileRequest.SessionToken, profileUpdate);
            }
            else
            {
                updateResult.ErrorKey = validationErrorKey;
            }

            return updateResult;
        }

        private static void ApplyProfileLookup(PlayerProfileLookup profileLookup, PlayerProfile playerProfile)
        {
            const int MinimumRank = 1;
            int initialStatisticValue = ValidationRules.InitialStatisticValue;
            bool hasValidStatistics = HasValidTotals(profileLookup, initialStatisticValue)
                && profileLookup.PersonalRank >= MinimumRank;

            if (hasValidStatistics)
            {
                playerProfile.Nickname = profileLookup.Nickname;
                playerProfile.Email = profileLookup.Email;
                playerProfile.AvatarKey = AvatarCatalog.NormalizeKey(profileLookup.AvatarKey);
                playerProfile.PasswordChangedAtUtc = profileLookup.PasswordChangedAtUtc;
                playerProfile.TotalPoints = profileLookup.TotalPoints;
                playerProfile.TotalWins = profileLookup.TotalWins;
                playerProfile.TotalGamesPlayed = profileLookup.TotalGamesPlayed;
                playerProfile.PersonalRank = profileLookup.PersonalRank;
                playerProfile.IsSuccess = true;
                playerProfile.ErrorKey = string.Empty;
            }
            else
            {
                playerProfile.ErrorKey = ErrorKeys.Profile.DataModel;
                _log.Warn("La consulta del perfil devolvió estadísticas inválidas.");
            }
        }

        private static PlayerProfileUpdate CreateProfileUpdate(PlayerProfileChanges updateProfileRequest)
        {
            PlayerProfileUpdate profileUpdate = null;

            if (updateProfileRequest != null)
            {
                profileUpdate = new PlayerProfileUpdate
                {
                    Nickname = updateProfileRequest.Nickname,
                    AvatarKey = updateProfileRequest.AvatarKey
                };
            }

            return profileUpdate;
        }

        private OperationResult SaveProfileUpdate(string sessionToken, PlayerProfileUpdate profileUpdate)
        {
            OperationResult updateResult = new OperationResult { ErrorKey = ErrorKeys.Common.Unexpected };
            SessionAuthorization authorization = _sessionAuthorizer.Authorize(
                sessionToken, SystemPermission.ManageProfile);

            if (authorization.Status != AuthorizationStatus.Granted)
            {
                updateResult.ErrorKey = authorization.ErrorKey;
            }
            else
            {
                PlayerExistenceLookupStatus existenceStatus =
                    _playerProfileRepository.FindNicknameExistenceStatusForOtherUsers(
                        authorization.UserId, profileUpdate.Nickname);

                if (existenceStatus == PlayerExistenceLookupStatus.NotFound)
                {
                    updateResult = PersistProfile(sessionToken, authorization.UserId, profileUpdate);
                }
                else if (existenceStatus == PlayerExistenceLookupStatus.Exists)
                {
                    updateResult.ErrorKey = ErrorKeys.Profile.NicknameTaken;
                }
                else if (existenceStatus == PlayerExistenceLookupStatus.DataFailure)
                {
                    updateResult.ErrorKey = ErrorKeys.Profile.DataModel;
                }
            }

            return updateResult;
        }

        private OperationResult PersistProfile(string sessionToken, int userId, PlayerProfileUpdate profileUpdate)
        {
            PlayerProfileUpdateStatus updateStatus = _playerProfileRepository.UpdateProfile(userId, profileUpdate);
            OperationResult updateResult = new OperationResult { ErrorKey = ErrorKeys.Common.Unexpected };

            if (updateStatus == PlayerProfileUpdateStatus.Updated)
            {
                if (!_sessionIdentityProvider.TryUpdateProfile(sessionToken, profileUpdate.Nickname,
                    profileUpdate.AvatarKey))
                {
                    _log.Info("El perfil se guardó después de finalizar la sesión.");
                }
                updateResult.IsSuccess = true;
                updateResult.ErrorKey = string.Empty;
                _log.InfoFormat("El jugador {0} actualizó su perfil.", userId);
            }
            else if (updateStatus == PlayerProfileUpdateStatus.NicknameTaken)
            {
                updateResult.ErrorKey = ErrorKeys.Profile.NicknameTaken;
            }
            else if (updateStatus == PlayerProfileUpdateStatus.PlayerNotFound)
            {
                updateResult.ErrorKey = ErrorKeys.Common.InvalidSession;
            }
            else if (updateStatus == PlayerProfileUpdateStatus.DataFailure)
            {
                updateResult.ErrorKey = ErrorKeys.Profile.DataModel;
            }

            return updateResult;
        }

        private static bool HasValidTotals(PlayerProfileLookup profileLookup, int initialStatisticValue)
        {
            return HasInitialTotals(profileLookup, initialStatisticValue)
                && profileLookup.TotalGamesPlayed >= profileLookup.TotalWins;
        }

        private static bool HasInitialTotals(PlayerProfileLookup profileLookup, int initialStatisticValue)
        {
            return profileLookup.TotalPoints >= initialStatisticValue
                && profileLookup.TotalWins >= initialStatisticValue;
        }
    }
}