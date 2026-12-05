using System;

using Xunit;

using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Services.Match;

namespace TLMG.Services.Tests
{
    public class MatchChallengeErrorKeyTests
    {
        private const int RevealStatusCount = 10;
        private const int PunishmentStatusCount = 16;

        [Theory]
        [InlineData(ChallengeRevealStatus.Revealed)]
        [InlineData(ChallengeRevealStatus.ChallengeSucceeded)]
        [InlineData(ChallengeRevealStatus.ChallengeFailed)]
        public void FindErrorKey_WithAcceptedRevealStatus_ReturnsNull(ChallengeRevealStatus revealStatus)
        {
            string errorKey = MatchErrorKeys.FindErrorKey(revealStatus);

            Assert.Null(errorKey);
        }

        [Theory]
        [InlineData(ChallengeRevealStatus.PlayerNotInMatch, MatchErrorKeys.NotInMatch)]
        [InlineData(ChallengeRevealStatus.NoChallengeInProgress, MatchErrorKeys.NoChallenge)]
        [InlineData(ChallengeRevealStatus.NotTheBettor, MatchErrorKeys.NotTheBettor)]
        [InlineData(ChallengeRevealStatus.PileOwnerNotInMatch, MatchErrorKeys.PileOwnerNotInMatch)]
        [InlineData(ChallengeRevealStatus.OwnPileFirst, MatchErrorKeys.OwnPileFirst)]
        [InlineData(ChallengeRevealStatus.PileFullyRevealed, MatchErrorKeys.PileEmpty)]
        public void FindErrorKey_WithRejectedRevealStatus_ReturnsItsOwnKey(
            ChallengeRevealStatus revealStatus, string expectedErrorKey)
        {
            string errorKey = MatchErrorKeys.FindErrorKey(revealStatus);

            Assert.Equal(expectedErrorKey, errorKey);
        }

        [Fact]
        public void FindErrorKey_WithCardRemovedStatus_ReturnsNull()
        {
            string errorKey = MatchErrorKeys.FindErrorKey(PunishmentStatus.CardRemoved);

            Assert.Null(errorKey);
        }

        [Theory]
        [InlineData(PunishmentStatus.PlayerNotInMatch, MatchErrorKeys.NotInMatch)]
        [InlineData(PunishmentStatus.NoPunishmentPending, MatchErrorKeys.NoPunishmentPending)]
        [InlineData(PunishmentStatus.NotTheChooser, MatchErrorKeys.NotTheChooser)]
        [InlineData(PunishmentStatus.CardIndexNotValid, MatchErrorKeys.CardIndexNotValid)]
        public void FindErrorKey_WithRejectedPunishmentStatus_ReturnsItsOwnKey(
            PunishmentStatus punishmentStatus, string expectedErrorKey)
        {
            string errorKey = MatchErrorKeys.FindErrorKey(punishmentStatus);

            Assert.Equal(expectedErrorKey, errorKey);
        }

        [Theory]
        [InlineData(PunishmentStatus.Suspended)]
        [InlineData(PunishmentStatus.Resumed)]
        [InlineData(PunishmentStatus.DeadlineExpired)]
        [InlineData(PunishmentStatus.DeadlineNotReached)]
        [InlineData(PunishmentStatus.PunishmentSuspended)]
        [InlineData(PunishmentStatus.PunishmentNotSuspended)]
        [InlineData(PunishmentStatus.NotThePunished)]
        public void FindErrorKey_WithStatusesOfTheReconnectionWindow_ReturnsUnexpectedError(
            PunishmentStatus punishmentStatus)
        {
            string errorKey = MatchErrorKeys.FindErrorKey(punishmentStatus);

            Assert.Equal(ErrorKeys.Common.Unexpected, errorKey);
        }

        [Fact]
        public void FindErrorKey_WithServerTimeOutsideUtc_RejectsRevealAsUnexpected()
        {
            Assert.False(MatchErrorKeys.IsAcceptedReveal(ChallengeRevealStatus.TimeNotUtc));
            Assert.Equal(ErrorKeys.Common.Unexpected, MatchErrorKeys.FindErrorKey(ChallengeRevealStatus.TimeNotUtc));
        }

        [Theory]
        [InlineData(PunishmentStatus.RandomIndexNotValid)]
        [InlineData(PunishmentStatus.TimeNotUtc)]
        [InlineData(PunishmentStatus.MissingRandomSelector)]
        [InlineData(PunishmentStatus.DeadlineOutOfRange)]
        public void FindErrorKey_WithInfrastructureRejection_ReturnsUnexpectedError(PunishmentStatus status)
        {
            string errorKey = MatchErrorKeys.FindErrorKey(status);

            Assert.Equal(ErrorKeys.Common.Unexpected, errorKey);
        }

        [Fact]
        public void EngineStatuses_Members_KeepTheMapsInSync()
        {
            int revealCount = Enum.GetNames(typeof(ChallengeRevealStatus)).Length;
            int punishmentCount = Enum.GetNames(typeof(PunishmentStatus)).Length;

            Assert.Equal(8, (int)ChallengeRevealStatus.PileFullyRevealed);
            Assert.Equal(12, (int)PunishmentStatus.RandomIndexNotValid);
            Assert.Equal(RevealStatusCount, revealCount);
            Assert.Equal(PunishmentStatusCount, punishmentCount);
        }
    }
}