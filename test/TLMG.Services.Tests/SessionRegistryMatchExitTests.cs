using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Repository.Hierarchy;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Domain.Repositories;
using TLMG.Services.Lobby;
using TLMG.Services.Match;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryMatchExitTests
    {
        private const int CancelledMatchPoints = 0;
        private const int MinimumPlayerCount = 3;
        private const int SecondRound = 2;
        private const int AfterOnePlacementAndExitVersion = 3;
        private const int CardsPerPlayer = MatchPlayScenario.CardsPerPlayerCount;
        private const int GraceSeconds = 15;
        private const int LateEvaluationSeconds = 25;
        private const int LossGapSeconds = 4;
        private const int FriendsHeartbeatCount = 9;
        private const int HeartbeatGapSeconds = 3;
        private const int ConfirmationDelaySeconds = 7;
        private const int MatchLinkSilenceSeconds = 9;
        private const int InitialConfirmedSequence = 0;
        private const int FirstPulseSequence = 1;
        private const int SecondPulseSequence = 2;
        private const int OneSecond = 1;
        private const int OrphanLimitSeconds = 30;
        private const int OrphanUserId = 1;
        private const int UnrelatedUserId = 90;
        private const int NoUserId = 0;
        private const int OneSuccessfulChallenge = 1;
        private const int OneMillisecond = 1;
        private const int RemainingPlayerCount = MinimumPlayerCount - 1;
        private const int LostPlayerIndex = 2;
        private const int SecondPlayerIndex = 1;
        private const int LossVersionIncrement = 1;
        private const int LossAndOutcomeVersionIncrement = 2;
        private const string ReturnChannelSuffix = "-return";

        [Theory]
        [InlineData(DateTimeKind.Unspecified)]
        [InlineData(DateTimeKind.Local)]
        public void LeaveRoom_WithInvalidClock_PreservesMembershipAndSubscription(DateTimeKind clockKind)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            int version = scenario.ReadVersionAs(userId);
            scenario.Clock.SetKind(clockKind);

            LobbyMembershipChange change = scenario.Registry.LeaveRoom(
                scenario.TokenOf(userId),
                out IReadOnlyList<MatchViewDelivery> deliveries);
            Assert.Equal(LobbyChangeStatus.DataFailure, change.Status);
            Assert.Empty(deliveries);
            Assert.False(scenario.CloseMatchChannelOf(userId));

            scenario.Clock.SetKind(DateTimeKind.Utc);
            MatchDelivery placed = scenario.Place(userId, MatchCardKind.Safe);
            Assert.True(placed.IsSuccess);
            Assert.Equal(scenario.UserIds.Count, placed.ViewDeliveries.Count);
            foreach (int expectedId in scenario.UserIds)
            {
                Assert.Single(placed.ViewDeliveries, delivery => delivery.Callback == scenario.CallbackOf(expectedId));
            }
            Assert.All(placed.ViewDeliveries, viewDelivery => Assert.Equal(
                version + 1, viewDelivery.MatchView.Version));
        }

        [Theory]
        [InlineData(DateTimeKind.Unspecified)]
        [InlineData(DateTimeKind.Local)]
        public void Subscribe_WithInvalidClock_PreservesPendingGraceUntilExpiry(DateTimeKind clockKind)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            Assert.True(scenario.CloseMatchChannelOf(userId));
            int version = scenario.ReadVersionAs(scenario.UserIds[1]);
            scenario.Clock.SetKind(clockKind);
            scenario.Clock.Advance(TimeSpan.FromSeconds(GraceSeconds));

            MatchDelivery rejected = scenario.Subscribe(userId);
            Assert.False(rejected.IsSuccess);
            Assert.Equal(ErrorKeys.Common.Unexpected, rejected.ErrorKey);
            Assert.Empty(rejected.ViewDeliveries);

            scenario.Clock.SetKind(DateTimeKind.Utc);
            MatchDelivery expired = scenario.Subscribe(userId);
            Assert.False(expired.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotInMatch, expired.ErrorKey);
            Assert.NotEmpty(expired.ViewDeliveries);
            Assert.All(expired.ViewDeliveries, viewDelivery => Assert.Equal(
                version + 1, viewDelivery.MatchView.Version));
            MatchDelivery repeated = scenario.Subscribe(userId);
            Assert.False(repeated.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotInMatch, repeated.ErrorKey);
            Assert.Empty(repeated.ViewDeliveries);
        }

        [Fact]
        public void StartRegisteredSession_WithInvalidReplacementTime_PreservesOldChannel()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            int version = scenario.ReadVersionAs(userId);
            scenario.Clock.SetKind(DateTimeKind.Unspecified);
            Assert.False(scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(userId, "Replacement"),
                out string rejectedToken, out SessionEnd replaced));
            Assert.Null(rejectedToken);
            Assert.Null(replaced);
            scenario.Clock.SetKind(DateTimeKind.Utc);
            Assert.Equal(version, scenario.ReadVersionAs(userId));
            Assert.True(scenario.Place(userId, MatchCardKind.Safe).IsSuccess);
        }

        [Fact]
        public void LeaveRoom_VoluntaryDuringMatch_RemovesPlayerFromEngineAndRestartsRound()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int creatorUserId = scenario.CreatorUserId;
            int leavingUserId = scenario.UserIds[1];
            scenario.Place(creatorUserId, MatchCardKind.Safe);

            IReadOnlyList<MatchViewDelivery> deliveries = LeaveVoluntarily(scenario, leavingUserId);

            MatchView creatorView = deliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(creatorUserId))).MatchView;
            Assert.Equal(SecondRound, creatorView.RoundNumber);
            Assert.Equal(AfterOnePlacementAndExitVersion, creatorView.Version);
            Assert.Equal(creatorUserId, creatorView.PlayerInTurnUserId);
            Assert.True(creatorView.Players.Single(player => player.UserId == leavingUserId).HasLeftMatch);
            MatchPlayerView creatorPlayer = creatorView.Players.Single(player => player.UserId == creatorUserId);
            Assert.Equal(0, creatorPlayer.PileCardCount);
            Assert.Equal(CardsPerPlayer, creatorPlayer.HandCardCount);
        }

        [Fact]
        public void LeaveRoom_VoluntaryDuringMatch_NotifiesOnlyTheOtherSubscribedPlayers()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            int leavingUserId = scenario.UserIds[1];
            int subscribedUserId = scenario.UserIds[2];
            Assert.True(scenario.Subscribe(leavingUserId).IsSuccess);
            Assert.True(scenario.Subscribe(subscribedUserId).IsSuccess);

            IReadOnlyList<MatchViewDelivery> deliveries = LeaveVoluntarily(scenario, leavingUserId);

            MatchViewDelivery delivery = Assert.Single(deliveries);
            Assert.Same(scenario.CallbackOf(subscribedUserId), delivery.Callback);
        }

        [Fact]
        public void LeaveRoom_WhenTurnPlayerLeaves_GivesTurnToFirstActivePlayer()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();

            IReadOnlyList<MatchViewDelivery> deliveries = LeaveVoluntarily(scenario, scenario.CreatorUserId);

            Assert.Equal(scenario.UserIds.Count - 1, deliveries.Count);
            foreach (int expectedId in scenario.UserIds.Where(id => id != scenario.CreatorUserId))
            {
                Assert.Single(deliveries, delivery => delivery.Callback == scenario.CallbackOf(expectedId));
            }
            Assert.All(deliveries, viewDelivery => Assert.Equal(
                scenario.UserIds[1], viewDelivery.MatchView.PlayerInTurnUserId));
        }

        [Fact]
        public void LeaveRoom_WhenOnlyOneActivePlayerRemains_HeWinsAtOnce()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int survivorUserId = scenario.UserIds[2];
            LeaveVoluntarily(scenario, scenario.CreatorUserId);

            IReadOnlyList<MatchViewDelivery> deliveries = LeaveVoluntarily(scenario, scenario.UserIds[1]);

            MatchView survivorView = Assert.Single(deliveries).MatchView;
            Assert.Equal(MatchRoundPhase.MatchFinished, survivorView.Phase);
            Assert.Equal(survivorUserId, survivorView.WinnerUserId);
            Assert.NotNull(survivorView.FinalStandings);
            Assert.Equal(scenario.UserIds.Count, survivorView.FinalStandings.Count);
            Assert.Equal(survivorUserId, survivorView.FinalStandings[0].UserId);
            Assert.All(survivorView.FinalStandings.Where(row => row.UserId != survivorUserId),
                row => Assert.Equal(0, row.Points));
            Assert.False(survivorView.CanPlaceCard);
        }

        [Fact]
        public void LeaveRoom_VoluntaryDuringMatch_ReportsCauseAndAuthorizedMatch()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            IReadOnlyList<MatchViewDelivery> deliveries;

            LobbyMembershipChange change = scenario.Registry.LeaveRoom(
                scenario.TokenOf(scenario.UserIds[1]), out deliveries);

            Assert.Equal(RoomExitCause.Voluntary, change.ExitCause);
            Assert.True(change.HasLeftAuthorizedMatch);
        }

        [Fact]
        public void LeaveRoom_BeforeTheMatch_DoesNotTouchAnyMatch()
        {
            LobbyScenario scenario = new LobbyScenario();
            IReadOnlyList<MatchViewDelivery> deliveries;

            LobbyMembershipChange change = scenario.Registry.LeaveRoom(scenario.CreatorToken, out deliveries);

            Assert.False(change.HasLeftAuthorizedMatch);
            Assert.Empty(deliveries);
            Assert.Equal(RoomExitCause.Voluntary, change.ExitCause);
        }

        [Fact]
        public void LeaveRoom_TwiceInARow_SecondIsRejectedWithoutDeliveries()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int leavingUserId = scenario.UserIds[1];
            LeaveVoluntarily(scenario, leavingUserId);
            int versionBefore = scenario.ReadVersionAs(scenario.CreatorUserId);
            IReadOnlyList<MatchViewDelivery> deliveries;

            LobbyMembershipChange secondChange = scenario.Registry.LeaveRoom(
                scenario.TokenOf(leavingUserId), out deliveries);

            Assert.Equal(LobbyChangeStatus.NotInRoom, secondChange.Status);
            Assert.Empty(deliveries);
            Assert.Equal(versionBefore, scenario.ReadVersionAs(scenario.CreatorUserId));
        }

        [Fact]
        public void LeaveRoom_WithInvalidToken_IsRejectedWithoutDeliveries()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int versionBefore = scenario.ReadVersionAs(scenario.CreatorUserId);
            IReadOnlyList<MatchViewDelivery> deliveries;

            LobbyMembershipChange change = scenario.Registry.LeaveRoom("unknown-token", out deliveries);

            Assert.Equal(LobbyChangeStatus.InvalidSession, change.Status);
            Assert.Empty(deliveries);
            Assert.Equal(versionBefore, scenario.ReadVersionAs(scenario.CreatorUserId));
        }

        [Fact]
        public void EndSession_DuringMatch_ReportsTheCauseAndLeavesTheEngineUntouched()
        {
            const RoomExitCause ExitCause = RoomExitCause.SessionEnded;
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int creatorUserId = scenario.CreatorUserId;
            int leavingUserId = scenario.UserIds[1];
            MatchView before = scenario.ReadViewAs(creatorUserId);

            LobbyMembershipChange change = LeaveByCause(scenario, leavingUserId, ExitCause);

            MatchView after = scenario.ReadViewAs(creatorUserId);
            Assert.Equal(ExitCause, change.ExitCause);
            Assert.True(change.HasLeftAuthorizedMatch);
            Assert.Equal(before.Version, after.Version);
            Assert.Equal(before.RoundNumber, after.RoundNumber);
            Assert.False(after.Players.Single(player => player.UserId == leavingUserId).HasLeftMatch);
        }

        [Fact]
        public void SubscribeToMatch_AfterEveryLinkWasLostAndGraceEnded_RejectsEveryPlayerAndFinishesTheMatch()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            CloseEveryMatchChannel(scenario);
            scenario.Clock.Advance(TimeSpan.FromSeconds(GraceSeconds));

            MatchDelivery recovery = scenario.Subscribe(scenario.CreatorUserId);

            MatchSnapshot match = scenario.Registry.FindMatchOfParticipant(scenario.MatchId, scenario.CreatorUserId);
            Assert.False(recovery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotInMatch, recovery.ErrorKey);
            Assert.Empty(recovery.ViewDeliveries);
            Assert.NotNull(match);
            Assert.Equal(RoundPhase.MatchFinished, match.Phase);
            AssertEveryPlayerIsRejected(scenario);
        }

        [Fact]
        public void SubscribeToMatch_WithinGraceAfterLosingTheLink_RecoversTheSameRoundAndHand()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            MatchView before = scenario.ReadViewAs(userId);
            Assert.True(scenario.CloseMatchChannelOf(userId));
            scenario.Clock.Advance(TimeSpan.FromSeconds(GraceSeconds - 1));

            MatchDelivery recovery = scenario.Subscribe(userId);

            Assert.True(recovery.IsSuccess);
            MatchView recovered = recovery.ViewDeliveries.Single(
                viewDelivery => viewDelivery.Callback == scenario.CallbackOf(userId))
                .MatchView;
            Assert.Null(recovery.ErrorKey);
            Assert.Equal(before.RoundNumber, recovered.RoundNumber);
            Assert.Equal(before.OwnHandCards, recovered.OwnHandCards);
            Assert.False(recovered.Players.Single(player => player.UserId == userId).HasLeftMatch);
        }

        [Fact]
        public void SubscribeToMatch_WithinGraceAfterWinningAChallenge_KeepsTheProgress()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            scenario.WinRoundWithABetOfOne();
            Assert.True(scenario.CloseMatchChannelOf(userId));
            scenario.Clock.Advance(TimeSpan.FromSeconds(GraceSeconds - 1));

            MatchDelivery recovery = scenario.Subscribe(userId);

            Assert.True(recovery.IsSuccess);
            MatchView recovered = recovery.ViewDeliveries.Single(
                viewDelivery => viewDelivery.Callback == scenario.CallbackOf(userId))
                .MatchView;
            MatchPlayerView leader = recovered.Players.Single(player => player.UserId == userId);
            Assert.False(leader.HasLeftMatch);
            Assert.Equal(OneSuccessfulChallenge, leader.SuccessfulChallengeCount);
            Assert.NotEqual(MatchRoundPhase.MatchFinished, recovered.Phase);
        }

        [Fact]
        public void SubscribeToMatch_AfterLeaderAndSecondPlayerGraceEnded_DeclaresLeaderAndPersistsOnce()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            MatchHistoryStub history = scenario.History;
            int leaderUserId = scenario.UserIds[0];
            int secondUserId = scenario.UserIds[1];
            int survivorUserId = scenario.UserIds[2];
            scenario.WinRoundWithABetOfOne();
            ExpireGraceOf(scenario, leaderUserId, survivorUserId);
            ExpireGraceOf(scenario, secondUserId, survivorUserId);

            MatchView view = scenario.ReadViewAs(survivorUserId);
            scenario.Registry.EvaluateConnectionDeadlines();

            GameFinalization finalization = Assert.Single(history.Finalizations);
            GameParticipantRecord winnerRecord = finalization.Participants.Single(
                record => record.FinalStatus == GameParticipantFinalStatus.Winner);
            Assert.Equal(MatchRoundPhase.MatchFinished, view.Phase);
            Assert.Equal(leaderUserId, view.WinnerUserId);
            Assert.Equal(new[] { leaderUserId, survivorUserId, secondUserId },
                view.FinalStandings.Select(row => row.UserId));
            Assert.Equal(new[] { 3, 1, 0 }, view.FinalStandings.Select(row => row.Points));
            Assert.False(finalization.IsAbandoned);
            Assert.Equal(leaderUserId, winnerRecord.UserId);
            Assert.Equal(view.FinalStandings[0].Position, winnerRecord.Position);
            Assert.Equal(view.FinalStandings[0].Points, winnerRecord.Points);
            Assert.NotNull(winnerRecord.LeftAtUtc);
        }

        [Fact]
        public void SubscribeToMatch_AfterTwoGraceEndsWithoutProgress_CancelsWithoutWinnerOrPoints()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            MatchHistoryStub history = scenario.History;
            int survivorUserId = scenario.UserIds[2];
            ExpireGraceOf(scenario, scenario.UserIds[0], survivorUserId);
            ExpireGraceOf(scenario, scenario.UserIds[1], survivorUserId);

            MatchView view = scenario.ReadViewAs(survivorUserId);

            GameFinalization finalization = Assert.Single(history.Finalizations);
            Assert.Equal(MatchRoundPhase.MatchFinished, view.Phase);
            Assert.Equal(NoUserId, view.WinnerUserId);
            Assert.Null(view.FinalStandings);
            Assert.True(finalization.IsAbandoned);
            Assert.Equal(scenario.UserIds.OrderBy(id => id),
                finalization.Participants.Select(record => record.UserId).OrderBy(id => id));
            Assert.All(finalization.Participants, record => Assert.Null(record.Position));
            Assert.All(finalization.Participants, record => Assert.Equal(CancelledMatchPoints, record.Points));
            Assert.DoesNotContain(finalization.Participants,
                record => record.FinalStatus == GameParticipantFinalStatus.Winner);
        }

        [Theory]
        [InlineData(GameFinalizationStatus.DataFailure)]
        [InlineData(GameFinalizationStatus.FinalizationConflict)]
        public void FinalizeMatch_AfterConfiguredFailure_SavesOnlyOnTheNextAttempt(GameFinalizationStatus failure)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            MatchHistoryStub history = scenario.History;
            GameFinalization finalization = new GameFinalization { MatchId = scenario.MatchId };
            history.NextFinalizationFailure = failure;

            Assert.Equal(failure, history.FinalizeMatch(finalization));
            Assert.Null(history.NextFinalizationFailure);
            Assert.Equal(GameFinalizationStatus.Saved, history.FinalizeMatch(finalization));
            Assert.Equal(GameFinalizationStatus.AlreadySaved, history.FinalizeMatch(finalization));
            Guid matchId = scenario.MatchId;
            Assert.Equal(new[] { matchId, matchId, matchId }, history.Finalizations.Select(record => record.MatchId));
        }

        [Fact]
        public void EvaluateConnectionDeadlines_AfterDataFailure_RetriesOnceAndKeepsTheSuccessfulWrite()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            CloseEveryMatchChannel(scenario);
            MatchHistoryStub history = scenario.History;
            Assert.Empty(history.Finalizations);
            history.NextFinalizationFailure = GameFinalizationStatus.DataFailure;
            scenario.Clock.Advance(TimeSpan.FromSeconds(GraceSeconds));

            scenario.Registry.EvaluateConnectionDeadlines();
            GameFinalization pending = Assert.Single(history.Finalizations);
            Assert.Equal(scenario.MatchId, pending.MatchId);
            Assert.Null(history.NextFinalizationFailure);

            scenario.Registry.EvaluateConnectionDeadlines();
            Assert.Equal(new[] { pending, pending }, history.Finalizations);
            Assert.False(history.AbandonUnpublishedMatch(pending.MatchId));
            scenario.Registry.EvaluateConnectionDeadlines();
            Assert.Equal(new[] { pending, pending }, history.Finalizations);
        }

        [Fact]
        public void EvaluateConnectionDeadlines_WithConflict_LogsOnceAndSavesTheNextMatch()
        {
            MatchPlayScenario first = new MatchPlayScenario(MinimumPlayerCount);
            MatchPlayScenario second = first.CreateAnotherMatch(MinimumPlayerCount, UnrelatedUserId);
            first.SubscribeAll();
            second.SubscribeAll();
            CloseEveryMatchChannel(first);
            CloseEveryMatchChannel(second);
            Guid[] orderedIds = { first.MatchId, second.MatchId };
            Array.Sort(orderedIds);
            MatchHistoryStub history = first.History;
            Assert.Empty(history.Finalizations);
            history.NextFinalizationFailure = GameFinalizationStatus.FinalizationConflict;
            first.Clock.Advance(TimeSpan.FromSeconds(GraceSeconds));
            Logger logger = (Logger)LogManager.GetLogger(
                typeof(SessionRegistry).Assembly, typeof(SessionRegistry)).Logger;
            MemoryAppender events = new MemoryAppender();
            Level previousLevel = logger.Level;
            bool wasConfigured = logger.Repository.Configured;
            try
            {
                logger.AddAppender(events);
                logger.Level = Level.Error;
                logger.Repository.Configured = true;
                first.Registry.EvaluateConnectionDeadlines();
                Assert.Equal(orderedIds, history.Finalizations.Select(record => record.MatchId));
                first.Registry.EvaluateConnectionDeadlines();
                Assert.Equal(orderedIds, history.Finalizations.Select(record => record.MatchId));
                LoggingEvent rejection = Assert.Single(events.GetEvents());
                Assert.Equal(Level.Error, rejection.Level);
                Assert.Contains(orderedIds.First().ToString(), rejection.RenderedMessage);
                Assert.Contains(GameFinalizationStatus.FinalizationConflict.ToString(), rejection.RenderedMessage);
                Assert.True(history.AbandonUnpublishedMatch(orderedIds.First()));
                Assert.False(history.AbandonUnpublishedMatch(orderedIds.Last()));
            }
            finally
            {
                logger.RemoveAppender(events);
                logger.Level = previousLevel;
                logger.Repository.Configured = wasConfigured;
                events.Close();
            }
        }

        [Fact]
        public void EvaluateConnectionDeadlines_WithInvalidFinalization_AttemptsItOnceAndSavesNextMatch()
        {
            MatchPlayScenario first = new MatchPlayScenario(MinimumPlayerCount);
            MatchPlayScenario second = first.CreateAnotherMatch(MinimumPlayerCount, UnrelatedUserId);
            first.SubscribeAll();
            second.SubscribeAll();
            CloseEveryMatchChannel(first);
            CloseEveryMatchChannel(second);
            Guid[] orderedIds = { first.MatchId, second.MatchId };
            Array.Sort(orderedIds);
            Guid rejectedId = orderedIds.First();
            Guid validId = orderedIds.Last();
            MatchHistoryStub history = first.History;
            Assert.True(history.AbandonUnpublishedMatch(rejectedId));
            Assert.Empty(history.Finalizations);
            first.Clock.Advance(TimeSpan.FromSeconds(GraceSeconds));

            first.Registry.EvaluateConnectionDeadlines();

            Assert.Equal(orderedIds, history.Finalizations.Select(record => record.MatchId));
            Assert.False(history.AbandonUnpublishedMatch(validId));

            first.Registry.EvaluateConnectionDeadlines();

            Assert.Equal(orderedIds, history.Finalizations.Select(record => record.MatchId));
        }

        [Fact]
        public void SubscribeToMatch_AfterFirstLinkDeadlineWithoutLinking_RejectsAndFinishesTheMatch()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            Assert.True(scenario.Subscribe(scenario.CreatorUserId).IsSuccess);
            scenario.Clock.Advance(TimeSpan.FromSeconds(LateEvaluationSeconds));

            MatchDelivery recovery = scenario.Subscribe(scenario.UserIds[1]);

            MatchSnapshot match = scenario.Registry.FindMatchOfParticipant(scenario.MatchId, scenario.CreatorUserId);
            Assert.False(recovery.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotInMatch, recovery.ErrorKey);
            Assert.NotNull(match);
            Assert.Equal(RoundPhase.MatchFinished, match.Phase);
        }

        [Fact]
        public void LeaveRoomByChannel_AfterMatchAuthorization_KeepsMatchLinkAndAllowsLobbyRebind()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            SessionChannelCaller original = new SessionChannelCaller(
                scenario.TokenOf(userId), MatchPlayScenario.LobbyChannelPrefix + userId);
            SessionChannelCaller rebound = new SessionChannelCaller(
                scenario.TokenOf(userId), original.ChannelId + "-new");

            scenario.Registry.LeaveRoomByChannel(original.ChannelId);
            LobbyMembershipChange rebind = scenario.Registry.EnterRoom(
                rebound, scenario.RoomId, scenario.LobbyCallbackOf(userId));
            scenario.Registry.LeaveRoomByChannel(original.ChannelId);

            Assert.Equal(LobbyChangeStatus.Applied, rebind.Status);
            MatchDelivery placement = scenario.Place(userId, MatchCardKind.Safe);
            Assert.True(placement.IsSuccess);
            Assert.Null(placement.ErrorKey);
            MatchDelivery subscription = scenario.Subscribe(userId);
            Assert.True(subscription.IsSuccess);
            Assert.Null(subscription.ErrorKey);
        }

        [Fact]
        public void StartRegisteredSession_DuringGrace_InvalidatesOldTokenAndPreservesTheRound()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            int round = scenario.ReadViewAs(userId).RoundNumber;
            Assert.True(scenario.CloseMatchChannelOf(userId));
            bool wasLoggedOut = scenario.Registry.TryLogOut(
                scenario.TokenOf(userId), out _, out bool hasParticipation);
            scenario.Clock.Advance(TimeSpan.FromSeconds(GraceSeconds - 1));
            MatchCallbackStub callback = new MatchCallbackStub();

            Assert.True(scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(userId, "Replacement"),
                out string replacement, out _));
            MatchDelivery recovered = scenario.Registry.SubscribeToMatch(
                new SessionChannelCaller(replacement, "replacement"), scenario.MatchId, callback);

            Assert.False(wasLoggedOut);
            Assert.True(hasParticipation);
            MatchDelivery previousSubscription = scenario.Subscribe(userId);
            Assert.False(previousSubscription.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, previousSubscription.ErrorKey);
            Assert.False(scenario.CloseMatchChannelOf(userId));
            Assert.True(recovered.IsSuccess);
            Assert.Null(recovered.ErrorKey);
            Assert.Equal(round, recovered.ViewDeliveries.Single(viewDelivery => viewDelivery.Callback == callback)
                .MatchView.RoundNumber);
        }

        [Fact]
        public void ProcessHeartbeat_OnFriendsLinkWhileMatchLinkIsSilent_DoesNotExtendTheMatchGrace()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            string token = scenario.TokenOf(userId);
            string friendsLink = MatchPlayScenario.FriendsChannelPrefix + userId;
            scenario.Registry.SubscribeFriendsChannel(
                new SessionChannelCaller(token, friendsLink),
                new FriendsCallbackStub(), Array.Empty<int>());

            int echoes = SendFriendsHeartbeats(scenario, token, friendsLink);

            Assert.Equal(FriendsHeartbeatCount, echoes);
            AssertSubscriptionRejected(scenario, userId);
            Assert.True(scenario.Registry.TryFindSessionByToken(token, out _));
            MatchSnapshot snapshot = scenario.Registry.FindMatchOfParticipant(scenario.MatchId, userId);
            Assert.NotNull(snapshot);
            Assert.Equal(RoundPhase.MatchFinished, snapshot.Phase);
        }

        [Fact]
        public void SubscribeToMatch_WithNullCaller_RejectsWithInvalidSession()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            MatchDelivery result = scenario.Registry.SubscribeToMatch(null, scenario.MatchId,
                scenario.CallbackOf(scenario.CreatorUserId));

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            Assert.Empty(result.ViewDeliveries);
        }

        [Theory]
        [InlineData(false, true, true)]
        [InlineData(true, false, true)]
        [InlineData(true, true, false)]
        public void ProcessHeartbeat_WithMissingArgument_PreservesEvidenceAndSkipsSweep(
            bool hasCaller, bool hasPulse, bool hasEcho)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            SessionChannelCaller caller = scenario.MatchCallerOf(scenario.CreatorUserId);
            Assert.True(scenario.Registry.TryFindSessionByToken(caller.SessionToken, out PlayerSession session));
            HeartbeatPulse first = new HeartbeatPulse(
                HeartbeatChannel.Match, FirstPulseSequence, InitialConfirmedSequence);
            void ExpectFirstEcho(int sequence, OperationResult result)
            {
                Assert.Equal(FirstPulseSequence, sequence);
                Assert.True(result.IsSuccess);
            }

            Assert.Single(scenario.Registry.ProcessHeartbeat(caller, first, ExpectFirstEcho))();
            DateTime evidenceUtc = session.Links[HeartbeatChannel.Match].EvidenceUtc;
            DateTime activityUtc = session.LastActivityUtc;
            HeartbeatPulse pulse = new HeartbeatPulse(HeartbeatChannel.Match, SecondPulseSequence, FirstPulseSequence);
            Action<int, OperationResult> echo = ExpectRejection;
            if (!hasCaller)
            {
                caller = null;
            }
            if (!hasPulse)
            {
                pulse = null;
            }
            if (!hasEcho)
            {
                echo = null;
            }

            foreach (int seconds in new[] { HeartbeatGapSeconds, MatchLinkSilenceSeconds })
            {
                scenario.Clock.Advance(evidenceUtc.AddSeconds(seconds) - scenario.Clock.NowUtc);
                IReadOnlyList<Action> notifications = scenario.Registry.ProcessHeartbeat(caller, pulse, echo);
                if (hasPulse && hasEcho)
                {
                    Assert.Single(notifications)();
                }
                else
                {
                    Assert.Empty(notifications);
                }

                Assert.True(session.Links.TryGetValue(HeartbeatChannel.Match, out LinkHealth link));
                Assert.Equal(evidenceUtc, link.EvidenceUtc);
                Assert.Equal(activityUtc, session.LastActivityUtc);
                Assert.Equal(activityUtc, link.LastPulseUtc);
                Assert.Equal(FirstPulseSequence, link.Sequence);
            }

            void ExpectRejection(int sequence, OperationResult result)
            {
                Assert.Equal(SecondPulseSequence, sequence);
                Assert.False(result.IsSuccess);
                Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            }
        }

        [Fact]
        public void ProcessHeartbeat_WithDuplicateOrTooFrequentPulse_DoesNotEchoNorChangeTheVersion()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            SessionChannelCaller caller = scenario.MatchCallerOf(scenario.CreatorUserId);
            int version = scenario.ReadVersionAs(scenario.CreatorUserId);
            List<int> echoedSequences = new List<int>();
            List<string> echoedErrors = new List<string>();
            void RecordEcho(int sequence, OperationResult heartbeatResult)
            {
                Assert.True(heartbeatResult.IsSuccess);
                echoedSequences.Add(sequence);
                echoedErrors.Add(heartbeatResult.ErrorKey);
            }

            IReadOnlyList<Action> first = scenario.Registry.ProcessHeartbeat(
                caller, new HeartbeatPulse(HeartbeatChannel.Match, 1, 0), RecordEcho);
            IReadOnlyList<Action> duplicate = scenario.Registry.ProcessHeartbeat(
                caller, new HeartbeatPulse(HeartbeatChannel.Match, 1, 0), RecordEcho);
            HeartbeatPulse secondPulse = new HeartbeatPulse(HeartbeatChannel.Match, SecondPulseSequence,
                FirstPulseSequence);
            IReadOnlyList<Action> tooFrequent = scenario.Registry.ProcessHeartbeat(caller, secondPulse, RecordEcho);
            RunNotifications(first.Concat(duplicate).Concat(tooFrequent));

            Assert.Single(first);
            Assert.Empty(duplicate);
            Assert.Empty(tooFrequent);
            Assert.Equal(new[] { 1 }, echoedSequences);
            Assert.Equal(new[] { string.Empty }, echoedErrors);
            Assert.Equal(version, scenario.ReadVersionAs(scenario.CreatorUserId));
        }

        [Theory]
        [InlineData(1, true)]
        [InlineData(OrphanLimitSeconds - 1, true)]
        [InlineData(OrphanLimitSeconds, false)]
        [InlineData(OrphanLimitSeconds + 1, false)]
        public void EvaluateConnectionDeadlines_OnSessionWithoutLinks_ExpiresItOnlyAtTheLimit(
            int seconds,
            bool isStillValid)
        {
            ManualUtcClock clock = new ManualUtcClock();
            SessionRegistry registry = new SessionRegistry(clock.ReadUtcNow);
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(OrphanUserId, "Orphan"),
                out string token, out _));
            clock.Advance(TimeSpan.FromSeconds(seconds));

            registry.EvaluateConnectionDeadlines();
            bool isValid = registry.TryFindSessionByToken(token, out _);

            Assert.Equal(isStillValid, isValid);
        }

        [Theory]
        [InlineData(OrphanLimitSeconds, false)]
        [InlineData(OrphanLimitSeconds - OneSecond, true)]
        public void EvaluateConnectionDeadlines_AtMaximumUtc_ExpiresOnlySessionsWhoseSilenceElapsed(
            int elapsedSeconds, bool isSessionExpected)
        {
            ManualUtcClock clock = new ManualUtcClock();
            DateTime maximumUtc = DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);
            TimeSpan elapsed = TimeSpan.FromSeconds(elapsedSeconds);
            clock.Advance(maximumUtc - elapsed - clock.NowUtc);
            SessionRegistry registry = new SessionRegistry(clock.ReadUtcNow);
            PlayerSession session = PlayerSession.CreateRegistered(OrphanUserId, "Orphan");
            Assert.True(registry.TryStartRegisteredSession(session, out string token, out _));
            clock.Advance(elapsed);

            registry.EvaluateConnectionDeadlines();
            Assert.Equal(isSessionExpected, registry.TryFindSessionByToken(token, out _));
        }

        [Fact]
        public void ProcessHeartbeat_AtMaximumUtc_AcknowledgesFreshEvidenceOnlyOnce()
        {
            ManualUtcClock clock = new ManualUtcClock();
            clock.Advance(DateTime.MaxValue - clock.NowUtc);
            SessionRegistry registry = new SessionRegistry(clock.ReadUtcNow);
            PlayerSession session = PlayerSession.CreateRegistered(OrphanUserId, "Player");
            Assert.True(registry.TryStartRegisteredSession(session, out string token, out _));
            SessionChannelCaller caller = new SessionChannelCaller(token, "friends");
            FriendsSubscription link = registry.SubscribeFriendsChannel(caller, new FriendsCallbackStub(),
                Array.Empty<int>());
            Assert.Equal(FriendsChangeStatus.Applied, link.Status);
            HeartbeatPulse pulse = new HeartbeatPulse(
                HeartbeatChannel.Friends, FirstPulseSequence, InitialConfirmedSequence);
            List<int> echoes = new List<int>();
            void RecordEcho(int sequence, OperationResult result)
            {
                Assert.True(result.IsSuccess);
                echoes.Add(sequence);
            }

            Assert.Single(registry.ProcessHeartbeat(caller, pulse, RecordEcho))();
            Assert.Empty(registry.ProcessHeartbeat(caller, pulse, RecordEcho));
            Assert.Equal(new[] { FirstPulseSequence }, echoes);
            Assert.Equal(clock.NowUtc, session.Links[HeartbeatChannel.Friends].EvidenceUtc);
        }

        [Fact]
        public void ProcessHeartbeat_FromReplacedFriendsLink_DoesNotAcknowledgeTheNewLink()
        {
            ManualUtcClock clock = new ManualUtcClock();
            SessionRegistry registry = new SessionRegistry(clock.ReadUtcNow);
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(OrphanUserId, "Player"),
                out string token, out _));
            FriendsCallbackStub callback = new FriendsCallbackStub();
            List<int> echoedSequences = new List<int>();
            List<string> echoedErrors = new List<string>();
            void RecordEcho(int sequence, OperationResult heartbeatResult)
            {
                Assert.True(heartbeatResult.IsSuccess);
                echoedSequences.Add(sequence);
                echoedErrors.Add(heartbeatResult.ErrorKey);
            }
            registry.SubscribeFriendsChannel(
                new SessionChannelCaller(token, "previous"), callback, Array.Empty<int>());
            IReadOnlyList<Action> acknowledged = registry.ProcessHeartbeat(
                new SessionChannelCaller(token, "previous"),
                new HeartbeatPulse(HeartbeatChannel.Friends, 1, 0), RecordEcho);
            registry.SubscribeFriendsChannel(
                new SessionChannelCaller(token, "current"), callback, Array.Empty<int>());

            IReadOnlyList<Action> fromReplaced = registry.ProcessHeartbeat(
                new SessionChannelCaller(token, "previous"),
                new HeartbeatPulse(HeartbeatChannel.Friends, SecondPulseSequence, FirstPulseSequence), RecordEcho);
            IReadOnlyList<Action> outOfSequence = registry.ProcessHeartbeat(
                new SessionChannelCaller(token, "current"),
                new HeartbeatPulse(HeartbeatChannel.Friends, SecondPulseSequence, FirstPulseSequence), RecordEcho);
            IReadOnlyList<Action> fromCurrent = registry.ProcessHeartbeat(
                new SessionChannelCaller(token, "current"),
                new HeartbeatPulse(HeartbeatChannel.Friends, 1, 0), RecordEcho);
            RunNotifications(acknowledged.Concat(fromReplaced).Concat(outOfSequence).Concat(fromCurrent));

            Assert.Single(acknowledged);
            Assert.Empty(fromReplaced);
            Assert.Empty(outOfSequence);
            Assert.Single(fromCurrent);
            Assert.Equal(new[] { 1, 1 }, echoedSequences);
            Assert.Equal(new[] { string.Empty, string.Empty }, echoedErrors);
        }

        [Fact]
        public void StartRegisteredSession_WithHealthyMatchLink_PublishesPauseOnlyToRemainingPlayers()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int replacedUserId = scenario.CreatorUserId;
            int previousVersion = scenario.ReadVersionAs(replacedUserId);

            Assert.True(scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(replacedUserId, "Replacement"),
                out _, out SessionEnd replaced));

            Assert.NotNull(replaced);
            Assert.Equal(MinimumPlayerCount - 1, replaced.MatchViews.Count);
            Assert.DoesNotContain(replaced.MatchViews, viewDelivery => viewDelivery.Callback == scenario.CallbackOf(
                replacedUserId));
            Assert.All(replaced.MatchViews, viewDelivery => Assert.Equal(
                previousVersion + 1, viewDelivery.MatchView.Version));
            Assert.All(replaced.MatchViews, viewDelivery => Assert.False(viewDelivery.MatchView.CanPlaceCard));
        }

        [Fact]
        public void GetRecoveryContext_AfterLoginInsideTheGrace_ReturnsRoomAndMatch()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            string previous = scenario.TokenOf(userId);
            Assert.True(scenario.CloseMatchChannelOf(userId));
            scenario.Clock.Advance(TimeSpan.FromSeconds(GraceSeconds - 1));
            Assert.True(scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(userId, "Replacement"),
                out string token, out _));

            SessionRecovery result = scenario.Registry.GetRecoveryContext(token).OperationResult;

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.Equal(scenario.RoomId, result.RoomId);
            Assert.Equal(scenario.MatchId, result.MatchId);
            Assert.False(scenario.Registry.GetRecoveryContext(previous).OperationResult.IsSuccess);
        }

        [Theory]
        [InlineData(GraceSeconds)]
        [InlineData(GraceSeconds + 1)]
        public void GetRecoveryContext_AfterLoginAtOrAfterTheGraceEnd_ReturnsNoReferences(int seconds)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            string previous = scenario.TokenOf(userId);
            Assert.True(scenario.CloseMatchChannelOf(userId));
            scenario.Clock.Advance(TimeSpan.FromSeconds(seconds));
            Assert.True(scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(userId, "Replacement"),
                out string token, out _));

            SessionRecovery result = scenario.Registry.GetRecoveryContext(token).OperationResult;

            Assert.True(result.IsSuccess);
            Assert.Null(result.RoomId);
            Assert.Null(result.MatchId);
            Assert.False(scenario.Registry.GetRecoveryContext(previous).OperationResult.IsSuccess);
        }

        [Fact]
        public void GetRecoveryContext_WithSameTokenAcrossTheGraceEnd_KeepsTheSeatThenReleasesIt()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            string token = scenario.TokenOf(userId);
            Assert.True(scenario.CloseMatchChannelOf(userId));
            DateTime deadlineUtc = scenario.Clock.NowUtc.AddSeconds(GraceSeconds);
            IEnumerable<SessionChannelCaller> observers = scenario.UserIds.Where(id => id != userId)
                .Select(scenario.MatchCallerOf);
            scenario.ConfirmMatchLinks(observers, TimeSpan.FromSeconds(ConfirmationDelaySeconds));
            scenario.Clock.Advance(deadlineUtc.AddSeconds(-OneSecond) - scenario.Clock.NowUtc);

            ResultWithNotification<SessionRecovery> insideGrace =
                scenario.Registry.GetRecoveryContext(token);
            scenario.Clock.Advance(TimeSpan.FromSeconds(OneSecond));
            SessionRecovery expired = scenario.Registry.GetRecoveryContext(token).OperationResult;

            Assert.True(insideGrace.OperationResult.IsSuccess);
            Assert.Equal(scenario.MatchId, insideGrace.OperationResult.MatchId);
            Assert.Empty(insideGrace.Notifications);
            Assert.True(expired.IsSuccess);
            Assert.Null(expired.RoomId);
            Assert.Null(expired.MatchId);
            AssertSubscriptionRejected(scenario, userId);
        }

        [Fact]
        public void GetRecoveryContext_WithSessionOutsideAnyMatch_ReturnsSuccessWithoutReferences()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            Assert.True(scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(UnrelatedUserId, "Unrelated"),
                out string unrelated, out _));

            SessionRecovery result = scenario.Registry.GetRecoveryContext(unrelated).OperationResult;

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.Null(result.RoomId);
            Assert.Null(result.MatchId);
        }

        [Fact]
        public void GetRecoveryContext_WithTokenUnknownToTheRegistry_ReturnsInvalidSessionWithoutReferences()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            SessionRegistry otherRegistry = new SessionRegistry();

            SessionRecovery result = otherRegistry
                .GetRecoveryContext(scenario.TokenOf(scenario.CreatorUserId)).OperationResult;

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            Assert.Null(result.RoomId);
            Assert.Null(result.MatchId);
        }

        [Theory]
        [InlineData(4)]
        [InlineData(6)]
        [InlineData(8)]
        public void SubscribeToMatch_AfterRecoveryContextAndLobbyRebind_ReturnsTheOwnPrivateView(int cards)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount, cards);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            scenario.CloseMatchChannelOf(userId);
            Assert.True(scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(userId, "Replacement"),
                out string token, out _));
            SessionRecovery context = scenario.Registry.GetRecoveryContext(token).OperationResult;
            Assert.True(context.IsSuccess);
            Assert.Equal(scenario.RoomId, context.RoomId);
            Assert.Equal(scenario.MatchId, context.MatchId);
            Assert.True(context.RoomId.HasValue);
            LobbyMembershipChange room = scenario.Registry.EnterRoom(
                new SessionChannelCaller(token, "recovered-lobby"),
                context.RoomId.Value, scenario.LobbyCallbackOf(userId));
            Assert.Equal(LobbyChangeStatus.Applied, room.Status);
            Assert.NotNull(room.Room);
            Assert.NotNull(room.Room.Start);
            Assert.Equal(scenario.MatchId, room.Room.Start.MatchId);
            MatchCallbackStub callback = new MatchCallbackStub();
            Assert.True(room.Room.Start.MatchId.HasValue);

            MatchDelivery delivery = scenario.Registry.SubscribeToMatch(
                new SessionChannelCaller(token, "recovered-match"), room.Room.Start.MatchId.Value, callback);

            Assert.True(delivery.IsSuccess);
            MatchView view = delivery.ViewDeliveries.Single(
                viewDelivery => viewDelivery.Callback == callback).MatchView;
            Assert.Null(delivery.ErrorKey);
            Assert.NotNull(view);
            Assert.Equal(cards, view.OwnHandCards.Count);
            Assert.Empty(view.OwnPileCards);
            Assert.Equal(MinimumPlayerCount, view.Players.Count);
            Assert.All(view.Players, player => Assert.Empty(player.RevealedPileCards));
        }

        [Fact]
        public void GetRecoveryContext_AfterMatchFinished_AllowsWinnerToRecoverAndLogOut()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            string token = scenario.TokenOf(scenario.CreatorUserId);
            LeaveRoomEveryPlayerExcept(scenario, scenario.CreatorUserId);

            SessionRecovery recovery = scenario.Registry.GetRecoveryContext(token).OperationResult;
            Assert.True(recovery.IsSuccess);
            Assert.Equal(scenario.MatchId, recovery.MatchId);
            Assert.Equal(scenario.RoomId, recovery.RoomId);
            Assert.True(scenario.Registry.TryLogOut(token, out SessionEnd sessionEnd, out bool hasActiveParticipation));
            Assert.NotNull(sessionEnd);
            Assert.False(hasActiveParticipation);
        }

        [Fact]
        public void SubscribeToMatch_WhenTheMatchFinishedBeforeTheSubscription_ReturnsTheTerminalView()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            Assert.True(scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(userId, "Replacement"),
                out string token, out _));
            SessionRecovery context = scenario.Registry.GetRecoveryContext(token).OperationResult;
            Assert.True(context.IsSuccess);
            Assert.Equal(scenario.RoomId, context.RoomId);
            Assert.Equal(scenario.MatchId, context.MatchId);
            LeaveRoomEveryPlayerExcept(scenario, userId);
            Assert.True(context.MatchId.HasValue);

            MatchDelivery delivery = scenario.Registry.SubscribeToMatch(
                new SessionChannelCaller(token, "terminal-match"), context.MatchId.Value, new MatchCallbackStub());

            Assert.True(delivery.IsSuccess);
            MatchView view = Assert.Single(delivery.ViewDeliveries).MatchView;
            Assert.NotNull(view);
            Assert.Null(delivery.ErrorKey);
            Assert.Equal(MatchRoundPhase.MatchFinished, view.Phase);
            Assert.Equal(userId, view.WinnerUserId);
        }

        [Fact]
        public void GetRecoveryContext_AfterLeavingALobbyOnlyRoom_ReturnsNoReferences()
        {
            SessionRegistry registry = new SessionRegistry();
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(OrphanUserId, "Player"),
                out string token, out _));
            registry.CreateRoom(new SessionChannelCaller(token, "initial-lobby"), new LobbyCallbackStub());
            registry.LeaveRoomByChannel("initial-lobby");
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(OrphanUserId, "Player"),
                out string replacement, out _));

            SessionRecovery result = registry.GetRecoveryContext(replacement).OperationResult;

            Assert.True(result.IsSuccess);
            Assert.Null(result.RoomId);
            Assert.Null(result.MatchId);
        }

        [Fact]
        public void SubscribeToMatch_WithTwoPlayersInGrace_ProjectsEachDeadlineAndTheServerTime()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            DateTime started = scenario.Clock.NowUtc;
            scenario.CloseMatchChannelOf(scenario.UserIds[1]);
            scenario.Clock.Advance(TimeSpan.FromSeconds(LossGapSeconds));
            scenario.CloseMatchChannelOf(scenario.UserIds[2]);

            MatchView view = scenario.ReadViewAs(scenario.CreatorUserId);

            Assert.Equal(started.AddSeconds(LossGapSeconds), view.ServerTimeUtc);
            Assert.Equal(started.AddSeconds(GraceSeconds), view.ReconnectDeadlinesUtc[scenario.UserIds[1]]);
            Assert.Equal(started.AddSeconds(GraceSeconds + LossGapSeconds),
                view.ReconnectDeadlinesUtc[scenario.UserIds[2]]);
            Assert.DoesNotContain(scenario.CreatorUserId, view.ReconnectDeadlinesUtc.Keys);
            Assert.False(view.IsWaitingForInitialLinks);
            Assert.False(view.CanPlaceCard);
        }

        [Fact]
        public void SubscribeToMatch_AfterTimePassesInsideTheGrace_KeepsTheSameVersion()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.CloseMatchChannelOf(scenario.UserIds[1]);
            MatchView before = scenario.ReadViewAs(scenario.CreatorUserId);
            scenario.Clock.Advance(TimeSpan.FromSeconds(OneSecond));

            MatchView after = scenario.ReadViewAs(scenario.CreatorUserId);

            Assert.Equal(before.Version, after.Version);
        }

        [Fact]
        public void LeaveLobby_WhileInMatch_DeliversLobbyAndMatchNoticesSeparately()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            LobbyService lobbyService = new LobbyService(scenario.Registry, scenario.Registry, scenario.MatchStart);
            int leavingUserId = scenario.UserIds[1];
            int remainingUserId = scenario.CreatorUserId;
            int lobbyCallsBefore = scenario.LobbyCallbackOf(remainingUserId).CallCount;
            int matchViewsBefore = scenario.CallbackOf(remainingUserId).Views.Count;

            ResultWithNotification<OperationResult> result = lobbyService.LeaveLobby(scenario.TokenOf(leavingUserId));
            RunNotifications(result.Notifications.ToArray());

            Assert.True(result.OperationResult.IsSuccess);
            Assert.Equal(lobbyCallsBefore + 1, scenario.LobbyCallbackOf(remainingUserId).CallCount);
            Assert.Equal(matchViewsBefore + 1, scenario.CallbackOf(remainingUserId).Views.Count);
            MatchView newView = Assert.Single(scenario.CallbackOf(remainingUserId).Views.Skip(matchViewsBefore));
            Assert.NotNull(newView);
            Assert.Equal(SecondRound, newView.RoundNumber);
        }

        [Fact]
        public void LeaveRoom_AfterMatchFinished_PreservesFinalStandings()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.WinRoundWithABetOfOne();
            scenario.WinRoundWithABetOfOne();
            MatchView before = scenario.ReadViewAs(scenario.UserIds[1]);

            LobbyMembershipChange departure = scenario.Registry.LeaveRoom(
                scenario.TokenOf(scenario.UserIds[0]), out IReadOnlyList<MatchViewDelivery> deliveries);
            MatchView after = scenario.ReadViewAs(scenario.UserIds[1]);

            Assert.Equal(LobbyChangeStatus.Applied, departure.Status);
            Assert.Empty(deliveries);
            Assert.Equal(before.WinnerUserId, after.WinnerUserId);
            Assert.Equal(before.Version, after.Version);
            Assert.Equal(before.FinalStandings.Select(row => (row.UserId, row.Position, row.Points)),
                after.FinalStandings.Select(row => (row.UserId, row.Position, row.Points)));
        }

        [Fact]
        public void RemoveMatchChannel_OfOneOfThreePlayers_PausesTheOtherTwoWithTheExactDeadlineAndNoMutation()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int turnUserId = scenario.CreatorUserId;
            int observerUserId = scenario.UserIds[SecondPlayerIndex];
            int lostUserId = scenario.UserIds[LostPlayerIndex];
            MatchView turnBefore = scenario.ReadViewAs(turnUserId);
            Assert.True(turnBefore.CanPlaceCard);
            DateTime lostAtUtc = scenario.Clock.NowUtc;

            bool wasRemoved = scenario.Registry.RemoveMatchChannel(MatchPlayScenario.MatchChannelPrefix + lostUserId,
                scenario.CallbackOf(lostUserId), out IReadOnlyList<MatchViewDelivery> pause);
            MatchDelivery attempt = scenario.Place(turnUserId, MatchCardKind.Safe);

            Assert.True(wasRemoved);
            Assert.NotNull(pause);
            Assert.Equal(RemainingPlayerCount, pause.Count);
            Assert.Single(pause, delivery => delivery.Callback == scenario.CallbackOf(turnUserId));
            Assert.Single(pause, delivery => delivery.Callback == scenario.CallbackOf(observerUserId));
            foreach (MatchViewDelivery delivery in pause)
            {
                AssertPausedFor(delivery.MatchView, lostUserId, lostAtUtc);
                AssertSharedStateUnchanged(turnBefore, delivery.MatchView);
                Assert.Equal(turnBefore.Version + LossVersionIncrement, delivery.MatchView.Version);
            }

            Assert.NotNull(attempt);
            Assert.False(attempt.IsSuccess);
            Assert.Equal(MatchErrorKeys.ReconnectionPending, attempt.ErrorKey);
            Assert.Empty(attempt.ViewDeliveries);
            MatchView turnAfter = scenario.ReadViewAs(turnUserId);
            AssertPausedFor(turnAfter, lostUserId, lostAtUtc);
            AssertSharedStateUnchanged(turnBefore, turnAfter);
            Assert.Equal(turnBefore.Version + LossVersionIncrement, turnAfter.Version);
            Assert.Equal(turnBefore.OwnHandCards, turnAfter.OwnHandCards);
            Assert.Equal(turnBefore.OwnPileCards, turnAfter.OwnPileCards);
            Assert.Empty(scenario.History.Finalizations);
        }

        [Fact]
        public void SubscribeToMatch_OneMillisecondBeforeTheIndividualDeadline_RestoresTheHandForEveryone()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int lostUserId = scenario.UserIds[LostPlayerIndex];
            MatchView lostBefore = scenario.ReadViewAs(lostUserId);
            DateTime deadlineUtc = scenario.Clock.NowUtc.AddSeconds(GraceSeconds);
            Assert.True(scenario.CloseMatchChannelOf(lostUserId));
            scenario.ConfirmMatchLinks(scenario.UserIds.Where(userId => userId != lostUserId)
                .Select(scenario.MatchCallerOf), TimeSpan.FromSeconds(ConfirmationDelaySeconds));
            scenario.Clock.Advance(deadlineUtc - TimeSpan.FromMilliseconds(OneMillisecond) - scenario.Clock.NowUtc);
            SessionChannelCaller returnCaller = new SessionChannelCaller(scenario.TokenOf(lostUserId),
                MatchPlayScenario.MatchChannelPrefix + lostUserId + ReturnChannelSuffix);

            MatchDelivery recovery = scenario.Registry.SubscribeToMatch(
                returnCaller, scenario.MatchId, scenario.CallbackOf(lostUserId));

            Assert.NotNull(recovery);
            Assert.True(recovery.IsSuccess);
            Assert.Null(recovery.ErrorKey);
            Assert.Equal(MinimumPlayerCount, recovery.ViewDeliveries.Count);
            foreach (int userId in scenario.UserIds)
            {
                MatchViewDelivery delivery = Assert.Single(recovery.ViewDeliveries,
                    viewDelivery => viewDelivery.Callback == scenario.CallbackOf(userId));
                Assert.NotNull(delivery.MatchView);
                Assert.Equal(lostBefore.Version + LossAndOutcomeVersionIncrement, delivery.MatchView.Version);
                Assert.Empty(delivery.MatchView.ReconnectDeadlinesUtc);
                AssertSharedStateUnchanged(lostBefore, delivery.MatchView);
            }

            MatchView restored = Assert.Single(recovery.ViewDeliveries,
                delivery => delivery.Callback == scenario.CallbackOf(lostUserId)).MatchView;
            Assert.Equal(lostBefore.OwnHandCards, restored.OwnHandCards);
            Assert.Equal(lostBefore.OwnPileCards, restored.OwnPileCards);
            Assert.Empty(scenario.History.Finalizations);
        }

        [Fact]
        public void SubscribeToMatch_AtTheExactIndividualDeadline_RejectsAndPublishesTheExitToTheOtherTwo()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int lostUserId = scenario.UserIds[LostPlayerIndex];
            int[] observerUserIds = scenario.UserIds.Where(userId => userId != lostUserId).ToArray();
            int versionBefore = scenario.ReadVersionAs(lostUserId);
            DateTime deadlineUtc = scenario.Clock.NowUtc.AddSeconds(GraceSeconds);
            Assert.True(scenario.CloseMatchChannelOf(lostUserId));
            scenario.ConfirmMatchLinks(observerUserIds.Select(scenario.MatchCallerOf),
                TimeSpan.FromSeconds(ConfirmationDelaySeconds));
            scenario.Clock.Advance(deadlineUtc - scenario.Clock.NowUtc);

            MatchDelivery rejection = scenario.Subscribe(lostUserId);

            Assert.NotNull(rejection);
            Assert.False(rejection.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotInMatch, rejection.ErrorKey);
            Assert.Equal(RemainingPlayerCount, rejection.ViewDeliveries.Count);
            foreach (int observerUserId in observerUserIds)
            {
                MatchViewDelivery delivery = Assert.Single(rejection.ViewDeliveries,
                    viewDelivery => viewDelivery.Callback == scenario.CallbackOf(observerUserId));
                Assert.NotNull(delivery.MatchView);
                Assert.Equal(versionBefore + LossAndOutcomeVersionIncrement, delivery.MatchView.Version);
                Assert.NotEqual(MatchRoundPhase.MatchFinished, delivery.MatchView.Phase);
                Assert.Empty(delivery.MatchView.ReconnectDeadlinesUtc);
                Assert.Equal(new[] { lostUserId }, delivery.MatchView.Players
                    .Where(player => player.HasLeftMatch).Select(player => player.UserId));
            }

            AssertSubscriptionRejected(scenario, lostUserId);
            Assert.Empty(scenario.History.Finalizations);
        }

        private static void AssertPausedFor(MatchView view, int lostUserId, DateTime lostAtUtc)
        {
            Assert.NotNull(view);
            Assert.Equal(lostAtUtc, view.ServerTimeUtc);
            Assert.NotNull(view.ReconnectDeadlinesUtc);
            Assert.Equal(lostUserId, Assert.Single(view.ReconnectDeadlinesUtc.Keys));
            Assert.Equal(lostAtUtc.AddSeconds(GraceSeconds), view.ReconnectDeadlinesUtc[lostUserId]);
            Assert.False(view.IsWaitingForInitialLinks);
            Assert.False(view.CanPlaceCard);
            Assert.False(view.CanPlaceBet);
            Assert.False(view.CanWithdrawFromBet);
            Assert.False(view.CanRevealCard);
        }

        private static void AssertSharedStateUnchanged(MatchView before, MatchView after)
        {
            Assert.Equal(before.Phase, after.Phase);
            Assert.Equal(before.RoundNumber, after.RoundNumber);
            Assert.Equal(before.PlayerInTurnUserId, after.PlayerInTurnUserId);
            Assert.Equal(before.CardsOnTable, after.CardsOnTable);
            Assert.Equal(
                before.Players.Select(player => (player.UserId, player.HandCardCount, player.PileCardCount)),
                after.Players.Select(player => (player.UserId, player.HandCardCount, player.PileCardCount)));
            Assert.Equal(before.Players.Select(player => player.HasLeftMatch),
                after.Players.Select(player => player.HasLeftMatch));
        }

        private static void ExpireGraceOf(MatchPlayScenario scenario, int disconnectedUserId, int observerUserId)
        {
            Assert.True(scenario.CloseMatchChannelOf(disconnectedUserId));
            scenario.Clock.Advance(TimeSpan.FromSeconds(GraceSeconds));
            scenario.ReadViewAs(observerUserId);
        }

        private static void CloseEveryMatchChannel(MatchPlayScenario scenario)
        {
            foreach (int userId in scenario.UserIds)
            {
                Assert.True(scenario.CloseMatchChannelOf(userId));
            }
        }

        private static void AssertSubscriptionRejected(MatchPlayScenario scenario, int userId)
        {
            MatchDelivery subscription = scenario.Subscribe(userId);
            Assert.False(subscription.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotInMatch, subscription.ErrorKey);
        }

        private static void AssertEveryPlayerIsRejected(MatchPlayScenario scenario)
        {
            foreach (int userId in scenario.UserIds)
            {
                AssertSubscriptionRejected(scenario, userId);
            }
        }

        private static void LeaveRoomEveryPlayerExcept(MatchPlayScenario scenario, int stayingUserId)
        {
            foreach (int userId in scenario.UserIds.Where(id => id != stayingUserId))
            {
                LobbyMembershipChange change = scenario.Registry.LeaveRoom(scenario.TokenOf(userId), out _);
                Assert.Equal(LobbyChangeStatus.Applied, change.Status);
            }
        }

        private static int SendFriendsHeartbeats(
            MatchPlayScenario scenario,
            string token,
            string friendsLink)
        {
            int echoes = 0;
            int sentSequence = 0;

            void CountEcho(int echoedSequence, OperationResult heartbeatResult)
            {
                Assert.Equal(sentSequence, echoedSequence);
                Assert.True(heartbeatResult.IsSuccess);
                Assert.Equal(string.Empty, heartbeatResult.ErrorKey);
                echoes++;
            }

            for (int sequence = 1; sequence <= FriendsHeartbeatCount; sequence++)
            {
                sentSequence = sequence;
                IReadOnlyList<Action> notifications = scenario.Registry.ProcessHeartbeat(
                    new SessionChannelCaller(token, friendsLink),
                    new HeartbeatPulse(HeartbeatChannel.Friends, sequence, sequence - 1), CountEcho);
                RunNotifications(notifications);

                scenario.Clock.Advance(TimeSpan.FromSeconds(HeartbeatGapSeconds));
            }

            return echoes;
        }

        private static void RunNotifications(IEnumerable<Action> notifications)
        {
            foreach (Action notification in notifications)
            {
                notification();
            }
        }

        private static IReadOnlyList<MatchViewDelivery> LeaveVoluntarily(MatchPlayScenario scenario, int userId)
        {
            IReadOnlyList<MatchViewDelivery> deliveries;
            LobbyMembershipChange change = scenario.Registry.LeaveRoom(scenario.TokenOf(userId), out deliveries);
            Assert.Equal(LobbyChangeStatus.Applied, change.Status);

            return deliveries;
        }

        private static LobbyMembershipChange LeaveByCause(MatchPlayScenario scenario, int userId, RoomExitCause cause)
        {
            LobbyMembershipChange change;
            SessionEnd sessionEnd;

            if (cause == RoomExitCause.LobbyChannelClosed)
            {
                change = scenario.Registry.LeaveRoomByChannel(MatchPlayScenario.LobbyChannelPrefix + userId);
            }
            else if (cause == RoomExitCause.SessionEnded)
            {
                Assert.True(scenario.Registry.EndSession(scenario.TokenOf(userId), out sessionEnd));
                Assert.NotNull(sessionEnd);
                change = sessionEnd.RoomDeparture;
            }
            else
            {
                Assert.True(scenario.Registry.TryStartRegisteredSession(
                    PlayerSession.CreateRegistered(userId, MatchPlayScenario.NicknamePrefix + userId),
                    out _, out sessionEnd));
                Assert.NotNull(sessionEnd);
                change = sessionEnd.RoomDeparture;
            }

            return change;
        }
    }
}