using System.Collections.Generic;

using TLMG.Domain.Constants;
using TLMG.Domain.Engine;

namespace TLMG.Services.Match
{
    public static class MatchErrorKeys
    {
        public const string NotInMatch = "Match_NotInMatchError";

        public const string NotSubscribed = "Match_NotSubscribedError";

        public const string ReconnectionPending = "Match_ReconnectionPending";

        public const string FugitiveKittenInProgress = "Match_FugitiveKittenInProgressError";

        public const string NotYourTurn = "Match_NotYourTurnError";

        public const string BetInProgress = "Match_BetInProgressError";

        public const string HandEmpty = "Match_HandEmptyError";

        public const string CardNotInHand = "Match_CardNotInHandError";

        public const string PunishmentPending = "Match_PunishmentPendingError";

        public const string MatchFinished = "Match_FinishedError";

        public const string CardNotValid = "Match_CardNotValidError";

        public const string NoBetInProgress = "Match_NoBetInProgressError";

        public const string TableEmpty = "Match_TableEmptyError";

        public const string EmptyHandBet = "Match_EmptyHandBetError";

        public const string BetValueNotValid = "Match_BetValueNotValidError";

        public const string NoCardPlaced = "Match_NoCardPlacedError";

        public const string NoChallenge = "Match_NoChallengeError";

        public const string NotTheBettor = "Match_NotTheBettorError";

        public const string PileOwnerNotInMatch = "Match_PileOwnerNotInMatchError";

        public const string OwnPileFirst = "Match_OwnPileFirstError";

        public const string PileEmpty = "Match_PileEmptyError";

        public const string NoPunishmentPending = "Match_NoPunishmentPendingError";

        public const string NotTheChooser = "Match_NotTheChooserError";

        public const string CardIndexNotValid = "Match_CardIndexNotValidError";

        private static readonly Dictionary<BetActionStatus, string> _errorKeysByBetStatus =
            new Dictionary<BetActionStatus, string>
            {
                { BetActionStatus.PlayerNotInMatch, NotInMatch },
                { BetActionStatus.NotPlayersTurn, NotYourTurn },
                { BetActionStatus.BetInProgress, BetInProgress },
                { BetActionStatus.NoBetInProgress, NoBetInProgress },
                { BetActionStatus.TableEmpty, TableEmpty },
                { BetActionStatus.EmptyHandRequiresBetOfOne, EmptyHandBet },
                { BetActionStatus.BetValueNotValid, BetValueNotValid },
                { BetActionStatus.NoCardPlacedInRound, NoCardPlaced },
                { BetActionStatus.PunishmentPending, PunishmentPending },
                { BetActionStatus.MatchFinished, MatchFinished }
            };

        private static readonly HashSet<ChallengeRevealStatus> _acceptedRevealStatuses =
            new HashSet<ChallengeRevealStatus>
            {
                ChallengeRevealStatus.Revealed,
                ChallengeRevealStatus.ChallengeSucceeded,
                ChallengeRevealStatus.ChallengeFailed
            };

        private static readonly Dictionary<ChallengeRevealStatus, string> _errorKeysByRevealStatus =
            new Dictionary<ChallengeRevealStatus, string>
            {
                { ChallengeRevealStatus.PlayerNotInMatch, NotInMatch },
                { ChallengeRevealStatus.NoChallengeInProgress, NoChallenge },
                { ChallengeRevealStatus.NotTheBettor, NotTheBettor },
                { ChallengeRevealStatus.PileOwnerNotInMatch, PileOwnerNotInMatch },
                { ChallengeRevealStatus.OwnPileFirst, OwnPileFirst },
                { ChallengeRevealStatus.PileFullyRevealed, PileEmpty }
            };

        private static readonly Dictionary<PunishmentStatus, string> _errorKeysByPunishmentStatus =
            new Dictionary<PunishmentStatus, string>
            {
                { PunishmentStatus.PlayerNotInMatch, NotInMatch },
                { PunishmentStatus.NoPunishmentPending, NoPunishmentPending },
                { PunishmentStatus.NotTheChooser, NotTheChooser },
                { PunishmentStatus.CardIndexNotValid, CardIndexNotValid },
                { PunishmentStatus.DeadlineOutOfRange, ErrorKeys.Common.Unexpected }
            };

        private static readonly Dictionary<CardPlacementStatus, string> _errorKeysByPlacementStatus =
            new Dictionary<CardPlacementStatus, string>
            {
                { CardPlacementStatus.PlayerNotInMatch, NotInMatch },
                { CardPlacementStatus.BetInProgress, BetInProgress },
                { CardPlacementStatus.NotPlayersTurn, NotYourTurn },
                { CardPlacementStatus.HandEmpty, HandEmpty },
                { CardPlacementStatus.CardNotInHand, CardNotInHand },
                { CardPlacementStatus.PunishmentPending, PunishmentPending },
                { CardPlacementStatus.MatchFinished, MatchFinished }
            };

        internal static bool IsAcceptedReveal(ChallengeRevealStatus revealStatus)
        {
            return _acceptedRevealStatuses.Contains(revealStatus);
        }

        internal static string FindErrorKey(BetActionStatus betStatus)
        {
            string errorKey;

            if (betStatus == BetActionStatus.Accepted)
            {
                errorKey = null;
            }
            else if (!_errorKeysByBetStatus.TryGetValue(betStatus, out errorKey))
            {
                errorKey = ErrorKeys.Common.Unexpected;
            }

            return errorKey;
        }

        internal static string FindErrorKey(ChallengeRevealStatus revealStatus)
        {
            string errorKey;

            if (IsAcceptedReveal(revealStatus))
            {
                errorKey = null;
            }
            else if (!_errorKeysByRevealStatus.TryGetValue(revealStatus, out errorKey))
            {
                errorKey = ErrorKeys.Common.Unexpected;
            }

            return errorKey;
        }

        internal static string FindErrorKey(PunishmentStatus punishmentStatus)
        {
            string errorKey;

            if (punishmentStatus == PunishmentStatus.CardRemoved)
            {
                errorKey = null;
            }
            else if (!_errorKeysByPunishmentStatus.TryGetValue(punishmentStatus, out errorKey))
            {
                errorKey = ErrorKeys.Common.Unexpected;
            }

            return errorKey;
        }

        internal static string FindErrorKey(CardPlacementStatus placementStatus)
        {
            string errorKey;

            if (placementStatus == CardPlacementStatus.Placed)
            {
                errorKey = null;
            }
            else if (!_errorKeysByPlacementStatus.TryGetValue(placementStatus, out errorKey))
            {
                errorKey = ErrorKeys.Common.Unexpected;
            }

            return errorKey;
        }
    }
}
