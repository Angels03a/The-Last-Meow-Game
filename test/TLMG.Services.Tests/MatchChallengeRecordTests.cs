using System.Linq;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class MatchChallengeRecordTests
    {
        private const int BettorUserId = 1;
        private const int OtherUserId = 2;
        private const int PromisedCount = 2;
        private const int SingleCard = 1;

        [Fact]
        public void Begin_WithBettorAndPromise_StartsInProgressWithoutCards()
        {
            MatchChallengeRecord record = MatchChallengeRecord.Begin(BettorUserId, PromisedCount);

            Assert.Equal(MatchChallengeStatus.InProgress, record.ChallengeStatus);
            Assert.Equal(BettorUserId, record.BettorUserId);
            Assert.Equal(PromisedCount, record.PromisedCount);
            Assert.Empty(record.RevealedCards);
            Assert.Equal(MatchPunishmentResolution.None, record.PunishmentResolution);
        }

        [Fact]
        public void RecordReveal_WithSeveralCards_KeepsOrderAndOwners()
        {
            MatchChallengeRecord record = MatchChallengeRecord.Begin(BettorUserId, PromisedCount);

            record.RecordReveal(BettorUserId, MatchCardKind.Safe);
            record.RecordReveal(OtherUserId, MatchCardKind.FatalCat);

            int[] owners = record.RevealedCards.Select(card => card.PileOwnerUserId).ToArray();
            Assert.Equal(new[] { BettorUserId, OtherUserId }, owners);
            Assert.Equal(MatchCardKind.FatalCat, record.RevealedCards.Last().Card);
        }

        [Fact]
        public void MarkSucceeded_AfterReveals_LeavesNoPunishment()
        {
            MatchChallengeRecord record = MatchChallengeRecord.Begin(BettorUserId, PromisedCount);

            record.MarkSucceeded();

            Assert.Equal(MatchChallengeStatus.Succeeded, record.ChallengeStatus);
            Assert.Equal(MatchPunishmentResolution.None, record.PunishmentResolution);
        }

        [Fact]
        public void MarkFailed_ThenResolvePunishment_KeepsWhoChoseAndHowItEnded()
        {
            MatchChallengeRecord record = MatchChallengeRecord.Begin(BettorUserId, PromisedCount);
            record.MarkFailed(OtherUserId, BettorUserId, MatchPunishmentResolution.Pending);

            record.ResolvePunishment(MatchPunishmentResolution.ChosenByChooser);

            Assert.Equal(MatchChallengeStatus.Failed, record.ChallengeStatus);
            Assert.Equal(OtherUserId, record.PunishmentChooserUserId);
            Assert.Equal(BettorUserId, record.PunishedUserId);
            Assert.Equal(MatchPunishmentResolution.ChosenByChooser, record.PunishmentResolution);
        }

        [Fact]
        public void MarkFailed_WithSingleLife_RecordsNoChoice()
        {
            MatchChallengeRecord record = MatchChallengeRecord.Begin(BettorUserId, SingleCard);

            record.MarkFailed(BettorUserId, BettorUserId, MatchPunishmentResolution.SingleLifeNoChoice);

            Assert.Equal(MatchPunishmentResolution.SingleLifeNoChoice, record.PunishmentResolution);
        }
    }
}
