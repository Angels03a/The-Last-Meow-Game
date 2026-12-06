using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Domain.Repositories;
using TLMG.Services.Match;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryFugitiveKittenTests
    {
        private const int PlayerCount = 3;
        private const int CardsWithKitten = 8;
        private const int CatchableMilliseconds = 900;
        private const int KittenWindowSeconds = 15;
        private const int SubscriptionGapMilliseconds = 100;
        private const int InitialLinkWaitSeconds = 3;
        private const int ReconnectStepSeconds = 2;
        private const int ViewAgeSeconds = 3;
        private const int SecondVersion = 2;
        private const int ThirdVersion = 3;
        private const int KittenWindowMilliseconds = 15000;
        private const int RouteSegmentCount = 15;

        [Theory]
        [InlineData(4)]
        [InlineData(6)]
        public void Start_WithFewerThanEightCards_CreatesNoFugitiveKitten(int cardsPerPlayerCount)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, cardsPerPlayerCount);

            FugitiveKittenSnapshot kitten = scenario.Registry.FindFugitiveKitten(
                scenario.MatchId, scenario.CreatorUserId);

            Assert.Null(kitten);
        }

        [Fact]
        public void CheckFugitiveKittenDeadline_WhenOtherPlayersMissFirstLink_PersistsFinishedMatchBeforeReturning()
        {
            const int FirstLinkAndGraceSeconds = 24;
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            int survivorId = scenario.CreatorUserId;
            Assert.True(scenario.Subscribe(survivorId).IsSuccess);
            scenario.Clock.Advance(TimeSpan.FromSeconds(FirstLinkAndGraceSeconds));
            Assert.Empty(scenario.History.Finalizations);

            MatchDelivery delivery = scenario.Registry.CheckFugitiveKittenDeadline(scenario.MatchCallerOf(survivorId));

            Assert.True(delivery.IsSuccess);
            MatchViewDelivery survivorView = Assert.Single(delivery.ViewDeliveries);
            Assert.Same(scenario.CallbackOf(survivorId), survivorView.Callback);
            Assert.Equal(MatchRoundPhase.MatchFinished, survivorView.MatchView.Phase);
            GameFinalization finalization = Assert.Single(scenario.History.Finalizations);
            Assert.Equal(scenario.MatchId, finalization.MatchId);
            Assert.True(finalization.IsAbandoned);
            Assert.Equal(PlayerCount, finalization.Participants.Count);
        }

        [Fact]
        public void KittenOperations_WithInvalidClock_PreserveVersionAndLife()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            int version = scenario.ReadVersionAs(userId);
            MatchState initialState = ReadMatchStateByReflection(scenario);
            Assert.Equal(scenario.UserIds, initialState.Players.Select(player => player.PlayerId));
            Assert.All(initialState.Players, player => Assert.False(player.HasExtraLife));
            scenario.Clock.Advance(TimeSpan.FromHours(1));
            scenario.Clock.SetKind(DateTimeKind.Local);
            SessionChannelCaller caller = scenario.MatchCallerOf(userId);
            foreach (MatchDelivery delivery in new[] { scenario.Registry.TryCatchFugitiveKitten(caller),
                scenario.Registry.CheckFugitiveKittenDeadline(caller) })
            {
                Assert.False(delivery.IsSuccess);
                Assert.Equal(ErrorKeys.Common.Unexpected, delivery.ErrorKey);
                Assert.Empty(delivery.ViewDeliveries);
            }

            Assert.Equal(version, scenario.Registry.FindFugitiveKitten(scenario.MatchId, userId).Version);
            MatchState finalState = ReadMatchStateByReflection(scenario);
            Assert.Equal(scenario.UserIds, finalState.Players.Select(player => player.PlayerId));
            Assert.All(finalState.Players, player => Assert.False(player.HasExtraLife));
        }

        [Fact]
        public void Start_WithEightCards_CreatesAFifteenSecondKittenThatLaterSubscriptionsDoNotRestart()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            DateTime creationTimeUtc = scenario.Clock.NowUtc;
            scenario.Subscribe(scenario.CreatorUserId);
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(SubscriptionGapMilliseconds));

            scenario.Subscribe(scenario.CreatorUserId);

            FugitiveKittenSnapshot kitten = scenario.Registry.FindFugitiveKitten(
                scenario.MatchId, scenario.CreatorUserId);
            Assert.Equal(creationTimeUtc, kitten.StartedAtUtc);
            Assert.Equal(TimeSpan.FromSeconds(KittenWindowSeconds), kitten.ExpiresAtUtc - kitten.StartedAtUtc);
        }

        [Fact]
        public void TryCatchFugitiveKitten_WhenPaused_PreservesRunningViewAndVersion()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            int userId = scenario.CreatorUserId;
            MatchView initial = scenario.Subscribe(userId).ViewDeliveries[0].MatchView;
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(CatchableMilliseconds));

            MatchDelivery delivery = scenario.Registry.TryCatchFugitiveKitten(scenario.MatchCallerOf(userId));

            Assert.NotNull(initial.FugitiveKitten.PausedAtUtc);
            Assert.Equal(FugitiveKittenPhase.InProgress, initial.FugitiveKitten.KittenPhase);
            Assert.True(delivery.IsSuccess);
            Assert.Null(delivery.ErrorKey);
            Assert.Empty(delivery.ViewDeliveries);
            Assert.Equal(initial.Version, scenario.Registry.FindFugitiveKitten(scenario.MatchId, userId).Version);
        }

        [Fact]
        public void Pause_WaitsForInitialLinksAndFreezesElapsedTimeDuringOverlappingLosses()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            scenario.Subscribe(scenario.CreatorUserId);
            scenario.Clock.Advance(TimeSpan.FromSeconds(InitialLinkWaitSeconds));
            Assert.True(scenario.Registry.FindFugitiveKitten(scenario.MatchId, scenario.CreatorUserId)
                .PausedAtUtc.HasValue);

            scenario.SubscribeAll();
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(CatchableMilliseconds));
            Assert.True(scenario.CloseMatchChannelOf(scenario.UserIds[1]));
            scenario.Clock.Advance(TimeSpan.FromSeconds(ReconnectStepSeconds));
            Assert.True(scenario.CloseMatchChannelOf(scenario.UserIds[2]));
            scenario.Clock.Advance(TimeSpan.FromSeconds(ReconnectStepSeconds));
            scenario.Subscribe(scenario.UserIds[1]);
            Assert.True(scenario.Registry.FindFugitiveKitten(scenario.MatchId, scenario.CreatorUserId)
                .PausedAtUtc.HasValue);
            scenario.Subscribe(scenario.UserIds[2]);

            FugitiveKittenSnapshot resumed = scenario.Registry.FindFugitiveKitten(
                scenario.MatchId, scenario.CreatorUserId);
            Assert.Null(resumed.PausedAtUtc);
            Assert.Equal(TimeSpan.FromMilliseconds(CatchableMilliseconds),
                scenario.Clock.NowUtc - resumed.StartedAtUtc);
        }

        [Fact]
        public void RecoveryContext_IsStableWhileKittenIsRunningPausedAndResolved()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            string token = scenario.TokenOf(userId);
            SessionRegistry registry = scenario.Registry;
            Assert.Equal(scenario.MatchId, registry.GetRecoveryContext(token).OperationResult.MatchId);
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(CatchableMilliseconds));
            scenario.CloseMatchChannelOf(userId);
            Assert.NotNull(registry.FindFugitiveKitten(scenario.MatchId, userId).PausedAtUtc);
            Assert.Equal(scenario.MatchId, registry.GetRecoveryContext(token).OperationResult.MatchId);
            scenario.Subscribe(userId);
            registry.TryCatchFugitiveKitten(scenario.MatchCallerOf(userId));
            FugitiveKittenSnapshot caught = registry.FindFugitiveKitten(scenario.MatchId, userId);
            Assert.Equal(FugitiveKittenStatus.Caught, caught.KittenStatus);
            Assert.Equal(scenario.MatchId, registry.GetRecoveryContext(token).OperationResult.MatchId);
            Assert.Equal(caught.Version, registry.FindFugitiveKitten(scenario.MatchId, userId).Version);
        }

        [Theory]
        [InlineData(900)]
        [InlineData(1950)]
        [InlineData(14250)]
        public void TryCatchFugitiveKitten_AtServerTimeInsideACatchableSegment_CatchesTheKitten(int milliseconds)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);

            MatchDelivery delivery = TryCatchAtServerTime(scenario, milliseconds);

            FugitiveKittenSnapshot kitten = FindCreatorKitten(scenario);
            Assert.True(delivery.IsSuccess);
            Assert.Null(delivery.ErrorKey);
            Assert.Equal(FugitiveKittenStatus.Caught, kitten.KittenStatus);
            Assert.Equal(MatchPlayScenario.FirstUserId, kitten.WinnerUserId);
            Assert.Equal(ThirdVersion, kitten.Version);
            Assert.Equal(PlayerCount, delivery.ViewDeliveries.Count);
        }

        [Theory]
        [InlineData(899)]
        [InlineData(1951)]
        [InlineData(14251)]
        public void TryCatchFugitiveKitten_AtServerTimeOutsideACatchableSegment_ChangesNothing(int milliseconds)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);

            MatchDelivery delivery = TryCatchAtServerTime(scenario, milliseconds);

            FugitiveKittenSnapshot kitten = FindCreatorKitten(scenario);
            Assert.True(delivery.IsSuccess);
            Assert.Null(delivery.ErrorKey);
            Assert.NotEqual(FugitiveKittenStatus.Caught, kitten.KittenStatus);
            Assert.Null(kitten.WinnerUserId);
            Assert.Equal(SecondVersion, kitten.Version);
            Assert.Empty(delivery.ViewDeliveries);
        }

        [Fact]
        public void TryCatchFugitiveKitten_AtTheEndOfTheWindow_ExpiresWithoutWinner()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);

            MatchDelivery delivery = TryCatchAtServerTime(scenario, KittenWindowMilliseconds);

            FugitiveKittenSnapshot kitten = FindCreatorKitten(scenario);
            Assert.True(delivery.IsSuccess);
            Assert.Null(delivery.ErrorKey);
            Assert.NotEqual(FugitiveKittenStatus.Caught, kitten.KittenStatus);
            Assert.Null(kitten.WinnerUserId);
            Assert.Equal(ThirdVersion, kitten.Version);
            Assert.Equal(PlayerCount, delivery.ViewDeliveries.Count);
        }

        [Fact]
        public void TryCatchFugitiveKitten_WhenAnotherPlayerAlreadyCaughtIt_KeepsTheFirstWinnerAndChangesNothing()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            scenario.SubscribeAll();
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(CatchableMilliseconds));
            scenario.Registry.TryCatchFugitiveKitten(scenario.MatchCallerOf(scenario.UserIds[0]));

            MatchDelivery second = scenario.Registry.TryCatchFugitiveKitten(
                scenario.MatchCallerOf(scenario.UserIds[1]));

            FugitiveKittenSnapshot kitten = scenario.Registry.FindFugitiveKitten(
                scenario.MatchId, scenario.CreatorUserId);
            Assert.Equal(scenario.UserIds[0], kitten.WinnerUserId);
            Assert.Equal(ThirdVersion, kitten.Version);
            Assert.True(second.IsSuccess);
            Assert.Null(second.ErrorKey);
            Assert.Empty(second.ViewDeliveries);
        }

        [Fact]
        public void TryCatchFugitiveKitten_WhenCaught_GrantsTheExtraLifeOnlyToTheWinner()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            scenario.SubscribeAll();
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(CatchableMilliseconds));

            scenario.Registry.TryCatchFugitiveKitten(scenario.MatchCallerOf(scenario.UserIds[0]));
            scenario.Registry.TryCatchFugitiveKitten(scenario.MatchCallerOf(scenario.UserIds[1]));

            MatchState match = ReadMatchStateByReflection(scenario);
            Assert.NotNull(match);
            Assert.Equal(PlayerCount, match.Players.Count);
            Assert.True(match.Players[0].HasExtraLife);
            Assert.False(match.Players[1].HasExtraLife);
            Assert.False(match.Players[2].HasExtraLife);
        }

        [Fact]
        public void PlayerActions_WhileTheKittenIsRunning_AreRejectedWithFugitiveKittenInProgress()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;

            MatchDelivery placement = scenario.Place(userId, MatchCardKind.Safe);
            MatchDelivery bet = scenario.PlaceBet(userId, 1);
            MatchDelivery withdrawal = scenario.Withdraw(userId);
            MatchDelivery reveal = scenario.Reveal(userId, 1);
            MatchDelivery choice = scenario.Choose(userId, 0);

            MatchDelivery[] attempts = { placement, bet, withdrawal, reveal, choice };
            Assert.All(attempts, attempt => Assert.NotNull(attempt));
            Assert.All(attempts, attempt => Assert.False(attempt.IsSuccess));
            Assert.All(attempts, attempt => Assert.Equal(MatchErrorKeys.FugitiveKittenInProgress, attempt.ErrorKey));
            Assert.All(attempts, attempt => Assert.Empty(attempt.ViewDeliveries));
        }

        [Fact]
        public void PlayerActions_WithPendingReconnectionAndUnresolvedKitten_AreRejectedWithReconnectionPending()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            Assert.True(scenario.CloseMatchChannelOf(scenario.UserIds[1]));
            FugitiveKittenSnapshot kittenBefore = scenario.Registry.FindFugitiveKitten(scenario.MatchId, userId);
            Assert.Equal(FugitiveKittenStatus.InProgress, kittenBefore.KittenStatus);
            Assert.True(kittenBefore.PausedAtUtc.HasValue);

            MatchDelivery placement = scenario.Place(userId, MatchCardKind.Safe);
            MatchDelivery bet = scenario.PlaceBet(userId, 1);
            MatchDelivery withdrawal = scenario.Withdraw(userId);
            MatchDelivery reveal = scenario.Reveal(userId, 1);
            MatchDelivery choice = scenario.Choose(userId, 0);

            MatchDelivery[] attempts = { placement, bet, withdrawal, reveal, choice };
            Assert.All(attempts, attempt => Assert.Equal("Match_ReconnectionPending", attempt.ErrorKey));
            Assert.All(attempts, attempt => Assert.Empty(attempt.ViewDeliveries));
            FugitiveKittenSnapshot kittenAfter = scenario.Registry.FindFugitiveKitten(scenario.MatchId, userId);
            Assert.Equal(FugitiveKittenStatus.InProgress, kittenAfter.KittenStatus);
            Assert.Equal(kittenBefore.Version, kittenAfter.Version);
        }

        [Fact]
        public void PlaceCard_AfterTheKittenWindowEnds_ResolvesTheKittenAndNotifiesEveryoneEvenIfTheActionIsRejected()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            scenario.SubscribeAll();
            scenario.Clock.Advance(TimeSpan.FromSeconds(KittenWindowSeconds));

            MatchDelivery rejected = scenario.Place(scenario.UserIds[1], MatchCardKind.Safe);

            Assert.NotNull(rejected);
            Assert.False(rejected.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotYourTurn, rejected.ErrorKey);
            Assert.Equal(PlayerCount, rejected.ViewDeliveries.Count);
            Assert.Equal(FugitiveKittenStatus.Escaped,
                scenario.Registry.FindFugitiveKitten(scenario.MatchId, scenario.CreatorUserId).KittenStatus);
        }

        [Fact]
        public void CheckFugitiveKittenDeadline_AfterTheKittenEscaped_ReturnsOnlyTheRequesterViewWithoutNewVersion()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            scenario.SubscribeAll();
            scenario.Clock.Advance(TimeSpan.FromSeconds(KittenWindowSeconds));
            scenario.Place(scenario.UserIds[1], MatchCardKind.Safe);

            MatchDelivery recovered = scenario.Registry.CheckFugitiveKittenDeadline(
                scenario.MatchCallerOf(scenario.CreatorUserId));

            MatchViewDelivery ownView = Assert.Single(recovered.ViewDeliveries);
            Assert.Same(scenario.CallbackOf(scenario.CreatorUserId), ownView.Callback);
            Assert.Equal(ThirdVersion, ownView.MatchView.Version);
            Assert.Equal(FugitiveKittenPhase.Escaped, ownView.MatchView.FugitiveKitten.KittenPhase);
            Assert.Equal(ThirdVersion,
                scenario.Registry.FindFugitiveKitten(scenario.MatchId, scenario.CreatorUserId).Version);
        }

        [Fact]
        public void PlaceCard_AfterTheKittenEscaped_IsAcceptedAgain()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            scenario.SubscribeAll();
            scenario.Clock.Advance(TimeSpan.FromSeconds(KittenWindowSeconds));
            scenario.Registry.CheckFugitiveKittenDeadline(scenario.MatchCallerOf(scenario.CreatorUserId));

            MatchDelivery placement = scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe);

            Assert.True(placement.IsSuccess);
            Assert.Null(placement.ErrorKey);
        }

        [Fact]
        public void Deadline_AfterCaught_ReturnsOnlyRequesterViewWithoutChangingVersion()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            scenario.SubscribeAll();
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(CatchableMilliseconds));
            scenario.Registry.TryCatchFugitiveKitten(scenario.MatchCallerOf(scenario.CreatorUserId));
            int requester = scenario.UserIds[1];
            MatchDelivery recovered = scenario.Registry.CheckFugitiveKittenDeadline(scenario.MatchCallerOf(requester));
            MatchViewDelivery view = Assert.Single(recovered.ViewDeliveries);
            Assert.Same(scenario.CallbackOf(requester), view.Callback);
            Assert.Equal(ThirdVersion, view.MatchView.Version);
            Assert.Equal(FugitiveKittenPhase.Caught, view.MatchView.FugitiveKitten.KittenPhase);
            Assert.Equal(scenario.CreatorUserId, view.MatchView.FugitiveKitten.WinnerUserId);
            Assert.Equal(ThirdVersion, scenario.Registry.FindFugitiveKitten(scenario.MatchId, requester).Version);
        }

        [Fact]
        public void PublicView_IsIndependentAndSerializable()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            scenario.SubscribeAll();
            scenario.Clock.Advance(TimeSpan.FromSeconds(ViewAgeSeconds));
            MatchView first = scenario.ReadViewAs(scenario.UserIds[0]);
            Assert.Equal(scenario.Clock.NowUtc, first.FugitiveKitten.ServerTimeUtc);
            Assert.Equal(TimeSpan.FromSeconds(ViewAgeSeconds),
                first.FugitiveKitten.ServerTimeUtc - first.FugitiveKitten.StartedAtUtc);
            MatchView second = scenario.ReadViewAs(scenario.UserIds[1]);
            Assert.NotSame(first.FugitiveKitten, second.FugitiveKitten);
            Assert.NotSame(first.FugitiveKitten.Segments, second.FugitiveKitten.Segments);
            first.FugitiveKitten.Segments[0].Kind = "changed";
            Assert.Equal("Start", second.FugitiveKitten.Segments[0].Kind);
            scenario.Registry.TryCatchFugitiveKitten(scenario.MatchCallerOf(scenario.CreatorUserId));
            MatchView caught = scenario.ReadViewAs(scenario.CreatorUserId);
            Assert.Equal(FugitiveKittenPhase.Caught, caught.FugitiveKitten.KittenPhase);
            Assert.Equal(scenario.CreatorUserId, caught.FugitiveKitten.WinnerUserId);
            Assert.Equal("Player1", caught.FugitiveKitten.WinnerNickname);
            DataContractSerializer serializer = new DataContractSerializer(typeof(MatchView));
            using (MemoryStream stream = new MemoryStream())
            {
                serializer.WriteObject(stream, caught);
                stream.Position = 0;
                MatchView copy = (MatchView)serializer.ReadObject(stream);
                Assert.Equal(caught.Version, copy.Version);
                Assert.Equal(caught.FugitiveKitten.ServerTimeUtc, copy.FugitiveKitten.ServerTimeUtc);
                Assert.Equal(FugitiveKittenPhase.Caught, copy.FugitiveKitten.KittenPhase);
                Assert.Equal(RouteSegmentCount, copy.FugitiveKitten.Segments.Count);
            }
        }

        [Fact]
        public void TryCatchFugitiveKitten_WithInvalidSession_RejectsWithInvalidSessionAndDoesNotChangeState()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount, CardsWithKitten);
            scenario.SubscribeAll();
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(CatchableMilliseconds));

            MatchDelivery result = scenario.Registry.TryCatchFugitiveKitten(
                MatchPlayScenario.CallerWithToken("invalid"));

            Assert.NotNull(result);
            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            Assert.Empty(result.ViewDeliveries);
            Assert.Equal(SecondVersion,
                scenario.Registry.FindFugitiveKitten(scenario.MatchId, scenario.CreatorUserId).Version);
        }

        internal static MatchState ReadMatchStateByReflection(MatchPlayScenario scenario)
        {
            FieldInfo matchesField = typeof(SessionRegistry).GetField(
                "_matchesById", BindingFlags.Instance | BindingFlags.NonPublic);
            IDictionary matches = (IDictionary)matchesField.GetValue(scenario.Registry);
            object record = matches[scenario.MatchId];

            return (MatchState)record.GetType().GetProperty("MatchState").GetValue(record);
        }

        private static MatchDelivery TryCatchAtServerTime(MatchPlayScenario scenario, int milliseconds)
        {
            scenario.SubscribeAll();
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(milliseconds));

            MatchDelivery delivery = scenario.Registry.TryCatchFugitiveKitten(
                scenario.MatchCallerOf(scenario.CreatorUserId));

            return delivery;
        }

        private static FugitiveKittenSnapshot FindCreatorKitten(MatchPlayScenario scenario)
        {
            FugitiveKittenSnapshot kitten = scenario.Registry.FindFugitiveKitten(
                scenario.MatchId, scenario.CreatorUserId);

            return kitten;
        }
    }
}
