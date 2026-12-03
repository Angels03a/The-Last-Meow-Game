using System;
using System.Collections.Generic;

namespace TLMG.Domain.Engine
{
    public sealed partial class MatchState
    {
        private const int MinimumRandomCardCount = 1;
        private const int InvalidRandomCardIndex = -1;

        public PendingPunishment LastPunishment { get; private set; }

        public IReadOnlyList<MatchPlayer> EliminatedPlayers { get; }

        public PunishmentStatus ChoosePunishmentCard(int playerId, int cardIndex, DateTime nowUtc)
        {
            ValidateUtc(nowUtc);
            PunishmentStatus punishmentStatus = ValidatePunishmentActor(playerId, PunishmentStatus.CardRemoved);

            if (punishmentStatus == PunishmentStatus.CardRemoved)
            {
                punishmentStatus = PendingPunishment.ValidateChoice(playerId, cardIndex, nowUtc);

                if (punishmentStatus == PunishmentStatus.CardRemoved)
                {
                    ApplyPunishment(cardIndex);
                }
            }

            return punishmentStatus;
        }

        public PunishmentStatus ExpirePunishment(DateTime nowUtc, Func<int, int> pickRandomIndex)
        {
            ValidateUtc(nowUtc);

            if (pickRandomIndex == null)
            {
                throw new ArgumentNullException(nameof(pickRandomIndex));
            }

            PunishmentStatus punishmentStatus = PunishmentStatus.NoPunishmentPending;

            if (Phase == RoundPhase.PunishmentPending)
            {
                punishmentStatus = PendingPunishment.ValidateExpiration(nowUtc);

                if (punishmentStatus == PunishmentStatus.CardRemoved)
                {
                    punishmentStatus = ResolvePunishmentAtRandom(pickRandomIndex);
                }
            }

            return punishmentStatus;
        }

        public PunishmentStatus SuspendPunishment(int playerId, DateTime nowUtc)
        {
            ValidateUtc(nowUtc);
            PunishmentStatus punishmentStatus = ValidatePunishmentActor(playerId, PunishmentStatus.Suspended);

            if (punishmentStatus == PunishmentStatus.Suspended)
            {
                punishmentStatus = PendingPunishment.Suspend(playerId, nowUtc);
            }

            return punishmentStatus;
        }

        public PunishmentStatus ResumePunishment(int playerId, DateTime nowUtc, Func<int, int> chooseRandomCardIndex)
        {
            ValidateUtc(nowUtc);

            if (chooseRandomCardIndex == null)
            {
                throw new ArgumentNullException(nameof(chooseRandomCardIndex));
            }

            PunishmentStatus punishmentStatus = ValidatePunishmentActor(playerId, PunishmentStatus.Resumed);

            if (punishmentStatus == PunishmentStatus.Resumed)
            {
                punishmentStatus = PendingPunishment.ValidateResume(playerId);

                if (punishmentStatus == PunishmentStatus.Resumed)
                {
                    punishmentStatus = ContinueResumedPunishment(playerId, nowUtc, chooseRandomCardIndex);
                }
            }

            return punishmentStatus;
        }

        private PunishmentStatus ValidatePunishmentActor(int playerId, PunishmentStatus allowedStatus)
        {
            PunishmentStatus punishmentStatus = allowedStatus;

            if (FindPlayer(playerId) == null)
            {
                punishmentStatus = PunishmentStatus.PlayerNotInMatch;
            }
            else if (Phase != RoundPhase.PunishmentPending)
            {
                punishmentStatus = PunishmentStatus.NoPunishmentPending;
            }

            return punishmentStatus;
        }

        private PunishmentStatus ContinueResumedPunishment(int playerId, DateTime nowUtc,
            Func<int, int> chooseRandomCardIndex)
        {
            PunishmentStatus punishmentStatus;

            if (FindPlayer(PendingPunishment.ChooserPlayerId) == null)
            {
                punishmentStatus = ResolvePunishmentAtRandom(chooseRandomCardIndex);
            }
            else
            {
                punishmentStatus = PendingPunishment.Resume(playerId, nowUtc);
            }

            return punishmentStatus;
        }

        private PunishmentStatus ResolvePunishmentAtRandom(Func<int, int> pickRandomIndex)
        {
            int cardIndex;
            bool hasValidIndex = TryPickRandomCardIndex(pickRandomIndex, out cardIndex);
            PunishmentStatus punishmentStatus = PunishmentStatus.RandomIndexNotValid;

            if (hasValidIndex)
            {
                ApplyPunishment(cardIndex);
                punishmentStatus = PunishmentStatus.CardRemoved;
            }

            return punishmentStatus;
        }

        private bool TryPickRandomCardIndex(Func<int, int> pickRandomIndex, out int cardIndex)
        {
            cardIndex = InvalidRandomCardIndex;
            bool hasValidIndex = false;
            int cardCount = PendingPunishment.PunishedCardCount;

            if (cardCount >= MinimumRandomCardCount)
            {
                cardIndex = pickRandomIndex(cardCount);
                hasValidIndex = PendingPunishment.IsValidCardIndex(cardIndex);
            }

            return hasValidIndex;
        }

        private void ApplyPunishment(int cardIndex)
        {
            PendingPunishment punishment = PendingPunishment;
            punishment.RemoveCard(cardIndex);
            LastPunishment = punishment;
            PendingPunishment = null;

            if (punishment.PunishedPlayer.IsEliminated)
            {
                _eliminatedPlayers.Add(punishment.PunishedPlayer);
            }

            if (HasSinglePlayerInPlay())
            {
                ResetBetting();
                FinishWithLastPlayerInPlay();
            }
            else
            {
                StartNextRound();
            }
        }
    }
}