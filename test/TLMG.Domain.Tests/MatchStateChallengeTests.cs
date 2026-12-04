using System;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    public class MatchStateChallengeTests
    {
        private const int FourCardsPerPlayer = 4;
        private const int EightCardsPerPlayer = 8;
        private const int PlayerAId = 1;
        private const int PlayerBId = 2;
        private const int PlayerCId = 3;
        private const int UnknownPlayerId = 99;
        private const int OneCardBet = 1;
        private const int TwoCardBet = 2;
        private const int ThreeCardBet = 3;
        private const int FourCardBet = 4;
        private const int NoCards = 0;
        private const int NoBet = 0;
        private const int NoCountedCards = 0;
        private const int OneCountedCard = 1;
        private const int TwoCountedCards = 2;
        private const int OneRevealedCard = 1;
        private const int NoChallenges = 0;
        private const int OneChallenge = 1;
        private const int TwoChallenges = 2;
        private const int FourChallenges = 4;
        private const int RoundsToFinishShortMatch = 2;
        private const int RoundsBeforeFourthWinInEightCardMode = 3;
        private const int RoundsBeforeThirdWinInEightCardMode = 2;
        private const int SpareRaiseValue = 2;
        private const CardKind SafeCard = CardKind.Safe;
        private const CardKind FatalCatCard = CardKind.FatalCat;

        private static readonly DateTime _nowUtc = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void RevealCard_Scenario1WithThreeSafePiles_SucceedsOnThirdReveal()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, ThreeCardBet);

            ChallengeRevealStatus ownPileStatus = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            ChallengeRevealStatus secondPileStatus = match.RevealCard(PlayerAId, PlayerBId, _nowUtc);
            ChallengeRevealStatus thirdPileStatus = match.RevealCard(PlayerAId, PlayerCId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.Revealed, ownPileStatus);
            Assert.Equal(ChallengeRevealStatus.Revealed, secondPileStatus);
            Assert.Equal(ChallengeRevealStatus.ChallengeSucceeded, thirdPileStatus);
        }

        [Fact]
        public void RevealCard_WhenChallengeSucceeds_AddsOneChallengeAndReturnsCardsToHands()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);

            PlaySuccessfulRound(match);

            Assert.Equal(OneChallenge, GetPlayer(match, PlayerAId).SuccessfulChallengeCount);
            Assert.All(match.Players, player => Assert.Equal(FourCardsPerPlayer, player.HandCards.Count));
            Assert.All(match.Players, player => Assert.Empty(player.PileCards));
            Assert.All(match.Players, player => Assert.Equal(NoCards, player.RevealedCardCount));
            Assert.All(match.Players, player => Assert.Equal(FourCardsPerPlayer, player.Lives));
        }

        [Fact]
        public void RevealCard_Scenario3WhenBettorIsNotFirstOfOrder_StartsNextRoundWithFirstPlayer()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerCId, PlayerAId, PlayerBId);
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, FourCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerBId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerCId, _nowUtc);

            ChallengeRevealStatus lastStatus = match.RevealCard(PlayerAId, PlayerCId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.ChallengeSucceeded, lastStatus);
            Assert.Equal(PlayerCId, match.PlayerInTurn.PlayerId);
            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
            Assert.Equal(NoBet, match.CurrentBet);
            Assert.Null(match.BetLeader);
        }

        [Fact]
        public void RevealCard_Scenario3WithPileFullyRevealed_RejectsWithoutChangingState()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerCId, PlayerAId, PlayerBId);
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, FourCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerBId, _nowUtc);

            ChallengeRevealStatus repeatedStatus = match.RevealCard(PlayerAId, PlayerBId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.PileFullyRevealed, repeatedStatus);
            Assert.Equal(TwoCountedCards, match.Resolution.CountedCardCount);
            Assert.Equal(OneRevealedCard, GetPlayer(match, PlayerBId).RevealedCardCount);
            Assert.Equal(RoundPhase.ChallengeReady, match.Phase);
        }

        [Fact]
        public void RevealCard_Scenario2WithTwoOwnCards_SucceedsAfterOwnPileThenOtherPile()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard, SafeCard, SafeCard);
            RaiseAndConcede(match, OneCardBet, FourCardBet);

            ChallengeRevealStatus firstOwnStatus = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            ChallengeRevealStatus secondOwnStatus = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            ChallengeRevealStatus firstOtherStatus = match.RevealCard(PlayerAId, PlayerBId, _nowUtc);
            ChallengeRevealStatus secondOtherStatus = match.RevealCard(PlayerAId, PlayerBId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.Revealed, firstOwnStatus);
            Assert.Equal(ChallengeRevealStatus.Revealed, secondOwnStatus);
            Assert.Equal(ChallengeRevealStatus.Revealed, firstOtherStatus);
            Assert.Equal(ChallengeRevealStatus.ChallengeSucceeded, secondOtherStatus);
        }

        [Fact]
        public void RevealCard_Scenario2bWithCatUnderSafeCard_FailsOnSecondCardOfOtherPile()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, SafeCard, FatalCatCard, SafeCard, SafeCard, SafeCard);
            RaiseAndConcede(match, OneCardBet, FourCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerBId, _nowUtc);

            ChallengeRevealStatus catStatus = match.RevealCard(PlayerAId, PlayerBId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.ChallengeFailed, catStatus);
            Assert.Equal(RoundPhase.PunishmentPending, match.Phase);
        }

        [Fact]
        public void RevealCard_Scenario2bWhenChallengeFails_RegistersBlindPunishmentForPileOwner()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, SafeCard, FatalCatCard, SafeCard, SafeCard, SafeCard);
            RaiseAndConcede(match, OneCardBet, FourCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerBId, _nowUtc);

            match.RevealCard(PlayerAId, PlayerBId, _nowUtc);

            Assert.Equal(PlayerBId, match.PendingPunishment.ChooserPlayerId);
            Assert.Equal(PlayerAId, match.PendingPunishment.PunishedPlayerId);
            Assert.True(match.PendingPunishment.IsBlindChoice);
        }

        [Fact]
        public void RevealCard_WhenChallengeFails_ReturnsEveryPlayedCardToHands()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, FatalCatCard, SafeCard, SafeCard, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, TwoCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.All(match.Players, player => Assert.Equal(FourCardsPerPlayer, player.HandCards.Count));
            Assert.All(match.Players, player => Assert.Empty(player.PileCards));
            Assert.All(match.Players, player => Assert.Equal(NoCards, player.RevealedCardCount));
            Assert.Equal(NoChallenges, GetPlayer(match, PlayerAId).SuccessfulChallengeCount);
        }

        [Fact]
        public void RevealCard_WithOtherPileBeforeOwnPile_ReturnsOwnPileFirstWithoutChangingState()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, ThreeCardBet);

            ChallengeRevealStatus status = match.RevealCard(PlayerAId, PlayerBId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.OwnPileFirst, status);
            Assert.Equal(NoCountedCards, match.Resolution.CountedCardCount);
            Assert.All(match.Players, player => Assert.Equal(NoCards, player.RevealedCardCount));
        }

        [Fact]
        public void RevealCard_Scenario4WithCatUnderSafeCard_FailsOnCatEvenIfNumberWouldBeReached()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, FatalCatCard, SafeCard, SafeCard, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, TwoCardBet);
            ChallengeRevealStatus safeStatus = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            ChallengeRevealStatus catStatus = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.Revealed, safeStatus);
            Assert.Equal(ChallengeRevealStatus.ChallengeFailed, catStatus);
        }

        [Fact]
        public void RevealCard_Scenario4WhenBettorOwnsTheCat_RegistersOwnChoicePunishment()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, FatalCatCard, SafeCard, SafeCard, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, TwoCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.Equal(PlayerAId, match.PendingPunishment.ChooserPlayerId);
            Assert.Equal(PlayerAId, match.PendingPunishment.PunishedPlayerId);
            Assert.False(match.PendingPunishment.IsBlindChoice);
        }

        [Fact]
        public void RevealCard_Scenario4bWithBetOfOne_SucceedsWithoutRevealingTheCat()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, FatalCatCard, SafeCard, SafeCard, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, OneCardBet);

            ChallengeRevealStatus status = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.ChallengeSucceeded, status);
            Assert.Equal(SafeCard, match.Resolution.LastRevealedCard);
            Assert.Equal(OneCountedCard, match.Resolution.CountedCardCount);
            Assert.Null(match.PendingPunishment);
        }

        [Fact]
        public void RevealCard_Scenario5WithExtraLife_ConsumesItAndCountsTheCat()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerBId, PlayerCId, PlayerAId);
            match.GrantExtraLife(PlayerAId);
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard, FatalCatCard);
            RaiseAndConcede(match, OneCardBet, ThreeCardBet);

            ChallengeRevealStatus ownStatus = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            ChallengeRevealStatus catStatus = match.RevealCard(PlayerAId, PlayerBId, _nowUtc);
            ChallengeRevealStatus lastStatus = match.RevealCard(PlayerAId, PlayerCId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.Revealed, ownStatus);
            Assert.Equal(ChallengeRevealStatus.Revealed, catStatus);
            Assert.Equal(ChallengeRevealStatus.ChallengeSucceeded, lastStatus);
            Assert.False(GetPlayer(match, PlayerAId).HasExtraLife);
            Assert.Null(match.PendingPunishment);
            Assert.Equal(EightCardsPerPlayer, GetPlayer(match, PlayerBId).HandCards.Count);
        }

        [Fact]
        public void RevealCard_Scenario5bWithTableExhausted_SucceedsOnFourthReveal()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerBId, PlayerCId, PlayerAId);
            match.GrantExtraLife(PlayerAId);
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard, FatalCatCard);
            RaiseAndConcede(match, OneCardBet, FourCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerBId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerBId, _nowUtc);

            ChallengeRevealStatus lastStatus = match.RevealCard(PlayerAId, PlayerCId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.ChallengeSucceeded, lastStatus);
            Assert.Equal(OneChallenge, GetPlayer(match, PlayerAId).SuccessfulChallengeCount);
        }

        [Fact]
        public void RevealCard_Scenario5cWithSingleCatOnOwnPile_SucceedsWithConsumedCat()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            match.GrantExtraLife(PlayerAId);
            PlaceInTurn(match, FatalCatCard, SafeCard, SafeCard);
            OpenAndConcede(match, OneCardBet);

            ChallengeRevealStatus status = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.ChallengeSucceeded, status);
            Assert.Equal(FatalCatCard, match.Resolution.LastRevealedCard);
            Assert.False(GetPlayer(match, PlayerAId).HasExtraLife);
            Assert.Null(match.PendingPunishment);
        }

        [Fact]
        public void RevealCard_Scenario6WithoutExtraLife_FailsOnFirstCat()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceCatsOnOwnPileOfFirstPlayer(match);
            OpenAndConcede(match, TwoCardBet);

            ChallengeRevealStatus status = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.ChallengeFailed, status);
            Assert.Equal(PlayerAId, match.PendingPunishment.ChooserPlayerId);
            Assert.False(match.PendingPunishment.IsBlindChoice);
        }

        [Fact]
        public void RevealCard_Scenario6WithExtraLife_FailsOnSecondCatBeforeCompleting()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            match.GrantExtraLife(PlayerAId);
            PlaceCatsOnOwnPileOfFirstPlayer(match);
            OpenAndConcede(match, ThreeCardBet);
            ChallengeRevealStatus firstCatStatus = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            ChallengeRevealStatus secondCatStatus = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.Revealed, firstCatStatus);
            Assert.Equal(ChallengeRevealStatus.ChallengeFailed, secondCatStatus);
        }

        [Fact]
        public void RevealCard_Scenario6WhenChallengeFailsAfterExtraLife_KeepsExtraLifeConsumed()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            match.GrantExtraLife(PlayerAId);
            PlaceCatsOnOwnPileOfFirstPlayer(match);
            OpenAndConcede(match, ThreeCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.False(GetPlayer(match, PlayerAId).HasExtraLife);
            Assert.Equal(PlayerAId, match.PendingPunishment.ChooserPlayerId);
            Assert.False(match.PendingPunishment.IsBlindChoice);
        }

        [Fact]
        public void RevealCard_Scenario6bWithCatsOnOtherPile_RegistersBlindPunishmentForPileOwner()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerBId, PlayerCId, PlayerAId);
            match.GrantExtraLife(PlayerAId);
            PlaceInTurn(match, FatalCatCard, SafeCard, SafeCard, FatalCatCard);
            RaiseAndConcede(match, OneCardBet, ThreeCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerBId, _nowUtc);

            ChallengeRevealStatus status = match.RevealCard(PlayerAId, PlayerBId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.ChallengeFailed, status);
            Assert.Equal(PlayerBId, match.PendingPunishment.ChooserPlayerId);
            Assert.Equal(PlayerAId, match.PendingPunishment.PunishedPlayerId);
            Assert.True(match.PendingPunishment.IsBlindChoice);
        }

        [Fact]
        public void RevealCard_WithSecondSuccessInShortMode_FinishesMatchWithWinner()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaySuccessfulRound(match);

            ChallengeRevealStatus status = PlaySuccessfulRound(match);

            Assert.Equal(ChallengeRevealStatus.ChallengeSucceeded, status);
            Assert.Equal(RoundPhase.MatchFinished, match.Phase);
            Assert.Same(GetPlayer(match, PlayerAId), match.Winner);
            Assert.Equal(TwoChallenges, GetPlayer(match, PlayerAId).SuccessfulChallengeCount);
        }

        [Fact]
        public void RevealCard_WithFourthSuccessInEightCardMode_FinishesMatchWithWinner()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlayRoundsToSuccess(match, RoundsBeforeFourthWinInEightCardMode);

            ChallengeRevealStatus status = PlaySuccessfulRound(match);

            Assert.Equal(ChallengeRevealStatus.ChallengeSucceeded, status);
            Assert.Equal(RoundPhase.MatchFinished, match.Phase);
            Assert.Equal(FourChallenges, match.Winner.SuccessfulChallengeCount);
        }

        [Fact]
        public void RevealCard_WithThirdSuccessInEightCardMode_KeepsMatchInProgress()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlayRoundsToSuccess(match, RoundsBeforeThirdWinInEightCardMode);

            PlaySuccessfulRound(match);

            Assert.Equal(RoundPhase.PlacingCards, match.Phase);
            Assert.Null(match.Winner);
        }

        [Fact]
        public void RevealCard_WithoutChallenge_ReturnsNoChallengeInProgress()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);

            ChallengeRevealStatus status = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.NoChallengeInProgress, status);
        }

        [Fact]
        public void RevealCard_ByPlayerWhoIsNotTheBettor_ReturnsNotTheBettor()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, ThreeCardBet);

            ChallengeRevealStatus status = match.RevealCard(PlayerBId, PlayerBId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.NotTheBettor, status);
            Assert.Equal(NoCountedCards, match.Resolution.CountedCardCount);
        }

        [Fact]
        public void RevealCard_ByUnknownPlayer_ReturnsPlayerNotInMatch()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, ThreeCardBet);

            ChallengeRevealStatus status = match.RevealCard(UnknownPlayerId, PlayerAId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.PlayerNotInMatch, status);
        }

        [Fact]
        public void RevealCard_WithUnknownPileOwner_ReturnsPileOwnerNotInMatch()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, ThreeCardBet);

            ChallengeRevealStatus status = match.RevealCard(PlayerAId, UnknownPlayerId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.PileOwnerNotInMatch, status);
            Assert.Equal(NoCountedCards, match.Resolution.CountedCardCount);
        }

        [Fact]
        public void RevealCard_AfterSuccess_ReturnsNoChallengeInProgress()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaySuccessfulRound(match);

            ChallengeRevealStatus status = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.NoChallengeInProgress, status);
        }

        [Fact]
        public void RevealCard_WithPunishmentPending_ReturnsNoChallengeInProgress()
        {
            MatchState match = CreateMatchWithPunishmentPending();

            ChallengeRevealStatus status = match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            Assert.Equal(ChallengeRevealStatus.NoChallengeInProgress, status);
        }

        [Fact]
        public void PlaceCard_WithPunishmentPending_ReturnsPunishmentPending()
        {
            MatchState match = CreateMatchWithPunishmentPending();

            CardPlacementStatus status = match.PlaceCard(PlayerAId, SafeCard);

            Assert.Equal(CardPlacementStatus.PunishmentPending, status);
            Assert.Equal(FourCardsPerPlayer, GetPlayer(match, PlayerAId).HandCards.Count);
        }

        [Fact]
        public void OpenBet_WithPunishmentPending_ReturnsPunishmentPending()
        {
            MatchState match = CreateMatchWithPunishmentPending();

            BetActionStatus status = match.OpenBet(PlayerAId, OneCardBet);

            Assert.Equal(BetActionStatus.PunishmentPending, status);
            Assert.Equal(RoundPhase.PunishmentPending, match.Phase);
        }

        [Fact]
        public void RaiseBet_WithPunishmentPending_ReturnsPunishmentPending()
        {
            MatchState match = CreateMatchWithPunishmentPending();

            BetActionStatus status = match.RaiseBet(PlayerAId, SpareRaiseValue);

            Assert.Equal(BetActionStatus.PunishmentPending, status);
        }

        [Fact]
        public void WithdrawFromBet_WithPunishmentPending_ReturnsPunishmentPending()
        {
            MatchState match = CreateMatchWithPunishmentPending();

            BetActionStatus status = match.WithdrawFromBet(PlayerAId);

            Assert.Equal(BetActionStatus.PunishmentPending, status);
        }

        [Fact]
        public void PlaceCard_WithMatchFinished_ReturnsMatchFinished()
        {
            MatchState match = CreateFinishedShortMatch();

            CardPlacementStatus status = match.PlaceCard(PlayerAId, SafeCard);

            Assert.Equal(CardPlacementStatus.MatchFinished, status);
        }

        [Fact]
        public void OpenBet_WithMatchFinished_ReturnsMatchFinished()
        {
            MatchState match = CreateFinishedShortMatch();

            BetActionStatus status = match.OpenBet(PlayerAId, OneCardBet);

            Assert.Equal(BetActionStatus.MatchFinished, status);
        }

        [Fact]
        public void Resolution_BeforeAnyChallenge_IsNull()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);

            Assert.Null(match.Resolution);
            Assert.Null(match.PendingPunishment);
            Assert.Null(match.Winner);
        }

        [Fact]
        public void Resolution_WhenChallengeIsReady_StartsWithoutCountedCards()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard);

            OpenAndConcede(match, ThreeCardBet);

            Assert.Equal(NoCountedCards, match.Resolution.CountedCardCount);
            Assert.Null(match.Resolution.LastRevealedCard);
            Assert.Null(match.Resolution.LastRevealedPlayerId);
        }

        [Fact]
        public void RevealCard_WithSafeCard_RecordsLastRevealedCardAndItsOwner()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, ThreeCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            match.RevealCard(PlayerAId, PlayerCId, _nowUtc);

            Assert.Equal(SafeCard, match.Resolution.LastRevealedCard);
            Assert.Equal(PlayerCId, match.Resolution.LastRevealedPlayerId);
            Assert.Equal(TwoCountedCards, match.Resolution.CountedCardCount);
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
            MatchPlayer foundPlayer = null;

            foreach (MatchPlayer player in match.Players)
            {
                if (player.PlayerId == playerId)
                {
                    foundPlayer = player;
                }
            }

            return foundPlayer;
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

        private static void RaiseAndConcede(MatchState match, int openingBet, int raisedBet)
        {
            match.OpenBet(match.PlayerInTurn.PlayerId, openingBet);
            match.RaiseBet(match.PlayerInTurn.PlayerId, raisedBet);
            WithdrawUntilChallengeReady(match);
        }

        private static void PlaceCatsOnOwnPileOfFirstPlayer(MatchState match)
        {
            PlaceInTurn(
                match,
                SafeCard,
                SafeCard,
                SafeCard,
                FatalCatCard,
                SafeCard,
                SafeCard,
                FatalCatCard,
                SafeCard,
                SafeCard);
        }

        private static ChallengeRevealStatus PlaySuccessfulRound(MatchState match)
        {
            PlaceInTurn(match, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, ThreeCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerBId, _nowUtc);
            ChallengeRevealStatus lastStatus = match.RevealCard(PlayerAId, PlayerCId, _nowUtc);

            return lastStatus;
        }

        private static void PlayRoundsToSuccess(MatchState match, int roundCount)
        {
            for (int roundIndex = 0; roundIndex < roundCount; roundIndex++)
            {
                PlaySuccessfulRound(match);
            }
        }

        private static MatchState CreateMatchWithPunishmentPending()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlaceInTurn(match, FatalCatCard, SafeCard, SafeCard, SafeCard, SafeCard, SafeCard);
            OpenAndConcede(match, TwoCardBet);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);
            match.RevealCard(PlayerAId, PlayerAId, _nowUtc);

            return match;
        }

        private static MatchState CreateFinishedShortMatch()
        {
            MatchState match = CreateMatch(FourCardsPerPlayer, PlayerAId, PlayerBId, PlayerCId);
            PlayRoundsToSuccess(match, RoundsToFinishShortMatch);

            return match;
        }
    }
}
