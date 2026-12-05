using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    public class MatchStatePunishmentExitTests
    {
        private const int FourCardsPerPlayer = 4;
        private const int PlayerAId = 1;
        private const int PlayerBId = 2;
        private const int PlayerCId = 3;
        private const int PlayerDId = 4;
        private const int OneCardBet = 1;
        private const int TwoCardBet = 2;
        private const int FirstCardIndex = 0;
        private const int FirstRoundNumber = 1;
        private const int OneRound = 1;
        private const int TwoRounds = 2;
        private const int ThreeLives = 3;
        private const int FourLives = 4;
        private const int NoBet = 0;
        private const int ChooserLeavesAfterSeconds = 3;
        private const int PunishmentChoiceSeconds = 10;
        private const int GraceSeconds = 15;
        private const int ReturnAfterSeconds = 12;
        private const CardKind SafeCard = CardKind.Safe;
        private const CardKind FatalCatCard = CardKind.FatalCat;

        private static readonly DateTime _startUtc = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime _chooserLeavesUtc = _startUtc.AddSeconds(ChooserLeavesAfterSeconds);
        private static readonly DateTime _deadlineUtc = _startUtc.AddSeconds(PunishmentChoiceSeconds);
        private static readonly DateTime _returnUtc = _startUtc.AddSeconds(ReturnAfterSeconds);
        private static readonly TimeSpan _remainingAtSuspension =
            TimeSpan.FromSeconds(PunishmentChoiceSeconds - ChooserLeavesAfterSeconds);

        [Fact]
        public void RemovePlayer_ScenarioE41ChooserLeavesActivePunishment_ResolvesAtRandomOnce()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            int previousRoundNumber = match.RoundNumber;

            PlayerExitStatus status = match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_chooserLeavesUtc),
                PickFirstCard);

            Assert.Equal(PlayerExitStatus.PunishmentResolvedAtRandom, status);
            Assert.Equal(ThreeLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Equal(FourLives, GetPlayer(match, PlayerCId).Lives);
            Assert.True(GetPlayer(match, PlayerBId).HasLeftMatch);
            Assert.Null(match.PendingPunishment);
            Assert.Equal(previousRoundNumber + OneRound, match.RoundNumber);
            Assert.Equal(PlayerAId, match.PlayerInTurn.PlayerId);
            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
        }

        [Fact]
        public void CalculateFromMatch_ScenarioE41AfterChooserLeft_PutsHimLastWithZero()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_chooserLeavesUtc), PickFirstCard);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, new int[0]);

            Assert.Equal(new[] { PlayerAId, PlayerCId, PlayerBId },
                finalStandings.Standings.Select(standing => standing.PlayerId));
            Assert.Equal(new[] { 3, 1, 0 }, finalStandings.Standings.Select(standing => standing.Points));
        }

        [Fact]
        public void RemovePlayer_ScenarioE41bChooserExpelledAfterExpiration_RestartsStartedRound()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            int previousRoundNumber = match.RoundNumber;
            PunishmentStatus suspendStatus = match.SuspendPunishment(PlayerBId, _chooserLeavesUtc);
            PunishmentStatus expireStatus = match.ExpirePunishment(_deadlineUtc, PickFirstCard);
            PlayerExit exitOfB = CreateDisconnectionExit(
                _chooserLeavesUtc, _chooserLeavesUtc.AddSeconds(GraceSeconds));

            PlayerExitStatus exitStatus = match.RemovePlayer(PlayerBId, exitOfB, PickFirstCard);

            Assert.Equal(PunishmentStatus.NotThePunished, suspendStatus);
            Assert.Equal(PunishmentStatus.CardRemoved, expireStatus);
            Assert.Equal(PlayerExitStatus.RoundRestarted, exitStatus);
            Assert.Equal(ThreeLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Equal(FourLives, GetPlayer(match, PlayerCId).Lives);
            Assert.Equal(previousRoundNumber + TwoRounds, match.RoundNumber);
        }

        [Fact]
        public void ExpirePunishment_AfterChooserLeftFirst_ReturnsNoPunishmentPendingWithoutSecondResolution()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            int previousRoundNumber = match.RoundNumber;
            match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_chooserLeavesUtc), PickFirstCard);
            string matchAfterExit = DescribeMatch(match);

            PunishmentStatus status = match.ExpirePunishment(_deadlineUtc, FailIfRandomIsUsed);

            Assert.Equal(PunishmentStatus.NoPunishmentPending, status);
            Assert.Equal(matchAfterExit, DescribeMatch(match));
            Assert.Equal(ThreeLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Equal(previousRoundNumber + OneRound, match.RoundNumber);
        }

        [Fact]
        public void RemovePlayer_ScenarioE62PunishedLeavesActivePunishment_CancelsWithoutLosingLife()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            int previousRoundNumber = match.RoundNumber;

            PlayerExitStatus status = match.RemovePlayer(PlayerAId, CreateVoluntaryExit(_chooserLeavesUtc),
                FailIfRandomIsUsed);

            Assert.Equal(PlayerExitStatus.PunishmentCancelled, status);
            Assert.Equal(FourLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Equal(FourLives, GetPlayer(match, PlayerBId).Lives);
            Assert.Equal(FourLives, GetPlayer(match, PlayerCId).Lives);
            Assert.Null(match.PendingPunishment);
            Assert.Null(match.LastPunishment);
            Assert.Equal(previousRoundNumber + OneRound, match.RoundNumber);
            Assert.Equal(PlayerBId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void RemovePlayer_ScenarioE62PunishedExpelledWhileSuspended_CancelsWithoutLosingLife()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            int previousRoundNumber = match.RoundNumber;
            match.SuspendPunishment(PlayerAId, _chooserLeavesUtc);
            PlayerExit exitOfA = CreateDisconnectionExit(
                _chooserLeavesUtc, _chooserLeavesUtc.AddSeconds(GraceSeconds));

            PlayerExitStatus status = match.RemovePlayer(PlayerAId, exitOfA, FailIfRandomIsUsed);

            Assert.Equal(PlayerExitStatus.PunishmentCancelled, status);
            Assert.Equal(FourLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Null(match.PendingPunishment);
            Assert.Equal(previousRoundNumber + OneRound, match.RoundNumber);
            Assert.Equal(PlayerBId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void RemovePlayer_ChooserLeavesSuspendedPunishment_RecordsExitOnly()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            int previousRoundNumber = match.RoundNumber;
            match.SuspendPunishment(PlayerAId, _chooserLeavesUtc);

            PlayerExitStatus status = match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_chooserLeavesUtc),
                FailIfRandomIsUsed);

            Assert.Equal(PlayerExitStatus.ExitRecorded, status);
            Assert.True(GetPlayer(match, PlayerBId).HasLeftMatch);
            Assert.Equal(FourLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Equal(_remainingAtSuspension, match.PendingPunishment.RemainingTime);
            Assert.Equal(RoundPhase.PunishmentPending, match.Phase);
            Assert.Equal(previousRoundNumber, match.RoundNumber);
        }

        [Fact]
        public void ResumePunishment_AfterChooserLeftWhileSuspended_ResolvesAtRandomInSameOperation()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            int previousRoundNumber = match.RoundNumber;
            match.SuspendPunishment(PlayerAId, _chooserLeavesUtc);
            match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_chooserLeavesUtc), PickFirstCard);

            PunishmentStatus status = match.ResumePunishment(PlayerAId, _returnUtc, PickFirstCard);

            Assert.Equal(PunishmentStatus.CardRemoved, status);
            Assert.Equal(ThreeLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Null(match.PendingPunishment);
            Assert.Equal(previousRoundNumber + OneRound, match.RoundNumber);
            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
        }

        [Fact]
        public void RemovePlayer_PunishedLeavesAfterChooserLeftWhileSuspended_CancelsWithoutLosingLife()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            int previousRoundNumber = match.RoundNumber;
            match.SuspendPunishment(PlayerAId, _chooserLeavesUtc);
            match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_chooserLeavesUtc), PickFirstCard);
            PlayerExit exitOfA = CreateDisconnectionExit(
                _chooserLeavesUtc, _chooserLeavesUtc.AddSeconds(GraceSeconds));

            PlayerExitStatus status = match.RemovePlayer(PlayerAId, exitOfA, FailIfRandomIsUsed);

            Assert.Equal(PlayerExitStatus.PunishmentCancelled, status);
            Assert.Equal(FourLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Null(match.PendingPunishment);
            Assert.Equal(previousRoundNumber + OneRound, match.RoundNumber);
        }

        [Fact]
        public void ResumePunishment_AtTheLatestRepresentableStart_RejectsOneTickLaterAndAllowsRetry()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            Assert.Equal(PunishmentStatus.Suspended, match.SuspendPunishment(PlayerAId, _chooserLeavesUtc));
            PendingPunishment pending = match.PendingPunishment;
            DateTime maximumUtc = DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);
            DateTime latestStartUtc = maximumUtc - _remainingAtSuspension;
            Assert.Null(pending.DeadlineUtc);
            Assert.Equal(_remainingAtSuspension, pending.RemainingTime);

            PunishmentStatus rejected = match.ResumePunishment(PlayerAId, latestStartUtc.AddTicks(1),
                FailIfRandomIsUsed);

            Assert.Equal(PunishmentStatus.DeadlineOutOfRange, rejected);
            Assert.Same(pending, match.PendingPunishment);
            Assert.Null(pending.DeadlineUtc);
            Assert.Equal(_remainingAtSuspension, pending.RemainingTime);
            PunishmentStatus resumed = match.ResumePunishment(PlayerAId, latestStartUtc, FailIfRandomIsUsed);
            Assert.Equal(PunishmentStatus.Resumed, resumed);
            Assert.Equal(maximumUtc, pending.DeadlineUtc);
            Assert.Null(pending.RemainingTime);
        }

        [Fact]
        public void ResumePunishment_WithChooserPresent_KeepsExactRemainingTimeWithoutRandom()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            match.SuspendPunishment(PlayerAId, _chooserLeavesUtc);

            PunishmentStatus status = match.ResumePunishment(PlayerAId, _returnUtc, FailIfRandomIsUsed);

            Assert.Equal(PunishmentStatus.Resumed, status);
            Assert.Equal(_returnUtc + _remainingAtSuspension, match.PendingPunishment.DeadlineUtc);
            Assert.Null(match.PendingPunishment.RemainingTime);
            Assert.Equal(FourLives, GetPlayer(match, PlayerAId).Lives);
        }

        [Fact]
        public void ResumePunishment_WithChooserAbsentAndInvalidRandomIndex_RejectsWithoutChange()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            match.SuspendPunishment(PlayerAId, _chooserLeavesUtc);
            match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_chooserLeavesUtc), PickFirstCard);
            string matchBeforeResume = DescribeMatch(match);

            PunishmentStatus status = match.ResumePunishment(PlayerAId, _returnUtc, PickInvalidCard);

            Assert.Equal(PunishmentStatus.RandomIndexNotValid, status);
            Assert.Equal(matchBeforeResume, DescribeMatch(match));
            Assert.Equal(_remainingAtSuspension, match.PendingPunishment.RemainingTime);

            PunishmentStatus retryStatus = match.ResumePunishment(PlayerAId, _returnUtc, PickFirstCard);

            Assert.Equal(PunishmentStatus.CardRemoved, retryStatus);
            Assert.Equal(ThreeLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Null(match.PendingPunishment);
        }

        [Fact]
        public void RemovePlayer_ChooserLeavesWithInvalidRandomIndex_RejectsWithoutChange()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            string matchBeforeExit = DescribeMatch(match);
            PlayerExit exit = CreateVoluntaryExit(_chooserLeavesUtc);

            PlayerExitStatus status = match.RemovePlayer(PlayerBId, exit, PickInvalidCard);

            Assert.Equal(PlayerExitStatus.RandomIndexNotValid, status);
            Assert.Equal(matchBeforeExit, DescribeMatch(match));
            Assert.False(GetPlayer(match, PlayerBId).HasLeftMatch);

            PlayerExitStatus retryStatus = match.RemovePlayer(PlayerBId, exit, PickFirstCard);

            Assert.Equal(PlayerExitStatus.PunishmentResolvedAtRandom, retryStatus);
            Assert.True(GetPlayer(match, PlayerBId).HasLeftMatch);
            Assert.Equal(ThreeLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Null(match.PendingPunishment);
        }

        [Fact]
        public void RemoveSimultaneousPlayers_WithInvalidRandomIndex_RejectsAllExitsWithoutChange()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            string matchBeforeExit = DescribeMatch(match);
            Dictionary<int, PlayerExit> exits = new Dictionary<int, PlayerExit>
            {
                { PlayerBId, CreateVoluntaryExit(_chooserLeavesUtc) },
                { PlayerCId, CreateVoluntaryExit(_chooserLeavesUtc) }
            };

            PlayerExitStatus status = match.RemoveSimultaneousPlayers(exits, PickInvalidCard);

            Assert.Equal(PlayerExitStatus.RandomIndexNotValid, status);
            Assert.Equal(matchBeforeExit, DescribeMatch(match));
            Assert.False(GetPlayer(match, PlayerBId).HasLeftMatch);
            Assert.False(GetPlayer(match, PlayerCId).HasLeftMatch);

            PlayerExitStatus retryStatus = match.RemoveSimultaneousPlayers(exits, PickFirstCard);

            Assert.Equal(PlayerExitStatus.PunishmentResolvedAtRandom, retryStatus);
            Assert.True(GetPlayer(match, PlayerBId).HasLeftMatch);
            Assert.True(GetPlayer(match, PlayerCId).HasLeftMatch);
            Assert.Equal(ThreeLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Null(match.PendingPunishment);
        }

        [Fact]
        public void ResumePunishment_WithNullRandom_RejectsWithoutChange()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            match.SuspendPunishment(PlayerAId, _chooserLeavesUtc);
            string matchBeforeResume = DescribeMatch(match);

            PunishmentStatus status = match.ResumePunishment(PlayerAId, _returnUtc, null);

            Assert.Equal(PunishmentStatus.MissingRandomSelector, status);
            Assert.Equal(matchBeforeResume, DescribeMatch(match));
        }

        [Fact]
        public void RemovePlayer_WithNullRandomDuringPunishment_RejectsWithoutChange()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            string matchBeforeExit = DescribeMatch(match);

            PlayerExitStatus status = match.RemovePlayer(
                PlayerBId, CreateVoluntaryExit(_chooserLeavesUtc), null);

            Assert.Equal(PlayerExitStatus.MissingRandomSelector, status);
            Assert.Equal(matchBeforeExit, DescribeMatch(match));
        }

        [Fact]
        public void SuspendAndResumePunishment_OnOwnCat_ResumesWithRemainingTimeWithoutRandom()
        {
            MatchState match = CreateMatchWithOwnPunishment();
            PunishmentStatus suspendStatus = match.SuspendPunishment(PlayerAId, _chooserLeavesUtc);

            PunishmentStatus resumeStatus = match.ResumePunishment(PlayerAId, _returnUtc, FailIfRandomIsUsed);

            Assert.Equal(PunishmentStatus.Suspended, suspendStatus);
            Assert.Equal(PunishmentStatus.Resumed, resumeStatus);
            Assert.Equal(_returnUtc + _remainingAtSuspension, match.PendingPunishment.DeadlineUtc);
        }

        [Fact]
        public void RemovePlayer_OnOwnCat_CancelsBecausePunishedConditionPrevails()
        {
            MatchState match = CreateMatchWithOwnPunishment();
            int previousRoundNumber = match.RoundNumber;

            PlayerExitStatus status = match.RemovePlayer(PlayerAId, CreateVoluntaryExit(_chooserLeavesUtc),
                FailIfRandomIsUsed);

            Assert.Equal(PlayerExitStatus.PunishmentCancelled, status);
            Assert.Equal(FourLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Equal(previousRoundNumber + OneRound, match.RoundNumber);
        }

        [Fact]
        public void RemovePlayer_ThirdPlayerLeavesActivePunishment_RecordsExitOnly()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            int previousRoundNumber = match.RoundNumber;
            DateTime? deadlineUtc = match.PendingPunishment.DeadlineUtc;

            PlayerExitStatus status = match.RemovePlayer(PlayerCId, CreateVoluntaryExit(_chooserLeavesUtc),
                FailIfRandomIsUsed);

            Assert.Equal(PlayerExitStatus.ExitRecorded, status);
            Assert.Equal(deadlineUtc, match.PendingPunishment.DeadlineUtc);
            Assert.Equal(RoundPhase.PunishmentPending, match.Phase);
            Assert.Equal(previousRoundNumber, match.RoundNumber);
            Assert.Equal(PunishmentStatus.CardRemoved,
                match.ChoosePunishmentCard(PlayerBId, FirstCardIndex, _chooserLeavesUtc));
        }

        [Fact]
        public void RemovePlayer_ThirdPlayerLeavesSuspendedPunishment_RecordsExitOnly()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            int previousRoundNumber = match.RoundNumber;
            match.SuspendPunishment(PlayerAId, _chooserLeavesUtc);

            PlayerExitStatus status = match.RemovePlayer(PlayerCId, CreateVoluntaryExit(_chooserLeavesUtc),
                FailIfRandomIsUsed);

            Assert.Equal(PlayerExitStatus.ExitRecorded, status);
            Assert.Equal(_remainingAtSuspension, match.PendingPunishment.RemainingTime);
            Assert.Equal(previousRoundNumber, match.RoundNumber);
        }

        [Theory]
        [InlineData(PlayerAId, PlayerBId)]
        [InlineData(PlayerBId, PlayerAId)]
        public void RemovePlayer_LeaveDuringPunishmentLeavesOnePlayer_FinishesWithCleanState(int leavingPlayerId,
            int winnerId)
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            LeaveNow(match, PlayerCId);
            FailOnCatOfB(match);
            int previousRoundNumber = match.RoundNumber;

            PlayerExitStatus status = match.RemovePlayer(leavingPlayerId, CreateVoluntaryExit(_chooserLeavesUtc),
                FailIfRandomIsUsed);

            Assert.Equal(PlayerExitStatus.MatchFinished, status);
            Assert.Equal(RoundPhase.MatchFinished, match.Phase);
            Assert.Equal(winnerId, match.Winner.PlayerId);
            Assert.Null(match.PendingPunishment);
            Assert.Equal(NoBet, match.CurrentBet);
            Assert.Null(match.BetLeader);
            Assert.Equal(FourLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Equal(previousRoundNumber, match.RoundNumber);
        }

        [Fact]
        public void RemovePlayer_SameChooserLeavesTwice_ReturnsPlayerAlreadyLeftWithoutChange()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_chooserLeavesUtc), PickFirstCard);
            string matchAfterExit = DescribeMatch(match);

            PlayerExitStatus status = match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_returnUtc),
                FailIfRandomIsUsed);

            Assert.Equal(PlayerExitStatus.PlayerAlreadyLeft, status);
            Assert.Equal(matchAfterExit, DescribeMatch(match));
        }

        [Fact]
        public void PunishmentActions_AfterCancellation_ReturnExistingStatusesWithoutChange()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            match.RemovePlayer(PlayerAId, CreateVoluntaryExit(_chooserLeavesUtc), FailIfRandomIsUsed);
            string matchAfterExit = DescribeMatch(match);

            PunishmentStatus resumeByPunishedStatus =
                match.ResumePunishment(PlayerAId, _returnUtc, FailIfRandomIsUsed);
            PunishmentStatus resumeStatus = match.ResumePunishment(PlayerCId, _returnUtc, FailIfRandomIsUsed);
            PunishmentStatus chooseStatus = match.ChoosePunishmentCard(PlayerBId, FirstCardIndex, _returnUtc);
            PunishmentStatus expireStatus = match.ExpirePunishment(_returnUtc, FailIfRandomIsUsed);
            PlayerExitStatus repeatedExitStatus = match.RemovePlayer(PlayerAId, CreateVoluntaryExit(_returnUtc),
                FailIfRandomIsUsed);

            Assert.Equal(PlayerExitStatus.PlayerAlreadyLeft, repeatedExitStatus);
            Assert.Equal(PunishmentStatus.PlayerNotInMatch, resumeByPunishedStatus);
            Assert.Equal(PunishmentStatus.NoPunishmentPending, resumeStatus);
            Assert.Equal(PunishmentStatus.NoPunishmentPending, chooseStatus);
            Assert.Equal(PunishmentStatus.NoPunishmentPending, expireStatus);
            Assert.Equal(matchAfterExit, DescribeMatch(match));
        }

        [Fact]
        public void PunishmentActions_AfterRandomResolution_ReturnExistingStatusesWithoutChange()
        {
            MatchState match = CreateMatchWithBlindPunishment(PlayerAId, PlayerBId, PlayerCId);
            match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_chooserLeavesUtc), PickFirstCard);
            string matchAfterExit = DescribeMatch(match);

            PunishmentStatus resumeStatus = match.ResumePunishment(PlayerAId, _returnUtc, FailIfRandomIsUsed);
            PunishmentStatus chooseStatus = match.ChoosePunishmentCard(PlayerAId, FirstCardIndex, _returnUtc);
            PunishmentStatus expireStatus = match.ExpirePunishment(_returnUtc, FailIfRandomIsUsed);
            PlayerExitStatus repeatedExitStatus = match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_returnUtc),
                FailIfRandomIsUsed);

            Assert.Equal(PunishmentStatus.NoPunishmentPending, expireStatus);
            Assert.Equal(PlayerExitStatus.PlayerAlreadyLeft, repeatedExitStatus);
            Assert.Equal(PunishmentStatus.NoPunishmentPending, resumeStatus);
            Assert.Equal(PunishmentStatus.NoPunishmentPending, chooseStatus);
            Assert.Equal(matchAfterExit, DescribeMatch(match));
        }

        private static int FailIfRandomIsUsed(int cardCount)
        {
            throw new InvalidOperationException("No se debía usar el azar.");
        }

        private static int PickInvalidCard(int cardCount)
        {
            return cardCount;
        }

        private static int PickFirstCard(int cardCount)
        {
            return FirstCardIndex;
        }

        private static void FailOnCatOfB(MatchState match)
        {
            match.PlaceCard(PlayerAId, SafeCard);
            match.PlaceCard(PlayerBId, FatalCatCard);
            PlaceSafeCardsUntilTurnOf(match, PlayerAId);
            OpenAndConcede(match, TwoCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _startUtc);
            match.RevealCard(PlayerAId, PlayerBId, _startUtc);
        }

        private static MatchState CreateMatchWithBlindPunishment(params int[] playerIdsInOrder)
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, playerIdsInOrder);
            FailOnCatOfB(match);

            return match;
        }

        private static MatchState CreateMatchWithOwnPunishment()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            BetOneOnOwnTopCard(match, PlayerAId, FatalCatCard);

            return match;
        }

        private static string DescribeMatch(MatchState match)
        {
            string players = string.Join(";", match.Players.Select(player =>
                $"{player.PlayerId}:{string.Join(",", player.HandCards)}|{string.Join(",", player.PileCards)}"
                + $"|{player.SuccessfulChallengeCount}|{player.HasLeftMatch}"));
            string round = $"{match.RoundNumber}#{match.Phase}#{match.CurrentBet}#{match.Winner?.PlayerId}"
                + $"#{match.PendingPunishment?.DeadlineUtc}#{match.PendingPunishment?.RemainingTime}";
            string details = $"{match.PlayerInTurn.PlayerId}#{match.BetLeader?.PlayerId}"
                + $"#{match.LastPunishment?.PunishedPlayerId}#{match.LastPunishment?.RemovedCard}"
                + $"#{match.Resolution?.CountedCardCount}#{match.Resolution?.LastRevealedPlayerId}";

            return $"{players}#{round}#{details}";
        }

        private static MatchState CreateMatch(int cardsPerPlayerCount, params int[] playerIdsInOrder)
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                cardsPerPlayerCount,
                out MatchModeRules modeRules));
            Assert.True(MatchState.TryCreate(modeRules, playerIdsInOrder, out MatchState match));

            return match;
        }

        private static MatchPlayer GetPlayer(MatchState match, int playerId)
        {
            return match.Players.First(player => player.PlayerId == playerId);
        }

        private static void OpenAndConcede(MatchState match, int betValue)
        {
            match.OpenBet(match.PlayerInTurn.PlayerId, betValue);
            int maximumWithdrawals = match.Players.Count;

            for (int withdrawal = 0; withdrawal < maximumWithdrawals && match.Phase == RoundPhase.Betting;
                withdrawal++)
            {
                int blockingPlayerId = match.PlayerInTurn.PlayerId;
                BetActionStatus status = match.WithdrawFromBet(blockingPlayerId);
                Assert.True(status == BetActionStatus.Accepted,
                    $"El jugador {blockingPlayerId} no pudo retirarse en la ronda {match.RoundNumber}: {status}.");
            }

            Assert.True(match.Phase != RoundPhase.Betting,
                $"La apuesta no se cerró en la ronda {match.RoundNumber}; turno de {match.PlayerInTurn.PlayerId}.");
        }

        private static void PlaceSafeCardsUntilTurnOf(MatchState match, int playerId)
        {
            int maximumPlacements = match.Players.Count;

            for (int placement = 0; placement < maximumPlacements && match.PlayerInTurn.PlayerId != playerId;
                placement++)
            {
                int blockingPlayerId = match.PlayerInTurn.PlayerId;
                CardPlacementStatus status = match.PlaceCard(blockingPlayerId, SafeCard);
                Assert.True(status == CardPlacementStatus.Placed,
                    $"El jugador {blockingPlayerId} no pudo colocar en la ronda {match.RoundNumber}: {status}.");
            }

            Assert.True(match.PlayerInTurn.PlayerId == playerId,
                $"El turno quedó en {match.PlayerInTurn.PlayerId} en la ronda {match.RoundNumber}, no en {playerId}.");
        }

        private static void BetOneOnOwnTopCard(MatchState match, int playerId, CardKind card)
        {
            PlaceSafeCardsUntilTurnOf(match, playerId);
            match.PlaceCard(playerId, card);
            PlaceSafeCardsUntilTurnOf(match, playerId);
            OpenAndConcede(match, OneCardBet);
            match.RevealCard(playerId, playerId, GetRoundTime(match));
        }

        private static DateTime GetRoundTime(MatchState match)
        {
            return _startUtc.AddMinutes(match.RoundNumber - FirstRoundNumber);
        }

        private static void WinChallenge(MatchState match, int playerId)
        {
            BetOneOnOwnTopCard(match, playerId, SafeCard);
        }

        private static void WinChallenges(MatchState match, int playerId, int challengeCount)
        {
            for (int attempt = 0; attempt < challengeCount
                && GetPlayer(match, playerId).SuccessfulChallengeCount < challengeCount; attempt++)
            {
                WinChallenge(match, playerId);
            }

            Assert.True(GetPlayer(match, playerId).SuccessfulChallengeCount >= challengeCount,
                $"El jugador {playerId} no llegó a {challengeCount} retos en la ronda {match.RoundNumber}.");
        }

        private static PlayerExitStatus LeaveNow(MatchState match, int playerId)
        {
            return match.RemovePlayer(playerId, CreateVoluntaryExit(_startUtc), PickFirstCard);
        }

        private static PlayerExit CreateVoluntaryExit(DateTime atUtc)
        {
            Assert.True(PlayerExit.TryCreateVoluntary(atUtc, out PlayerExit exit));
            return exit;
        }

        private static PlayerExit CreateDisconnectionExit(DateTime startedAtUtc, DateTime effectiveAtUtc)
        {
            Assert.True(PlayerExit.TryCreateDisconnection(startedAtUtc, effectiveAtUtc, out PlayerExit exit));
            return exit;
        }
    }
}