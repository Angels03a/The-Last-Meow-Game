using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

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
        private const int MinimumPlayerCount = 3;
        private const int SecondRound = 2;
        private const int AfterOnePlacementAndExitVersion = 3;
        private const int CardsPerPlayer = MatchPlayScenario.CardsPerPlayerCount;
        private const int GraceSeconds = 15;
        private const int LateEvaluationSeconds = 25;
        private const int LossGapSeconds = 4;
        private const int FriendsHeartbeatCount = 9;
        private const int HeartbeatGapSeconds = 3;
        private const int OrphanLimitSeconds = 30;
        private const int OrphanUserId = 1;
        private const int UnrelatedUserId = 90;
        private const int NoUserId = 0;
        private const int OneSuccessfulChallenge = 1;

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
            Assert.Empty(scenario.Subscribe(userId).ViewDeliveries);
        }

        [Fact]
        public void StartRegisteredSession_WithInvalidReplacementTime_PreservesOldChannel()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int userId = scenario.CreatorUserId;
            scenario.Clock.SetKind(DateTimeKind.Unspecified);
            Assert.Null(scenario.Registry.StartRegisteredSession(userId, "Replacement", out SessionEnd replaced));
            Assert.Null(replaced);
            scenario.Clock.SetKind(DateTimeKind.Utc);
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
            scenario.Subscribe(leavingUserId);
            scenario.Subscribe(subscribedUserId);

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
            Assert.Equal(MatchErrorKeys.NotInMatch, recovery.ErrorKey);
            Assert.Empty(recovery.ViewDeliveries);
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

            MatchView recovered = recovery.ViewDeliveries.Single(
                viewDelivery => viewDelivery.Callback == scenario.CallbackOf(userId))
                .MatchView;
            MatchPlayerView leader = recovered.Players.Single(player => player.UserId == userId);
            Assert.True(recovery.IsSuccess);
            Assert.False(leader.HasLeftMatch);
            Assert.Equal(OneSuccessfulChallenge, leader.SuccessfulChallengeCount);
            Assert.NotEqual(MatchRoundPhase.MatchFinished, recovered.Phase);
        }

        [Fact]
        public void SubscribeToMatch_AfterLeaderAndSecondPlayerGraceEnded_DeclaresLeaderAndPersistsOnce()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            MatchHistoryStub history = AttachRegisteredHistory(scenario);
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
            MatchHistoryStub history = AttachRegisteredHistory(scenario);
            int survivorUserId = scenario.UserIds[2];
            ExpireGraceOf(scenario, scenario.UserIds[0], survivorUserId);
            ExpireGraceOf(scenario, scenario.UserIds[1], survivorUserId);

            MatchView view = scenario.ReadViewAs(survivorUserId);

            GameFinalization finalization = Assert.Single(history.Finalizations);
            Assert.Equal(MatchRoundPhase.MatchFinished, view.Phase);
            Assert.Equal(NoUserId, view.WinnerUserId);
            Assert.Null(view.FinalStandings);
            Assert.True(finalization.IsAbandoned);
            Assert.All(finalization.Participants, record => Assert.Null(record.Position));
            Assert.All(finalization.Participants, record => Assert.Equal(0, record.Points));
            Assert.DoesNotContain(finalization.Participants,
                record => record.FinalStatus == GameParticipantFinalStatus.Winner);
        }

        [Fact]
        public void SubscribeToMatch_AfterFirstLinkDeadlineWithoutLinking_RejectsAndFinishesTheMatch()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.Subscribe(scenario.CreatorUserId);
            scenario.Clock.Advance(TimeSpan.FromSeconds(LateEvaluationSeconds));

            MatchDelivery recovery = scenario.Subscribe(scenario.UserIds[1]);

            MatchSnapshot match = scenario.Registry.FindMatchOfParticipant(scenario.MatchId, scenario.CreatorUserId);
            Assert.Equal(MatchErrorKeys.NotInMatch, recovery.ErrorKey);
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
            Assert.Null(scenario.Place(userId, MatchCardKind.Safe).ErrorKey);
            Assert.Null(scenario.Subscribe(userId).ErrorKey);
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

            string replacement = scenario.Registry.StartRegisteredSession(userId, "Replacement", out _);
            MatchDelivery recovered = scenario.Registry.SubscribeToMatch(
                new SessionChannelCaller(replacement, "replacement"), scenario.MatchId, callback);

            Assert.False(wasLoggedOut);
            Assert.True(hasParticipation);
            Assert.Equal(ErrorKeys.Common.InvalidSession, scenario.Subscribe(userId).ErrorKey);
            Assert.False(scenario.CloseMatchChannelOf(userId));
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
            Assert.Equal(MatchErrorKeys.NotInMatch, scenario.Subscribe(userId).ErrorKey);
            Assert.True(scenario.Registry.TryFindSessionByToken(token, out _));
            Assert.Equal(RoundPhase.MatchFinished,
                scenario.Registry.FindMatchOfParticipant(scenario.MatchId, userId).Phase);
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
            IReadOnlyList<Action> tooFrequent = scenario.Registry.ProcessHeartbeat(
                caller, new HeartbeatPulse(HeartbeatChannel.Match, 2, 1), RecordEcho);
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
            string token = registry.StartRegisteredSession(OrphanUserId, "Orphan", out _);
            clock.Advance(TimeSpan.FromSeconds(seconds));

            registry.EvaluateConnectionDeadlines();
            bool isValid = registry.TryFindSessionByToken(token, out _);

            Assert.Equal(isStillValid, isValid);
        }

        [Fact]
        public void ProcessHeartbeat_FromReplacedFriendsLink_DoesNotAcknowledgeTheNewLink()
        {
            ManualUtcClock clock = new ManualUtcClock();
            SessionRegistry registry = new SessionRegistry(clock.ReadUtcNow);
            string token = registry.StartRegisteredSession(OrphanUserId, "Player", out _);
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
                new HeartbeatPulse(HeartbeatChannel.Friends, 2, 1), RecordEcho);
            IReadOnlyList<Action> outOfSequence = registry.ProcessHeartbeat(
                new SessionChannelCaller(token, "current"),
                new HeartbeatPulse(HeartbeatChannel.Friends, 2, 1), RecordEcho);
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

            scenario.Registry.StartRegisteredSession(replacedUserId, "Replacement", out SessionEnd replaced);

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
            string token = scenario.Registry.StartRegisteredSession(userId, "Replacement", out _);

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
            string token = scenario.Registry.StartRegisteredSession(userId, "Replacement", out _);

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
            scenario.CloseMatchChannelOf(userId);
            scenario.Clock.Advance(TimeSpan.FromSeconds(GraceSeconds - 1));

            ResultWithNotification<SessionRecovery> insideGrace =
                scenario.Registry.GetRecoveryContext(token);
            scenario.Clock.Advance(TimeSpan.FromSeconds(1));
            SessionRecovery expired = scenario.Registry.GetRecoveryContext(token).OperationResult;

            Assert.Equal(scenario.MatchId, insideGrace.OperationResult.MatchId);
            Assert.Empty(insideGrace.Notifications);
            Assert.True(expired.IsSuccess);
            Assert.Null(expired.RoomId);
            Assert.Null(expired.MatchId);
            Assert.Equal(MatchErrorKeys.NotInMatch, scenario.Subscribe(userId).ErrorKey);
        }

        [Fact]
        public void GetRecoveryContext_WithSessionOutsideAnyMatch_ReturnsSuccessWithoutReferences()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            string unrelated = scenario.Registry.StartRegisteredSession(UnrelatedUserId, "Unrelated", out _);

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
            string token = scenario.Registry.StartRegisteredSession(userId, "Replacement", out _);
            SessionRecovery context = scenario.Registry.GetRecoveryContext(token).OperationResult;
            LobbyMembershipChange room = scenario.Registry.EnterRoom(
                new SessionChannelCaller(token, "recovered-lobby"),
                context.RoomId.Value, scenario.LobbyCallbackOf(userId));
            MatchCallbackStub callback = new MatchCallbackStub();

            MatchDelivery delivery = scenario.Registry.SubscribeToMatch(
                new SessionChannelCaller(token, "recovered-match"), room.Room.Start.MatchId.Value, callback);

            MatchView view = delivery.ViewDeliveries.Single(
                viewDelivery => viewDelivery.Callback == callback).MatchView;
            Assert.Null(delivery.ErrorKey);
            Assert.Equal(cards, view.OwnHandCards.Count);
            Assert.Empty(view.OwnPileCards);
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
            string token = scenario.Registry.StartRegisteredSession(userId, "Replacement", out _);
            SessionRecovery context = scenario.Registry.GetRecoveryContext(token).OperationResult;
            LeaveRoomEveryPlayerExcept(scenario, userId);

            MatchDelivery delivery = scenario.Registry.SubscribeToMatch(
                new SessionChannelCaller(token, "terminal-match"), context.MatchId.Value, new MatchCallbackStub());

            MatchView view = Assert.Single(delivery.ViewDeliveries).MatchView;
            Assert.Null(delivery.ErrorKey);
            Assert.Equal(MatchRoundPhase.MatchFinished, view.Phase);
            Assert.Equal(userId, view.WinnerUserId);
        }

        [Fact]
        public void GetRecoveryContext_AfterLeavingALobbyOnlyRoom_ReturnsNoReferences()
        {
            SessionRegistry registry = new SessionRegistry();
            string token = registry.StartRegisteredSession(OrphanUserId, "Player", out _);
            registry.CreateRoom(new SessionChannelCaller(token, "initial-lobby"), new LobbyCallbackStub());
            registry.LeaveRoomByChannel("initial-lobby");
            string replacement = registry.StartRegisteredSession(OrphanUserId, "Player", out _);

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
            scenario.Clock.Advance(TimeSpan.FromSeconds(1));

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
            Assert.Equal(SecondRound, scenario.CallbackOf(remainingUserId).LastView.RoundNumber);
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

        private static MatchHistoryStub AttachRegisteredHistory(MatchPlayScenario scenario)
        {
            MatchHistoryStub history = new MatchHistoryStub();
            history.RegisterStartedMatch(new GameRegistration { MatchId = scenario.MatchId });
            scenario.Registry.ConfigureMatchHistory(history);

            return history;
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

        private static void AssertEveryPlayerIsRejected(MatchPlayScenario scenario)
        {
            foreach (int userId in scenario.UserIds)
            {
                Assert.Equal(MatchErrorKeys.NotInMatch, scenario.Subscribe(userId).ErrorKey);
            }
        }

        private static void LeaveRoomEveryPlayerExcept(MatchPlayScenario scenario, int stayingUserId)
        {
            foreach (int userId in scenario.UserIds.Where(id => id != stayingUserId))
            {
                scenario.Registry.LeaveRoom(scenario.TokenOf(userId), out _);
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
            scenario.Registry.LeaveRoom(scenario.TokenOf(userId), out deliveries);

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
                scenario.Registry.EndSession(scenario.TokenOf(userId), out sessionEnd);
                change = sessionEnd.RoomDeparture;
            }
            else
            {
                scenario.Registry.StartRegisteredSession(
                    userId, MatchPlayScenario.NicknamePrefix + userId, out sessionEnd);
                change = sessionEnd.RoomDeparture;
            }

            return change;
        }
    }
}