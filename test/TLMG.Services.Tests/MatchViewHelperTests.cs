using System;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Services.Helpers;
using TLMG.Services.Match;

namespace TLMG.Services.Tests
{
    public class MatchViewHelperTests
    {
        private const int UndefinedCardValue = 99;

        [Fact]
        public void FindErrorKey_WithPlacedStatus_ReturnsNull()
        {
            CardPlacementStatus placementStatus = CardPlacementStatus.Placed;

            string errorKey = MatchErrorKeys.FindErrorKey(placementStatus);

            Assert.Null(errorKey);
        }

        [Theory]
        [InlineData(CardPlacementStatus.PlayerNotInMatch, MatchErrorKeys.NotInMatch)]
        [InlineData(CardPlacementStatus.BetInProgress, MatchErrorKeys.BetInProgress)]
        [InlineData(CardPlacementStatus.NotPlayersTurn, MatchErrorKeys.NotYourTurn)]
        [InlineData(CardPlacementStatus.HandEmpty, MatchErrorKeys.HandEmpty)]
        [InlineData(CardPlacementStatus.CardNotInHand, MatchErrorKeys.CardNotInHand)]
        [InlineData(CardPlacementStatus.PunishmentPending, MatchErrorKeys.PunishmentPending)]
        [InlineData(CardPlacementStatus.MatchFinished, MatchErrorKeys.MatchFinished)]
        public void FindErrorKey_WithRejectedStatus_ReturnsItsOwnKey(
            CardPlacementStatus placementStatus,
            string expectedErrorKey)
        {
            string errorKey = MatchErrorKeys.FindErrorKey(placementStatus);

            Assert.Equal(expectedErrorKey, errorKey);
        }

        [Fact]
        public void FindErrorKey_WithUnknownStatus_ReturnsUnexpectedError()
        {
            CardPlacementStatus unknownStatus = (CardPlacementStatus)UndefinedCardValue;

            string errorKey = MatchErrorKeys.FindErrorKey(unknownStatus);

            Assert.Equal(ErrorKeys.Common.Unexpected, errorKey);
        }

        [Theory]
        [InlineData(RoundPhase.PlacingCards, MatchRoundPhase.PlacingCards)]
        [InlineData(RoundPhase.Betting, MatchRoundPhase.Betting)]
        [InlineData(RoundPhase.ChallengeReady, MatchRoundPhase.ChallengeReady)]
        [InlineData(RoundPhase.PunishmentPending, MatchRoundPhase.PunishmentPending)]
        [InlineData(RoundPhase.MatchFinished, MatchRoundPhase.MatchFinished)]
        public void ConvertToContractPhase_WithEnginePhase_ReturnsSameNamedPhase(
            RoundPhase enginePhase,
            MatchRoundPhase expectedPhase)
        {
            MatchRoundPhase contractPhase = MatchViewHelper.ConvertToContractPhase(enginePhase);

            Assert.Equal(expectedPhase, contractPhase);
        }

        [Theory]
        [InlineData(CardKind.Safe, MatchCardKind.Safe)]
        [InlineData(CardKind.FatalCat, MatchCardKind.FatalCat)]
        public void ConvertToContractCard_WithEngineCard_ReturnsSameNamedCard(
            CardKind engineCard,
            MatchCardKind expectedCard)
        {
            MatchCardKind contractCard = MatchViewHelper.ConvertToContractCard(engineCard);

            Assert.Equal(expectedCard, contractCard);
        }

        [Theory]
        [InlineData(MatchCardKind.Safe, CardKind.Safe)]
        [InlineData(MatchCardKind.FatalCat, CardKind.FatalCat)]
        public void TryConvertToEngineCard_WithDefinedCard_ReturnsEngineCard(
            MatchCardKind contractCard,
            CardKind expectedCard)
        {
            CardKind engineCard;

            bool isValid = MatchViewHelper.TryConvertToEngineCard(contractCard, out engineCard);

            Assert.True(isValid);
            Assert.Equal(expectedCard, engineCard);
        }

        [Fact]
        public void TryConvertToEngineCard_WithUndefinedCard_ReturnsFalse()
        {
            CardKind engineCard;

            bool isValid = MatchViewHelper.TryConvertToEngineCard((MatchCardKind)UndefinedCardValue, out engineCard);

            Assert.False(isValid);
        }

        [Theory]
        [InlineData(typeof(RoundPhase), typeof(MatchRoundPhase))]
        [InlineData(typeof(CardKind), typeof(MatchCardKind))]
        public void ContractEnums_AgainstEngineEnums_HaveSameMemberCount(Type engineEnum, Type contractEnum)
        {
            int engineCount = Enum.GetNames(engineEnum).Length;
            int contractCount = Enum.GetNames(contractEnum).Length;

            Assert.Equal(engineCount, contractCount);
        }

        [Fact]
        public void CardPlacementStatus_Members_AreEightSoMappingStaysInSync()
        {
            const int EngineStatusCount = 8;

            int statusCount = Enum.GetNames(typeof(CardPlacementStatus)).Length;

            Assert.Equal(EngineStatusCount, statusCount);
        }
    }
}
