using Xunit;

using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Services.Match;

namespace TLMG.Services.Tests
{
    public class MatchBetErrorKeyTests
    {
        private const int UndefinedStatusValue = 99;

        [Fact]
        public void FindErrorKey_WithAcceptedBetStatus_ReturnsNull()
        {
            string errorKey = MatchErrorKeys.FindErrorKey(BetActionStatus.Accepted);

            Assert.Null(errorKey);
        }

        [Theory]
        [InlineData(BetActionStatus.PlayerNotInMatch, MatchErrorKeys.NotInMatch)]
        [InlineData(BetActionStatus.NotPlayersTurn, MatchErrorKeys.NotYourTurn)]
        [InlineData(BetActionStatus.BetInProgress, MatchErrorKeys.BetInProgress)]
        [InlineData(BetActionStatus.NoBetInProgress, MatchErrorKeys.NoBetInProgress)]
        [InlineData(BetActionStatus.TableEmpty, MatchErrorKeys.TableEmpty)]
        [InlineData(BetActionStatus.EmptyHandRequiresBetOfOne, MatchErrorKeys.EmptyHandBet)]
        [InlineData(BetActionStatus.BetValueNotValid, MatchErrorKeys.BetValueNotValid)]
        [InlineData(BetActionStatus.NoCardPlacedInRound, MatchErrorKeys.NoCardPlaced)]
        [InlineData(BetActionStatus.PunishmentPending, MatchErrorKeys.PunishmentPending)]
        [InlineData(BetActionStatus.MatchFinished, MatchErrorKeys.MatchFinished)]
        public void FindErrorKey_WithRejectedBetStatus_ReturnsItsOwnKey(
            BetActionStatus betStatus,
            string expectedErrorKey)
        {
            string errorKey = MatchErrorKeys.FindErrorKey(betStatus);

            Assert.Equal(expectedErrorKey, errorKey);
        }

        [Fact]
        public void FindErrorKey_WithUnknownBetStatus_ReturnsUnexpectedError()
        {
            BetActionStatus unknownStatus = (BetActionStatus)UndefinedStatusValue;

            string errorKey = MatchErrorKeys.FindErrorKey(unknownStatus);

            Assert.Equal(ErrorKeys.Common.Unexpected, errorKey);
        }

        [Fact]
        public void BetActionStatus_Members_AreElevenSoTheMapStaysInSync()
        {
            const int EngineStatusCount = 11;

            int statusCount = System.Enum.GetNames(typeof(BetActionStatus)).Length;

            Assert.Equal(EngineStatusCount, statusCount);
        }
    }
}
