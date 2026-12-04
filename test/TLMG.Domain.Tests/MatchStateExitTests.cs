using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    public class MatchStateExitTests
    {
        private const int FourCardsPerPlayer = 4;
        private const int SixCardsPerPlayer = 6;
        private const int EightCardsPerPlayer = 8;
        private const int PlayerAId = 1;
        private const int PlayerBId = 2;
        private const int PlayerCId = 3;
        private const int PlayerDId = 4;
        private const int UnknownPlayerId = 99;
        private const int OneCardBet = 1;
        private const int TwoCardBet = 2;
        private const int ThreeCardBet = 3;
        private const int FirstCardIndex = 0;
        private const int FirstRoundNumber = 1;
        private const int OneRound = 1;
        private const int FourLives = 4;
        private const int EightLives = 8;
        private const int NoChallenges = 0;
        private const int NoBet = 0;
        private const int NoCardsOnTable = 0;
        private const CardKind SafeCard = CardKind.Safe;
        private const CardKind FatalCatCard = CardKind.FatalCat;

        private static readonly DateTime _startUtc = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void RemovePlayer_ScenarioE61BetLeaderLeavesBeforeRevealing_RestartsRoundOpenedByA()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            PlaceAllInTurnOrder(match);
            match.OpenBet(PlayerAId, TwoCardBet);
            match.RaiseBet(PlayerBId, ThreeCardBet);
            match.WithdrawFromBet(PlayerCId);
            match.WithdrawFromBet(PlayerDId);
            match.WithdrawFromBet(PlayerAId);
            int previousRoundNumber = match.RoundNumber;

            PlayerExitStatus status = LeaveNow(match, PlayerBId);

            Assert.Equal(PlayerExitStatus.RoundRestarted, status);
            Assert.Equal(previousRoundNumber + OneRound, match.RoundNumber);
            AssertRestartedRound(match, PlayerAId);
            AssertFullHandsWithoutChallenges(match, PlayerAId, PlayerCId, PlayerDId);
        }

        [Fact]
        public void RemovePlayer_ScenarioE61VariantDuringPlacement_RestartsRoundOpenedByA()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            match.PlaceCard(PlayerAId, SafeCard);
            match.PlaceCard(PlayerBId, SafeCard);
            int previousRoundNumber = match.RoundNumber;

            PlayerExitStatus status = LeaveNow(match, PlayerBId);

            Assert.Equal(PlayerExitStatus.RoundRestarted, status);
            Assert.Equal(previousRoundNumber + OneRound, match.RoundNumber);
            AssertRestartedRound(match, PlayerAId);
            AssertFullHandsWithoutChallenges(match, PlayerAId, PlayerCId, PlayerDId);
        }

        [Fact]
        public void RemovePlayer_ScenarioE63FirstPlayerLeavesInTurn_RestartsRoundOpenedByB()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            PlaceAllInTurnOrder(match);
            int previousRoundNumber = match.RoundNumber;

            PlayerExitStatus status = LeaveNow(match, PlayerAId);

            Assert.Equal(PlayerExitStatus.RoundRestarted, status);
            Assert.Equal(previousRoundNumber + OneRound, match.RoundNumber);
            AssertRestartedRound(match, PlayerBId);
            AssertFullHandsWithoutChallenges(match, PlayerBId, PlayerCId, PlayerDId);
            Assert.All(new[] { PlayerBId, PlayerCId, PlayerDId },
                playerId => Assert.Equal(FourLives, GetPlayer(match, playerId).HandCards.Count));
        }

        [Fact]
        public void PlaceCard_AfterFirstPlayerLeft_SkipsHimInTurnOrder()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            PlaceAllInTurnOrder(match);
            LeaveNow(match, PlayerAId);
            match.PlaceCard(PlayerBId, SafeCard);
            match.PlaceCard(PlayerCId, SafeCard);

            match.PlaceCard(PlayerDId, SafeCard);

            Assert.Equal(PlayerBId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void WithdrawFromBet_AfterFirstPlayerLeft_SkipsHimAmongBettors()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            LeaveNow(match, PlayerAId);
            PlaceAllInTurnOrder(match);
            match.OpenBet(PlayerBId, OneCardBet);
            match.WithdrawFromBet(PlayerCId);

            BetActionStatus status = match.WithdrawFromBet(PlayerDId);

            Assert.Equal(BetActionStatus.Accepted, status);
            Assert.Equal(RoundPhase.ChallengeReady, match.Phase);
            Assert.Equal(PlayerBId, match.BetLeader.PlayerId);
        }

        [Fact]
        public void RemovePlayer_DuringHalfRevealedChallenge_DiscardsRevealedCardsAndRestarts()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            PlaceAllInTurnOrder(match);
            OpenAndConcede(match, TwoCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _startUtc);
            int previousRoundNumber = match.RoundNumber;

            PlayerExitStatus status = LeaveNow(match, PlayerCId);

            Assert.Equal(PlayerExitStatus.RoundRestarted, status);
            Assert.Equal(previousRoundNumber + OneRound, match.RoundNumber);
            Assert.Null(match.Resolution);
            Assert.All(match.Players, player => Assert.Equal(NoCardsOnTable, player.RevealedCardCount));
            AssertRestartedRound(match, PlayerAId);
        }

        [Fact]
        public void RemovePlayer_AtRoundStartWithEmptyTable_RestartsAndCountsOneRound()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);

            PlayerExitStatus status = LeaveNow(match, PlayerDId);

            Assert.Equal(PlayerExitStatus.RoundRestarted, status);
            Assert.Equal(FirstRoundNumber + OneRound, match.RoundNumber);
            AssertRestartedRound(match, PlayerAId);
        }

        [Fact]
        public void RemovePlayer_ScenarioE64SecondLeaveLeavesOnePlayer_FinishesWithoutNewRound()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            LeaveNow(match, PlayerBId);
            match.PlaceCard(PlayerAId, SafeCard);
            int previousRoundNumber = match.RoundNumber;

            PlayerExitStatus status = LeaveNow(match, PlayerCId);

            Assert.Equal(PlayerExitStatus.MatchFinished, status);
            Assert.Equal(RoundPhase.MatchFinished, match.Phase);
            Assert.Equal(PlayerAId, match.Winner.PlayerId);
            Assert.Equal(previousRoundNumber, match.RoundNumber);
        }

        [Fact]
        public void RemovePlayer_LastLeaveWithOpenBet_FinishesWithCleanRoundState()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            LeaveNow(match, PlayerCId);
            PlaceAllInTurnOrder(match);
            match.OpenBet(PlayerAId, TwoCardBet);
            int previousRoundNumber = match.RoundNumber;

            PlayerExitStatus status = LeaveNow(match, PlayerBId);

            Assert.Equal(PlayerExitStatus.MatchFinished, status);
            Assert.Equal(PlayerAId, match.Winner.PlayerId);
            Assert.Equal(RoundPhase.MatchFinished, match.Phase);
            Assert.Equal(previousRoundNumber, match.RoundNumber);
            Assert.Equal(NoCardsOnTable, match.CardsOnTable);
            Assert.All(match.Players, player => Assert.Equal(FourLives, player.HandCards.Count));
            Assert.Equal(NoBet, match.CurrentBet);
            Assert.Null(match.BetLeader);
            Assert.All(match.Players, player => Assert.False(player.HasWithdrawnFromBet));
            Assert.Null(match.Resolution);
        }

        [Fact]
        public void Actions_AfterMatchFinishedByLeave_AreRejectedWithExistingStatuses()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            LeaveNow(match, PlayerCId);
            Assert.Equal(PlayerExitStatus.MatchFinished, LeaveNow(match, PlayerBId));
            string matchBeforeActions = DescribeMatch(match);

            CardPlacementStatus placementStatus = match.PlaceCard(PlayerAId, SafeCard);
            BetActionStatus openStatus = match.OpenBet(PlayerAId, OneCardBet);
            BetActionStatus withdrawStatus = match.WithdrawFromBet(PlayerAId);
            ChallengeRevealStatus revealStatus = match.RevealCard(PlayerAId, PlayerAId, _startUtc);
            PunishmentStatus punishmentStatus = match.ChoosePunishmentCard(PlayerAId, FirstCardIndex, _startUtc);

            Assert.Equal(CardPlacementStatus.MatchFinished, placementStatus);
            Assert.Equal(BetActionStatus.MatchFinished, openStatus);
            Assert.Equal(BetActionStatus.MatchFinished, withdrawStatus);
            Assert.Equal(ChallengeRevealStatus.NoChallengeInProgress, revealStatus);
            Assert.Equal(PunishmentStatus.NoPunishmentPending, punishmentStatus);
            Assert.Equal(matchBeforeActions, DescribeMatch(match));
        }

        [Fact]
        public void RemovePlayer_WhenExtraLifeWasConsumedInRound_KeepsItConsumed()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            match.GrantExtraLife(PlayerAId);
            match.PlaceCard(PlayerAId, FatalCatCard);
            PlaceSafeCardsUntilTurnOf(match, PlayerAId);
            OpenAndConcede(match, TwoCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _startUtc);

            PlayerExitStatus status = LeaveNow(match, PlayerBId);

            Assert.Equal(PlayerExitStatus.RoundRestarted, status);
            Assert.False(GetPlayer(match, PlayerAId).HasExtraLife);
            Assert.Equal(EightLives, GetPlayer(match, PlayerAId).Lives);
        }

        [Fact]
        public void RemovePlayer_ScenarioE55cEliminatedPlayerLeaves_ReturnsEliminatedPlayerLeftWithoutChange()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            EliminateOnOwnCat(match, PlayerCId);
            match.PlaceCard(PlayerAId, SafeCard);
            string matchBeforeExit = DescribeMatch(match);

            PlayerExitStatus firstStatus = LeaveNow(match, PlayerCId);
            PlayerExitStatus secondStatus = LeaveNow(match, PlayerCId);

            Assert.Equal(PlayerExitStatus.EliminatedPlayerLeft, firstStatus);
            Assert.Equal(PlayerExitStatus.EliminatedPlayerLeft, secondStatus);
            Assert.False(GetPlayer(match, PlayerCId).HasLeftMatch);
            Assert.Equal(matchBeforeExit, DescribeMatch(match));
        }

        [Fact]
        public void RemovePlayer_WhenPlayerAlreadyLeft_ReturnsPlayerAlreadyLeftWithoutChange()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            LeaveNow(match, PlayerBId);
            match.PlaceCard(PlayerAId, SafeCard);
            string matchBeforeExit = DescribeMatch(match);

            PlayerExitStatus status = LeaveNow(match, PlayerBId);

            Assert.Equal(PlayerExitStatus.PlayerAlreadyLeft, status);
            Assert.Equal(matchBeforeExit, DescribeMatch(match));
        }

        [Fact]
        public void RemovePlayer_WithUnknownPlayer_ReturnsPlayerNotInMatchWithoutChange()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            match.PlaceCard(PlayerAId, SafeCard);
            string matchBeforeExit = DescribeMatch(match);

            PlayerExitStatus status = LeaveNow(match, UnknownPlayerId);

            Assert.Equal(PlayerExitStatus.PlayerNotInMatch, status);
            Assert.Equal(matchBeforeExit, DescribeMatch(match));
        }

        [Theory]
        [InlineData(PlayerAId)]
        [InlineData(PlayerCId)]
        [InlineData(UnknownPlayerId)]
        public void RemovePlayer_AfterMatchFinished_ReturnsMatchAlreadyFinishedWithoutChange(int playerId)
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            LeaveNow(match, PlayerBId);
            LeaveNow(match, PlayerCId);
            string matchBeforeExit = DescribeMatch(match);

            PlayerExitStatus status = LeaveNow(match, playerId);

            Assert.Equal(PlayerExitStatus.MatchAlreadyFinished, status);
            Assert.Equal(matchBeforeExit, DescribeMatch(match));
        }

        [Fact]
        public void RemovePlayer_WithNullExit_RejectsWithoutChange()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            string matchBeforeExit = DescribeMatch(match);

            PlayerExitStatus status = match.RemovePlayer(PlayerBId, null, PickFirstCard);

            Assert.Equal(PlayerExitStatus.InvalidExit, status);
            Assert.Equal(matchBeforeExit, DescribeMatch(match));
        }

        [Fact]
        public void RemovePlayer_WithNullRandomSelector_RejectsWithoutChange()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            string matchBeforeExit = DescribeMatch(match);

            PlayerExitStatus status = match.RemovePlayer(PlayerBId, CreateVoluntaryExit(_startUtc), null);

            Assert.Equal(PlayerExitStatus.MissingRandomSelector, status);
            Assert.Equal(matchBeforeExit, DescribeMatch(match));
        }

        [Fact]
        public void ActionsOfPlayerWhoLeft_InPlacementAndBetting_ReturnPlayerNotInMatch()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            LeaveNow(match, PlayerBId);
            CardPlacementStatus placementStatus = match.PlaceCard(PlayerBId, SafeCard);
            PlaceAllInTurnOrder(match);
            BetActionStatus openStatus = match.OpenBet(PlayerBId, OneCardBet);
            match.OpenBet(PlayerAId, OneCardBet);
            string matchBeforeActions = DescribeMatch(match);

            BetActionStatus raiseStatus = match.RaiseBet(PlayerBId, TwoCardBet);
            BetActionStatus withdrawStatus = match.WithdrawFromBet(PlayerBId);

            Assert.Equal(CardPlacementStatus.PlayerNotInMatch, placementStatus);
            Assert.Equal(BetActionStatus.PlayerNotInMatch, openStatus);
            Assert.Equal(BetActionStatus.PlayerNotInMatch, raiseStatus);
            Assert.Equal(BetActionStatus.PlayerNotInMatch, withdrawStatus);
            Assert.Equal(matchBeforeActions, DescribeMatch(match));
        }

        [Fact]
        public void RevealCard_ByOrOnPlayerWhoLeft_ReturnsNotInMatchStatuses()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            LeaveNow(match, PlayerDId);
            PlaceAllInTurnOrder(match);
            OpenAndConcede(match, TwoCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _startUtc);
            string matchBeforeReveals = DescribeMatch(match);

            ChallengeRevealStatus byLeaverStatus = match.RevealCard(PlayerDId, PlayerBId, _startUtc);
            ChallengeRevealStatus onLeaverStatus = match.RevealCard(PlayerAId, PlayerDId, _startUtc);

            Assert.Equal(ChallengeRevealStatus.PlayerNotInMatch, byLeaverStatus);
            Assert.Equal(ChallengeRevealStatus.PileOwnerNotInMatch, onLeaverStatus);
            Assert.Equal(matchBeforeReveals, DescribeMatch(match));
        }

        [Fact]
        public void PunishmentActions_ByPlayerWhoLeft_ReturnPlayerNotInMatch()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            LeaveNow(match, PlayerDId);
            FailOnCatOfB(match);
            string matchBeforeActions = DescribeMatch(match);

            PunishmentStatus chooseStatus = match.ChoosePunishmentCard(PlayerDId, FirstCardIndex, _startUtc);
            PunishmentStatus suspendStatus = match.SuspendPunishment(PlayerDId, _startUtc);
            PunishmentStatus resumeStatus = match.ResumePunishment(PlayerDId, _startUtc, PickFirstCard);

            Assert.Equal(PunishmentStatus.PlayerNotInMatch, chooseStatus);
            Assert.Equal(PunishmentStatus.PlayerNotInMatch, suspendStatus);
            Assert.Equal(PunishmentStatus.PlayerNotInMatch, resumeStatus);
            Assert.Equal(matchBeforeActions, DescribeMatch(match));
        }

        [Fact]
        public void GrantExtraLife_ToPlayerWhoLeftBeforeAnyCard_ReturnsPlayerNotInMatch()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            LeaveNow(match, PlayerBId);

            ExtraLifeStatus status = match.GrantExtraLife(PlayerBId);

            Assert.Equal(ExtraLifeStatus.PlayerNotInMatch, status);
            Assert.False(GetPlayer(match, PlayerBId).HasExtraLife);
        }

        [Fact]
        public void RoundNumber_WhenMatchStarts_IsOne()
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                FourCardsPerPlayer,
                out MatchModeRules modeRules));

            Assert.True(MatchState.TryCreate(
                modeRules,
                new[] { PlayerAId, PlayerBId, PlayerCId },
                out MatchState match));

            Assert.Equal(FirstRoundNumber, match.RoundNumber);
        }

        [Fact]
        public void RevealCard_WhenChallengeSucceeds_CountsOneRound()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);

            WinChallenge(match, PlayerAId);

            Assert.Equal(FirstRoundNumber + OneRound, match.RoundNumber);
        }

        [Fact]
        public void ChoosePunishmentCard_AfterFailedChallenge_CountsOneRoundOnly()
        {
            MatchState match = CreateMatchWithBlindPunishment();
            int roundNumberWithPunishment = match.RoundNumber;

            match.ChoosePunishmentCard(PlayerBId, FirstCardIndex, _startUtc);

            Assert.Equal(FirstRoundNumber, roundNumberWithPunishment);
            Assert.Equal(FirstRoundNumber + OneRound, match.RoundNumber);
        }

        [Fact]
        public void RemovePlayer_FirstPlayerLeavesTwice_CountsOneRoundOnly()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            LeaveNow(match, PlayerAId);

            LeaveNow(match, PlayerAId);

            Assert.Equal(FirstRoundNumber + OneRound, match.RoundNumber);
        }

        private static int PickFirstCard(int cardCount)
        {
            return FirstCardIndex;
        }

        private static void PlaceAllInTurnOrder(MatchState match)
        {
            int firstPlayerId = match.PlayerInTurn.PlayerId;
            match.PlaceCard(firstPlayerId, SafeCard);
            PlaceSafeCardsUntilTurnOf(match, firstPlayerId);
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

        [Fact]
        public void RemoveSimultaneousPlayers_WithInvalidBatch_ValidatesEveryExitBeforeApplyingAny()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            string before = DescribeMatch(match);
            PlayerExit exit = CreateVoluntaryExit(_startUtc);
            Dictionary<int, PlayerExit> exits = new Dictionary<int, PlayerExit> { [PlayerAId] = exit };

            Assert.Equal(PlayerExitStatus.InvalidSimultaneousExits, match.RemoveSimultaneousPlayers(null, null));
            Assert.Equal(PlayerExitStatus.MissingRandomSelector, match.RemoveSimultaneousPlayers(exits, null));
            Assert.Equal(
                PlayerExitStatus.InvalidSimultaneousExits,
                match.RemoveSimultaneousPlayers(exits, PickFirstCard));
            exits[PlayerBId] = null;
            Assert.Equal(
                PlayerExitStatus.InvalidSimultaneousExits,
                match.RemoveSimultaneousPlayers(exits, PickFirstCard));
            exits[PlayerBId] = CreateVoluntaryExit(_startUtc.AddTicks(TimeSpan.TicksPerSecond));
            Assert.Equal(
                PlayerExitStatus.InvalidSimultaneousExits,
                match.RemoveSimultaneousPlayers(exits, PickFirstCard));
            exits[PlayerBId] = exit;
            exits[UnknownPlayerId] = exit;
            Assert.Equal(PlayerExitStatus.PlayerNotInMatch, match.RemoveSimultaneousPlayers(exits, PickFirstCard));

            Assert.Equal(before, DescribeMatch(match));
            Assert.All(match.Players, player => Assert.Null(player.Exit));
        }

        [Fact]
        public void PlayerExitStatus_Members_KeepExistingOrdinals()
        {
            const int OriginalLastOrdinal = 9;
            const int ExpectedMemberCount = 13;
            Assert.Equal(OriginalLastOrdinal, (int)PlayerExitStatus.RandomIndexNotValid);
            Assert.Equal(ExpectedMemberCount, Enum.GetNames(typeof(PlayerExitStatus)).Length);
        }

        private static MatchState CreateMatchWithBlindPunishment()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            FailOnCatOfB(match);

            return match;
        }

        private static void AssertRestartedRound(MatchState match, int openingPlayerId)
        {
            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
            Assert.Equal(NoBet, match.CurrentBet);
            Assert.Null(match.BetLeader);
            Assert.Equal(NoCardsOnTable, match.CardsOnTable);
            Assert.Equal(openingPlayerId, match.PlayerInTurn.PlayerId);
        }

        private static void AssertFullHandsWithoutChallenges(MatchState match, params int[] playerIds)
        {
            Assert.All(playerIds, playerId => Assert.Equal(FourLives, GetPlayer(match, playerId).Lives));
            Assert.All(playerIds,
                playerId => Assert.Equal(NoChallenges, GetPlayer(match, playerId).SuccessfulChallengeCount));
        }

        private static string DescribeMatch(MatchState match)
        {
            string players = string.Join(";", match.Players.Select(player =>
                $"{player.PlayerId}:{string.Join(",", player.HandCards)}|{string.Join(",", player.PileCards)}"
                + $"|{player.RevealedCardCount}|{player.SuccessfulChallengeCount}|{player.HasLeftMatch}"));
            string round = $"{match.RoundNumber}#{match.Phase}#{match.PlayerInTurn.PlayerId}#{match.CurrentBet}"
                + $"#{match.BetLeader?.PlayerId}#{match.Winner?.PlayerId}#{match.PendingPunishment?.DeadlineUtc}";

            return $"{players}#{round}";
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
    }
}
