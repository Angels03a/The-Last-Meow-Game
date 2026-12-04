using System;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    public class MatchStateExtraLifeTests
    {
        private const int FourCardsPerPlayer = 4;
        private const int SixCardsPerPlayer = 6;
        private const int EightCardsPerPlayer = 8;
        private const int FirstPlayerId = 1;
        private const int SecondPlayerId = 2;
        private const int ThirdPlayerId = 3;
        private const int UnknownPlayerId = 99;
        private const int OneCardBet = 1;

        private static readonly DateTime _nowUtc = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void GrantExtraLife_WithEightCardMode_GrantsItToThePlayer()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer);

            ExtraLifeStatus status = match.GrantExtraLife(FirstPlayerId);

            Assert.Equal(ExtraLifeStatus.Granted, status);
            Assert.True(match.Players[0].HasExtraLife);
            Assert.Equal(EightCardsPerPlayer, match.Players[0].Lives);
        }

        [Theory]
        [InlineData(FourCardsPerPlayer)]
        [InlineData(SixCardsPerPlayer)]
        public void GrantExtraLife_WithModeWithoutExtraLife_ReturnsModeDoesNotAllowExtraLife(int cardsPerPlayerCount)
        {
            MatchState match = CreateMatch(cardsPerPlayerCount);

            ExtraLifeStatus status = match.GrantExtraLife(FirstPlayerId);

            Assert.Equal(ExtraLifeStatus.ModeDoesNotAllowExtraLife, status);
            Assert.False(match.Players[0].HasExtraLife);
        }

        [Fact]
        public void GrantExtraLife_WithAnotherPlayerAfterTheFirst_ReturnsExtraLifeAlreadyGranted()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer);
            match.GrantExtraLife(FirstPlayerId);

            ExtraLifeStatus status = match.GrantExtraLife(SecondPlayerId);

            Assert.Equal(ExtraLifeStatus.ExtraLifeAlreadyGranted, status);
            Assert.False(match.Players[1].HasExtraLife);
        }

        [Fact]
        public void GrantExtraLife_WithTheSamePlayerTwice_DoesNotAccumulateIt()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer);
            match.GrantExtraLife(FirstPlayerId);

            ExtraLifeStatus status = match.GrantExtraLife(FirstPlayerId);

            Assert.Equal(ExtraLifeStatus.ExtraLifeAlreadyGranted, status);
            Assert.True(match.Players[0].HasExtraLife);
        }

        [Fact]
        public void GrantExtraLife_AfterTheExtraLifeWasConsumed_ReturnsExtraLifeAlreadyGranted()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer);
            match.GrantExtraLife(FirstPlayerId);
            match.PlaceCard(FirstPlayerId, CardKind.FatalCat);
            match.PlaceCard(SecondPlayerId, CardKind.Safe);
            match.PlaceCard(ThirdPlayerId, CardKind.Safe);
            match.OpenBet(FirstPlayerId, OneCardBet);
            match.WithdrawFromBet(SecondPlayerId);
            match.WithdrawFromBet(ThirdPlayerId);
            match.RevealCard(FirstPlayerId, FirstPlayerId, _nowUtc);

            ExtraLifeStatus status = match.GrantExtraLife(SecondPlayerId);

            Assert.Equal(ExtraLifeStatus.ExtraLifeAlreadyGranted, status);
            Assert.False(match.Players[0].HasExtraLife);
            Assert.False(match.Players[1].HasExtraLife);
        }

        [Fact]
        public void GrantExtraLife_WithUnknownPlayer_ReturnsPlayerNotInMatch()
        {
            MatchState match = CreateMatch(EightCardsPerPlayer);

            ExtraLifeStatus status = match.GrantExtraLife(UnknownPlayerId);

            Assert.Equal(ExtraLifeStatus.PlayerNotInMatch, status);
        }

        private static MatchState CreateMatch(int cardsPerPlayerCount)
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                cardsPerPlayerCount,
                out MatchModeRules modeRules));
            Assert.True(MatchState.TryCreate(
                modeRules,
                new[] { FirstPlayerId, SecondPlayerId, ThirdPlayerId },
                out MatchState match));

            return match;
        }
    }
}
