using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    public class FinalStandingsExitTests
    {
        private const int FourCardsPerPlayer = 4;
        private const int SixCardsPerPlayer = 6;
        private const int EightCardsPerPlayer = 8;
        private const int PlayerAId = 1;
        private const int PlayerBId = 2;
        private const int PlayerCId = 3;
        private const int PlayerDId = 4;
        private const int PlayerEId = 5;
        private const int OneCardBet = 1;
        private const int TwoCardBet = 2;
        private const int ThreeCardBet = 3;
        private const int FirstCardIndex = 0;
        private const int FirstPosition = 1;
        private const int NoChallenges = 0;
        private const int OneChallenge = 1;
        private const int NoPlayerId = 0;
        private const int GraceSeconds = 15;
        private const int FirstDisconnectionSeconds = 60;
        private const int SecondDisconnectionSeconds = 120;
        private const int LastExitSeconds = 300;
        private const int StaggeredLossSeconds = 4;
        private const CardKind SafeCard = CardKind.Safe;
        private const CardKind FatalCatCard = CardKind.FatalCat;

        private static readonly DateTime _startUtc = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime _firstDisconnectionUtc = _startUtc.AddSeconds(FirstDisconnectionSeconds);
        private static readonly DateTime _firstGraceEndUtc = _firstDisconnectionUtc.AddSeconds(GraceSeconds);
        private static readonly DateTime _secondDisconnectionUtc = _startUtc.AddSeconds(SecondDisconnectionSeconds);
        private static readonly int[] _noGuests = new int[0];

        [Theory]
        [InlineData(false, 3)]
        [InlineData(true, 0)]
        public void CalculateFromMatch_WithCollectiveAbandonment_PreservesEliminatedPlayers(bool isGuest,
            int expectedFirstPoints)
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            EliminateOnOwnCat(match, PlayerCId);
            EliminateOnOwnCat(match, PlayerDId);
            Dictionary<int, PlayerExit> exits = new Dictionary<int, PlayerExit>
            {
                [PlayerBId] = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc),
                [PlayerAId] = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc)
            };

            PlayerExitStatus status = match.RemoveSimultaneousPlayers(exits, PickFirstCard);
            int[] guestPlayerIds = _noGuests;

            if (isGuest)
            {
                guestPlayerIds = new[] { PlayerDId };
            }

            FinalStandings result = FinalStandings.CalculateFromMatch(match, guestPlayerIds);

            Assert.Equal(PlayerExitStatus.MatchFinished, status);
            Assert.True(match.HasEndedByCollectiveAbandonment);
            Assert.False(match.WasCancelledByDisconnections);
            Assert.Null(match.Winner);
            AssertStandings(result, new[] { PlayerDId, PlayerCId, PlayerAId, PlayerBId },
                new[] { expectedFirstPoints, 2, 0, 0 });
        }

        [Fact]
        public void CalculateFromMatch_WhenAllPlayersAbandon_ReturnsZeroPoints()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            Dictionary<int, PlayerExit> exits = new[] { PlayerCId, PlayerBId, PlayerAId }.ToDictionary(id => id,
                id => CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc));

            match.RemoveSimultaneousPlayers(exits, PickFirstCard);

            AssertStandings(FinalStandings.CalculateFromMatch(match, _noGuests),
                new[] { PlayerAId, PlayerBId, PlayerCId }, new[] { 0, 0, 0 });
        }

        [Theory]
        [InlineData(NoPlayerId)]
        [InlineData(PlayerAId)]
        [InlineData(PlayerBId)]
        public void RemoveSimultaneousPlayers_WithOneSurvivor_DecidesByCompetitiveProgress(int leaderId)
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            if (leaderId != NoPlayerId)
            {
                WinChallenge(match, leaderId);
            }

            Dictionary<int, PlayerExit> exits = new[] { PlayerCId, PlayerBId }.ToDictionary(id => id,
                id => CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc));

            PlayerExitStatus status = match.RemoveSimultaneousPlayers(exits, PickFirstCard);

            Assert.Equal(PlayerExitStatus.MatchFinished, status);
            Assert.Equal(leaderId, match.Winner?.PlayerId ?? NoPlayerId);
            Assert.Equal(leaderId == NoPlayerId, match.WasCancelledByDisconnections);
            Assert.False(match.HasEndedByCollectiveAbandonment);
        }

        [Fact]
        public void CalculateFromMatch_ScenarioF03LeaderDisconnectsBeforeSecondPlayer_RanksLeaderSurvivorAndLeaver()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);
            DisconnectDefinitively(match, PlayerAId, _firstDisconnectionUtc);

            PlayerExitStatus status = DisconnectDefinitively(match, PlayerBId, _secondDisconnectionUtc);
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(PlayerExitStatus.MatchFinished, status);
            Assert.Equal(PlayerAId, match.Winner.PlayerId);
            Assert.True(match.Winner.HasLeftMatch);
            Assert.Equal(PlayerExitCause.Disconnection, match.Winner.Exit.Cause);
            Assert.Equal(OneChallenge, match.Winner.SuccessfulChallengeCount);
            Assert.False(match.WasCancelledByDisconnections);
            Assert.False(match.HasEndedByCollectiveAbandonment);
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerCId, PlayerBId }, new[] { 3, 1, 0 });
        }

        [Theory]
        [InlineData(PlayerBId, PlayerAId, PlayerCId)]
        [InlineData(PlayerAId, PlayerCId, PlayerBId)]
        [InlineData(PlayerCId, PlayerAId, PlayerBId)]
        [InlineData(PlayerBId, PlayerCId, PlayerCId)]
        [InlineData(PlayerCId, PlayerBId, PlayerBId)]
        public void RemovePlayer_WithUniqueLeaderInAnyDisconnectionOrder_DeclaresLeaderWinner(int firstLeavingId,
            int secondLeavingId, int expectedSecondId)
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);
            DisconnectDefinitively(match, firstLeavingId, _firstDisconnectionUtc);

            PlayerExitStatus status = DisconnectDefinitively(match, secondLeavingId, _secondDisconnectionUtc);
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(PlayerExitStatus.MatchFinished, status);
            Assert.Equal(PlayerAId, match.Winner.PlayerId);
            Assert.Equal(FinalStandingsStatus.Calculated, finalStandings.Status);
            int expectedThirdId = new[] { PlayerBId, PlayerCId }.Single(id => id != expectedSecondId);
            Assert.Equal(new[] { PlayerAId, expectedSecondId, expectedThirdId },
                finalStandings.Standings.Select(standing => standing.PlayerId));
            Assert.Equal(match.Winner.PlayerId, finalStandings.Standings.First().PlayerId);
        }

        [Fact]
        public void CalculateFromMatch_DisconnectedLeaderWithEliminatedPlayer_KeepsExistingSecondaryCriteria()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            EliminateOnOwnCat(match, PlayerDId);
            WinChallenge(match, PlayerAId);
            DisconnectDefinitively(match, PlayerAId, _firstDisconnectionUtc);

            DisconnectDefinitively(match, PlayerBId, _secondDisconnectionUtc);
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(PlayerAId, match.Winner.PlayerId);
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerCId, PlayerDId, PlayerBId },
                new[] { 4, 2, 1, 0 });
        }

        [Fact]
        public void CalculateFromMatch_DisconnectedGuestLeader_WinsWithoutPoints()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);
            DisconnectDefinitively(match, PlayerAId, _firstDisconnectionUtc);
            DisconnectDefinitively(match, PlayerBId, _secondDisconnectionUtc);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, new[] { PlayerAId });

            Assert.Equal(PlayerAId, match.Winner.PlayerId);
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerCId, PlayerBId }, new[] { 0, 1, 0 });
        }

        [Theory]
        [InlineData(PlayerBId)]
        [InlineData(PlayerCId)]
        public void RemovePlayer_WhenTopProgressIsTiedAfterDisconnections_CancelsWithoutWinner(int secondLeaderId)
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);
            WinChallenge(match, secondLeaderId);
            DisconnectDefinitively(match, PlayerAId, _firstDisconnectionUtc);

            PlayerExitStatus status = DisconnectDefinitively(match, PlayerBId, _secondDisconnectionUtc);

            AssertCancelledByDisconnections(match, status);
        }

        [Fact]
        public void RemovePlayer_WhenNoContenderHasProgressAfterDisconnections_CancelsWithoutWinner()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            DisconnectDefinitively(match, PlayerAId, _firstDisconnectionUtc);

            PlayerExitStatus status = DisconnectDefinitively(match, PlayerBId, _secondDisconnectionUtc);

            AssertCancelledByDisconnections(match, status);
        }

        [Fact]
        public void RemovePlayer_DisconnectionWithTiedLeadersAndPlayersRemaining_ContinuesTheMatch()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);
            WinChallenge(match, PlayerBId);

            PlayerExitStatus status = DisconnectDefinitively(match, PlayerCId, _firstDisconnectionUtc);

            Assert.Equal(PlayerExitStatus.RoundRestarted, status);
            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
            Assert.Null(match.Winner);
            Assert.False(match.WasCancelledByDisconnections);
            Assert.Equal(FinalStandingsStatus.MatchNotFinished,
                FinalStandings.CalculateFromMatch(match, _noGuests).Status);
        }

        [Fact]
        public void RemovePlayer_AfterNormalVictory_KeepsWinnerAndStandings()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);
            DisconnectDefinitively(match, PlayerBId, _firstDisconnectionUtc);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            PlayerExitStatus status = DisconnectDefinitively(match, PlayerCId, _secondDisconnectionUtc);
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(PlayerExitStatus.MatchAlreadyFinished, status);
            Assert.Equal(PlayerAId, match.Winner.PlayerId);
            Assert.False(GetPlayer(match, PlayerCId).HasLeftMatch);
            Assert.False(match.WasCancelledByDisconnections);
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerCId, PlayerBId }, new[] { 3, 1, 0 });
        }

        [Theory]
        [InlineData(PlayerExitCause.Voluntary, true)]
        [InlineData(PlayerExitCause.VotedOut, true)]
        [InlineData(PlayerExitCause.Sanctioned, true)]
        [InlineData(PlayerExitCause.Voluntary, false)]
        [InlineData(PlayerExitCause.VotedOut, false)]
        [InlineData(PlayerExitCause.Sanctioned, false)]
        public void RemovePlayer_WhenLeaderLeftByRestrictedCause_ExcludesHimFromVictory(PlayerExitCause cause,
            bool hasSurvivorProgress)
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);
            if (hasSurvivorProgress)
            {
                WinChallenge(match, PlayerCId);
            }

            match.RemovePlayer(PlayerAId, CreateRestrictedExit(cause, _firstDisconnectionUtc), PickFirstCard);
            PlayerExitStatus status = DisconnectDefinitively(match, PlayerBId, _secondDisconnectionUtc);

            Assert.Equal(PlayerExitStatus.MatchFinished, status);
            Assert.Equal(cause, GetPlayer(match, PlayerAId).Exit.Cause);
            Assert.Equal(hasSurvivorProgress, match.Winner != null && match.Winner.PlayerId == PlayerCId);
            Assert.Equal(!hasSurvivorProgress, match.WasCancelledByDisconnections);
            if (hasSurvivorProgress)
            {
                AssertStandings(FinalStandings.CalculateFromMatch(match, _noGuests),
                    new[] { PlayerCId, PlayerBId, PlayerAId }, new[] { 3, 0, 0 });
            }
        }

        [Fact]
        public void RemovePlayer_WhenEliminationEndsMatchAfterLeaderDisconnection_KeepsLastPlayerVictory()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);
            DisconnectDefinitively(match, PlayerAId, _firstDisconnectionUtc);

            EliminateOnOwnCat(match, PlayerBId);
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(RoundPhase.MatchFinished, match.Phase);
            Assert.Equal(PlayerCId, match.Winner.PlayerId);
            Assert.False(match.WasCancelledByDisconnections);
            AssertStandings(finalStandings, new[] { PlayerCId, PlayerBId, PlayerAId }, new[] { 3, 1, 0 });
        }


        [Fact]
        public void CalculateFromMatch_ScenarioE61AfterBetLeaderLeft_PutsHimLastWithZero()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            match.PlaceCard(PlayerAId, SafeCard);
            PlaceSafeCardsUntilTurnOf(match, PlayerAId);
            match.OpenBet(PlayerAId, TwoCardBet);
            match.RaiseBet(PlayerBId, ThreeCardBet);
            match.WithdrawFromBet(PlayerCId);
            match.WithdrawFromBet(PlayerDId);
            match.WithdrawFromBet(PlayerAId);
            LeaveNow(match, PlayerBId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerCId, PlayerDId, PlayerBId }, new[] { 3, 1, 0, 0 });
        }

        [Fact]
        public void CalculateFromMatch_ScenarioE63AfterFirstPlayerLeft_PutsHimFourthWithZero()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            match.PlaceCard(PlayerAId, SafeCard);
            PlaceSafeCardsUntilTurnOf(match, PlayerAId);
            LeaveNow(match, PlayerAId);
            WinChallenges(match, PlayerBId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            AssertStandings(finalStandings, new[] { PlayerBId, PlayerCId, PlayerDId, PlayerAId }, new[] { 3, 1, 0, 0 });
        }

        [Fact]
        public void CalculateFromMatch_ScenarioE64AfterTwoLeaves_Pays4And0And0()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_startUtc), PickFirstCard);
            match.PlaceCard(PlayerAId, SafeCard);
            match.RemovePlayer(PlayerCId, CreateVoluntaryExit(_firstDisconnectionUtc), PickFirstCard);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerCId, PlayerBId }, new[] { 4, 0, 0 });
        }

        [Fact]
        public void CalculateFromMatch_ScenarioE55WithTwoExits_RanksLaterExitHigher()
        {
            PlayerExit exitOfD = CreateVoluntaryExit(_startUtc);
            PlayerExit exitOfE = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc);

            FinalStandings finalStandings = FinishAfterExitsOfDAndE(exitOfD, exitOfE);

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerEId, PlayerDId },
                new[] { 3, 1, 0, 0, 0 });
        }

        [Fact]
        public void CalculateFromMatch_ScenarioE55bSimultaneousDisconnections_RanksByTurnOrder()
        {
            PlayerExit exitOfD = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc);
            PlayerExit exitOfE = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc);

            FinalStandings finalStandings = FinishAfterExitsOfDAndE(exitOfD, exitOfE);

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId },
                new[] { 3, 1, 0, 0, 0 });
        }

        [Fact]
        public void CalculateFromMatch_ScenarioE55bDisconnectionsAtDifferentTimes_RanksLaterExitHigher()
        {
            PlayerExit exitOfD = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc);
            PlayerExit exitOfE = CreateDisconnectionExit(_secondDisconnectionUtc,
                _secondDisconnectionUtc.AddSeconds(GraceSeconds));

            FinalStandings finalStandings = FinishAfterExitsOfDAndE(exitOfD, exitOfE);

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerEId, PlayerDId },
                new[] { 3, 1, 0, 0, 0 });
        }

        [Fact]
        public void CalculateFromMatch_ScenarioE55bVoluntaryExitAtGraceEnd_RanksAboveDisconnection()
        {
            PlayerExit exitOfD = CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc);
            PlayerExit exitOfE = CreateVoluntaryExit(_firstGraceEndUtc);

            FinalStandings finalStandings = FinishAfterExitsOfDAndE(exitOfD, exitOfE);

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerEId, PlayerDId },
                new[] { 3, 1, 0, 0, 0 });
        }

        [Fact]
        public void CalculateFromMatch_ScenarioE55cEliminatedPlayerLeft_KeepsPositionAndPoints()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            EliminateOnOwnCat(match, PlayerCId);
            LeaveNow(match, PlayerCId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerDId, PlayerCId }, new[] { 5, 3, 2, 1 });
        }

        [Fact]
        public void CalculateFromMatch_ScenarioE56WithOneCountedPlayer_Pays5WithMinimumBase()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_startUtc), PickFirstCard);
            match.RemovePlayer(
                PlayerCId, CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc), PickFirstCard);
            match.RemovePlayer(
                PlayerDId, CreateVoluntaryExit(_startUtc.AddSeconds(LastExitSeconds)), PickFirstCard);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(PlayerAId, match.Winner.PlayerId);
            Assert.Equal(NoChallenges, match.Winner.SuccessfulChallengeCount);
            AssertStandings(finalStandings, new[] { PlayerAId, PlayerDId, PlayerCId, PlayerBId }, new[] { 5, 0, 0, 0 });
        }

        [Fact]
        public void CalculateFromMatch_DomainScenario8WithOneLeaver_Pays5And3And2And1And0()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId);
            WinChallenge(match, PlayerAId);
            LeaveNow(match, PlayerEId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId },
                new[] { 5, 3, 2, 1, 0 });
        }

        [Fact]
        public void CalculateFromMatch_GuestWhoLeft_IsNotCountedForBase()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId);
            LeaveNow(match, PlayerBId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, new[] { PlayerBId });

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerCId, PlayerDId, PlayerEId, PlayerBId },
                new[] { 4, 2, 1, 0, 0 });
        }

        [Fact]
        public void CalculateFromMatch_GuestWhoStays_IsCountedForBase()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId);
            LeaveNow(match, PlayerEId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, new[] { PlayerCId });

            AssertStandings(finalStandings, new[] { PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId },
                new[] { 4, 2, 0, 0, 0 });
        }

        [Fact]
        public void CancelByCollectiveDisconnection_WithAUniqueLeader_CancelsWithoutWinner()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);
            Dictionary<int, PlayerExit> exits = CreateStaggeredDisconnections(PlayerAId, PlayerBId, PlayerCId);

            PlayerExitStatus status = match.CancelByCollectiveDisconnection(exits);

            AssertCancelledByDisconnections(match, status);
            Assert.Equal(OneChallenge, GetPlayer(match, PlayerAId).SuccessfulChallengeCount);
            Assert.Equal(new[] { PlayerAId, PlayerBId, PlayerCId }, match.Players.Select(player => player.PlayerId));
            Assert.All(match.Players, player => Assert.Same(exits[player.PlayerId], player.Exit));
        }

        [Fact]
        public void CancelByCollectiveDisconnection_WithOneRecoveredPlayer_KeepsThatPlayerWithoutVictory()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);
            Dictionary<int, PlayerExit> exits = CreateStaggeredDisconnections(PlayerBId, PlayerCId);

            PlayerExitStatus status = match.CancelByCollectiveDisconnection(exits);

            AssertCancelledByDisconnections(match, status);
            Assert.False(GetPlayer(match, PlayerAId).HasLeftMatch);
            Assert.True(GetPlayer(match, PlayerBId).HasLeftMatch);
            Assert.True(GetPlayer(match, PlayerCId).HasLeftMatch);
        }

        [Fact]
        public void CancelByCollectiveDisconnection_WithPendingPunishment_DiscardsThePunishment()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            BetOneOnOwnTopCard(match, PlayerAId, FatalCatCard);
            Assert.NotNull(match.PendingPunishment);

            PlayerExitStatus status = match.CancelByCollectiveDisconnection(
                CreateStaggeredDisconnections(PlayerAId, PlayerBId, PlayerCId));

            AssertCancelledByDisconnections(match, status);
            Assert.Null(match.PendingPunishment);
        }

        [Theory]
        [InlineData(PlayerExitCause.Voluntary)]
        [InlineData(PlayerExitCause.VotedOut)]
        [InlineData(PlayerExitCause.Sanctioned)]
        public void CancelByCollectiveDisconnection_WithALastExitOfAnotherCause_KeepsTheCauseWithoutWinner(
            PlayerExitCause cause)
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);
            Dictionary<int, PlayerExit> exits = new Dictionary<int, PlayerExit>
            {
                [PlayerCId] = CreateRestrictedExit(cause, _secondDisconnectionUtc)
            };

            PlayerExitStatus status = match.CancelByCollectiveDisconnection(exits);

            AssertCancelledByDisconnections(match, status);
            Assert.Equal(cause, GetPlayer(match, PlayerCId).Exit.Cause);
            Assert.False(GetPlayer(match, PlayerAId).HasLeftMatch);
            Assert.False(GetPlayer(match, PlayerBId).HasLeftMatch);
        }

        [Fact]
        public void CancelAfterCollectiveRecoveryFailure_DiscardsPunishmentWithoutAssigningExits()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            BetOneOnOwnTopCard(match, PlayerAId, FatalCatCard);
            Assert.NotNull(match.PendingPunishment);

            PlayerExitStatus status = match.CancelAfterCollectiveRecoveryFailure();

            AssertCancelledByDisconnections(match, status);
            Assert.Null(match.PendingPunishment);
            Assert.Equal(new[] { PlayerAId, PlayerBId, PlayerCId }, match.Players.Select(player => player.PlayerId));
            Assert.All(match.Players, player => Assert.Null(player.Exit));
        }

        [Fact]
        public void CancelAfterCollectiveRecoveryFailure_AfterVictory_PreservesWinnerAndRealExit()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            WinChallenge(match, PlayerAId);
            DisconnectDefinitively(match, PlayerBId, _firstDisconnectionUtc);
            PlayerExit originalExit = GetPlayer(match, PlayerBId).Exit;
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);

            PlayerExitStatus status = match.CancelAfterCollectiveRecoveryFailure();

            Assert.Equal(PlayerExitStatus.MatchAlreadyFinished, status);
            Assert.Equal(PlayerAId, match.Winner.PlayerId);
            Assert.Same(originalExit, GetPlayer(match, PlayerBId).Exit);
            Assert.False(match.WasCancelledByDisconnections);
        }

        [Fact]
        public void CancelByCollectiveDisconnection_WithoutExits_RejectsWithoutChanges()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);

            PlayerExitStatus nullStatus = match.CancelByCollectiveDisconnection(null);
            PlayerExitStatus emptyStatus = match.CancelByCollectiveDisconnection(new Dictionary<int, PlayerExit>());

            AssertUnchangedAfterRejectedCancellation(match, nullStatus, PlayerExitStatus.InvalidExit);
            AssertUnchangedAfterRejectedCancellation(match, emptyStatus, PlayerExitStatus.InvalidExit);
        }

        [Fact]
        public void CancelByCollectiveDisconnection_WithANullExit_RejectsWithoutChanges()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            Dictionary<int, PlayerExit> exits = CreateStaggeredDisconnections(PlayerAId, PlayerBId);
            exits[PlayerCId] = null;

            PlayerExitStatus status = match.CancelByCollectiveDisconnection(exits);

            AssertUnchangedAfterRejectedCancellation(match, status, PlayerExitStatus.InvalidExit);
        }

        [Fact]
        public void CancelByCollectiveDisconnection_WithAnUnknownPlayer_RejectsWithoutChanges()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);

            PlayerExitStatus status = match.CancelByCollectiveDisconnection(
                CreateStaggeredDisconnections(PlayerAId, PlayerDId));

            AssertUnchangedAfterRejectedCancellation(match, status, PlayerExitStatus.PlayerNotInMatch);
        }

        [Fact]
        public void CancelByCollectiveDisconnection_AfterTheMatchFinished_KeepsTheFormerResult()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            Dictionary<int, PlayerExit> exits = new[] { PlayerCId, PlayerBId, PlayerAId }.ToDictionary(
                playerId => playerId, playerId => CreateDisconnectionExit(_firstDisconnectionUtc, _firstGraceEndUtc));
            match.RemoveSimultaneousPlayers(exits, PickFirstCard);

            PlayerExitStatus status = match.CancelByCollectiveDisconnection(exits);

            Assert.Equal(PlayerExitStatus.MatchAlreadyFinished, status);
            Assert.False(match.WasCancelledByDisconnections);
            Assert.True(match.HasEndedByCollectiveAbandonment);
        }

        private static Dictionary<int, PlayerExit> CreateStaggeredDisconnections(params int[] playerIds)
        {
            Dictionary<int, PlayerExit> exits = new Dictionary<int, PlayerExit>();

            for (int index = 0; index < playerIds.Length; index++)
            {
                DateTime startedAtUtc = _firstDisconnectionUtc.AddSeconds(index * StaggeredLossSeconds);
                DateTime effectiveAtUtc = startedAtUtc.AddSeconds(GraceSeconds);
                exits.Add(playerIds[index], CreateDisconnectionExit(startedAtUtc, effectiveAtUtc));
            }

            return exits;
        }

        private static void AssertUnchangedAfterRejectedCancellation(MatchState match, PlayerExitStatus status,
            PlayerExitStatus expectedStatus)
        {
            Assert.Equal(expectedStatus, status);
            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
            Assert.Null(match.Winner);
            Assert.False(match.WasCancelledByDisconnections);
            Assert.Equal(new[] { PlayerAId, PlayerBId, PlayerCId }, match.Players.Select(player => player.PlayerId));
            Assert.All(match.Players, player => Assert.False(player.HasLeftMatch));
        }

        private static int PickFirstCard(int cardCount)
        {
            return FirstCardIndex;
        }

        private static FinalStandings FinishAfterExitsOfDAndE(PlayerExit exitOfD, PlayerExit exitOfE)
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId, PlayerEId);
            match.RemovePlayer(PlayerDId, exitOfD, PickFirstCard);
            match.RemovePlayer(PlayerEId, exitOfE, PickFirstCard);
            WinChallenge(match, PlayerBId);
            WinChallenges(match, PlayerAId, match.ModeRules.SuccessfulChallengesToWin);
            Assert.Equal(OneChallenge, GetPlayer(match, PlayerBId).SuccessfulChallengeCount);

            return FinalStandings.CalculateFromMatch(match, _noGuests);
        }

        private static void AssertStandings(FinalStandings finalStandings, int[] expectedPlayerIds,
            int[] expectedPoints)
        {
            Assert.Equal(FinalStandingsStatus.Calculated, finalStandings.Status);
            Assert.Equal(expectedPlayerIds, finalStandings.Standings.Select(standing => standing.PlayerId));
            Assert.Equal(Enumerable.Range(FirstPosition, expectedPlayerIds.Length),
                finalStandings.Standings.Select(standing => standing.Position));
            Assert.Equal(expectedPoints, finalStandings.Standings.Select(standing => standing.Points));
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
            match.RevealCard(playerId, playerId, _startUtc);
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

        private static void LoseCardOnOwnCat(MatchState match, int playerId)
        {
            BetOneOnOwnTopCard(match, playerId, FatalCatCard);
            int safeCardIndex = GetPlayer(match, playerId).HandCards.ToList().IndexOf(SafeCard);
            match.ChoosePunishmentCard(playerId, Math.Max(safeCardIndex, FirstCardIndex), _startUtc);
        }

        private static void EliminateOnOwnCat(MatchState match, int playerId)
        {
            int maximumLosses = match.ModeRules.CardsPerPlayerCount;

            for (int loss = 0; loss < maximumLosses && !GetPlayer(match, playerId).IsEliminated; loss++)
            {
                LoseCardOnOwnCat(match, playerId);
            }

            Assert.True(GetPlayer(match, playerId).IsEliminated,
                $"El jugador {playerId} no quedó eliminado en la ronda {match.RoundNumber}.");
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

        private static PlayerExitStatus DisconnectDefinitively(MatchState match, int playerId, DateTime startedAtUtc)
        {
            PlayerExit exit = CreateDisconnectionExit(startedAtUtc, startedAtUtc.AddSeconds(GraceSeconds));

            return match.RemovePlayer(playerId, exit, PickFirstCard);
        }

        private static PlayerExit CreateRestrictedExit(PlayerExitCause cause, DateTime atUtc)
        {
            PlayerExit exit;
            bool isCreated;

            if (cause == PlayerExitCause.VotedOut)
            {
                isCreated = PlayerExit.TryCreateVotedOut(atUtc, out exit);
            }
            else if (cause == PlayerExitCause.Sanctioned)
            {
                isCreated = PlayerExit.TryCreateSanctioned(atUtc, out exit);
            }
            else
            {
                isCreated = PlayerExit.TryCreateVoluntary(atUtc, out exit);
            }

            Assert.True(isCreated);
            return exit;
        }

        private static void AssertCancelledByDisconnections(MatchState match, PlayerExitStatus status)
        {
            FinalStandings finalStandings = FinalStandings.CalculateFromMatch(match, _noGuests);

            Assert.Equal(PlayerExitStatus.MatchFinished, status);
            Assert.Equal(RoundPhase.MatchFinished, match.Phase);
            Assert.Null(match.Winner);
            Assert.True(match.WasCancelledByDisconnections);
            Assert.False(match.HasEndedByCollectiveAbandonment);
            Assert.Equal(FinalStandingsStatus.MatchCancelled, finalStandings.Status);
            Assert.Empty(finalStandings.Standings);
        }
    }
}
