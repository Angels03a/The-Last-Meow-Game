using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

using TLMG.Services.Lobby;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryMatchesTests
    {
        private const int CreatorUserId = 1;
        private const int FirstGuestUserId = 2;
        private const int SecondGuestUserId = 3;
        private const int OneRecoveryAttempt = 1;
        private const int FourRecoveryAttempts = 4;
        private const int MinimumPlayerCount = 3;
        private const int MaximumPlayerCount = 6;
        private const int TwoPlayers = 2;
        private const int FourCardsPerPlayer = 4;
        private const int SixCardsPerPlayer = 6;
        private const int EightCardsPerPlayer = 8;
        private const int CountdownSeconds = 3;
        private const int OneSecond = 1;
        private const int FirstRoundNumber = 1;
        private const int NonParticipantUserId = 99;
        private const int NewcomerUserId = 4;
        private const int UnknownRoomOffset = 100;
        private const string LobbyChannelPrefix = "lobby";
        private const int ExpectedRegistrationCount = 2;

        private static readonly DateTime _startUtc = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void LeaveRoom_AfterFinalizationAndRepeatedSweep_PersistsTheMatchOnce()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            SessionRegistry registry = start.Scenario.Registry;
            MatchHistoryStub history = new MatchHistoryStub();
            registry.ConfigureMatchHistory(history);
            MatchStartCoordinator coordinator = new MatchStartCoordinator(registry, history);
            start.Clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));
            LobbyMembershipChange change = coordinator.RequestMatchStart(start.CallerOf(CreatorUserId),
                start.Scenario.RoomId, start.ArmedRoom.Room.Start.CountdownId);

            start.LeaveAll();
            registry.EvaluateConnectionDeadlines();
            Assert.Equal(change.Room.Start.MatchId.Value, Assert.Single(history.Finalizations).MatchId);
        }

        [Fact]
        public void RequestMatchStart_WithReservedMatchAndInvalidTime_DefersWriteUntilClockRecovers()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            MatchHistoryStub history = new MatchHistoryStub();
            MatchStartCoordinator coordinator = new MatchStartCoordinator(start.Scenario.Registry, history);
            SessionChannelCaller caller = start.CallerOf(CreatorUserId);
            int roomId = start.Scenario.RoomId;
            long countdown = start.ArmedRoom.Room.Start.CountdownId;
            start.Clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));
            MatchStartPreparation preparation = start.Scenario.Registry.PrepareMatchStart(caller, roomId, countdown);
            Guid reserved = preparation.GameRegistration.MatchId;
            start.Clock.SetKind(DateTimeKind.Local);

            LobbyMembershipChange rejected = coordinator.RequestMatchStart(caller, roomId, countdown);
            Assert.Equal(LobbyChangeStatus.DataFailure, rejected.Status);
            Assert.Empty(history.Registrations);
            Assert.Empty(history.Cancellations);
            start.Clock.SetKind(DateTimeKind.Utc);
            LobbyMembershipChange accepted = coordinator.RequestMatchStart(caller, roomId, countdown);
            Assert.Equal(reserved, accepted.Room.Start.MatchId);
            Assert.Equal(reserved, Assert.Single(history.Registrations));
        }

        [Fact]
        public void RequestMatchStart_WithInvalidPublicationTime_ReconcilesOnceAndAllowsNewStart()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            MatchHistoryStub history = new MatchHistoryStub();
            MatchStartCoordinator coordinator = new MatchStartCoordinator(start.Scenario.Registry, history);
            SessionChannelCaller caller = start.CallerOf(CreatorUserId);
            int roomId = start.Scenario.RoomId;
            long countdown = start.ArmedRoom.Room.Start.CountdownId;
            start.Clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));
            history.AfterRegistration = matchId => start.Clock.SetKind(DateTimeKind.Unspecified);

            LobbyMembershipChange rejected = coordinator.RequestMatchStart(caller, roomId, countdown);
            Guid cancelled = Assert.Single(history.Registrations);
            Assert.Equal(LobbyChangeStatus.DataFailure, rejected.Status);
            Assert.Empty(rejected.RecipientCallbacks);
            Assert.Equal(cancelled, Assert.Single(history.Cancellations));
            Assert.Null(start.Scenario.Registry.FindMatchOfParticipant(cancelled, CreatorUserId));
            Assert.Empty(start.Scenario.Registry.FindCancelledMatchIds());
            Assert.Equal(
                LobbyChangeStatus.DataFailure,
                coordinator.RequestMatchStart(caller, roomId, countdown).Status);
            Assert.Single(history.Registrations);

            start.Clock.SetKind(DateTimeKind.Utc);
            history.AfterRegistration = null;
            LobbyMembershipChange accepted = coordinator.RequestMatchStart(caller, roomId, countdown);
            Assert.Equal(LobbyChangeStatus.Applied, accepted.Status);
            Assert.NotEqual(cancelled, start.FindMatch(accepted, CreatorUserId).MatchId);
            Assert.Equal(ExpectedRegistrationCount, history.Registrations.Distinct().Count());
            coordinator.RequestMatchStart(caller, roomId, countdown);
            Assert.Equal(ExpectedRegistrationCount, history.Registrations.Count);
        }

        [Fact]
        public void RequestMatchStart_AfterStartupRecoverySucceeded_RegistersOnceWithoutRepeatingRecovery()
        {
            TestClock clock = new TestClock();
            LobbyScenario scenario = new LobbyScenario(new SessionRegistry(clock.ReadUtcNow));
            MatchHistoryStub history = new MatchHistoryStub();
            MatchStartCoordinator coordinator = history.CreateCoordinatorFor(scenario.Registry);
            LobbyCallbackStub firstGuestCallback = new LobbyCallbackStub();
            LobbyCallbackStub secondGuestCallback = new LobbyCallbackStub();
            long countdownId = ArmRoomWithCallbacks(scenario, firstGuestCallback, secondGuestCallback);
            SessionChannelCaller caller = new SessionChannelCaller(
                scenario.CreatorToken, LobbyReadinessHelper.CreatorChannelId);
            Assert.True(coordinator.RecoverInterruptedMatches());
            clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));

            LobbyMembershipChange started = coordinator.RequestMatchStart(caller, scenario.RoomId, countdownId);
            LobbyMembershipChange repeated = coordinator.RequestMatchStart(caller, scenario.RoomId, countdownId);

            Guid matchId = Assert.Single(history.Registrations);
            Assert.Equal(matchId, AssertAppliedStart(started).MatchId);
            Assert.Equal(TwoPlayers, started.RecipientCallbacks.Count);
            Assert.Contains(firstGuestCallback, started.RecipientCallbacks);
            Assert.Contains(secondGuestCallback, started.RecipientCallbacks);
            Assert.NotNull(scenario.Registry.FindMatchOfParticipant(matchId, CreatorUserId));
            Assert.Equal(matchId, AssertAppliedStart(repeated).MatchId);
            Assert.Empty(repeated.RecipientCallbacks);
            Assert.Equal(OneRecoveryAttempt, history.RecoveryAttempts);
            Assert.Empty(history.Cancellations);
            Assert.Empty(history.Finalizations);
        }

        [Fact]
        public void RequestMatchStart_WhenRecoveryFailsThenSucceeds_PublishesTheOriginalReservationOnce()
        {
            TestClock clock = new TestClock();
            LobbyScenario scenario = new LobbyScenario(new SessionRegistry(clock.ReadUtcNow));
            MatchHistoryStub history = new MatchHistoryStub { IsRecoverySuccessful = false };
            MatchStartCoordinator coordinator = history.CreateCoordinatorFor(scenario.Registry);
            LobbyCallbackStub firstGuestCallback = new LobbyCallbackStub();
            LobbyCallbackStub secondGuestCallback = new LobbyCallbackStub();
            long countdownId = ArmRoomWithCallbacks(scenario, firstGuestCallback, secondGuestCallback);
            SessionChannelCaller caller = new SessionChannelCaller(
                scenario.CreatorToken, LobbyReadinessHelper.CreatorChannelId);
            Assert.False(coordinator.RecoverInterruptedMatches());
            clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));
            Guid reserved = ReserveMatchStart(scenario, caller, countdownId);

            LobbyMembershipChange firstPending = coordinator.RequestMatchStart(caller, scenario.RoomId, countdownId);
            LobbyMembershipChange secondPending = coordinator.RequestMatchStart(caller, scenario.RoomId, countdownId);

            AssertPendingStart(firstPending, countdownId);
            AssertPendingStart(secondPending, countdownId);
            Assert.Empty(history.Registrations);
            Assert.Empty(scenario.Registry.FindCancelledMatchIds());
            Assert.Null(scenario.Registry.FindMatchOfParticipant(reserved, CreatorUserId));
            history.IsRecoverySuccessful = true;
            LobbyMembershipChange started = coordinator.RequestMatchStart(caller, scenario.RoomId, countdownId);
            Assert.Equal(reserved, Assert.Single(history.Registrations));
            Assert.Equal(reserved, AssertAppliedStart(started).MatchId);
            Assert.Equal(TwoPlayers, started.RecipientCallbacks.Count);
            Assert.Contains(firstGuestCallback, started.RecipientCallbacks);
            Assert.Contains(secondGuestCallback, started.RecipientCallbacks);
            Assert.NotNull(scenario.Registry.FindMatchOfParticipant(reserved, CreatorUserId));
            Assert.Equal(FourRecoveryAttempts, history.RecoveryAttempts);
            Assert.Empty(history.Cancellations);
            Assert.Empty(history.Finalizations);
        }

        [Fact]
        public void RequestMatchStart_WhenRecoveryKeepsFailing_KeepsTheReservationUntilThePlayerCancels()
        {
            TestClock clock = new TestClock();
            LobbyScenario scenario = new LobbyScenario(new SessionRegistry(clock.ReadUtcNow));
            MatchHistoryStub history = new MatchHistoryStub { IsRecoverySuccessful = false };
            MatchStartCoordinator coordinator = history.CreateCoordinatorFor(scenario.Registry);
            LobbyCallbackStub firstGuestCallback = new LobbyCallbackStub();
            LobbyCallbackStub secondGuestCallback = new LobbyCallbackStub();
            long countdownId = ArmRoomWithCallbacks(scenario, firstGuestCallback, secondGuestCallback);
            SessionChannelCaller caller = new SessionChannelCaller(
                scenario.CreatorToken, LobbyReadinessHelper.CreatorChannelId);
            Assert.False(coordinator.RecoverInterruptedMatches());
            clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));
            Guid reserved = ReserveMatchStart(scenario, caller, countdownId);
            AssertPendingStart(coordinator.RequestMatchStart(caller, scenario.RoomId, countdownId), countdownId);
            AssertPendingStart(coordinator.RequestMatchStart(caller, scenario.RoomId, countdownId), countdownId);
            AssertPendingStart(coordinator.RequestMatchStart(caller, scenario.RoomId, countdownId), countdownId);
            Assert.Empty(history.Registrations);
            Assert.Empty(history.Finalizations);
            Assert.Empty(history.Cancellations);
            Assert.Empty(scenario.Registry.FindCancelledMatchIds());

            LobbyMembershipChange cancelled = scenario.Registry.ChangePlayerReadiness(caller, scenario.RoomId, false);
            Assert.Equal(reserved, Assert.Single(scenario.Registry.FindCancelledMatchIds()));
            Assert.Empty(history.Cancellations);
            coordinator.ReconcileCancelledStarts();
            coordinator.ReconcileCancelledStarts();

            LobbyStartSnapshot cancelledStart = AssertAppliedStart(cancelled);
            Assert.False(cancelledStart.CountdownEndsAtUtc.HasValue);
            Assert.False(cancelledStart.MatchId.HasValue);
            Assert.DoesNotContain(CreatorUserId, cancelledStart.ReadyUserIds);
            Assert.Equal(reserved, Assert.Single(history.Cancellations));
            Assert.Empty(scenario.Registry.FindCancelledMatchIds());
            Assert.Null(scenario.Registry.FindMatchOfParticipant(reserved, CreatorUserId));
            Assert.Empty(history.Registrations);
            Assert.Empty(history.Finalizations);
            Assert.Equal(FourRecoveryAttempts, history.RecoveryAttempts);
        }

        [Theory]
        [InlineData(MinimumPlayerCount)]
        [InlineData(MaximumPlayerCount)]
        public void RequestMatchStart_WithEveryPlayerReady_CreatesMatchWithAllParticipants(int playerCount)
        {
            MatchStartScenario start = new MatchStartScenario(playerCount, FourCardsPerPlayer);

            LobbyMembershipChange change = start.RequestStartAfterCountdown();

            MatchSnapshot match = start.FindMatch(change, CreatorUserId);
            Assert.NotNull(match);
            Assert.Equal(playerCount, match.ParticipantUserIds.Count);
            Assert.Equal(FirstRoundNumber, match.RoundNumber);
            Assert.Equal(CreatorUserId, match.PlayerInTurnUserId);
        }

        [Theory]
        [InlineData(FourCardsPerPlayer)]
        [InlineData(SixCardsPerPlayer)]
        [InlineData(EightCardsPerPlayer)]
        public void RequestMatchStart_WithRoomMode_CreatesEngineWithSameCardsPerPlayer(int cardsPerPlayerCount)
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, cardsPerPlayerCount);

            LobbyMembershipChange change = start.RequestStartAfterCountdown();

            Assert.Equal(cardsPerPlayerCount, start.FindMatch(change, CreatorUserId).CardsPerPlayerCount);
        }

        [Fact]
        public void RequestMatchStart_WithSeveralPlayers_KeepsJoinOrder()
        {
            MatchStartScenario start = new MatchStartScenario(MaximumPlayerCount, FourCardsPerPlayer);

            LobbyMembershipChange change = start.RequestStartAfterCountdown();

            Assert.Equal(start.UserIdsInJoinOrder, start.FindMatch(change, CreatorUserId).ParticipantUserIds);
        }

        [Fact]
        public void RequestMatchStart_WhenAuthorized_LinksMatchIdAndRoomId()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);

            LobbyMembershipChange change = start.RequestStartAfterCountdown();

            MatchSnapshot match = start.FindMatch(change, CreatorUserId);
            Assert.Equal(change.Room.Start.MatchId, match.MatchId);
            Assert.Equal(start.Scenario.RoomId, match.RoomId);
            Assert.Equal(start.Scenario.RoomId, change.RoomId);
        }

        [Fact]
        public void RequestMatchStart_SequentialReentryOfSameGeneration_KeepsMatchIdAndMatch()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange firstChange = start.RequestStartAfterCountdown();

            LobbyMembershipChange secondChange = start.RequestStartAs(FirstGuestUserId);

            Assert.Equal(firstChange.Room.Start.MatchId, secondChange.Room.Start.MatchId);
            Assert.Empty(secondChange.RecipientCallbacks);
            Assert.Equal(firstChange.Room.Start.Version, secondChange.Room.Start.Version);
            Assert.Equal(start.UserIdsInJoinOrder, start.FindMatch(secondChange, CreatorUserId).ParticipantUserIds);
        }

        [Fact]
        public void RequestMatchStart_BeforeCountdownEnds_CreatesNoMatch()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            start.Clock.Advance(TimeSpan.FromSeconds(CountdownSeconds - OneSecond));

            LobbyMembershipChange change = start.RequestStartAs(CreatorUserId);

            Assert.False(change.Room.Start.MatchId.HasValue);
            Assert.Empty(change.RecipientCallbacks);
        }

        [Fact]
        public void RequestMatchStart_WhenOnePlayerIsNotReady_CreatesNoMatch()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            start.ChangeReadiness(start.UserIdsInJoinOrder.Last(), false);
            start.Clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));

            LobbyMembershipChange change = start.RequestStartAs(CreatorUserId);

            Assert.False(change.Room.Start.MatchId.HasValue);
            Assert.Empty(change.RecipientCallbacks);
        }

        [Fact]
        public void RequestMatchStart_WithFewerThanThreePlayers_CreatesNoMatch()
        {
            MatchStartScenario start = new MatchStartScenario(TwoPlayers, FourCardsPerPlayer);
            start.Clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));

            LobbyMembershipChange change = start.RequestStartAs(CreatorUserId);

            Assert.False(change.Room.Start.MatchId.HasValue);
            Assert.False(change.Room.Start.CountdownEndsAtUtc.HasValue);
        }

        [Fact]
        public void LeaveRoom_AfterMatchStarted_KeepsMatchParticipants()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange change = start.RequestStartAfterCountdown();

            start.Scenario.Registry.LeaveRoom(start.TokenOf(FirstGuestUserId), out _);

            Assert.Equal(start.UserIdsInJoinOrder, start.FindMatch(change, CreatorUserId).ParticipantUserIds);
        }

        [Fact]
        public void LeaveRoom_WhenRoomBecomesEmpty_ReleasesMatch()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange change = start.RequestStartAfterCountdown();

            LobbyMembershipChange lastDeparture = start.LeaveAll();

            Assert.Null(lastDeparture.Room);
            Assert.Null(start.FindMatch(change, CreatorUserId));
        }

        [Fact]
        public void TryLogOut_WithActiveParticipation_PreservesSessionAndMatch()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange change = start.RequestStartAfterCountdown();
            string token = start.TokenOf(CreatorUserId);

            bool wasLoggedOut = start.Scenario.Registry.TryLogOut(token, out SessionEnd sessionEnd,
                out bool hasActiveParticipation);

            Assert.False(wasLoggedOut);
            Assert.True(hasActiveParticipation);
            Assert.Null(sessionEnd);
            Assert.True(start.Scenario.Registry.TryFindSessionByToken(token, out _));
            Assert.NotNull(start.FindMatch(change, CreatorUserId));
        }

        [Fact]
        public void TryLogOut_WithoutMatch_RevokesSession()
        {
            SessionRegistry registry = new SessionRegistry();
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(CreatorUserId, "Creator"),
                out string token, out _));

            bool wasLoggedOut = registry.TryLogOut(token, out SessionEnd sessionEnd,
                out bool hasActiveParticipation);

            Assert.True(wasLoggedOut);
            Assert.False(hasActiveParticipation);
            Assert.NotNull(sessionEnd);
            Assert.False(registry.TryFindSessionByToken(token, out _));
        }


        [Fact]
        public void EndSession_OfLastRoomMember_ReleasesMatch()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange change = start.RequestStartAfterCountdown();
            start.LeaveAllExceptCreator();

            bool wasEnded = start.Scenario.Registry.EndSession(start.TokenOf(CreatorUserId), out SessionEnd sessionEnd);

            Assert.True(wasEnded);
            Assert.Null(sessionEnd.RoomDeparture.Room);
            Assert.Null(start.FindMatch(change, CreatorUserId));
        }

        [Fact]
        public void FindMatchOfParticipant_WithUserOutsideMatch_ReturnsNull()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange change = start.RequestStartAfterCountdown();

            MatchSnapshot match = start.FindMatch(change, NonParticipantUserId);

            Assert.Null(match);
        }

        [Fact]
        public void FindMatchOfParticipant_WithUnknownMatchId_ReturnsNull()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            start.RequestStartAfterCountdown();

            MatchSnapshot match = start.Scenario.Registry.FindMatchOfParticipant(Guid.NewGuid(), CreatorUserId);

            Assert.Null(match);
        }

        [Fact]
        public void ChangePlayerReadiness_WhenTheLastPlayerBecomesReady_ArmsANewCountdownOfThreeSeconds()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            long firstCountdownId = start.ArmedRoom.Room.Start.CountdownId;
            int lastUserId = start.UserIdsInJoinOrder.Last();
            start.ChangeReadiness(lastUserId, false);
            start.Clock.Advance(TimeSpan.FromSeconds(CountdownSeconds + OneSecond));

            LobbyMembershipChange change = start.ChangeReadiness(lastUserId, true);

            Assert.Equal(LobbyChangeStatus.Applied, change.Status);
            Assert.Equal(firstCountdownId + 1, change.Room.Start.CountdownId);
            Assert.Equal(start.Clock.NowUtc.AddSeconds(CountdownSeconds), change.Room.Start.CountdownEndsAtUtc);
            Assert.Equal(MinimumPlayerCount, change.Room.Start.ReadyUserIds.Count);
        }

        [Fact]
        public void ChangePlayerReadiness_WhenAReadyPlayerBecomesNotReady_CancelsTheCountdown()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange armed = start.ArmedRoom;
            int lastUserId = start.UserIdsInJoinOrder.Last();

            LobbyMembershipChange change = start.ChangeReadiness(lastUserId, false);

            Assert.True(armed.Room.Start.CountdownEndsAtUtc.HasValue);
            Assert.Equal(LobbyChangeStatus.Applied, change.Status);
            Assert.False(change.Room.Start.CountdownEndsAtUtc.HasValue);
            Assert.DoesNotContain(lastUserId, change.Room.Start.ReadyUserIds);
            Assert.Equal(MinimumPlayerCount - 1, change.Room.Start.ReadyUserIds.Count);
            Assert.True(change.Room.Start.Version > armed.Room.Start.Version);
        }

        [Fact]
        public void ChangePlayerReadiness_ToTheStateThePlayerAlreadyHas_ChangesNothingAndNotifiesNobody()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange armed = start.ArmedRoom;

            LobbyMembershipChange change = start.ChangeReadiness(CreatorUserId, true);

            Assert.Equal(LobbyChangeStatus.Applied, change.Status);
            Assert.Equal(armed.Room.Start.Version, change.Room.Start.Version);
            Assert.Equal(armed.Room.Start.CountdownId, change.Room.Start.CountdownId);
            Assert.Equal(armed.Room.Start.CountdownEndsAtUtc, change.Room.Start.CountdownEndsAtUtc);
            Assert.Empty(change.RecipientCallbacks);
        }

        [Fact]
        public void ChangePlayerReadiness_ToNotReadyWhenAlreadyNotReady_ChangesNothing()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            int lastUserId = start.UserIdsInJoinOrder.Last();
            LobbyMembershipChange firstChange = start.ChangeReadiness(lastUserId, false);

            LobbyMembershipChange repeated = start.ChangeReadiness(lastUserId, false);

            Assert.Equal(firstChange.Room.Start.Version, repeated.Room.Start.Version);
            Assert.Equal(firstChange.Room.Start.ReadyUserIds, repeated.Room.Start.ReadyUserIds);
            Assert.Empty(repeated.RecipientCallbacks);
        }

        [Fact]
        public void ChangePlayerReadiness_WithOnlyTwoPlayersReady_DoesNotArmACountdown()
        {
            MatchStartScenario start = new MatchStartScenario(TwoPlayers, FourCardsPerPlayer, readyPlayerCount: 1);

            LobbyMembershipChange change = start.ChangeReadiness(start.UserIdsInJoinOrder.Last(), true);

            Assert.Equal(TwoPlayers, change.Room.Start.ReadyUserIds.Count);
            Assert.False(change.Room.Start.CountdownEndsAtUtc.HasValue);
        }

        [Fact]
        public void ChangePlayerReadiness_WhenApplied_ReturnsTheCallbacksOfTheRoomMembersWithoutInvokingThem()
        {
            LobbyScenario scenario = new LobbyScenario();
            LobbyCallbackStub secondCallback = new LobbyCallbackStub();
            LobbyCallbackStub thirdCallback = new LobbyCallbackStub();
            scenario.AddPlayer(FirstGuestUserId, "lobby2", secondCallback);
            scenario.AddPlayer(FirstGuestUserId + 1, "lobby3", thirdCallback);

            LobbyMembershipChange change = LobbyReadinessHelper.MarkReady(
                scenario, scenario.CreatorToken, LobbyReadinessHelper.CreatorChannelId);

            Assert.Equal(new[] { CreatorUserId }, change.Room.Start.ReadyUserIds);
            Assert.Equal(TwoPlayers, change.RecipientCallbacks.Count);
            Assert.Contains(secondCallback, change.RecipientCallbacks);
            Assert.Contains(thirdCallback, change.RecipientCallbacks);
            Assert.Equal(0, secondCallback.CallCount);
            Assert.Equal(0, thirdCallback.CallCount);
        }

        [Fact]
        public void EnterRoom_WhileTheCountdownRuns_CancelsItBecauseTheNewPlayerIsNotReady()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            long armedCountdownId = start.ArmedRoom.Room.Start.CountdownId;

            string newcomerToken = start.Scenario.Authorize(NewcomerUserId);

            LobbyMembershipChange entry = start.Scenario.Registry.EnterRoom(
                new SessionChannelCaller(newcomerToken, "lobby" + NewcomerUserId), start.Scenario.RoomId, null);

            Assert.Equal(LobbyChangeStatus.Applied, entry.Status);
            Assert.False(entry.Room.Start.CountdownEndsAtUtc.HasValue);
            Assert.Equal(MinimumPlayerCount, entry.Room.Start.ReadyUserIds.Count);
            Assert.Equal(armedCountdownId, entry.Room.Start.CountdownId);
        }

        [Fact]
        public void LeaveRoom_OfTheOnlyPlayerWhoIsNotReady_ArmsTheCountdownForTheRest()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount + 1, FourCardsPerPlayer);
            long firstCountdownId = start.ArmedRoom.Room.Start.CountdownId;
            int notReadyUserId = start.UserIdsInJoinOrder.Last();
            LobbyMembershipChange cancelled = start.ChangeReadiness(notReadyUserId, false);

            LobbyMembershipChange departure = start.Scenario.Registry.LeaveRoom(start.TokenOf(notReadyUserId), out _);

            Assert.False(cancelled.Room.Start.CountdownEndsAtUtc.HasValue);
            Assert.True(departure.Room.Start.CountdownEndsAtUtc.HasValue);
            Assert.Equal(firstCountdownId + 1, departure.Room.Start.CountdownId);
            Assert.Equal(MinimumPlayerCount, departure.Room.Start.ReadyUserIds.Count);
        }

        [Fact]
        public void LeaveRoom_WhenFewerThanThreePlayersWouldRemain_CancelsTheCountdown()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange armed = start.ArmedRoom;

            LobbyMembershipChange departure = start.Scenario.Registry.LeaveRoom(
                start.TokenOf(start.UserIdsInJoinOrder.Last()), out _);

            Assert.True(armed.Room.Start.CountdownEndsAtUtc.HasValue);
            Assert.False(departure.Room.Start.CountdownEndsAtUtc.HasValue);
            Assert.Equal(TwoPlayers, departure.Room.Start.ReadyUserIds.Count);
        }

        [Fact]
        public void RequestMatchStart_WithStaleCountdownId_CreatesNoMatchUntilTheCurrentIdIsUsed()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            long staleCountdownId = start.ArmedRoom.Room.Start.CountdownId;
            int lastUserId = start.UserIdsInJoinOrder.Last();
            start.ChangeReadiness(lastUserId, false);
            long currentCountdownId = start.ChangeReadiness(lastUserId, true).Room.Start.CountdownId;
            start.Clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));

            LobbyMembershipChange withStaleId = start.RequestStartWithCountdownId(CreatorUserId, staleCountdownId);
            LobbyMembershipChange withCurrentId = start.RequestStartWithCountdownId(CreatorUserId, currentCountdownId);

            Assert.NotEqual(staleCountdownId, currentCountdownId);
            Assert.False(withStaleId.Room.Start.MatchId.HasValue);
            Assert.Empty(withStaleId.RecipientCallbacks);
            Assert.True(withCurrentId.Room.Start.MatchId.HasValue);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("unknown")]
        public void ChangePlayerReadiness_WithInvalidSession_RejectsWithoutChangingTheRoom(string token)
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange before = start.ArmedRoom;
            SessionChannelCaller invalidCaller = new SessionChannelCaller(token, LobbyReadinessHelper.CreatorChannelId);

            LobbyMembershipChange change = start.Scenario.Registry.ChangePlayerReadiness(
                invalidCaller, start.Scenario.RoomId, false);

            Assert.Equal(LobbyChangeStatus.InvalidSession, change.Status);
            Assert.Null(change.Room);
            LobbyMembershipChange repeated = start.ChangeReadiness(CreatorUserId, true);
            Assert.Equal(before.Room.Start.Version, repeated.Room.Start.Version);
            Assert.Empty(repeated.RecipientCallbacks);
        }

        [Fact]
        public void ChangePlayerReadiness_ByPlayerOutsideTheRoom_RejectsWithNotInRoomWithoutChangingTheRoom()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange before = start.ArmedRoom;
            Assert.True(start.Scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(NonParticipantUserId, "Outsider"),
                out string outsiderToken, out _));

            LobbyMembershipChange change = start.Scenario.Registry.ChangePlayerReadiness(
                new SessionChannelCaller(outsiderToken, "outsider"), start.Scenario.RoomId, true);

            Assert.Equal(LobbyChangeStatus.NotInRoom, change.Status);
            Assert.Null(change.Room);
            LobbyMembershipChange repeated = start.ChangeReadiness(CreatorUserId, true);
            Assert.Equal(before.Room.Start.Version, repeated.Room.Start.Version);
            Assert.Empty(repeated.RecipientCallbacks);
        }

        [Fact]
        public void ChangePlayerReadiness_ForAnotherRoomId_RejectsWithNotInRoomWithoutChangingTheRoom()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange before = start.ArmedRoom;

            LobbyMembershipChange change = start.Scenario.Registry.ChangePlayerReadiness(
                new SessionChannelCaller(start.TokenOf(CreatorUserId), LobbyReadinessHelper.CreatorChannelId),
                start.Scenario.RoomId + UnknownRoomOffset,
                false);

            Assert.Equal(LobbyChangeStatus.NotInRoom, change.Status);
            Assert.Null(change.Room);
            LobbyMembershipChange repeated = start.ChangeReadiness(CreatorUserId, true);
            Assert.Equal(before.Room.Start.Version, repeated.Room.Start.Version);
            Assert.Empty(repeated.RecipientCallbacks);
        }

        [Fact]
        public void RequestMatchStart_ByPlayerOutsideTheRoom_RejectsWithNotInRoomAndCreatesNoMatch()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange before = start.ArmedRoom;
            Assert.True(start.Scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(NonParticipantUserId, "Outsider"),
                out string outsiderToken, out _));
            start.Clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));

            LobbyMembershipChange change = start.Scenario.MatchStart.RequestMatchStart(
                new SessionChannelCaller(
                    outsiderToken, "outsider"), start.Scenario.RoomId, before.Room.Start.CountdownId);

            Assert.Equal(LobbyChangeStatus.NotInRoom, change.Status);
            Assert.Null(change.Room);
            Assert.Empty(change.RecipientCallbacks);
            LobbyMembershipChange repeated = start.ChangeReadiness(CreatorUserId, true);
            Assert.False(repeated.Room.Start.MatchId.HasValue);
            Assert.Equal(before.Room.Start.Version, repeated.Room.Start.Version);
            Assert.Equal(before.Room.Start.CountdownId, repeated.Room.Start.CountdownId);
            Assert.Empty(repeated.RecipientCallbacks);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("unknown")]
        public void RequestMatchStart_WithInvalidSession_RejectsAndCreatesNoMatch(string token)
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            long countdownId = start.ArmedRoom.Room.Start.CountdownId;
            start.Clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));

            LobbyMembershipChange change = start.Scenario.MatchStart.RequestMatchStart(
                new SessionChannelCaller(
                    token, LobbyReadinessHelper.CreatorChannelId), start.Scenario.RoomId, countdownId);

            Assert.Equal(LobbyChangeStatus.InvalidSession, change.Status);
            Assert.Null(change.Room);
            LobbyMembershipChange repeated = start.ChangeReadiness(CreatorUserId, true);
            Assert.False(repeated.Room.Start.MatchId.HasValue);
            Assert.Empty(repeated.RecipientCallbacks);
        }

        [Fact]
        public void ChangePlayerReadiness_AfterTheMatchStarted_RejectsAChangeWithMatchAlreadyStarted()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange started = start.RequestStartAfterCountdown();

            LobbyMembershipChange change = start.ChangeReadiness(start.UserIdsInJoinOrder.Last(), false);

            Assert.Equal(LobbyChangeStatus.MatchAlreadyStarted, change.Status);
            Assert.Null(change.Room);
            LobbyMembershipChange repeated = start.ChangeReadiness(CreatorUserId, true);
            Assert.Equal(started.Room.Start.MatchId, repeated.Room.Start.MatchId);
            Assert.Equal(started.Room.Start.Version, repeated.Room.Start.Version);
            Assert.Empty(repeated.RecipientCallbacks);
        }

        [Fact]
        public void ChangePlayerReadiness_AfterTheMatchStartedToTheSameState_IsAppliedWithoutChanges()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange started = start.RequestStartAfterCountdown();

            LobbyMembershipChange change = start.ChangeReadiness(CreatorUserId, true);

            Assert.Equal(LobbyChangeStatus.Applied, change.Status);
            Assert.Equal(started.Room.Start.Version, change.Room.Start.Version);
            Assert.Equal(started.Room.Start.MatchId, change.Room.Start.MatchId);
        }

        [Fact]
        public void ChangeCardsPerPlayer_AfterTheMatchStarted_RejectsAnotherModeAndKeepsTheMatchMode()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange started = start.RequestStartAfterCountdown();

            LobbyMembershipChange change = start.ChangeCardsPerPlayer(CreatorUserId, EightCardsPerPlayer);

            Assert.Equal(LobbyChangeStatus.MatchAlreadyStarted, change.Status);
            Assert.Null(change.Room);
            Assert.Equal(FourCardsPerPlayer, start.FindMatch(started, CreatorUserId).CardsPerPlayerCount);
        }

        [Fact]
        public void ChangeCardsPerPlayer_AfterTheMatchStartedToTheSameMode_IsAppliedWithoutChanges()
        {
            MatchStartScenario start = new MatchStartScenario(MinimumPlayerCount, FourCardsPerPlayer);
            LobbyMembershipChange started = start.RequestStartAfterCountdown();

            LobbyMembershipChange change = start.ChangeCardsPerPlayer(CreatorUserId, FourCardsPerPlayer);

            Assert.Equal(LobbyChangeStatus.Applied, change.Status);
            Assert.Equal(started.Room.Start.Version, change.Room.Start.Version);
            Assert.Equal(started.Room.Start.MatchId, change.Room.Start.MatchId);
        }

        private static long ArmRoomWithCallbacks(
            LobbyScenario scenario, LobbyCallbackStub firstGuestCallback, LobbyCallbackStub secondGuestCallback)
        {
            string firstGuestChannel = LobbyChannelPrefix + FirstGuestUserId;
            string secondGuestChannel = LobbyChannelPrefix + SecondGuestUserId;
            string firstGuestToken = scenario.AddPlayer(FirstGuestUserId, firstGuestChannel, firstGuestCallback);
            string secondGuestToken = scenario.AddPlayer(SecondGuestUserId, secondGuestChannel, secondGuestCallback);
            LobbyMembershipChange creatorReady = LobbyReadinessHelper.MarkReady(
                scenario, scenario.CreatorToken, LobbyReadinessHelper.CreatorChannelId);
            LobbyMembershipChange firstGuestReady = LobbyReadinessHelper.MarkReady(
                scenario, firstGuestToken, firstGuestChannel);
            LobbyMembershipChange armed = LobbyReadinessHelper.MarkReady(
                scenario, secondGuestToken, secondGuestChannel);
            AssertAppliedStart(creatorReady);
            AssertAppliedStart(firstGuestReady);
            LobbyStartSnapshot armedStart = AssertAppliedStart(armed);
            Assert.True(armedStart.CountdownEndsAtUtc.HasValue);
            Assert.False(armedStart.MatchId.HasValue);
            Assert.Equal(MinimumPlayerCount, armedStart.ReadyUserIds.Count);

            return armedStart.CountdownId;
        }

        private static Guid ReserveMatchStart(LobbyScenario scenario, SessionChannelCaller caller, long countdownId)
        {
            MatchStartPreparation preparation = scenario.Registry.PrepareMatchStart(
                caller, scenario.RoomId, countdownId);
            Assert.NotNull(preparation);
            AssertAppliedStart(preparation.LobbyMembershipChange);
            Assert.NotNull(preparation.GameRegistration);
            Assert.NotEqual(Guid.Empty, preparation.GameRegistration.MatchId);

            return preparation.GameRegistration.MatchId;
        }

        private static LobbyStartSnapshot AssertAppliedStart(LobbyMembershipChange change)
        {
            Assert.NotNull(change);
            Assert.Equal(LobbyChangeStatus.Applied, change.Status);
            Assert.NotNull(change.Room);
            Assert.NotNull(change.Room.Start);
            Assert.NotNull(change.RecipientCallbacks);

            return change.Room.Start;
        }

        private static void AssertPendingStart(LobbyMembershipChange change, long countdownId)
        {
            LobbyStartSnapshot pendingStart = AssertAppliedStart(change);
            Assert.False(pendingStart.MatchId.HasValue);
            Assert.True(pendingStart.CountdownEndsAtUtc.HasValue);
            Assert.Equal(countdownId, pendingStart.CountdownId);
            Assert.Equal(MinimumPlayerCount, pendingStart.ReadyUserIds.Count);
            Assert.Empty(change.RecipientCallbacks);
        }

        private sealed class TestClock
        {
            internal DateTime NowUtc { get; private set; } = _startUtc;

            internal void Advance(TimeSpan elapsed)
            {
                NowUtc = NowUtc.Add(elapsed);
            }

            internal void SetKind(DateTimeKind kind)
            {
                NowUtc = DateTime.SpecifyKind(NowUtc, kind);
            }

            internal DateTime ReadUtcNow()
            {
                return NowUtc;
            }
        }

        private sealed class MatchStartScenario
        {
            private readonly Dictionary<int, string> _tokensByUserId = new Dictionary<int, string>();

            internal MatchStartScenario(int playerCount, int cardsPerPlayerCount)
                : this(playerCount, cardsPerPlayerCount, playerCount)
            {
            }

            internal MatchStartScenario(int playerCount, int cardsPerPlayerCount, int readyPlayerCount)
            {
                Clock = new TestClock();
                Scenario = new LobbyScenario(new SessionRegistry(Clock.ReadUtcNow));
                _tokensByUserId[CreatorUserId] = Scenario.CreatorToken;
                UserIdsInJoinOrder = Enumerable.Range(CreatorUserId, playerCount).ToList().AsReadOnly();

                foreach (int userId in UserIdsInJoinOrder.Skip(1))
                {
                    _tokensByUserId[userId] = Scenario.AddPlayer(userId, ChannelOf(userId), null);
                }

                Scenario.Registry.ChangeCardsPerPlayer(CallerOf(CreatorUserId), Scenario.RoomId, cardsPerPlayerCount);

                foreach (int userId in UserIdsInJoinOrder.Take(readyPlayerCount))
                {
                    ArmedRoom = ChangeReadiness(userId, true);
                }
            }

            internal TestClock Clock { get; }

            internal LobbyMembershipChange ArmedRoom { get; }

            internal LobbyScenario Scenario { get; }

            internal IReadOnlyList<int> UserIdsInJoinOrder { get; }

            internal string TokenOf(int userId)
            {
                return _tokensByUserId[userId];
            }

            internal LobbyMembershipChange ChangeReadiness(int userId, bool isReady)
            {
                return Scenario.Registry.ChangePlayerReadiness(CallerOf(userId), Scenario.RoomId, isReady);
            }

            internal LobbyMembershipChange ChangeCardsPerPlayer(int userId, int cardsPerPlayerCount)
            {
                return Scenario.Registry.ChangeCardsPerPlayer(CallerOf(userId), Scenario.RoomId, cardsPerPlayerCount);
            }

            internal LobbyMembershipChange RequestStartWithCountdownId(int userId, long countdownId)
            {
                return Scenario.MatchStart.RequestMatchStart(CallerOf(userId), Scenario.RoomId, countdownId);
            }

            internal LobbyMembershipChange RequestStartAfterCountdown()
            {
                Clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));

                return RequestStartAs(CreatorUserId);
            }

            internal LobbyMembershipChange RequestStartAs(int userId)
            {
                long armedCountdownId = ArmedRoom.Room.Start.CountdownId;

                return Scenario.MatchStart.RequestMatchStart(CallerOf(userId), Scenario.RoomId, armedCountdownId);
            }

            internal MatchSnapshot FindMatch(LobbyMembershipChange change, int userId)
            {
                return Scenario.Registry.FindMatchOfParticipant(change.Room.Start.MatchId.Value, userId);
            }

            internal void LeaveAllExceptCreator()
            {
                foreach (int userId in UserIdsInJoinOrder.Skip(1))
                {
                    Scenario.Registry.LeaveRoom(TokenOf(userId), out _);
                }
            }

            internal LobbyMembershipChange LeaveAll()
            {
                LobbyMembershipChange lastDeparture = null;

                foreach (int userId in UserIdsInJoinOrder)
                {
                    lastDeparture = Scenario.Registry.LeaveRoom(TokenOf(userId), out _);
                }

                return lastDeparture;
            }

            internal SessionChannelCaller CallerOf(int userId)
            {
                string channelId;

                if (userId == CreatorUserId)
                {
                    channelId = LobbyReadinessHelper.CreatorChannelId;
                }
                else
                {
                    channelId = ChannelOf(userId);
                }

                return new SessionChannelCaller(TokenOf(userId), channelId);
            }

            private static string ChannelOf(int userId)
            {
                return LobbyChannelPrefix + userId;
            }
        }
    }
}
