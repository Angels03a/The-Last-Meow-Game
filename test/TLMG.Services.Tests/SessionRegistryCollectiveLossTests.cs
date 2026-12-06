using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Domain.Repositories;
using TLMG.Services.Match;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class SessionRegistryCollectiveLossTests
    {
        private const int MinimumPlayerCount = 3;
        private const int FourPlayerCount = 4;
        private const int EightCardsPerPlayer = 8;
        private const int FirstPlayerIndex = 0;
        private const int SecondPlayerIndex = 1;
        private const int ThirdPlayerIndex = 2;
        private const int FirstCardIndex = 0;
        private const int NoPoints = 0;
        private const int NoUserId = 0;
        private const int OneReturningPlayer = 1;
        private const int CollectiveRecoverySeconds = 15;
        private const int GraceSeconds = 15;
        private const int LossGapSeconds = 4;
        private const int ReturnGapSeconds = 1;
        private const int LinkSilenceSeconds = 9;
        private const int SanctionLeadSeconds = 5;
        private const int OneMillisecond = 1;
        private const int KittenElapsedMilliseconds = 900;
        private const int TwoReturningPlayers = 2;
        private const int OneVersion = 1;
        private const int OneRound = 1;
        private const int LateEvaluationSeconds = 5;
        private const string ReturnChannelSuffix = "-return";

        private static readonly TimeSpan _collectiveRecovery = TimeSpan.FromSeconds(CollectiveRecoverySeconds);
        private static readonly TimeSpan _lossGap = TimeSpan.FromSeconds(LossGapSeconds);
        private static readonly TimeSpan _returnGap = TimeSpan.FromSeconds(ReturnGapSeconds);
        private static readonly TimeSpan _oneMillisecond = TimeSpan.FromMilliseconds(OneMillisecond);
        private static readonly TimeSpan _lateEvaluation = TimeSpan.FromSeconds(LateEvaluationSeconds);
        private static readonly TimeSpan _linkSilence = TimeSpan.FromSeconds(LinkSilenceSeconds);
        private static readonly TimeSpan _punishmentLimit =
            TimeSpan.FromSeconds(ValidationRules.PunishmentChoiceSeconds);

        [Fact]
        public void EvaluateConnectionDeadlines_AfterEveryPlayerLosesTheLinkWithGaps_HoldsExitsUntilTheDeadline()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            MatchHistoryStub history = scenario.History;
            scenario.WinRoundWithABetOfOne();
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            MoveClockTo(scenario, deadlineUtc - _oneMillisecond);

            scenario.Registry.EvaluateConnectionDeadlines();

            Assert.NotEqual(RoundPhase.MatchFinished, PhaseOf(scenario));
            Assert.Empty(history.Finalizations);
        }

        [Theory]
        [InlineData(-OneMillisecond, false)]
        [InlineData(0, true)]
        [InlineData(OneMillisecond, true)]
        public void EvaluateConnectionDeadlines_AroundTheCollectiveDeadline_CancelsOnlyFromTheDeadline(
            int offsetMilliseconds, bool isFinishedExpected)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            MoveClockTo(scenario, deadlineUtc + TimeSpan.FromMilliseconds(offsetMilliseconds));

            scenario.Registry.EvaluateConnectionDeadlines();

            Assert.Equal(isFinishedExpected, PhaseOf(scenario) == RoundPhase.MatchFinished);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void EvaluateConnectionDeadlines_AtTheCollectiveDeadline_PersistsOneCancellationWithoutWinner(
            bool hasUniqueLeader)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            if (hasUniqueLeader)
            {
                scenario.WinRoundWithABetOfOne();
            }

            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            MoveClockTo(scenario, deadlineUtc);

            scenario.Registry.EvaluateConnectionDeadlines();
            scenario.Registry.EvaluateConnectionDeadlines();

            GameFinalization finalization = AssertSingleCancellation(scenario);
            Assert.All(finalization.Participants, record => Assert.Equal(
                GameParticipantFinalStatus.Kicked, record.FinalStatus));
            Assert.All(finalization.Participants, record => Assert.True(
                record.LeftAtUtc <= finalization.EndedAtUtc));
        }

        [Fact]
        public void EvaluateConnectionDeadlines_AtTheCollectiveDeadline_KeepsTheOriginalExitTimes()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            DateTime firstLossUtc = scenario.Clock.NowUtc;
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            MoveClockTo(scenario, deadlineUtc);

            scenario.Registry.EvaluateConnectionDeadlines();

            GameFinalization finalization = AssertSingleCancellation(scenario);
            for (int index = FirstPlayerIndex; index < scenario.UserIds.Count; index++)
            {
                DateTime expectedExitUtc = firstLossUtc.AddSeconds(GraceSeconds + (index * LossGapSeconds));
                Assert.Equal(expectedExitUtc, FindRecordOf(finalization, scenario.UserIds[index]).LeftAtUtc);
            }
        }

        [Fact]
        public void EvaluateConnectionDeadlines_WhenSilentLinksAreDetectedLate_AnchorsTheDeadlineToTheEvidence()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            DateTime lastEvidenceUtc = SubscribeEveryPlayerWithGaps(scenario);
            scenario.WinRoundWithABetOfOne();
            DateTime deadlineUtc = lastEvidenceUtc.AddSeconds(LinkSilenceSeconds) + _collectiveRecovery;
            MoveClockTo(scenario, deadlineUtc - _oneMillisecond);

            scenario.Registry.EvaluateConnectionDeadlines();
            scenario.Registry.EvaluateConnectionDeadlines();
            RoundPhase phaseBeforeDeadline = PhaseOf(scenario);
            MoveClockTo(scenario, deadlineUtc);
            scenario.Registry.EvaluateConnectionDeadlines();

            Assert.NotEqual(RoundPhase.MatchFinished, phaseBeforeDeadline);
            Assert.Equal(RoundPhase.MatchFinished, PhaseOf(scenario));
            AssertSingleCancellation(scenario);
        }

        [Fact]
        public void EvaluateConnectionDeadlines_WhenTheFirstEvaluationArrivesLate_CancelsWithoutRestartingTheWindow()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.WinRoundWithABetOfOne();
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            MoveClockTo(scenario, deadlineUtc + _collectiveRecovery);

            scenario.Registry.EvaluateConnectionDeadlines();

            AssertSingleCancellation(scenario);
            Assert.Null(scenario.Registry.FindMatchOfParticipant(scenario.MatchId, scenario.UserIds.Last()));
        }

        [Fact]
        public void SubscribeToMatch_DuringCollectiveRecovery_KeepsOneDeadlineForTheMissingPlayers()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            scenario.Clock.Advance(_returnGap);

            MatchView firstView = scenario.ReadViewAs(scenario.UserIds[FirstPlayerIndex]);
            scenario.Clock.Advance(_returnGap);
            MatchView secondView = scenario.ReadViewAs(scenario.UserIds[SecondPlayerIndex]);

            Assert.Equal(new[] { scenario.UserIds[SecondPlayerIndex], scenario.UserIds[ThirdPlayerIndex] },
                firstView.ReconnectDeadlinesUtc.Keys.OrderBy(userId => userId));
            Assert.All(firstView.ReconnectDeadlinesUtc.Values, value => Assert.Equal(deadlineUtc, value));
            Assert.Equal(deadlineUtc, Assert.Single(secondView.ReconnectDeadlinesUtc).Value);
            Assert.Equal(scenario.UserIds[ThirdPlayerIndex], secondView.ReconnectDeadlinesUtc.Keys.Single());
        }

        [Fact]
        public void PlaceCard_ByAReturnedPlayerDuringCollectiveRecovery_RejectsWithReconnectionPending()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            LoseEveryLinkWithGaps(scenario);
            scenario.Clock.Advance(_returnGap);
            MatchView before = scenario.ReadViewAs(scenario.CreatorUserId);

            MatchDelivery placed = PlaceSafeCard(scenario, scenario.CreatorUserId);

            Assert.False(placed.IsSuccess);
            Assert.Equal(MatchErrorKeys.ReconnectionPending, placed.ErrorKey);
            Assert.Empty(placed.ViewDeliveries);
            MatchView after = scenario.ReadViewAs(scenario.CreatorUserId);
            AssertUnchangedAfterRejection(before, after);
            Assert.Null(before.Punishment);
            Assert.Null(after.Punishment);
        }

        [Fact]
        public void ChoosePunishmentCard_ByTheReturnedChooserDuringCollectiveRecovery_RejectsTheChoice()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.ReachBlindPunishment();
            int chooserUserId = scenario.UserIds[SecondPlayerIndex];
            LoseEveryLinkWithGaps(scenario);
            scenario.Clock.Advance(_returnGap);
            MatchView before = scenario.ReadViewAs(chooserUserId);

            MatchDelivery choice = scenario.Choose(chooserUserId, FirstCardIndex);

            Assert.False(choice.IsSuccess);
            Assert.Equal(MatchErrorKeys.ReconnectionPending, choice.ErrorKey);
            Assert.Empty(choice.ViewDeliveries);
            MatchView after = scenario.ReadViewAs(chooserUserId);
            AssertUnchangedAfterRejection(before, after);
            Assert.NotNull(before.Punishment);
            Assert.NotNull(after.Punishment);
            Assert.Equal(chooserUserId, after.Punishment.ChooserUserId);
            Assert.Equal(before.Punishment.PunishedUserId, after.Punishment.PunishedUserId);
            Assert.True(after.Punishment.IsBlindChoice);
            Assert.Equal(before.Punishment.CardSlotCount, after.Punishment.CardSlotCount);
        }

        [Fact]
        public void SubscribeToMatch_WhenEveryPlayerReturnsBeforeTheDeadline_ResumesTheSameRound()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            MatchHistoryStub history = scenario.History;
            int roundBefore = scenario.ReadViewAs(scenario.CreatorUserId).RoundNumber;
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            ReturnPlayers(scenario, scenario.UserIds.Count);

            MatchDelivery placed = PlaceSafeCard(scenario, scenario.CreatorUserId);
            MoveClockTo(scenario, deadlineUtc);
            MatchView view = scenario.ReadViewAs(scenario.CreatorUserId);

            Assert.True(placed.IsSuccess);
            Assert.Equal(roundBefore, view.RoundNumber);
            Assert.NotEqual(MatchRoundPhase.MatchFinished, view.Phase);
            Assert.Empty(view.ReconnectDeadlinesUtc);
            Assert.Empty(history.Finalizations);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void CollectiveRecovery_WhenRandomSelectorFails_UsesFallbackKeepingOnlyTheRealExit(
            bool isLeavingBeforeRelease)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.ReachBlindPunishment();

            int chooserId = scenario.UserIds[SecondPlayerIndex];
            int observerId = scenario.UserIds[FirstPlayerIndex];
            int lastId = scenario.UserIds[ThirdPlayerIndex];

            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            MoveClockTo(scenario, deadlineUtc - _oneMillisecond);

            SessionChannelCaller observerCaller = CreateReturnCaller(scenario, observerId);
            SessionChannelCaller lastCaller = CreateReturnCaller(scenario, lastId);
            MatchCallbackStub observer = scenario.CallbackOf(observerId);

            Assert.True(scenario.Registry.SubscribeToMatch(
                observerCaller, scenario.MatchId, observer).IsSuccess);

            if (isLeavingBeforeRelease)
            {
                scenario.Registry.LeaveRoom(scenario.TokenOf(chooserId), out _);
            }
            else
            {
                Assert.True(scenario.Registry.SubscribeToMatch(
                    lastCaller, scenario.MatchId, scenario.CallbackOf(lastId)).IsSuccess);
            }

            Assert.Empty(scenario.History.Finalizations);

            MatchDelivery previousDelivery = scenario.Registry.SubscribeToMatch(
                observerCaller, scenario.MatchId, observer);

            Assert.True(previousDelivery.IsSuccess);

            MatchView previous = Assert.Single(previousDelivery.ViewDeliveries.Where(
                view => view.Callback == observer)).MatchView;

            Assert.NotNull(previous);

            int previousViewCount = observer.Views.Count;
            MatchView published;

            scenario.RandomSource.UncheckedNextIndex = int.MaxValue;

            if (isLeavingBeforeRelease)
            {
                MatchDelivery release = scenario.Registry.SubscribeToMatch(
                    lastCaller, scenario.MatchId, scenario.CallbackOf(lastId));

                Assert.True(release.IsSuccess);

                published = Assert.Single(release.ViewDeliveries.Where(
                    view => view.Callback == observer)).MatchView;
            }
            else
            {
                MoveClockTo(scenario, deadlineUtc);
                RunAll(scenario.Registry.EvaluateConnectionDeadlines());

                published = Assert.Single(observer.Views.Skip(previousViewCount));
            }

            Assert.NotNull(published);
            Assert.NotNull(published.Challenge);
            Assert.Equal(previous.Version + OneVersion, published.Version);
            Assert.Equal(previous.RoundNumber + OneRound, published.RoundNumber);
            Assert.NotEqual(MatchRoundPhase.MatchFinished, published.Phase);
            Assert.Null(published.Punishment);
            Assert.Equal(MatchPunishmentResolution.ChosenAtRandom, published.Challenge.PunishmentResolution);
            Assert.Empty(published.ReconnectDeadlinesUtc);
            Assert.Null(scenario.RandomSource.UncheckedNextIndex);

            Assert.Equal(
                scenario.UserIds.OrderBy(userId => userId),
                published.Players.Select(player => player.UserId).OrderBy(userId => userId));

            Assert.True(published.Players.Single(player => player.UserId == chooserId).HasLeftMatch);

            Assert.All(published.Players.Where(player => player.UserId != chooserId),
                player => Assert.False(player.HasLeftMatch));

            Assert.NotEqual(RoundPhase.MatchFinished, PhaseOf(scenario));

            scenario.Registry.EvaluateConnectionDeadlines();

            Assert.Empty(scenario.History.Finalizations);
        }

        [Fact]
        public void PlaceCard_WhenResumedPunishmentDeadlineIsOutOfRange_PersistsOneCollectiveCancellation()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.ReachBlindPunishment();
            LoseEveryLinkWithGaps(scenario);
            ReturnPlayers(scenario, TwoReturningPlayers);
            Assert.Empty(scenario.History.Finalizations);
            MoveClockTo(scenario, DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc));

            MatchDelivery delivery = PlaceSafeCard(scenario, scenario.CreatorUserId);

            Assert.False(delivery.IsSuccess);
            Assert.Equal(MatchErrorKeys.MatchFinished, delivery.ErrorKey);
            Assert.Equal(RoundPhase.MatchFinished, PhaseOf(scenario));
            GameFinalization finalization = AssertSingleCancellation(scenario);
            Assert.Equal(scenario.MatchId, finalization.MatchId);
            Assert.Equal(scenario.Clock.NowUtc, finalization.EndedAtUtc);
            Assert.Null(FindRecordOf(finalization, scenario.CreatorUserId).LeftAtUtc);
            Assert.Null(FindRecordOf(finalization, scenario.UserIds[SecondPlayerIndex]).LeftAtUtc);
            GameParticipantRecord missing = FindRecordOf(finalization, scenario.UserIds[ThirdPlayerIndex]);
            Assert.Equal(GameParticipantFinalStatus.Kicked, missing.FinalStatus);
            Assert.True(missing.LeftAtUtc.HasValue);
            PlaceSafeCard(scenario, scenario.CreatorUserId);
            Assert.Same(finalization, Assert.Single(scenario.History.Finalizations));
        }

        [Fact]
        public void SubscribeToMatch_WhenEveryPlayerReturnsDuringABlindPunishment_LetsTheChooserChoose()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.ReachBlindPunishment();
            int chooserUserId = scenario.UserIds[SecondPlayerIndex];
            LoseEveryLinkWithGaps(scenario);
            ReturnPlayers(scenario, scenario.UserIds.Count);

            MatchDelivery choice = scenario.Choose(chooserUserId, FirstCardIndex);

            Assert.True(choice.IsSuccess);
        }

        [Theory]
        [InlineData(MinimumPlayerCount, 1, true)]
        [InlineData(MinimumPlayerCount, 2, false)]
        [InlineData(FourPlayerCount, 1, true)]
        [InlineData(FourPlayerCount, 2, false)]
        [InlineData(FourPlayerCount, 3, false)]
        public void PlaceCard_AtTheDeadlineAfterAPartialReturn_ContinuesOnlyWithTwoReturnedPlayers(int playerCount,
            int returningCount, bool isFinishedExpected)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(playerCount);
            scenario.SubscribeAll();
            MatchHistoryStub history = scenario.History;
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            ReturnPlayers(scenario, returningCount);
            MoveClockTo(scenario, deadlineUtc);

            PlaceSafeCard(scenario, scenario.CreatorUserId);

            Assert.Equal(isFinishedExpected, PhaseOf(scenario) == RoundPhase.MatchFinished);
            if (isFinishedExpected)
            {
                GameFinalization finalization = AssertSingleCancellation(scenario);
                foreach (int recoveredId in scenario.UserIds.Take(returningCount))
                {
                    GameParticipantRecord recovered = FindRecordOf(finalization, recoveredId);
                    Assert.Equal(GameParticipantFinalStatus.Unclassified, recovered.FinalStatus);
                    Assert.Null(recovered.LeftAtUtc);
                }
                foreach (int missingId in scenario.UserIds.Skip(returningCount))
                {
                    GameParticipantRecord missing = FindRecordOf(finalization, missingId);
                    Assert.Equal(GameParticipantFinalStatus.Kicked, missing.FinalStatus);
                    Assert.True(missing.LeftAtUtc.HasValue);
                }
            }
            else
            {
                Assert.Empty(history.Finalizations);
            }
        }

        [Fact]
        public void PlaceCard_AtTheDeadlineWithOnlyTheLeaderBack_CancelsWithoutDeclaringTheLeaderWinner()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int leaderUserId = scenario.CreatorUserId;
            scenario.WinRoundWithABetOfOne();
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            ReturnPlayers(scenario, OneReturningPlayer);
            MoveClockTo(scenario, deadlineUtc);

            MatchDelivery probe = PlaceSafeCard(scenario, leaderUserId);

            GameFinalization finalization = AssertSingleCancellation(scenario);
            GameParticipantRecord leaderRecord = FindRecordOf(finalization, leaderUserId);
            MatchView leaderView = probe.ViewDeliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(leaderUserId))).MatchView;
            Assert.Equal(GameParticipantFinalStatus.Unclassified, leaderRecord.FinalStatus);
            Assert.Null(leaderRecord.LeftAtUtc);
            Assert.Equal(MatchRoundPhase.MatchFinished, leaderView.Phase);
            Assert.Equal(NoUserId, leaderView.WinnerUserId);
            Assert.Null(leaderView.FinalStandings);
        }

        [Theory]
        [InlineData(-OneMillisecond, true, null)]
        [InlineData(0, false, MatchErrorKeys.NotInMatch)]
        public void SubscribeToMatch_AroundTheCollectiveDeadline_AcceptsOnlyBeforeTheDeadline(
            int offsetMilliseconds, bool isAcceptedExpected, string expectedErrorKey)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            MoveClockTo(scenario, deadlineUtc + TimeSpan.FromMilliseconds(offsetMilliseconds));

            MatchDelivery recovery = scenario.Subscribe(scenario.CreatorUserId);

            Assert.Equal(isAcceptedExpected, recovery.IsSuccess);
            Assert.Equal(expectedErrorKey, recovery.ErrorKey);
        }

        [Fact]
        public void SubscribeToMatch_DuringCollectiveRecovery_KeepsTheKittenPausedUntilEveryPlayerReturns()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount, EightCardsPerPlayer);
            scenario.SubscribeAll();
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(KittenElapsedMilliseconds));
            LoseEveryLinkWithGaps(scenario);
            ReturnPlayers(scenario, OneReturningPlayer);
            FugitiveKittenSnapshot partial = scenario.Registry.FindFugitiveKitten(
                scenario.MatchId, scenario.CreatorUserId);

            ReturnPlayers(scenario, scenario.UserIds.Count);

            FugitiveKittenSnapshot resumed = scenario.Registry.FindFugitiveKitten(
                scenario.MatchId, scenario.CreatorUserId);
            Assert.NotNull(partial);
            Assert.NotNull(resumed);
            Assert.True(partial.PausedAtUtc.HasValue);
            Assert.Null(resumed.PausedAtUtc);
            Assert.Equal(TimeSpan.FromMilliseconds(KittenElapsedMilliseconds),
                scenario.Clock.NowUtc - resumed.StartedAtUtc);
        }

        [Fact]
        public void EvaluateConnectionDeadlines_WhenAPlayerNeverLinked_KeepsTheIndividualExitsOfTheFirstLink()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            DateTime startUtc = scenario.Clock.NowUtc;
            Assert.True(scenario.Subscribe(scenario.UserIds[FirstPlayerIndex]).IsSuccess);
            Assert.True(scenario.Subscribe(scenario.UserIds[SecondPlayerIndex]).IsSuccess);
            Assert.True(scenario.CloseMatchChannelOf(scenario.UserIds[FirstPlayerIndex]));
            Assert.True(scenario.CloseMatchChannelOf(scenario.UserIds[SecondPlayerIndex]));
            MoveClockTo(scenario, startUtc.AddSeconds(GraceSeconds) - _oneMillisecond);

            scenario.Registry.EvaluateConnectionDeadlines();
            RoundPhase phaseBeforeGraceEnd = PhaseOf(scenario);
            MoveClockTo(scenario, startUtc.AddSeconds(GraceSeconds));
            scenario.Registry.EvaluateConnectionDeadlines();

            GameFinalization finalization = AssertSingleCancellation(scenario);
            Assert.NotEqual(RoundPhase.MatchFinished, phaseBeforeGraceEnd);
            Assert.Equal(RoundPhase.MatchFinished, PhaseOf(scenario));
            Assert.Null(FindRecordOf(finalization, scenario.UserIds[ThirdPlayerIndex]).LeftAtUtc);
        }

        [Fact]
        public void RemoveMatchChannel_WithUnknownChannel_PersistsExpiredMatchDuringTheSweep()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            MoveClockTo(scenario, deadlineUtc);
            Assert.Empty(scenario.History.Finalizations);

            bool wasRemoved = scenario.Registry.SweepAndRemoveMatchChannel("unknown", scenario.CallbackOf(
                scenario.CreatorUserId), out _);

            Assert.False(wasRemoved);
            GameFinalization finalization = AssertSingleCancellation(scenario);
            Assert.Equal(scenario.MatchId, finalization.MatchId);
            scenario.Registry.EvaluateConnectionDeadlines();
            Assert.Same(finalization, Assert.Single(scenario.History.Finalizations));
        }

        [Fact]
        public void PlaceCard_WhenALeaderKeepsTheLink_AppliesIndividualExitsAndDeclaresTheLeader()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            MatchHistoryStub history = scenario.History;
            int leaderUserId = scenario.CreatorUserId;
            scenario.WinRoundWithABetOfOne();
            Assert.True(scenario.CloseMatchChannelOf(scenario.UserIds[SecondPlayerIndex]));
            scenario.Clock.Advance(_lossGap);
            Assert.True(scenario.CloseMatchChannelOf(scenario.UserIds[ThirdPlayerIndex]));
            scenario.Clock.Advance(TimeSpan.FromSeconds(GraceSeconds));

            PlaceSafeCard(scenario, leaderUserId);

            GameFinalization finalization = Assert.Single(history.Finalizations);
            Assert.False(finalization.IsAbandoned);
            Assert.Equal(leaderUserId, finalization.Participants.Single(
                record => record.FinalStatus == GameParticipantFinalStatus.Winner).UserId);
        }

        [Fact]
        public void LeaveRoom_ByAReturnedPlayerDuringCollectiveRecovery_KeepsTheVoluntaryExitAndCancels()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int leavingUserId = scenario.CreatorUserId;
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            ReturnPlayers(scenario, OneReturningPlayer);

            scenario.Registry.LeaveRoom(scenario.TokenOf(leavingUserId), out _);
            RoundPhase phaseAfterLeaving = PhaseOf(scenario);
            MoveClockTo(scenario, deadlineUtc);
            scenario.Registry.EvaluateConnectionDeadlines();

            GameFinalization finalization = AssertSingleCancellation(scenario);
            Assert.NotEqual(RoundPhase.MatchFinished, phaseAfterLeaving);
            Assert.Equal(GameParticipantFinalStatus.Abandoned, FindRecordOf(finalization, leavingUserId).FinalStatus);
        }

        [Fact]
        public void RevokeSanctionedSession_DuringCollectiveRecovery_KeepsTheSanctionAndTheDeadline()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int sanctionedUserId = scenario.CreatorUserId;
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            MoveClockTo(scenario, deadlineUtc.AddSeconds(-SanctionLeadSeconds));

            scenario.Registry.RevokeSanctionedSession(sanctionedUserId, scenario.Clock.NowUtc);
            RoundPhase phaseAfterSanction = PhaseOf(scenario);
            MoveClockTo(scenario, deadlineUtc);
            scenario.Registry.EvaluateConnectionDeadlines();

            GameFinalization finalization = AssertSingleCancellation(scenario);
            Assert.NotEqual(RoundPhase.MatchFinished, phaseAfterSanction);
            Assert.Equal(GameParticipantFinalStatus.Kicked, FindRecordOf(finalization, sanctionedUserId).FinalStatus);
        }

        [Theory]
        [InlineData(false, DateTimeKind.Unspecified)]
        [InlineData(true, DateTimeKind.Local)]
        public void RecoveredChannel_WithInvalidClock_KeepsTheSessionAndCollectiveWindow(
            bool isSessionReplaced, DateTimeKind invalidKind)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            ReturnPlayers(scenario, TwoReturningPlayers);
            int observerId = scenario.CreatorUserId;
            int recoveredId = scenario.UserIds[SecondPlayerIndex];
            int version = scenario.ReadVersionAs(observerId);
            DateTime validUtc = scenario.Clock.NowUtc;
            MoveClockTo(scenario, deadlineUtc);
            scenario.Clock.SetKind(invalidKind);

            if (isSessionReplaced)
            {
                Assert.False(scenario.Registry.TryStartRegisteredSession(
                    PlayerSession.CreateRegistered(recoveredId, "Replacement"),
                    out string token, out SessionEnd end));
                Assert.Null(token);
                Assert.Null(end);
            }
            else
            {
                bool wasRemoved = scenario.Registry.RemoveMatchChannel(
                    MatchPlayScenario.MatchChannelPrefix + recoveredId,
                    scenario.CallbackOf(recoveredId), out IReadOnlyList<MatchViewDelivery> deliveries);
                Assert.False(wasRemoved);
                Assert.Empty(deliveries);
            }

            scenario.Clock.SetKind(DateTimeKind.Utc);
            MoveClockTo(scenario, validUtc);
            MatchDelivery action = PlaceSafeCard(scenario, recoveredId);
            Assert.False(action.IsSuccess);
            Assert.Equal(MatchErrorKeys.ReconnectionPending, action.ErrorKey);
            MatchView view = scenario.ReadViewAs(observerId);
            Assert.Equal(version, view.Version);
            KeyValuePair<int, DateTime> pending = Assert.Single(view.ReconnectDeadlinesUtc);
            Assert.Equal(scenario.UserIds[ThirdPlayerIndex], pending.Key);
            Assert.Equal(deadlineUtc, pending.Value);
            Assert.Empty(scenario.History.Finalizations);
        }

        [Fact]
        public void ReadViewAs_WhenRecoveryPublishesSeveralViews_ReturnsTheRequestingPlayersPile()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int secondUserId = scenario.UserIds[SecondPlayerIndex];
            Assert.True(scenario.Place(scenario.CreatorUserId, MatchCardKind.Safe).IsSuccess);
            Assert.True(scenario.Place(secondUserId, MatchCardKind.FatalCat).IsSuccess);
            Assert.True(scenario.CloseMatchChannelOf(secondUserId));

            MatchView recovered = scenario.ReadViewAs(secondUserId);

            Assert.Equal(MatchCardKind.FatalCat, Assert.Single(recovered.OwnPileCards));
            Assert.Equal(MatchCardKind.Safe, Assert.Single(scenario.ReadViewAs(scenario.CreatorUserId).OwnPileCards));
        }

        [Fact]
        public void RemoveMatchChannel_WhenARecoveredPlayerLosesTheLinkAgain_PublishesThePendingPlayers()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            ReturnPlayers(scenario, TwoReturningPlayers);
            int firstUserId = scenario.UserIds[FirstPlayerIndex];
            int secondUserId = scenario.UserIds[SecondPlayerIndex];
            int versionBefore = scenario.ReadVersionAs(firstUserId);
            scenario.Clock.Advance(_returnGap);

            bool wasRemoved = scenario.Registry.RemoveMatchChannel(
                MatchPlayScenario.MatchChannelPrefix + secondUserId, scenario.CallbackOf(secondUserId),
                out IReadOnlyList<MatchViewDelivery> deliveries);

            MatchViewDelivery delivery = Assert.Single(deliveries);
            Assert.True(wasRemoved);
            Assert.Same(scenario.CallbackOf(firstUserId), delivery.Callback);
            Assert.Equal(versionBefore + OneVersion, delivery.MatchView.Version);
            AssertPendingPlayers(scenario, delivery.MatchView, deadlineUtc);
        }

        [Fact]
        public void SubscribeToMatch_RepeatedByARecoveredPlayer_KeepsTheVersion()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            LoseEveryLinkWithGaps(scenario);
            ReturnPlayers(scenario, OneReturningPlayer);

            int firstVersion = scenario.ReadVersionAs(scenario.CreatorUserId);
            int repeatedVersion = scenario.ReadVersionAs(scenario.CreatorUserId);

            Assert.Equal(firstVersion, repeatedVersion);
        }

        [Fact]
        public void EvaluateConnectionDeadlines_WhenARecoveredLinkFallsSilent_PublishesThePendingPlayers()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            int firstUserId = scenario.UserIds[FirstPlayerIndex];
            int secondUserId = scenario.UserIds[SecondPlayerIndex];
            SessionChannelCaller firstCaller = CreateReturnCaller(scenario, firstUserId);
            scenario.Clock.Advance(_returnGap);
            Assert.True(scenario.Registry.SubscribeToMatch(
                firstCaller, scenario.MatchId, scenario.CallbackOf(firstUserId)).IsSuccess);
            scenario.Clock.Advance(_returnGap);
            DateTime secondReturnUtc = scenario.Clock.NowUtc;
            MatchDelivery secondReturn = scenario.Registry.SubscribeToMatch(
                CreateReturnCaller(scenario, secondUserId), scenario.MatchId, scenario.CallbackOf(secondUserId));
            Assert.True(secondReturn.IsSuccess);
            int versionBefore = secondReturn.ViewDeliveries.Single(viewDelivery => ReferenceEquals(
                viewDelivery.Callback, scenario.CallbackOf(secondUserId))).MatchView.Version;
            scenario.ConfirmMatchLinks(new[] { firstCaller }, _lossGap);
            MoveClockTo(scenario, secondReturnUtc + _linkSilence);

            MatchCallbackStub observer = scenario.CallbackOf(firstUserId);
            int viewsBefore = observer.Views.Count;
            RunAll(scenario.Registry.EvaluateConnectionDeadlines());

            MatchView firstView = Assert.Single(observer.Views.Skip(viewsBefore));
            AssertPendingPlayers(scenario, firstView, deadlineUtc);
            Assert.Equal(versionBefore + OneVersion, firstView.Version);
        }

        [Fact]
        public void EvaluateConnectionDeadlines_WhenRecoveredLinksExpireAfterTheDeadline_KeepsBothSeats()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            MoveClockTo(scenario, deadlineUtc - _lossGap);
            List<SessionChannelCaller> callers = new List<SessionChannelCaller>();
            foreach (int userId in scenario.UserIds.Take(TwoReturningPlayers))
            {
                SessionChannelCaller caller = CreateReturnCaller(scenario, userId);
                Assert.True(scenario.Registry.SubscribeToMatch(caller, scenario.MatchId,
                    scenario.CallbackOf(userId)).IsSuccess);
                callers.Add(caller);
            }

            scenario.ConfirmMatchLinks(callers, _returnGap);
            DateTime lossUtc = scenario.Clock.NowUtc + _linkSilence;
            MoveClockTo(scenario, lossUtc + _oneMillisecond);
            scenario.Registry.EvaluateConnectionDeadlines();

            MatchView firstView = scenario.ReadViewAs(scenario.CreatorUserId);
            KeyValuePair<int, DateTime> pending = Assert.Single(firstView.ReconnectDeadlinesUtc);
            Assert.Equal(scenario.UserIds[SecondPlayerIndex], pending.Key);
            Assert.Equal(lossUtc + _collectiveRecovery, pending.Value);
            Assert.True(scenario.Subscribe(scenario.UserIds[SecondPlayerIndex]).IsSuccess);
            MatchDelivery missing = scenario.Subscribe(scenario.UserIds[ThirdPlayerIndex]);
            Assert.False(missing.IsSuccess);
            Assert.Equal(MatchErrorKeys.NotInMatch, missing.ErrorKey);
            Assert.Empty(scenario.History.Finalizations);
        }

        [Fact]
        public void StartRegisteredSession_ForARecoveredPlayer_PublishesThePendingPlayers()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            ReturnPlayers(scenario, TwoReturningPlayers);
            int firstUserId = scenario.UserIds[FirstPlayerIndex];
            int secondUserId = scenario.UserIds[SecondPlayerIndex];
            int versionBefore = scenario.ReadVersionAs(firstUserId);

            Assert.True(scenario.Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(secondUserId, "Replacement"),
                out string replacement, out _));

            MatchView firstView = scenario.ReadViewAs(firstUserId);
            Assert.NotNull(replacement);
            Assert.Equal(versionBefore + OneVersion, firstView.Version);
            AssertPendingPlayers(scenario, firstView, deadlineUtc);
        }

        [Theory]
        [InlineData(-OneMillisecond, true)]
        [InlineData(0, false)]
        public void ChoosePunishmentCard_AfterALatePartialRelease_CountsTheLimitFromTheRelease(
            int offsetMilliseconds, bool isAcceptedExpected)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            scenario.ReachBlindPunishment();
            int chooserUserId = scenario.UserIds[SecondPlayerIndex];
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            ReturnPlayers(scenario, TwoReturningPlayers);
            MoveClockTo(scenario, deadlineUtc + _lateEvaluation);
            PlaceSafeCard(scenario, scenario.CreatorUserId);
            DateTime releaseUtc = scenario.Clock.NowUtc;
            scenario.RandomSource.Enqueue(FirstCardIndex);
            MoveClockTo(scenario, releaseUtc + _punishmentLimit + TimeSpan.FromMilliseconds(offsetMilliseconds));

            MatchDelivery choice = scenario.Choose(chooserUserId, FirstCardIndex);

            Assert.Equal(isAcceptedExpected, choice.IsSuccess);
            Assert.NotEqual(RoundPhase.MatchFinished, PhaseOf(scenario));
        }

        [Fact]
        public void PlaceCard_AfterALatePartialRelease_ResumesTheKittenWithoutCountingTheIncident()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount, EightCardsPerPlayer);
            scenario.SubscribeAll();
            scenario.Clock.Advance(TimeSpan.FromMilliseconds(KittenElapsedMilliseconds));
            DateTime deadlineUtc = LoseEveryLinkWithGaps(scenario);
            ReturnPlayers(scenario, TwoReturningPlayers);
            MoveClockTo(scenario, deadlineUtc + _lateEvaluation);

            PlaceSafeCard(scenario, scenario.CreatorUserId);

            FugitiveKittenSnapshot kitten = scenario.Registry.FindFugitiveKitten(
                scenario.MatchId, scenario.CreatorUserId);
            Assert.NotEqual(RoundPhase.MatchFinished, PhaseOf(scenario));
            Assert.NotNull(kitten);
            Assert.Null(kitten.PausedAtUtc);
            Assert.Equal(TimeSpan.FromMilliseconds(KittenElapsedMilliseconds),
                scenario.Clock.NowUtc - kitten.StartedAtUtc);
        }

        [Fact]
        public void LeaveRoom_WhenSuccessiveExitsLeaveOnlyTheDisconnectedLeader_CancelsWithoutWinner()
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int leaderUserId = scenario.UserIds[FirstPlayerIndex];
            int leavingUserId = scenario.UserIds[SecondPlayerIndex];
            int sanctionedUserId = scenario.UserIds[ThirdPlayerIndex];
            scenario.WinRoundWithABetOfOne();
            LoseEveryLinkWithGaps(scenario);
            scenario.Clock.Advance(_returnGap);

            scenario.Registry.LeaveRoom(scenario.TokenOf(leavingUserId), out _);
            RoundPhase phaseAfterLeaving = PhaseOf(scenario);
            scenario.Registry.RevokeSanctionedSession(sanctionedUserId, scenario.Clock.NowUtc);

            GameFinalization finalization = AssertSingleCancellation(scenario);
            GameParticipantRecord leaderRecord = FindRecordOf(finalization, leaderUserId);
            Assert.NotEqual(RoundPhase.MatchFinished, phaseAfterLeaving);
            Assert.Equal(GameParticipantFinalStatus.Abandoned, FindRecordOf(finalization, leavingUserId).FinalStatus);
            Assert.Equal(GameParticipantFinalStatus.Kicked, FindRecordOf(finalization, sanctionedUserId).FinalStatus);
            Assert.Equal(GameParticipantFinalStatus.Unclassified, leaderRecord.FinalStatus);
            Assert.Null(leaderRecord.LeftAtUtc);
        }

        [Theory]
        [InlineData(RoomExitCause.Voluntary, GameParticipantFinalStatus.Abandoned)]
        [InlineData(RoomExitCause.Sanctioned, GameParticipantFinalStatus.Kicked)]
        public void LeaveRoom_WithTwoActivePlayersInTheIncident_CancelsInsteadOfDeclaringTheLeader(
            RoomExitCause exitCause, GameParticipantFinalStatus expectedStatus)
        {
            MatchPlayScenario scenario = new MatchPlayScenario(MinimumPlayerCount);
            scenario.SubscribeAll();
            int leaderUserId = scenario.UserIds[FirstPlayerIndex];
            int exitingUserId = scenario.UserIds[SecondPlayerIndex];
            scenario.WinRoundWithABetOfOne();
            scenario.Registry.LeaveRoom(scenario.TokenOf(scenario.UserIds[ThirdPlayerIndex]), out _);
            Assert.True(scenario.CloseMatchChannelOf(leaderUserId));
            scenario.Clock.Advance(_lossGap);
            Assert.True(scenario.CloseMatchChannelOf(exitingUserId));
            scenario.Clock.Advance(_returnGap);

            ExitDuringIncident(scenario, exitingUserId, exitCause);

            GameFinalization finalization = AssertSingleCancellation(scenario);
            Assert.Equal(expectedStatus, FindRecordOf(finalization, exitingUserId).FinalStatus);
            Assert.Equal(GameParticipantFinalStatus.Unclassified, FindRecordOf(finalization, leaderUserId).FinalStatus);
        }

        private static DateTime LoseEveryLinkWithGaps(MatchPlayScenario scenario)
        {
            for (int index = FirstPlayerIndex; index < scenario.UserIds.Count; index++)
            {
                if (index > FirstPlayerIndex)
                {
                    scenario.Clock.Advance(_lossGap);
                }

                Assert.True(scenario.CloseMatchChannelOf(scenario.UserIds[index]));
            }

            return scenario.Clock.NowUtc + _collectiveRecovery;
        }

        private static DateTime SubscribeEveryPlayerWithGaps(MatchPlayScenario scenario)
        {
            for (int index = FirstPlayerIndex; index < scenario.UserIds.Count; index++)
            {
                if (index > FirstPlayerIndex)
                {
                    scenario.Clock.Advance(_lossGap);
                }

                Assert.True(scenario.Subscribe(scenario.UserIds[index]).IsSuccess);
            }

            return scenario.Clock.NowUtc;
        }

        private static void ReturnPlayers(MatchPlayScenario scenario, int returningCount)
        {
            foreach (int userId in scenario.UserIds.Take(returningCount))
            {
                scenario.Clock.Advance(_returnGap);
                Assert.True(scenario.Subscribe(userId).IsSuccess);
            }
        }

        private static void MoveClockTo(MatchPlayScenario scenario, DateTime targetUtc)
        {
            scenario.Clock.Advance(targetUtc - scenario.Clock.NowUtc);
        }

        private static MatchDelivery PlaceSafeCard(MatchPlayScenario scenario, int userId)
        {
            return scenario.Place(userId, MatchCardKind.Safe);
        }

        private static RoundPhase PhaseOf(MatchPlayScenario scenario)
        {
            MatchSnapshot snapshot = scenario.Registry.FindMatchOfParticipant(
                scenario.MatchId, scenario.UserIds.Last());
            Assert.NotNull(snapshot);

            return snapshot.Phase;
        }

        private static SessionChannelCaller CreateReturnCaller(MatchPlayScenario scenario, int userId)
        {
            string channelId = MatchPlayScenario.MatchChannelPrefix + userId + ReturnChannelSuffix;

            return new SessionChannelCaller(scenario.TokenOf(userId), channelId);
        }

        private static void ExitDuringIncident(MatchPlayScenario scenario, int userId, RoomExitCause exitCause)
        {
            if (exitCause == RoomExitCause.Sanctioned)
            {
                scenario.Registry.RevokeSanctionedSession(userId, scenario.Clock.NowUtc);
            }
            else
            {
                scenario.Registry.LeaveRoom(scenario.TokenOf(userId), out _);
            }
        }

        private static void RunAll(IEnumerable<Action> notifications)
        {
            foreach (Action notification in notifications)
            {
                notification();
            }
        }

        private static void AssertPendingPlayers(MatchPlayScenario scenario, MatchView view, DateTime deadlineUtc)
        {
            Assert.NotNull(view);
            Assert.NotEqual(MatchRoundPhase.MatchFinished, view.Phase);
            Assert.NotNull(view.ReconnectDeadlinesUtc);
            Assert.Equal(new[] { scenario.UserIds[SecondPlayerIndex], scenario.UserIds[ThirdPlayerIndex] },
                view.ReconnectDeadlinesUtc.Keys.OrderBy(userId => userId));
            Assert.All(view.ReconnectDeadlinesUtc.Values, value => Assert.Equal(deadlineUtc, value));
        }

        private static GameParticipantRecord FindRecordOf(GameFinalization finalization, int userId)
        {
            return finalization.Participants.Single(record => record.UserId == userId);
        }

        private static void AssertUnchangedAfterRejection(MatchView before, MatchView after)
        {
            Assert.Equal(before.Version, after.Version);
            Assert.Equal(before.RoundNumber, after.RoundNumber);
            Assert.Equal(before.Phase, after.Phase);
            Assert.Equal(before.PlayerInTurnUserId, after.PlayerInTurnUserId);
            Assert.Equal(before.CardsOnTable, after.CardsOnTable);
            Assert.Equal(before.OwnHandCards, after.OwnHandCards);
            Assert.Equal(before.OwnPileCards, after.OwnPileCards);
            Assert.Equal(before.Players.Select(player => (player.UserId, player.HandCardCount, player.HasLeftMatch)),
                after.Players.Select(player => (player.UserId, player.HandCardCount, player.HasLeftMatch)));
            Assert.Equal(before.Players.Select(player => player.PileCardCount),
                after.Players.Select(player => player.PileCardCount));
            Assert.Equal(before.ReconnectDeadlinesUtc.OrderBy(entry => entry.Key),
                after.ReconnectDeadlinesUtc.OrderBy(entry => entry.Key));
        }

        private static GameFinalization AssertSingleCancellation(MatchPlayScenario scenario)
        {
            GameFinalization finalization = Assert.Single(scenario.History.Finalizations);
            Assert.Equal(scenario.UserIds.OrderBy(id => id), finalization.Participants.Select(record => record.UserId)
                .OrderBy(id => id));
            Assert.True(finalization.IsAbandoned);
            Assert.DoesNotContain(finalization.Participants,
                record => record.FinalStatus == GameParticipantFinalStatus.Winner);
            Assert.All(finalization.Participants, record => Assert.Null(record.Position));
            Assert.All(finalization.Participants, record => Assert.Equal(NoPoints, record.Points));

            return finalization;
        }
    }
}