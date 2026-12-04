using System;
using System.Linq;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    public class MatchStatePunishmentTests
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
        private const int PunishmentChoiceSeconds = 10;
        private const int OneTick = 1;
        private const int ThirdCardIndex = 2;
        private const int FirstCardIndex = 0;
        private const int NegativeCardIndex = -1;
        private const int ThreeLives = 3;
        private const int FiveLives = 5;
        private const int SafeCardsToLoseBeforeLastLife = 3;
        private const int OneChallenge = 1;
        private const CardKind SafeCard = CardKind.Safe;
        private const CardKind FatalCatCard = CardKind.FatalCat;

        private static readonly DateTime _nowUtc = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime _deadlineUtc = _nowUtc.AddSeconds(PunishmentChoiceSeconds);
        private static readonly DateTime _beforeDeadlineUtc = _deadlineUtc.AddTicks(-OneTick);

        [Fact]
        public void RevealCard_WhenChallengeFails_SetsDeadlineAfterPunishmentChoiceSeconds()
        {
            MatchState match = CreateBlindPunishmentReadyToFail();

            match.RevealCard(PlayerAId, PlayerBId, _nowUtc);

            Assert.Equal(_deadlineUtc, match.PendingPunishment.DeadlineUtc);
            Assert.Null(match.PendingPunishment.RemovedCard);
            Assert.Equal(RoundPhase.PunishmentPending, match.Phase);
        }

        [Fact]
        public void ExpirePunishment_Scenario2WithBlindChoice_RemovesTheRandomCard()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, SafeCard, SafeCard, FatalCatCard);
            OpenAndConcede(match, ThreeCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerBId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerCId, _nowUtc);

            PunishmentStatus status = match.ExpirePunishment(_deadlineUtc, SelectThirdCard);

            Assert.Equal(PunishmentStatus.CardRemoved, status);
            Assert.Equal(FiveLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Null(match.PendingPunishment);
            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
        }

        [Fact]
        public void ChoosePunishmentCard_Scenario2AfterRandomChoice_ReturnsNoPunishmentPending()
        {
            MatchState match = CreateMatch(SixCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, SafeCard, SafeCard, FatalCatCard);
            OpenAndConcede(match, ThreeCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerBId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerCId, _nowUtc);
            match.ExpirePunishment(_deadlineUtc, SelectThirdCard);

            PunishmentStatus status = match.ChoosePunishmentCard(PlayerCId, FirstCardIndex, _deadlineUtc);

            Assert.Equal(PunishmentStatus.NoPunishmentPending, status);
            Assert.Equal(FiveLives, GetPlayer(match, PlayerAId).Lives);
        }

        [Fact]
        public void ExpirePunishment_Scenario2WithOwnCat_CanRemoveTheCat()
        {
            MatchState match = CreateOwnPunishment(SixCardsPerPlayer);
            int catIndex = IndexOfCard(match, PlayerAId, FatalCatCard);

            PunishmentStatus status = match.ExpirePunishment(_deadlineUtc, cardCount => catIndex);

            Assert.Equal(PunishmentStatus.CardRemoved, status);
            Assert.Equal(FatalCatCard, match.LastPunishment.RemovedCard);
            Assert.DoesNotContain(FatalCatCard, GetPlayer(match, PlayerAId).HandCards);
        }

        [Fact]
        public void ChoosePunishmentCard_Scenario3WithBlindChoiceOfTheCat_LeavesThreeSafeCards()
        {
            MatchState match = CreateBlindPunishment();
            int catIndex = IndexOfCard(match, PlayerAId, FatalCatCard);

            PunishmentStatus status = match.ChoosePunishmentCard(PlayerBId, catIndex, _nowUtc);

            Assert.Equal(PunishmentStatus.CardRemoved, status);
            Assert.All(GetPlayer(match, PlayerAId).HandCards, card => Assert.Equal(SafeCard, card));
            Assert.Equal(ThreeLives, GetPlayer(match, PlayerAId).Lives);
        }

        [Fact]
        public void ChoosePunishmentCard_WithBlindChoice_StartsNextRoundWithFirstActivePlayer()
        {
            MatchState match = CreateBlindPunishment();

            match.ChoosePunishmentCard(PlayerBId, FirstCardIndex, _nowUtc);

            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
            Assert.Equal(PlayerAId, match.PlayerInTurn.PlayerId);
            Assert.Null(match.PendingPunishment);
            Assert.Equal(PlayerAId, match.LastPunishment.PunishedPlayerId);
        }

        [Fact]
        public void ChoosePunishmentCard_WithOwnChoice_RemovesTheChosenSafeCard()
        {
            MatchState match = CreateOwnPunishment(FourCardsPerPlayer);
            int safeIndex = IndexOfCard(match, PlayerAId, SafeCard);

            PunishmentStatus status = match.ChoosePunishmentCard(PlayerAId, safeIndex, _nowUtc);

            Assert.Equal(PunishmentStatus.CardRemoved, status);
            Assert.Equal(SafeCard, match.LastPunishment.RemovedCard);
            Assert.Equal(ThreeLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Equal(PlayerAId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void RevealCard_Scenario4WithOneLife_EliminatesInTheSameOperation()
        {
            MatchState match = CreateLastLifeChallengeOfFirstPlayer();

            ChallengeRevealStatus status = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.ChallengeFailed, status);
            Assert.True(GetPlayer(match, PlayerAId).IsEliminated);
            Assert.Null(match.PendingPunishment);
            Assert.Equal(FatalCatCard, match.LastPunishment.RemovedCard);
            Assert.Equal(new[] { PlayerAId }, match.EliminatedPlayers.Select(player => player.PlayerId));
        }

        [Fact]
        public void RevealCard_Scenario4WithFirstOfOrderEliminated_StartsRoundWithNextActive()
        {
            MatchState match = CreateLastLifeChallengeOfFirstPlayer();

            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
            Assert.Equal(PlayerBId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void PlaceCard_WithEliminatedPlayer_SkipsHimInTheTurnOrder()
        {
            MatchState match = CreateMatchWithFirstPlayerEliminated();

            PlaceInTurn(match, SafeCard, SafeCard, SafeCard);

            Assert.Equal(PlayerBId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void WithdrawFromBet_WithEliminatedPlayer_DoesNotCountHimAsBettor()
        {
            MatchState match = CreateMatchWithFirstPlayerEliminated();
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard);
            match.OpenBet(PlayerBId, OneCardBet);
            match.WithdrawFromBet(PlayerCId);

            match.WithdrawFromBet(PlayerDId);

            Assert.Equal(RoundPhase.ChallengeReady, match.Phase);
            Assert.Equal(PlayerBId, match.BetLeader.PlayerId);
        }

        [Fact]
        public void OpenBet_WithEliminatedPlayerNextInOrder_PassesTurnToNextActive()
        {
            MatchState match = CreateMatchWithFirstPlayerEliminated();
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard, SafeCard, SafeCard);

            match.OpenBet(PlayerDId, OneCardBet);

            Assert.Equal(PlayerBId, match.PlayerInTurn.PlayerId);
        }

        [Fact]
        public void RevealCard_Scenario5WithLastSurvivor_FinishesMatchWithHisVictory()
        {
            MatchState match = CreateMatchBeforeLastSurvivor();

            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.Equal(RoundPhase.MatchFinished, match.Phase);
            Assert.Equal(PlayerCId, match.Winner.PlayerId);
            Assert.Equal(OneChallenge, match.Winner.SuccessfulChallengeCount);
            Assert.Equal(
                new[] { PlayerBId, PlayerAId },
                match.EliminatedPlayers.Select(player => player.PlayerId));
        }

        [Fact]
        public void IsEliminated_WithEmptyHandAndCardsInPile_ReturnsFalse()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);

            PlaceInTurn(
                match,
                FatalCatCard,
                FatalCatCard,
                FatalCatCard,
                SafeCard,
                SafeCard,
                SafeCard,
                SafeCard,
                SafeCard,
                SafeCard,
                SafeCard,
                SafeCard);

            Assert.Empty(GetPlayer(match, PlayerAId).HandCards);
            Assert.False(GetPlayer(match, PlayerAId).IsEliminated);
            Assert.Equal(FourCardsPerPlayer, GetPlayer(match, PlayerAId).Lives);
        }

        [Fact]
        public void GrantExtraLife_AfterFirstCardPlaced_ReturnsCardAlreadyPlaced()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            match.PlaceCard(PlayerAId, SafeCard);

            ExtraLifeStatus status = match.GrantExtraLife(PlayerBId);

            Assert.Equal(ExtraLifeStatus.CardAlreadyPlaced, status);
            Assert.False(GetPlayer(match, PlayerBId).HasExtraLife);
        }

        [Fact]
        public void ChoosePunishmentCard_ByPlayerWhoIsNotTheChooser_ReturnsNotTheChooser()
        {
            MatchState match = CreateBlindPunishment();
            PendingPunishment punishment = match.PendingPunishment;

            PunishmentStatus status = match.ChoosePunishmentCard(PlayerAId, FirstCardIndex, _nowUtc);

            Assert.Equal(PunishmentStatus.NotTheChooser, status);
            Assert.Same(punishment, match.PendingPunishment);
            Assert.Equal(FourCardsPerPlayer, GetPlayer(match, PlayerAId).Lives);
        }

        [Fact]
        public void ChoosePunishmentCard_ByUnknownPlayer_ReturnsPlayerNotInMatch()
        {
            MatchState match = CreateBlindPunishment();

            PunishmentStatus status = match.ChoosePunishmentCard(UnknownPlayerId, FirstCardIndex, _nowUtc);

            Assert.Equal(PunishmentStatus.PlayerNotInMatch, status);
            Assert.Equal(RoundPhase.PunishmentPending, match.Phase);
        }

        [Fact]
        public void ChoosePunishmentCard_ASecondTime_ReturnsNoPunishmentPending()
        {
            MatchState match = CreateBlindPunishment();
            match.ChoosePunishmentCard(PlayerBId, FirstCardIndex, _nowUtc);

            PunishmentStatus status = match.ChoosePunishmentCard(PlayerBId, FirstCardIndex, _nowUtc);

            Assert.Equal(PunishmentStatus.NoPunishmentPending, status);
            Assert.Equal(ThreeLives, GetPlayer(match, PlayerAId).Lives);
        }

        [Theory]
        [InlineData(NegativeCardIndex)]
        [InlineData(FourCardsPerPlayer)]
        public void ChoosePunishmentCard_WithIndexOutOfHand_ReturnsCardIndexNotValid(int cardIndex)
        {
            MatchState match = CreateBlindPunishment();

            PunishmentStatus status = match.ChoosePunishmentCard(PlayerBId, cardIndex, _nowUtc);

            Assert.Equal(PunishmentStatus.CardIndexNotValid, status);
            Assert.Equal(FourCardsPerPlayer, GetPlayer(match, PlayerAId).Lives);
            Assert.Equal(RoundPhase.PunishmentPending, match.Phase);
        }

        [Fact]
        public void ChoosePunishmentCard_WithoutPunishment_ReturnsNoPunishmentPending()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);

            PunishmentStatus status = match.ChoosePunishmentCard(PlayerAId, FirstCardIndex, _nowUtc);

            Assert.Equal(PunishmentStatus.NoPunishmentPending, status);
            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
        }

        [Fact]
        public void ChoosePunishmentCard_OneTickBeforeDeadline_RemovesTheCard()
        {
            MatchState match = CreateBlindPunishment();

            PunishmentStatus status = match.ChoosePunishmentCard(PlayerBId, FirstCardIndex, _beforeDeadlineUtc);

            Assert.Equal(PunishmentStatus.CardRemoved, status);
        }

        [Fact]
        public void ChoosePunishmentCard_AtDeadline_ReturnsDeadlineExpired()
        {
            MatchState match = CreateBlindPunishment();

            PunishmentStatus status = match.ChoosePunishmentCard(PlayerBId, FirstCardIndex, _deadlineUtc);

            Assert.Equal(PunishmentStatus.DeadlineExpired, status);
            Assert.Equal(FourCardsPerPlayer, GetPlayer(match, PlayerAId).Lives);
            Assert.NotNull(match.PendingPunishment);
        }

        [Fact]
        public void ExpirePunishment_OneTickBeforeDeadline_ReturnsDeadlineNotReached()
        {
            MatchState match = CreateBlindPunishment();

            PunishmentStatus status = match.ExpirePunishment(_beforeDeadlineUtc, SelectFirstCard);

            Assert.Equal(PunishmentStatus.DeadlineNotReached, status);
            Assert.Equal(FourCardsPerPlayer, GetPlayer(match, PlayerAId).Lives);
            Assert.NotNull(match.PendingPunishment);
        }

        [Fact]
        public void ExpirePunishment_WithoutPunishment_ReturnsNoPunishmentPending()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);

            PunishmentStatus status = match.ExpirePunishment(_deadlineUtc, SelectFirstCard);

            Assert.Equal(PunishmentStatus.NoPunishmentPending, status);
        }

        [Fact]
        public void ExpirePunishment_WithNullRandomFunction_RejectsInput()
        {
            MatchState match = CreateBlindPunishment();

            PunishmentStatus status = match.ExpirePunishment(_deadlineUtc, null);

            Assert.Equal(PunishmentStatus.MissingRandomSelector, status);
            Assert.NotNull(match.PendingPunishment);
        }

        [Theory]
        [InlineData(NegativeCardIndex)]
        [InlineData(FourCardsPerPlayer)]
        public void ExpirePunishment_WithRandomIndexOutOfRange_RejectsWithoutChangingState(int randomIndex)
        {
            MatchState match = CreateBlindPunishment();
            PendingPunishment pendingPunishment = match.PendingPunishment;
            int roundNumber = match.RoundNumber;

            int PickInvalidIndex(int cardCount)
            {
                return randomIndex;
            }

            int PickValidIndex(int cardCount)
            {
                return FirstCardIndex;
            }

            PunishmentStatus status = match.ExpirePunishment(_deadlineUtc, PickInvalidIndex);

            Assert.Equal(PunishmentStatus.RandomIndexNotValid, status);
            Assert.Same(pendingPunishment, match.PendingPunishment);
            Assert.Equal(roundNumber, match.RoundNumber);
            Assert.Equal(FourCardsPerPlayer, GetPlayer(match, PlayerAId).Lives);
            Assert.Equal(RoundPhase.PunishmentPending, match.Phase);

            PunishmentStatus retryStatus = match.ExpirePunishment(_deadlineUtc, PickValidIndex);

            Assert.Equal(PunishmentStatus.CardRemoved, retryStatus);
            Assert.Equal(ThreeLives, GetPlayer(match, PlayerAId).Lives);
            Assert.Null(match.PendingPunishment);
        }

        [Theory]
        [InlineData(DateTimeKind.Local)]
        [InlineData(DateTimeKind.Unspecified)]
        public void ChoosePunishmentCard_WithTimeThatIsNotUtc_RejectsInput(DateTimeKind timeKind)
        {
            MatchState match = CreateBlindPunishment();
            DateTime notUtcTime = DateTime.SpecifyKind(_nowUtc, timeKind);

            PunishmentStatus status = match.ChoosePunishmentCard(PlayerBId, FirstCardIndex, notUtcTime);

            Assert.Equal(PunishmentStatus.TimeNotUtc, status);
            Assert.NotNull(match.PendingPunishment);
        }

        [Theory]
        [InlineData(DateTimeKind.Local)]
        [InlineData(DateTimeKind.Unspecified)]
        public void ExpirePunishment_WithTimeThatIsNotUtc_RejectsInput(DateTimeKind timeKind)
        {
            MatchState match = CreateBlindPunishment();
            DateTime notUtcTime = DateTime.SpecifyKind(_deadlineUtc, timeKind);

            PunishmentStatus status = match.ExpirePunishment(notUtcTime, SelectFirstCard);

            Assert.Equal(PunishmentStatus.TimeNotUtc, status);
            Assert.NotNull(match.PendingPunishment);
        }

        [Theory]
        [InlineData(DateTimeKind.Local)]
        [InlineData(DateTimeKind.Unspecified)]
        public void RevealCard_WithTimeThatIsNotUtc_RejectsInput(DateTimeKind timeKind)
        {
            MatchState match = CreateBlindPunishmentReadyToFail();
            DateTime notUtcTime = DateTime.SpecifyKind(_nowUtc, timeKind);

            ChallengeRevealStatus status = match.RevealCard(PlayerAId, PlayerBId, notUtcTime);

            Assert.Equal(ChallengeRevealStatus.TimeNotUtc, status);
            Assert.Equal(RoundPhase.ChallengeReady, match.Phase);
        }

        [Fact]
        public void PlaceCard_AfterLastSurvivorWins_ReturnsMatchFinished()
        {
            MatchState match = CreateMatchFinishedByLastSurvivor();

            CardPlacementStatus status = match.PlaceCard(PlayerCId, SafeCard);

            Assert.Equal(CardPlacementStatus.MatchFinished, status);
        }

        [Fact]
        public void OpenBet_AfterLastSurvivorWins_ReturnsMatchFinished()
        {
            MatchState match = CreateMatchFinishedByLastSurvivor();

            BetActionStatus status = match.OpenBet(PlayerCId, OneCardBet);

            Assert.Equal(BetActionStatus.MatchFinished, status);
        }

        [Fact]
        public void RevealCard_AfterLastSurvivorWins_ReturnsNoChallengeInProgress()
        {
            MatchState match = CreateMatchFinishedByLastSurvivor();

            ChallengeRevealStatus status = match.RevealCard(PlayerCId, PlayerCId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.NoChallengeInProgress, status);
        }

        [Fact]
        public void ChoosePunishmentCard_AfterLastSurvivorWins_ReturnsNoPunishmentPending()
        {
            MatchState match = CreateMatchFinishedByLastSurvivor();

            PunishmentStatus status = match.ChoosePunishmentCard(PlayerCId, FirstCardIndex, _nowUtc);

            Assert.Equal(PunishmentStatus.NoPunishmentPending, status);
            Assert.Equal(RoundPhase.MatchFinished, match.Phase);
        }

        [Fact]
        public void ExpirePunishment_AfterLastSurvivorWins_ReturnsNoPunishmentPending()
        {
            MatchState match = CreateMatchFinishedByLastSurvivor();

            PunishmentStatus status = match.ExpirePunishment(_deadlineUtc, SelectFirstCard);

            Assert.Equal(PunishmentStatus.NoPunishmentPending, status);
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

        private static int IndexOfCard(MatchState match, int playerId, CardKind card)
        {
            return GetPlayer(match, playerId).HandCards.ToList().IndexOf(card);
        }

        private static void PlaceInTurn(MatchState match, params CardKind[] cards)
        {
            foreach (CardKind card in cards)
            {
                match.PlaceCard(match.PlayerInTurn.PlayerId, card);
            }
        }

        private static void WithdrawUntilChallengeReady(MatchState match)
        {
            int maximumWithdrawals = match.Players.Count;

            for (int withdrawal = 0; withdrawal < maximumWithdrawals && match.Phase == RoundPhase.Betting;
                withdrawal++)
            {
                int blockingPlayerId = match.PlayerInTurn.PlayerId;
                BetActionStatus status = match.WithdrawFromBet(blockingPlayerId);
                Assert.True(status == BetActionStatus.Accepted,
                    $"El jugador {blockingPlayerId} no pudo retirarse en la ronda {match.RoundNumber}: {status}.");
            }

            Assert.True(match.Phase == RoundPhase.ChallengeReady,
                $"El reto no quedó listo en la ronda {match.RoundNumber}: fase {match.Phase}, turno de "
                + $"{match.PlayerInTurn.PlayerId}.");
        }

        private static void OpenAndConcede(MatchState match, int betValue)
        {
            int openingPlayerId = match.PlayerInTurn.PlayerId;
            BetActionStatus openStatus = match.OpenBet(openingPlayerId, betValue);
            Assert.True(openStatus == BetActionStatus.Accepted,
                $"El jugador {openingPlayerId} no pudo abrir la apuesta de {betValue} en la ronda "
                + $"{match.RoundNumber}: {openStatus}.");
            WithdrawUntilChallengeReady(match);
        }

        private static MatchState CreateBlindPunishmentReadyToFail()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, SafeCard, FatalCatCard, SafeCard);
            OpenAndConcede(match, TwoCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            return match;
        }

        private static MatchState CreateBlindPunishment()
        {
            MatchState match = CreateBlindPunishmentReadyToFail();
            match.RevealCard(PlayerAId, PlayerBId, _nowUtc);

            return match;
        }

        private static MatchState CreateOwnPunishment(int cardsPerPlayerCount)
        {
            MatchState match = CreateMatch(cardsPerPlayerCount, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, FatalCatCard, SafeCard, SafeCard);
            OpenAndConcede(match, OneCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            return match;
        }

        private static void LoseSafeCardsOnOwnCat(MatchState match, int roundCount)
        {
            for (int roundIndex = 0; roundIndex < roundCount; roundIndex++)
            {
                PlaceInTurn(match, FatalCatCard);
                PlaceSafeCardsUntilTurnOf(match, PlayerAId);
                OpenAndConcede(match, OneCardBet);
                match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
                match.ChoosePunishmentCard(PlayerAId, IndexOfCard(match, PlayerAId, SafeCard), _nowUtc);
            }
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

        private static MatchState CreateLastLifeChallengeOfFirstPlayer()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId, PlayerDId);
            LoseSafeCardsOnOwnCat(match, SafeCardsToLoseBeforeLastLife);
            PlaceInTurn(match, FatalCatCard, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, OneCardBet);

            return match;
        }

        private static MatchState CreateMatchWithFirstPlayerEliminated()
        {
            MatchState match = CreateLastLifeChallengeOfFirstPlayer();
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            return match;
        }

        private static MatchState CreateMatchBeforeLastSurvivor()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            EliminateSecondPlayer(match);
            PlaceInTurn(match, SafeCard, SafeCard);
            match.OpenBet(PlayerAId, OneCardBet);
            match.RaiseBet(PlayerCId, TwoCardBet);
            match.WithdrawFromBet(PlayerAId);
            match.RevealCard(PlayerCId, PlayerCId, _nowUtc);
            match.RevealCard(PlayerCId, PlayerAId, _nowUtc);
            LoseSafeCardsOnOwnCat(match, SafeCardsToLoseBeforeLastLife);
            PlaceInTurn(match, FatalCatCard, SafeCard);
            OpenAndConcede(match, OneCardBet);

            return match;
        }

        private static void EliminateSecondPlayer(MatchState match)
        {
            int maximumLosses = match.ModeRules.CardsPerPlayerCount;

            for (int loss = 0; loss < maximumLosses && !GetPlayer(match, PlayerBId).IsEliminated; loss++)
            {
                PlaceInTurn(match, SafeCard, FatalCatCard, SafeCard, SafeCard);
                OpenAndConcede(match, OneCardBet);
                match.RevealCard(PlayerBId, PlayerBId, _nowUtc);
                ChooseSafeCardIfPending(match, PlayerBId);
            }

            Assert.True(GetPlayer(match, PlayerBId).IsEliminated,
                $"El jugador {PlayerBId} no quedó eliminado en la ronda {match.RoundNumber}.");
        }

        private static void ChooseSafeCardIfPending(MatchState match, int playerId)
        {
            if (match.Phase == RoundPhase.PunishmentPending)
            {
                match.ChoosePunishmentCard(playerId, IndexOfCard(match, playerId, SafeCard), _nowUtc);
            }
        }

        private static MatchState CreateMatchFinishedByLastSurvivor()
        {
            MatchState match = CreateMatchBeforeLastSurvivor();
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            return match;
        }

        private static int SelectFirstCard(int cardCount) => FirstCardIndex;

        private static int SelectThirdCard(int cardCount) => ThirdCardIndex;
    }
}