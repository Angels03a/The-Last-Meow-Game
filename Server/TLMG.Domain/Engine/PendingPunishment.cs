using System;

namespace TLMG.Domain.Engine
{
    public sealed class PendingPunishment
    {
        private const int FirstCardIndex = 0;

        private readonly MatchPlayer _punishedPlayer;

        internal PendingPunishment(
            int chooserPlayerId,
            MatchPlayer punishedPlayer,
            bool isBlindChoice,
            DateTime deadlineUtc)
        {
            ChooserPlayerId = chooserPlayerId;
            _punishedPlayer = punishedPlayer;
            IsBlindChoice = isBlindChoice;
            DeadlineUtc = deadlineUtc;
        }

        public int ChooserPlayerId { get; }

        public int PunishedPlayerId => _punishedPlayer.PlayerId;

        public bool IsBlindChoice { get; }

        public DateTime? DeadlineUtc { get; private set; }

        public TimeSpan? RemainingTime { get; private set; }

        public CardKind? RemovedCard { get; private set; }

        internal MatchPlayer PunishedPlayer => _punishedPlayer;

        internal int PunishedCardCount => _punishedPlayer.HandCards.Count;

        internal bool IsSuspended => RemainingTime.HasValue;

        internal bool HasExpired(DateTime nowUtc)
        {
            return DeadlineUtc.HasValue && nowUtc >= DeadlineUtc.Value;
        }

        internal bool IsValidCardIndex(int cardIndex)
        {
            return cardIndex >= FirstCardIndex && cardIndex < PunishedCardCount;
        }

        internal PunishmentStatus ValidateChoice(int playerId, int cardIndex, DateTime nowUtc)
        {
            PunishmentStatus punishmentStatus = PunishmentStatus.CardRemoved;

            if (IsSuspended)
            {
                punishmentStatus = PunishmentStatus.PunishmentSuspended;
            }
            else if (playerId != ChooserPlayerId)
            {
                punishmentStatus = PunishmentStatus.NotTheChooser;
            }
            else if (HasExpired(nowUtc))
            {
                punishmentStatus = PunishmentStatus.DeadlineExpired;
            }
            else if (!IsValidCardIndex(cardIndex))
            {
                punishmentStatus = PunishmentStatus.CardIndexNotValid;
            }

            return punishmentStatus;
        }

        internal PunishmentStatus ValidateExpiration(DateTime nowUtc)
        {
            PunishmentStatus punishmentStatus = PunishmentStatus.CardRemoved;

            if (IsSuspended)
            {
                punishmentStatus = PunishmentStatus.PunishmentSuspended;
            }
            else if (!HasExpired(nowUtc))
            {
                punishmentStatus = PunishmentStatus.DeadlineNotReached;
            }

            return punishmentStatus;
        }

        internal PunishmentStatus Suspend(int playerId, DateTime nowUtc)
        {
            PunishmentStatus punishmentStatus = PunishmentStatus.Suspended;

            if (playerId != PunishedPlayerId)
            {
                punishmentStatus = PunishmentStatus.NotThePunished;
            }
            else if (IsSuspended)
            {
                punishmentStatus = PunishmentStatus.PunishmentSuspended;
            }
            else if (HasExpired(nowUtc))
            {
                punishmentStatus = PunishmentStatus.DeadlineExpired;
            }
            else
            {
                RemainingTime = DeadlineUtc.Value - nowUtc;
                DeadlineUtc = null;
            }

            return punishmentStatus;
        }

        internal PunishmentStatus Resume(int playerId, DateTime nowUtc)
        {
            PunishmentStatus punishmentStatus = ValidateResume(playerId);

            if (punishmentStatus == PunishmentStatus.Resumed)
            {
                TimeSpan remaining = RemainingTime.Value;
                if (remaining <= DateTime.MaxValue - nowUtc)
                {
                    DeadlineUtc = nowUtc + remaining;
                    RemainingTime = null;
                }
                else
                {
                    punishmentStatus = PunishmentStatus.DeadlineOutOfRange;
                }
            }

            return punishmentStatus;
        }

        internal PunishmentStatus ValidateResume(int playerId)
        {
            PunishmentStatus punishmentStatus = PunishmentStatus.Resumed;

            if (playerId != PunishedPlayerId)
            {
                punishmentStatus = PunishmentStatus.NotThePunished;
            }
            else if (!IsSuspended)
            {
                punishmentStatus = PunishmentStatus.PunishmentNotSuspended;
            }

            return punishmentStatus;
        }

        internal void RemoveCard(int cardIndex)
        {
            RemovedCard = _punishedPlayer.RemoveHandCardAt(cardIndex);
        }
    }
}
