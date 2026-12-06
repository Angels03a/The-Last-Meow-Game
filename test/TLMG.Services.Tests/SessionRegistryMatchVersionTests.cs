using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Services.Match;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryMatchVersionTests
    {
        private const int MinimumPlayerCount = 3;
        private const int EightCardsPerPlayer = 8;
        private const int OneVersion = 1;
        private const int TwoVersions = 2;
        private const int ThreeVersions = 3;
        private const int TwoSubscribers = 2;
        private const int FirstPlayerIndex = 0;
        private const int SecondPlayerIndex = 1;
        private const int ThirdPlayerIndex = 2;
        private const int FirstCardIndex = 0;

        private const int ClockStepSeconds = 1;
        private const int PulseGapSeconds = 3;
        private const int JustPastLinkSilenceMilliseconds = 3100;
        private const int ReconnectGraceSeconds = 15;
        private const int FugitiveKittenLimitSeconds = 15;
        private const int HeartbeatPeriodSeconds = 2;
        private const int HalfSecondMilliseconds = 500;
        private const int CatchableMilliseconds = 900;
        private const int SecondsBeforePunishedPlayerLeaves = 4;
        private const int SecondsUntilPunishedPlayerReturns = 8;
        private const int SecondsBeforeRemainingTimeEnds = 5;
        private const int SecondsPastRemainingTime = 2;
        private const int LinkSilenceSeconds = 9;
        private const int SecondsPastOriginalLimit = ValidationRules.PunishmentChoiceSeconds + HeartbeatPeriodSeconds;
        private const int SecondsLeftAtTheSilentLoss = ValidationRules.PunishmentChoiceSeconds - LinkSilenceSeconds;
        private const string ReconnectionPendingErrorKey = "Match_ReconnectionPending";

        private static readonly TimeSpan _punishmentLimit =
            TimeSpan.FromSeconds(ValidationRules.PunishmentChoiceSeconds);

        [Fact]
        public void SubscribeToMatch_RepeatedWithoutTransition_KeepsVersionAndDeliversOnlyOwnView()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.Place(scenario.UserIds[FirstPlayerIndex], MatchCardKind.Safe);
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[SecondPlayerIndex]);

            MatchDelivery firstRead = scenario.Subscribe(scenario.UserIds[SecondPlayerIndex]);
            MatchDelivery secondRead = scenario.Subscribe(scenario.UserIds[SecondPlayerIndex]);

            Assert.Single(firstRead.ViewDeliveries);
            Assert.Single(secondRead.ViewDeliveries);
            Assert.Equal(versionBefore, firstRead.ViewDeliveries[0].MatchView.Version);
            Assert.Equal(versionBefore, secondRead.ViewDeliveries[0].MatchView.Version);
        }

        [Fact]
        public void ChoosePunishmentCard_RejectedAfterExpiry_RaisesVersionOnceAndPublishesViews()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[ThirdPlayerIndex]);
            scenario.RandomSource.Enqueue(FirstCardIndex);
            scenario.Clock.Advance(_punishmentLimit);

            MatchDelivery delivery = scenario.Choose(scenario.UserIds[SecondPlayerIndex], FirstCardIndex);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NoPunishmentPending, delivery.ErrorKey);
            Assert.Equal(MinimumPlayerCount, delivery.ViewDeliveries.Count);
            AssertVersionOfAll(delivery.ViewDeliveries, versionBefore + OneVersion);
        }

        [Fact]
        public void EvaluateConnectionDeadlines_WithExpiredPunishment_RaisesVersionOnceAndNotifiesSubscribers()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[ThirdPlayerIndex]);
            scenario.RandomSource.Enqueue(FirstCardIndex);
            MatchLinkKeeper keeper = new MatchLinkKeeper(scenario);
            keeper.PulseEverySecondPair(ValidationRules.PunishmentChoiceSeconds, scenario.UserIds);
            Assert.All(scenario.UserIds, userId => Assert.Empty(scenario.CallbackOf(userId).Views));

            IReadOnlyList<Action> notifications = scenario.Registry.EvaluateConnectionDeadlines();
            MatchLinkKeeper.RunAll(notifications);

            Assert.Equal(MinimumPlayerCount, notifications.Count);
            Assert.All(scenario.UserIds, userId => Assert.Single(scenario.CallbackOf(userId).Views));
            Assert.All(scenario.UserIds, userId => Assert.Equal(
                versionBefore + OneVersion, scenario.CallbackOf(userId).LastView.Version));
            Assert.NotEqual(MatchRoundPhase.PunishmentPending, scenario.CallbackOf(scenario.UserIds[FirstPlayerIndex])
                .LastView.Phase);
        }

        [Fact]
        public void EvaluateConnectionDeadlines_WithoutChanges_KeepsVersionAndPublishesNothing()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[FirstPlayerIndex]);
            MatchLinkKeeper keeper = new MatchLinkKeeper(scenario);
            keeper.PulseEverySecondPair(HeartbeatPeriodSeconds * PulseGapSeconds, scenario.UserIds);

            IReadOnlyList<Action> notifications = scenario.Registry.EvaluateConnectionDeadlines();

            Assert.Empty(notifications);
            Assert.All(scenario.UserIds, userId => Assert.Empty(scenario.CallbackOf(userId).Views));
            Assert.Equal(versionBefore, scenario.ReadVersionAs(scenario.UserIds[FirstPlayerIndex]));
        }

        [Fact]
        public void EvaluateConnectionDeadlines_WithTwoLinksSilentInTheSameSweep_RaisesVersionOnce()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[FirstPlayerIndex]);
            MatchLinkKeeper keeper = new MatchLinkKeeper(scenario);
            scenario.Clock.Advance(TimeSpan.FromSeconds(PulseGapSeconds));
            keeper.Pulse(scenario.UserIds[FirstPlayerIndex]);
            scenario.Clock.Advance(TimeSpan.FromSeconds(PulseGapSeconds));
            keeper.Pulse(scenario.UserIds[FirstPlayerIndex]);
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(JustPastLinkSilenceMilliseconds));

            IReadOnlyList<Action> notifications = scenario.Registry.EvaluateConnectionDeadlines();
            MatchLinkKeeper.RunAll(notifications);

            Assert.Single(notifications);
            MatchCallbackStub remaining = scenario.CallbackOf(scenario.UserIds[FirstPlayerIndex]);
            Assert.Single(remaining.Views);
            Assert.Equal(versionBefore + OneVersion, remaining.LastView.Version);
            Assert.Empty(scenario.CallbackOf(scenario.UserIds[SecondPlayerIndex]).Views);
            Assert.Empty(scenario.CallbackOf(scenario.UserIds[ThirdPlayerIndex]).Views);
        }

        [Fact]
        public void RemoveMatchChannel_ForTwoPlayersOneByOne_RaisesVersionOncePerLoss()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int versionBefore = scenario.ReadVersionAs(scenario.UserIds[FirstPlayerIndex]);

            IReadOnlyList<MatchViewDelivery> firstLoss = CloseMatchChannel(scenario, SecondPlayerIndex);
            IReadOnlyList<MatchViewDelivery> secondLoss = CloseMatchChannel(scenario, ThirdPlayerIndex);

            Assert.Equal(TwoSubscribers, firstLoss.Count);
            AssertVersionOfAll(firstLoss, versionBefore + OneVersion);
            Assert.Single(secondLoss);
            AssertVersionOfAll(secondLoss, versionBefore + TwoVersions);
        }

        [Fact]
        public void EvaluateConnectionDeadlines_WhenGraceExpires_RaisesVersionOnceAndMarksPlayerAsGone()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int lostUserId = scenario.UserIds[SecondPlayerIndex];
            MatchLinkKeeper keeper = new MatchLinkKeeper(scenario);
            keeper.Pulse(scenario.UserIds[FirstPlayerIndex], scenario.UserIds[ThirdPlayerIndex]);
            CloseMatchChannel(scenario, SecondPlayerIndex);
            int versionAfterLoss = scenario.ReadVersionAs(scenario.UserIds[FirstPlayerIndex]);
            keeper.PulseEverySecondPair(ReconnectGraceSeconds - ClockStepSeconds,
                new[] { scenario.UserIds[FirstPlayerIndex], scenario.UserIds[ThirdPlayerIndex] });
            Assert.All(scenario.UserIds, userId => Assert.Empty(scenario.CallbackOf(userId).Views));
            scenario.Clock.Advance(TimeSpan.FromSeconds(ClockStepSeconds));

            IReadOnlyList<Action> notifications = scenario.Registry.EvaluateConnectionDeadlines();
            MatchLinkKeeper.RunAll(notifications);
            IReadOnlyList<Action> repeatedSweep = scenario.Registry.EvaluateConnectionDeadlines();

            MatchView view = scenario.CallbackOf(scenario.UserIds[FirstPlayerIndex]).LastView;
            Assert.Equal(versionAfterLoss + OneVersion, view.Version);
            Assert.True(view.Players.Single(player => player.UserId == lostUserId).HasLeftMatch);
            Assert.Empty(repeatedSweep);
            Assert.Equal(versionAfterLoss + OneVersion, scenario.ReadVersionAs(scenario.UserIds[FirstPlayerIndex]));
        }

        [Fact]
        public void PunishedPlayerLink_LostAndRestored_SuspendsAndResumesTheDeadlineWithOneVersionPerTransition()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            MatchView before = scenario.ReadViewAs(scenario.UserIds[ThirdPlayerIndex]);
            int punishedUserId = before.Punishment.PunishedUserId;
            int chooserUserId = before.Punishment.ChooserUserId;
            int bystanderUserId = scenario.UserIds.Single(
                userId => userId != punishedUserId && userId != chooserUserId);
            scenario.Clock.Advance(TimeSpan.FromSeconds(SecondsBeforePunishedPlayerLeaves));

            IReadOnlyList<MatchViewDelivery> loss = CloseMatchChannel(
                scenario, scenario.UserIds.ToList().IndexOf(punishedUserId));
            Assert.Equal(TwoSubscribers, loss.Count);
            AssertVersionOfAll(loss, before.Version + OneVersion);
            scenario.Clock.Advance(TimeSpan.FromSeconds(SecondsUntilPunishedPlayerReturns));
            MatchDelivery chooserAttempt = scenario.Choose(chooserUserId, FirstCardIndex);
            Assert.NotNull(chooserAttempt.ErrorKey);
            Assert.Empty(chooserAttempt.ViewDeliveries);

            MatchDelivery returned = scenario.Subscribe(punishedUserId);
            Assert.True(returned.IsSuccess);
            Assert.Null(returned.ErrorKey);
            Assert.Equal(MinimumPlayerCount, returned.ViewDeliveries.Count);
            AssertVersionOfAll(returned.ViewDeliveries, before.Version + TwoVersions);
            AssertPunishmentPending(returned.ViewDeliveries, true);
            scenario.Clock.Advance(TimeSpan.FromSeconds(SecondsBeforeRemainingTimeEnds));
            MatchView stillPending = scenario.ReadViewAs(bystanderUserId);
            Assert.Equal(before.Version + TwoVersions, stillPending.Version);
            Assert.Equal(MatchRoundPhase.PunishmentPending, stillPending.Phase);

            scenario.RandomSource.Enqueue(FirstCardIndex);
            scenario.Clock.Advance(TimeSpan.FromSeconds(SecondsPastRemainingTime));
            MatchDelivery expired = scenario.Subscribe(bystanderUserId);
            Assert.Equal(MinimumPlayerCount, expired.ViewDeliveries.Count);
            AssertVersionOfAll(expired.ViewDeliveries, before.Version + ThreeVersions);
            AssertPunishmentPending(expired.ViewDeliveries, false);
        }

        [Fact]
        public void ChooserLink_SilentDuringThePunishment_SuspendsAndResumesTheDeadlineWithOneVersionPerTransition()
        {
            MatchPlayScenario scenario = StartBlindPunishment();
            MatchView before = scenario.ReadViewAs(scenario.UserIds[ThirdPlayerIndex]);
            Assert.NotNull(before.Punishment);
            int punishedUserId = before.Punishment.PunishedUserId;
            int chooserUserId = before.Punishment.ChooserUserId;
            int bystanderUserId = scenario.UserIds.Single(userId => userId != punishedUserId
                && userId != chooserUserId);
            int[] connectedUserIds = { punishedUserId, bystanderUserId };
            MatchLinkKeeper keeper = new MatchLinkKeeper(scenario);
            int randomCallsBefore = scenario.RandomSource.CallCount;

            keeper.PulseEverySecondPair(SecondsPastOriginalLimit, connectedUserIds);
            MatchDelivery attempt = PlaceSafeCard(scenario, scenario.UserIds.ToList().IndexOf(bystanderUserId));

            Assert.All(connectedUserIds, userId => Assert.Single(scenario.CallbackOf(userId).Views));
            Assert.Empty(scenario.CallbackOf(chooserUserId).Views);
            foreach (int userId in connectedUserIds)
            {
                MatchView paused = scenario.CallbackOf(userId).LastView;
                Assert.Equal(before.Version + OneVersion, paused.Version);
                Assert.Equal(MatchRoundPhase.PunishmentPending, paused.Phase);
                Assert.Equal(before.RoundNumber, paused.RoundNumber);
                Assert.Equal(chooserUserId, Assert.Single(paused.ReconnectDeadlinesUtc.Keys));
                Assert.False(paused.CanChoosePunishmentCard);
            }

            Assert.False(attempt.IsSuccess);
            Assert.Equal(ReconnectionPendingErrorKey, attempt.ErrorKey);
            Assert.Empty(attempt.ViewDeliveries);
            Assert.Equal(randomCallsBefore, scenario.RandomSource.CallCount);
            MatchView stillPaused = scenario.ReadViewAs(bystanderUserId);
            Assert.Equal(before.Version + OneVersion, stillPaused.Version);
            Assert.Equal(MatchRoundPhase.PunishmentPending, stillPaused.Phase);
            Assert.Equal(before.Players.Select(player => player.HandCardCount),
                stillPaused.Players.Select(player => player.HandCardCount));

            MatchDelivery returned = scenario.Subscribe(chooserUserId);
            Assert.True(returned.IsSuccess);
            Assert.Null(returned.ErrorKey);
            Assert.Equal(MinimumPlayerCount, returned.ViewDeliveries.Count);
            AssertVersionOfAll(returned.ViewDeliveries, before.Version + TwoVersions);
            AssertPunishmentPending(returned.ViewDeliveries, true);
            scenario.RandomSource.Enqueue(FirstCardIndex);
            keeper.PulseEverySecondPair(SecondsLeftAtTheSilentLoss, scenario.UserIds);

            Assert.All(scenario.UserIds, userId => Assert.Equal(
                before.Version + ThreeVersions, scenario.CallbackOf(userId).LastView.Version));
            Assert.All(scenario.UserIds, userId => Assert.Equal(MatchPunishmentResolution.ChosenAtRandom,
                scenario.CallbackOf(userId).LastView.Challenge.PunishmentResolution));
            Assert.All(scenario.UserIds, userId => Assert.NotEqual(MatchRoundPhase.PunishmentPending,
                scenario.CallbackOf(userId).LastView.Phase));
        }

        [Fact]
        public void SubscribeToMatch_WithFugitiveKitten_RaisesVersionOnlyWhenTheLastFirstLinkArrives()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount, EightCardsPerPlayer);

            scenario.Subscribe(scenario.UserIds[FirstPlayerIndex]);
            int versionAfterFirstLink = KittenVersion(scenario);
            scenario.Subscribe(scenario.UserIds[SecondPlayerIndex]);
            int versionAfterSecondLink = KittenVersion(scenario);
            MatchDelivery lastLink = scenario.Subscribe(scenario.UserIds[ThirdPlayerIndex]);

            Assert.Equal(MatchPlayScenario.InitialVersion, versionAfterFirstLink);
            Assert.Equal(MatchPlayScenario.InitialVersion, versionAfterSecondLink);
            Assert.Equal(MinimumPlayerCount, lastLink.ViewDeliveries.Count);
            AssertVersionOfAll(lastLink.ViewDeliveries, MatchPlayScenario.InitialVersion + OneVersion);
            Assert.Equal(MatchPlayScenario.InitialVersion + OneVersion, KittenVersion(scenario));
        }

        [Fact]
        public void TryCatchFugitiveKitten_WithValidCatch_PublishesTheNewVersionToEverySubscriber()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount, EightCardsPerPlayer);
            scenario.SubscribeAll();
            int versionBefore = KittenVersion(scenario);
            int catcherUserId = scenario.UserIds[FirstPlayerIndex];
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(CatchableMilliseconds));

            MatchDelivery caught = scenario.Registry.TryCatchFugitiveKitten(scenario.MatchCallerOf(catcherUserId));

            Assert.True(caught.IsSuccess);
            Assert.Null(caught.ErrorKey);
            Assert.Equal(
                scenario.UserIds.Select(scenario.CallbackOf),
                caught.ViewDeliveries.Select(viewDelivery => viewDelivery.Callback));
            AssertVersionOfAll(caught.ViewDeliveries, versionBefore + OneVersion);
            Assert.All(caught.ViewDeliveries, viewDelivery => Assert.Equal(
                FugitiveKittenPhase.Caught, viewDelivery.MatchView.FugitiveKitten.KittenPhase));
            Assert.All(caught.ViewDeliveries, viewDelivery => Assert.Equal(
                catcherUserId, viewDelivery.MatchView.FugitiveKitten.WinnerUserId));
            Assert.Equal(versionBefore + OneVersion, KittenVersion(scenario));
        }

        [Fact]
        public void FugitiveKitten_DeadlineReached_RaisesVersionOnceAndRepeatedCheckOnlyReadsOwnView()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount, EightCardsPerPlayer);
            scenario.SubscribeAll();
            int versionBefore = KittenVersion(scenario);
            scenario.Clock.Advance(TimeSpan.FromSeconds(FugitiveKittenLimitSeconds));
            SessionChannelCaller caller = scenario.MatchCallerOf(scenario.UserIds[FirstPlayerIndex]);

            MatchDelivery first = scenario.Registry.CheckFugitiveKittenDeadline(caller);
            MatchDelivery repeated = scenario.Registry.CheckFugitiveKittenDeadline(caller);

            Assert.Equal(MinimumPlayerCount, first.ViewDeliveries.Count);
            AssertVersionOfAll(first.ViewDeliveries, versionBefore + OneVersion);
            Assert.Single(repeated.ViewDeliveries);
            Assert.Equal(versionBefore + OneVersion, repeated.ViewDeliveries[0].MatchView.Version);
            Assert.Equal(versionBefore + OneVersion, KittenVersion(scenario));
        }

        [Fact]
        public void FugitiveKitten_LinkLostAndRestored_RaisesVersionOncePerTransition()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount, EightCardsPerPlayer);
            scenario.SubscribeAll();
            int versionBefore = KittenVersion(scenario);
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(HalfSecondMilliseconds));

            IReadOnlyList<MatchViewDelivery> loss = CloseMatchChannel(scenario, SecondPlayerIndex);
            Assert.Equal(TwoSubscribers, loss.Count);
            Assert.Equal(versionBefore + OneVersion, KittenVersion(scenario));

            scenario.Clock.Advance(TimeSpan.FromSeconds(PulseGapSeconds));
            MatchDelivery returned = scenario.Subscribe(scenario.UserIds[SecondPlayerIndex]);
            Assert.Equal(MinimumPlayerCount, returned.ViewDeliveries.Count);
            Assert.Equal(versionBefore + TwoVersions, KittenVersion(scenario));
        }

        [Fact]
        public void PlaceCard_WhileFugitiveKittenInProgress_IsRejectedWithoutVersionChange()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount, EightCardsPerPlayer);
            scenario.SubscribeAll();
            int versionBefore = KittenVersion(scenario);

            MatchDelivery delivery = scenario.Place(scenario.UserIds[FirstPlayerIndex], MatchCardKind.Safe);

            Assert.NotNull(delivery);
            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.FugitiveKittenInProgress, delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
            Assert.Equal(versionBefore, KittenVersion(scenario));
        }

        [Fact]
        public void SessionReplacement_RecoveryContextAndRebind_RaiseVersionOnlyOnReplacementAndFirstRebind()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.UserIds[FirstPlayerIndex];
            int versionBefore = scenario.ReadVersionAs(userId);
            Assert.True(scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(userId, "Replacement"),
                out string newToken, out SessionEnd replaced));
            MatchCallbackStub newCallback = new MatchCallbackStub();
            SessionChannelCaller newCaller = new SessionChannelCaller(newToken, "replacement-match");

            bool hasContext = scenario.Registry.GetRecoveryContext(newToken).OperationResult.IsSuccess;
            scenario.Clock.Advance(TimeSpan.FromSeconds(PulseGapSeconds));
            MatchDelivery rebind = scenario.Registry.SubscribeToMatch(newCaller, scenario.MatchId, newCallback);
            MatchDelivery repeatedRebind = scenario.Registry.SubscribeToMatch(newCaller, scenario.MatchId, newCallback);

            Assert.Equal(TwoSubscribers, replaced.MatchViews.Count);
            AssertVersionOfAll(replaced.MatchViews, versionBefore + OneVersion);
            Assert.True(hasContext);
            Assert.Equal(MinimumPlayerCount, rebind.ViewDeliveries.Count);
            AssertVersionOfAll(rebind.ViewDeliveries, versionBefore + TwoVersions);
            Assert.Single(repeatedRebind.ViewDeliveries);
            Assert.Equal(versionBefore + TwoVersions, repeatedRebind.ViewDeliveries[0].MatchView.Version);
        }

        [Fact]
        public void RegistryOperations_InAMixedSequence_DeliverVersionsThatNeverDecreaseForAnySubscriber()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            Dictionary<MatchCallbackStub, List<int>> versionsByCallback =
                new Dictionary<MatchCallbackStub, List<int>>();
            CollectSubscriptionOfEveryPlayer(scenario, versionsByCallback);

            MatchDelivery accepted = PlaceSafeCard(scenario, FirstPlayerIndex);
            MatchDelivery rejected = PlaceSafeCard(scenario, FirstPlayerIndex);
            IReadOnlyList<MatchViewDelivery> loss = CloseMatchChannel(scenario, ThirdPlayerIndex);
            scenario.Clock.Advance(TimeSpan.FromSeconds(PulseGapSeconds));
            MatchDelivery returned = scenario.Subscribe(scenario.UserIds[ThirdPlayerIndex]);
            MatchDelivery repeated = scenario.Subscribe(scenario.UserIds[ThirdPlayerIndex]);
            MatchDelivery secondAccepted = PlaceSafeCard(scenario, SecondPlayerIndex);
            Collect(versionsByCallback, accepted.ViewDeliveries);
            Collect(versionsByCallback, rejected.ViewDeliveries);
            Collect(versionsByCallback, loss);
            Collect(versionsByCallback, returned.ViewDeliveries);
            Collect(versionsByCallback, repeated.ViewDeliveries);
            Collect(versionsByCallback, secondAccepted.ViewDeliveries);

            Assert.True(accepted.IsSuccess);
            Assert.Null(accepted.ErrorKey);
            Assert.Equal(MinimumPlayerCount, accepted.ViewDeliveries.Count);
            Assert.Equal(MatchErrorKeys.NotYourTurn, rejected.ErrorKey);
            Assert.Empty(rejected.ViewDeliveries);
            Assert.Equal(TwoSubscribers, loss.Count);
            Assert.True(returned.IsSuccess);
            Assert.Null(returned.ErrorKey);
            Assert.Equal(MinimumPlayerCount, returned.ViewDeliveries.Count);
            Assert.True(repeated.IsSuccess);
            Assert.Null(repeated.ErrorKey);
            Assert.Single(repeated.ViewDeliveries);
            Assert.True(secondAccepted.IsSuccess);
            Assert.Null(secondAccepted.ErrorKey);
            Assert.Equal(MinimumPlayerCount, versionsByCallback.Count);
            AssertNeverDecreasing(versionsByCallback);
            Assert.True(versionsByCallback.Values.All(versions => versions.Count > TwoVersions));
        }

        private static MatchPlayScenario StartBlindPunishment()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.ReachBlindPunishment();

            return scenario;
        }

        private static IReadOnlyList<MatchViewDelivery> CloseMatchChannel(MatchPlayScenario scenario, int playerIndex)
        {
            int userId = scenario.UserIds[playerIndex];
            IReadOnlyList<MatchViewDelivery> deliveries;
            bool wasRemoved = scenario.Registry.RemoveMatchChannel(
                MatchPlayScenario.MatchChannelPrefix + userId, scenario.CallbackOf(userId), out deliveries);
            Assert.True(wasRemoved);

            return deliveries;
        }

        private static void AssertVersionOfAll(IEnumerable<MatchViewDelivery> deliveries, int expectedVersion)
        {
            Assert.All(deliveries, viewDelivery => Assert.Equal(expectedVersion, viewDelivery.MatchView.Version));
        }

        private static void AssertPunishmentPending(IEnumerable<MatchViewDelivery> deliveries, bool isPending)
        {
            Assert.All(deliveries, viewDelivery => Assert.Equal(
                isPending, viewDelivery.MatchView.Phase == MatchRoundPhase.PunishmentPending));
        }

        private static MatchDelivery PlaceSafeCard(MatchPlayScenario scenario, int playerIndex)
        {
            return scenario.Place(scenario.UserIds[playerIndex], MatchCardKind.Safe);
        }

        private static int KittenVersion(MatchPlayScenario scenario)
        {
            return scenario.Registry.FindFugitiveKitten(scenario.MatchId, scenario.CreatorUserId).Version;
        }

        private static void CollectSubscriptionOfEveryPlayer(
            MatchPlayScenario scenario,
            Dictionary<MatchCallbackStub, List<int>> versionsByCallback)
        {
            foreach (int userId in scenario.UserIds)
            {
                MatchDelivery subscription = scenario.Subscribe(userId);
                Assert.True(subscription.IsSuccess);
                Assert.Null(subscription.ErrorKey);
                Collect(versionsByCallback, subscription.ViewDeliveries);
            }
        }

        private static void AssertNeverDecreasing(Dictionary<MatchCallbackStub, List<int>> versionsByCallback)
        {
            foreach (List<int> versions in versionsByCallback.Values)
            {
                Assert.Equal(versions.OrderBy(version => version).ToList(), versions);
            }
        }

        private static void Collect(
            Dictionary<MatchCallbackStub, List<int>> versionsByCallback,
            IEnumerable<MatchViewDelivery> deliveries)
        {
            foreach (MatchViewDelivery delivery in deliveries)
            {
                MatchCallbackStub callback = (MatchCallbackStub)delivery.Callback;

                if (!versionsByCallback.ContainsKey(callback))
                {
                    versionsByCallback[callback] = new List<int>();
                }

                versionsByCallback[callback].Add(delivery.MatchView.Version);
            }
        }

        private sealed class MatchLinkKeeper
        {
            private readonly MatchPlayScenario _scenario;
            private readonly Dictionary<int, int> _sequencesByUserId = new Dictionary<int, int>();

            internal MatchLinkKeeper(MatchPlayScenario scenario)
            {
                _scenario = scenario;
            }

            internal static void RunAll(IReadOnlyList<Action> notifications)
            {
                foreach (Action notification in notifications)
                {
                    notification();
                }
            }

            internal void Pulse(params int[] userIds)
            {
                foreach (int userId in userIds)
                {
                    int sequence;
                    _sequencesByUserId.TryGetValue(userId, out sequence);
                    sequence++;
                    _sequencesByUserId[userId] = sequence;
                    SessionChannelCaller caller = _scenario.MatchCallerOf(userId);
                    HeartbeatPulse pulse = new HeartbeatPulse(HeartbeatChannel.Match, sequence, sequence - 1);
                    RunAll(_scenario.Registry.ProcessHeartbeat(caller, pulse, IgnoreEcho));
                }
            }

            internal void PulseEverySecondPair(int seconds, IEnumerable<int> userIds)
            {
                int[] pulsingUserIds = userIds.ToArray();

                for (int second = 1; second <= seconds; second++)
                {
                    _scenario.Clock.Advance(TimeSpan.FromSeconds(ClockStepSeconds));

                    if (second % HeartbeatPeriodSeconds == 1)
                    {
                        Pulse(pulsingUserIds);
                    }
                }
            }

            private static void IgnoreEcho(int sequence, OperationResult heartbeatResult)
            {
            }
        }
    }
}