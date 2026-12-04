using System;

using TLMG.Domain.Constants;

namespace TLMG.Domain.Engine
{
    public sealed partial class MatchState
    {
        private const int SingleLife = 1;
        private const int OnlyCardIndex = 0;

        public ChallengeRevealStatus RevealCard(int playerId, int pileOwnerId, DateTime nowUtc)
        {
            ChallengeRevealStatus revealStatus;
            MatchPlayer pileOwner = FindPlayer(pileOwnerId);

            if (!PlayerExit.IsUtc(nowUtc))
            {
                revealStatus = ChallengeRevealStatus.TimeNotUtc;
            }
            else if (FindPlayer(playerId) == null)
            {
                revealStatus = ChallengeRevealStatus.PlayerNotInMatch;
            }
            else if (Phase != RoundPhase.ChallengeReady)
            {
                revealStatus = ChallengeRevealStatus.NoChallengeInProgress;
            }
            else if (playerId != BetLeader.PlayerId)
            {
                revealStatus = ChallengeRevealStatus.NotTheBettor;
            }
            else if (pileOwner == null)
            {
                revealStatus = ChallengeRevealStatus.PileOwnerNotInMatch;
            }
            else
            {
                revealStatus = Resolution.RevealCard(pileOwner);
                ApplyChallengeRevealStatus(revealStatus, nowUtc);
            }

            return revealStatus;
        }

        private void ApplyChallengeRevealStatus(ChallengeRevealStatus revealStatus, DateTime nowUtc)
        {
            if (revealStatus == ChallengeRevealStatus.ChallengeSucceeded)
            {
                CompleteChallengeSuccess();
            }
            else if (revealStatus == ChallengeRevealStatus.ChallengeFailed)
            {
                CompleteChallengeFailure(nowUtc);
            }
        }

        private void CompleteChallengeSuccess()
        {
            MatchPlayer bettor = BetLeader;
            Resolution.ReturnPilesToHands();
            bettor.SuccessfulChallengeCount++;
            _successfulChallengeSequence++;
            bettor.LastSuccessfulChallengeSequence = _successfulChallengeSequence;

            if (bettor.SuccessfulChallengeCount >= ModeRules.SuccessfulChallengesToWin)
            {
                Winner = bettor;
                ResetBetting();
                Phase = RoundPhase.MatchFinished;
            }
            else
            {
                StartNextRound();
            }
        }

        private void CompleteChallengeFailure(DateTime nowUtc)
        {
            MatchPlayer bettor = BetLeader;
            MatchPlayer chooser = Resolution.FatalCatOwner;
            bool isBlindChoice = !ReferenceEquals(chooser, bettor);
            DateTime deadlineUtc = nowUtc.AddSeconds(ValidationRules.PunishmentChoiceSeconds);
            Resolution.ReturnPilesToHands();
            PendingPunishment = new PendingPunishment(chooser.PlayerId, bettor, isBlindChoice, deadlineUtc);
            Phase = RoundPhase.PunishmentPending;

            if (bettor.Lives == SingleLife)
            {
                ApplyPunishment(OnlyCardIndex);
            }
        }
    }
}