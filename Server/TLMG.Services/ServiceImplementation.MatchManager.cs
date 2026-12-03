using System;
using System.ServiceModel;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Services.Sessions;

namespace TLMG.Services
{
    public partial class ServiceImplementation : IMatchManager
    {
        private bool _isMatchChannelObserved;
        private string _matchChannelId;
        private IMatchManagerCallback _matchCallback;

        public void SubscribeToMatch(string sessionToken, Guid matchId)
        {
            SafeNotifyAll(_sessionRegistry.EvaluateConnectionDeadlines());
            LogChannelOperation("Match", "SubscribeToMatch", sessionToken);
            IMatchManagerCallback callback = GetMatchCallback();

            ResultWithNotification<OperationResult> subscribeToMatchResult =
                _matchService.SubscribeToMatch(CreateMatchCaller(sessionToken), matchId, callback);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(subscribeToMatchResult.Notifications);

            void NotifyCaller()
            {
                callback.SubscribeToMatchResult(subscribeToMatchResult.OperationResult);
            }
        }

        public void TryCatchFugitiveKitten(string sessionToken)
        {
            IMatchManagerCallback callback = GetMatchCallback();

            ResultWithNotification<OperationResult> kittenCatchAttemptResult =
                _matchService.TryCatchFugitiveKitten(CreateMatchCaller(sessionToken));

            SafeNotify(NotifyCaller);
            SafeNotifyAll(kittenCatchAttemptResult.Notifications);

            void NotifyCaller()
            {
                callback.TryCatchFugitiveKittenResult(kittenCatchAttemptResult.OperationResult);
            }
        }

        public void CheckFugitiveKittenDeadline(string sessionToken)
        {
            IMatchManagerCallback callback = GetMatchCallback();

            ResultWithNotification<OperationResult> kittenDeadlineCheckResult =
                _matchService.CheckFugitiveKittenDeadline(CreateMatchCaller(sessionToken));

            SafeNotify(NotifyCaller);
            SafeNotifyAll(kittenDeadlineCheckResult.Notifications);

            void NotifyCaller()
            {
                callback.CheckFugitiveKittenDeadlineResult(kittenDeadlineCheckResult.OperationResult);
            }
        }

        public void PlaceCard(string sessionToken, MatchCardKind cardKind)
        {
            LogChannelOperation("Match", "PlaceCard", sessionToken);
            IMatchManagerCallback callback = GetMatchCallback();

            ResultWithNotification<OperationResult> placeCardResult =
                _matchService.PlaceCard(CreateMatchCaller(sessionToken), cardKind);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(placeCardResult.Notifications);

            void NotifyCaller()
            {
                callback.PlaceCardResult(placeCardResult.OperationResult);
            }
        }

        public void PlaceBet(string sessionToken, int betValue)
        {
            LogChannelOperation("Match", "PlaceBet", sessionToken);
            IMatchManagerCallback callback = GetMatchCallback();

            ResultWithNotification<OperationResult> placeBetResult =
                _matchService.PlaceBet(CreateMatchCaller(sessionToken), betValue);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(placeBetResult.Notifications);

            void NotifyCaller()
            {
                callback.PlaceBetResult(placeBetResult.OperationResult);
            }
        }

        public void WithdrawFromBet(string sessionToken)
        {
            LogChannelOperation("Match", "WithdrawFromBet", sessionToken);
            IMatchManagerCallback callback = GetMatchCallback();

            ResultWithNotification<OperationResult> withdrawFromBetResult =
                _matchService.WithdrawFromBet(CreateMatchCaller(sessionToken));

            SafeNotify(NotifyCaller);
            SafeNotifyAll(withdrawFromBetResult.Notifications);

            void NotifyCaller()
            {
                callback.WithdrawFromBetResult(withdrawFromBetResult.OperationResult);
            }
        }

        public void RevealCard(string sessionToken, int pileOwnerUserId)
        {
            LogChannelOperation("Match", "RevealCard", sessionToken);
            IMatchManagerCallback callback = GetMatchCallback();

            ResultWithNotification<OperationResult> revealCardResult =
                _matchService.RevealCard(CreateMatchCaller(sessionToken), pileOwnerUserId);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(revealCardResult.Notifications);

            void NotifyCaller()
            {
                callback.RevealCardResult(revealCardResult.OperationResult);
            }
        }

        public void ChoosePunishmentCard(string sessionToken, int cardIndex)
        {
            LogChannelOperation("Match", "ChoosePunishmentCard", sessionToken);
            IMatchManagerCallback callback = GetMatchCallback();

            ResultWithNotification<OperationResult> choosePunishmentCardResult =
                _matchService.ChoosePunishmentCard(CreateMatchCaller(sessionToken), cardIndex);

            SafeNotify(NotifyCaller);
            SafeNotifyAll(choosePunishmentCardResult.Notifications);

            void NotifyCaller()
            {
                callback.ChoosePunishmentCardResult(choosePunishmentCardResult.OperationResult);
            }
        }

        private IMatchManagerCallback GetMatchCallback()
        {
            ObserveMatchChannel();

            return _matchCallback;
        }

        private SessionChannelCaller CreateMatchCaller(string sessionToken)
        {
            SessionChannelCaller matchCaller = new SessionChannelCaller(sessionToken, _matchChannelId);

            return matchCaller;
        }

        private void ObserveMatchChannel()
        {
            if (!_isMatchChannelObserved)
            {
                IContextChannel matchChannel = OperationContext.Current.Channel;
                _matchChannelId = matchChannel.SessionId;
                _matchCallback = OperationContext.Current.GetCallbackChannel<IMatchManagerCallback>();
                matchChannel.Closed += OnMatchChannelClosed;
                matchChannel.Faulted += OnMatchChannelFaulted;
                _isMatchChannelObserved = true;
            }
        }

        private void OnMatchChannelClosed(object sender, EventArgs eventArguments)
        {
            LogChannelEnd("Match", "Closed", sender);
            OnMatchChannelEnded(sender, eventArguments);
        }

        private void OnMatchChannelFaulted(object sender, EventArgs eventArguments)
        {
            LogChannelEnd("Match", "Faulted", sender);
            OnMatchChannelEnded(sender, eventArguments);
        }

        private void OnMatchChannelEnded(object sender, EventArgs eventArguments)
        {
            SafeNotifyAll(_matchService.RemoveMatchChannel(_matchChannelId, _matchCallback));
        }

        void IMatchManager.MatchHeartbeat(string sessionToken, int sequence, int confirmedSequence)
        {
            IMatchManagerCallback callback =
                OperationContext.Current.GetCallbackChannel<IMatchManagerCallback>();
            SessionChannelCaller caller = new SessionChannelCaller(sessionToken, _matchChannelId);
            HeartbeatPulse pulse = new HeartbeatPulse(HeartbeatChannel.Match, sequence, confirmedSequence);
            SafeNotifyAll(_sessionRegistry.ProcessHeartbeat(caller, pulse, callback.MatchHeartbeatEcho));
        }
    }
}