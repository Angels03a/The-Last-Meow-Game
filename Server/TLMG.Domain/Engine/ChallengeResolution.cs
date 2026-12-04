using System.Collections.Generic;

namespace TLMG.Domain.Engine
{
    public sealed class ChallengeResolution
    {
        private readonly MatchPlayer _bettor;
        private readonly int _promisedCardCount;
        private readonly IReadOnlyList<MatchPlayer> _players;

        internal ChallengeResolution(MatchPlayer bettor, int promisedCardCount, IReadOnlyList<MatchPlayer> players)
        {
            _bettor = bettor;
            _promisedCardCount = promisedCardCount;
            _players = players;
        }

        public int CountedCardCount { get; private set; }

        public CardKind? LastRevealedCard { get; private set; }

        public int? LastRevealedPlayerId { get; private set; }

        internal MatchPlayer FatalCatOwner { get; private set; }

        internal ChallengeRevealStatus RevealCard(MatchPlayer pileOwner)
        {
            ChallengeRevealStatus revealStatus;

            if (pileOwner.UnrevealedCardCount == 0)
            {
                revealStatus = ChallengeRevealStatus.PileFullyRevealed;
            }
            else if (_bettor.UnrevealedCardCount > 0 && !ReferenceEquals(pileOwner, _bettor))
            {
                revealStatus = ChallengeRevealStatus.OwnPileFirst;
            }
            else
            {
                revealStatus = ApplyReveal(pileOwner);
            }

            return revealStatus;
        }

        internal void ReturnPilesToHands()
        {
            foreach (MatchPlayer player in _players)
            {
                player.ReturnPileToHand();
            }
        }

        private ChallengeRevealStatus ApplyReveal(MatchPlayer pileOwner)
        {
            CardKind revealedCard = pileOwner.RevealTopCard();
            ChallengeRevealStatus revealStatus;
            LastRevealedCard = revealedCard;
            LastRevealedPlayerId = pileOwner.PlayerId;

            if (revealedCard == CardKind.FatalCat && !_bettor.HasExtraLife)
            {
                FatalCatOwner = pileOwner;
                revealStatus = ChallengeRevealStatus.ChallengeFailed;
            }
            else
            {
                revealStatus = CountRevealedCard(revealedCard);
            }

            return revealStatus;
        }

        private ChallengeRevealStatus CountRevealedCard(CardKind revealedCard)
        {
            ChallengeRevealStatus revealStatus = ChallengeRevealStatus.Revealed;

            if (revealedCard == CardKind.FatalCat)
            {
                _bettor.HasExtraLife = false;
            }

            CountedCardCount++;

            if (CountedCardCount >= _promisedCardCount)
            {
                revealStatus = ChallengeRevealStatus.ChallengeSucceeded;
            }

            return revealStatus;
        }
    }
}
