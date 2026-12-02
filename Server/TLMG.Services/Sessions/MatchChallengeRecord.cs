using System.Collections.Generic;

using TLMG.Contracts.DataContracts;

namespace TLMG.Services.Sessions
{
    internal sealed class MatchChallengeRecord
    {
        private readonly List<MatchRevealedCardView> _revealedCards = new List<MatchRevealedCardView>();

        private MatchChallengeRecord(int bettorUserId, int promisedCount)
        {
            BettorUserId = bettorUserId;
            PromisedCount = promisedCount;
            ChallengeStatus = MatchChallengeStatus.InProgress;
            PunishmentResolution = MatchPunishmentResolution.None;
        }

        internal int BettorUserId { get; }

        internal int PromisedCount { get; }

        internal MatchChallengeStatus ChallengeStatus { get; private set; }

        internal IReadOnlyList<MatchRevealedCardView> RevealedCards => _revealedCards.AsReadOnly();

        internal int PunishedUserId { get; private set; }

        internal int PunishmentChooserUserId { get; private set; }

        internal MatchPunishmentResolution PunishmentResolution { get; private set; }

        internal static MatchChallengeRecord Begin(int bettorUserId, int promisedCount)
        {
            MatchChallengeRecord challengeRecord = new MatchChallengeRecord(bettorUserId, promisedCount);

            return challengeRecord;
        }

        internal void RecordReveal(int pileOwnerUserId, MatchCardKind card)
        {
            _revealedCards.Add(new MatchRevealedCardView { PileOwnerUserId = pileOwnerUserId, Card = card });
        }

        internal void MarkSucceeded()
        {
            ChallengeStatus = MatchChallengeStatus.Succeeded;
        }

        internal void MarkFailed(int chooserUserId, int punishedUserId, MatchPunishmentResolution resolution)
        {
            ChallengeStatus = MatchChallengeStatus.Failed;
            PunishmentChooserUserId = chooserUserId;
            PunishedUserId = punishedUserId;
            PunishmentResolution = resolution;
        }

        internal void ResolvePunishment(MatchPunishmentResolution resolution)
        {
            PunishmentResolution = resolution;
        }
    }
}