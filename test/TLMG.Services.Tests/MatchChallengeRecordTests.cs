using System.Linq;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    /// <summary>Tests the last challenge outcome stored by the registry after the engine moves on.</summary>
    public class MatchChallengeRecordTests
    {
        private const int BettorUserId = 1;
        private const int OtherUserId = 2;
        private const int PromisedCount = 2;
        private const int SingleCard = 1;

        /// <summary>Checks Begin_WithBettorAndPromise_StartsInProgressWithoutCards.</summary>
        [Fact]
        public void Begin_WithBettorAndPromise_StartsInProgressWithoutCards()
        {
            // Arrange & Act
            MatchChallengeRecord record = MatchChallengeRecord.Begin(BettorUserId, PromisedCount);

            // Assert
            Assert.Equal(MatchChallengeStatus.InProgress, record.ChallengeStatus);
            Assert.Equal(BettorUserId, record.BettorUserId);
            Assert.Equal(PromisedCount, record.PromisedCount);
            Assert.Empty(record.RevealedCards);
            Assert.Equal(MatchPunishmentResolution.None, record.PunishmentResolution);
        }

        /// <summary>Checks RecordReveal_WithSeveralCards_KeepsOrderAndOwners.</summary>
        [Fact]
        public void RecordReveal_WithSeveralCards_KeepsOrderAndOwners()
        {
            // Arrange
            MatchChallengeRecord record = MatchChallengeRecord.Begin(BettorUserId, PromisedCount);

            // Act
            record.RecordReveal(BettorUserId, MatchCardKind.Safe);
            record.RecordReveal(OtherUserId, MatchCardKind.FatalCat);

            // Assert
            int[] owners = record.RevealedCards.Select(card => card.PileOwnerUserId).ToArray();
            Assert.Equal(new[] { BettorUserId, OtherUserId }, owners);
            Assert.Equal(MatchCardKind.FatalCat, record.RevealedCards.Last().Card);
        }

        /// <summary>Checks MarkSucceeded_AfterReveals_LeavesNoPunishment.</summary>
        [Fact]
        public void MarkSucceeded_AfterReveals_LeavesNoPunishment()
        {
            // Arrange
            MatchChallengeRecord record = MatchChallengeRecord.Begin(BettorUserId, PromisedCount);

            // Act
            record.MarkSucceeded();

            // Assert
            Assert.Equal(MatchChallengeStatus.Succeeded, record.ChallengeStatus);
            Assert.Equal(MatchPunishmentResolution.None, record.PunishmentResolution);
        }

        /// <summary>Checks MarkFailed_ThenResolvePunishment_KeepsWhoChoseAndHowItEnded.</summary>
        [Fact]
        public void MarkFailed_ThenResolvePunishment_KeepsWhoChoseAndHowItEnded()
        {
            // Arrange
            MatchChallengeRecord record = MatchChallengeRecord.Begin(BettorUserId, PromisedCount);
            record.MarkFailed(OtherUserId, BettorUserId, MatchPunishmentResolution.Pending);

            // Act
            record.ResolvePunishment(MatchPunishmentResolution.ChosenByChooser);

            // Assert
            Assert.Equal(MatchChallengeStatus.Failed, record.ChallengeStatus);
            Assert.Equal(OtherUserId, record.PunishmentChooserUserId);
            Assert.Equal(BettorUserId, record.PunishedUserId);
            Assert.Equal(MatchPunishmentResolution.ChosenByChooser, record.PunishmentResolution);
        }

        /// <summary>Checks MarkFailed_WithSingleLife_RecordsNoChoice.</summary>
        [Fact]
        public void MarkFailed_WithSingleLife_RecordsNoChoice()
        {
            // Arrange
            MatchChallengeRecord record = MatchChallengeRecord.Begin(BettorUserId, SingleCard);

            // Act
            record.MarkFailed(BettorUserId, BettorUserId, MatchPunishmentResolution.SingleLifeNoChoice);

            // Assert
            Assert.Equal(MatchPunishmentResolution.SingleLifeNoChoice, record.PunishmentResolution);
        }
    }
}
