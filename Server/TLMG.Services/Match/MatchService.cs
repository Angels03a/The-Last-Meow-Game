using System;
using System.Collections.Generic;

using log4net;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Services.Helpers;
using TLMG.Services.Sessions;

namespace TLMG.Services.Match
{
    public sealed class MatchService
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(MatchService));

        private readonly IMatchRegistry _sessionRegistry;

        public MatchService(IMatchRegistry sessionRegistry)
        {
            _sessionRegistry = sessionRegistry;
        }

        public ResultWithNotification<OperationResult> SubscribeToMatch(
            SessionChannelCaller caller, Guid matchId, IMatchManagerCallback callback)
        {
            MatchDelivery matchDelivery = _sessionRegistry.SubscribeToMatch(caller, matchId, callback);
            ResultWithNotification<OperationResult> subscribeToMatchResult = CreateResult(matchDelivery);

            if (subscribeToMatchResult.OperationResult.IsSuccess)
            {
                _log.InfoFormat("Un jugador se suscribió a la partida {0}.", matchId);
            }

            return subscribeToMatchResult;
        }

        public ResultWithNotification<OperationResult> TryCatchFugitiveKitten(SessionChannelCaller caller)
        {
            ResultWithNotification<OperationResult> catchResult =
                CreateResult(_sessionRegistry.TryCatchFugitiveKitten(caller));

            return catchResult;
        }

        public ResultWithNotification<OperationResult> CheckFugitiveKittenDeadline(SessionChannelCaller caller)
        {
            ResultWithNotification<OperationResult> deadlineResult =
                CreateResult(_sessionRegistry.CheckFugitiveKittenDeadline(caller));

            return deadlineResult;
        }

        public ResultWithNotification<OperationResult> PlaceCard(SessionChannelCaller caller, MatchCardKind card)
        {
            MatchDelivery matchDelivery = _sessionRegistry.PlaceCard(caller, card);
            ResultWithNotification<OperationResult> placeCardResult = CreateResult(matchDelivery);

            return placeCardResult;
        }

        public ResultWithNotification<OperationResult> PlaceBet(SessionChannelCaller caller, int betValue)
        {
            MatchDelivery matchDelivery = _sessionRegistry.PlaceBet(caller, betValue);
            ResultWithNotification<OperationResult> placeBetResult = CreateResult(matchDelivery);

            return placeBetResult;
        }

        public ResultWithNotification<OperationResult> WithdrawFromBet(SessionChannelCaller caller)
        {
            MatchDelivery matchDelivery = _sessionRegistry.WithdrawFromBet(caller);
            ResultWithNotification<OperationResult> withdrawFromBetResult = CreateResult(matchDelivery);

            return withdrawFromBetResult;
        }

        public ResultWithNotification<OperationResult> RevealCard(SessionChannelCaller caller, int pileOwnerUserId)
        {
            MatchDelivery matchDelivery = _sessionRegistry.RevealCard(caller, pileOwnerUserId);
            ResultWithNotification<OperationResult> revealCardResult = CreateResult(matchDelivery);

            return revealCardResult;
        }

        public ResultWithNotification<OperationResult> ChoosePunishmentCard(SessionChannelCaller caller, int cardIndex)
        {
            MatchDelivery matchDelivery = _sessionRegistry.ChoosePunishmentCard(caller, cardIndex);
            ResultWithNotification<OperationResult> choosePunishmentCardResult = CreateResult(matchDelivery);

            return choosePunishmentCardResult;
        }

        public IReadOnlyList<Action> RemoveMatchChannel(string channelId, IMatchManagerCallback closedCallback)
        {
            IReadOnlyList<MatchViewDelivery> deliveries;

            if (_sessionRegistry.RemoveMatchChannel(channelId, closedCallback, out deliveries))
            {
                _log.InfoFormat("Se quitó la suscripción del canal de partida {0}.", channelId);
            }

            IReadOnlyList<Action> notifications = SessionNotificationHelper.CreateMatchViewNotifications(deliveries);

            return notifications;
        }

        private static ResultWithNotification<OperationResult> CreateResult(MatchDelivery matchDelivery)
        {
            OperationResult operationResult = new OperationResult
            {
                IsSuccess = matchDelivery != null && matchDelivery.IsSuccess,
                ErrorKey = string.Empty
            };

            if (!operationResult.IsSuccess)
            {
                operationResult.ErrorKey = matchDelivery?.ErrorKey;

                if (string.IsNullOrWhiteSpace(operationResult.ErrorKey))
                {
                    operationResult.ErrorKey = ErrorKeys.Common.Unexpected;
                }

                _log.WarnFormat("Se rechazó una operación de partida: {0}.", operationResult.ErrorKey);
            }

            IReadOnlyList<Action> notifications = Array.Empty<Action>();

            if (matchDelivery?.ViewDeliveries != null)
            {
                notifications = SessionNotificationHelper.CreateMatchViewNotifications(matchDelivery.ViewDeliveries);
            }

            ResultWithNotification<OperationResult> matchResult =
                new ResultWithNotification<OperationResult>(operationResult, notifications);

            return matchResult;
        }
    }
}