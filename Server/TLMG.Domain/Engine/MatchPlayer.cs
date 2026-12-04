using System.Collections.Generic;
using System.Linq;

namespace TLMG.Domain.Engine
{
    public sealed class MatchPlayer
    {
        private const int LastIndexOffset = 1;
        private const int NoLives = 0;

        private readonly List<CardKind> _handCards = new List<CardKind>();
        private readonly List<CardKind> _pileCards = new List<CardKind>();

        internal MatchPlayer(int playerId, MatchModeRules modeRules)
        {
            PlayerId = playerId;
            HandCards = _handCards.AsReadOnly();
            PileCards = _pileCards.AsReadOnly();

            _handCards.AddRange(Enumerable.Repeat(CardKind.FatalCat, modeRules.FatalCatCount));
            _handCards.AddRange(Enumerable.Repeat(CardKind.Safe, modeRules.SafeCardCount));
        }

        public int PlayerId { get; }

        public IReadOnlyList<CardKind> HandCards { get; }

        public IReadOnlyList<CardKind> PileCards { get; }

        public int Lives => _handCards.Count + _pileCards.Count;

        public bool IsEliminated => Lives == NoLives;

        public PlayerExit Exit { get; internal set; }

        public bool HasLeftMatch => Exit != null;

        public bool IsInPlay => !IsEliminated && !HasLeftMatch;

        public bool HasWithdrawnFromBet { get; internal set; }

        public int RevealedCardCount { get; private set; }

        public int SuccessfulChallengeCount { get; internal set; }

        public int LastSuccessfulChallengeSequence { get; internal set; }

        public bool HasExtraLife { get; internal set; }

        internal int UnrevealedCardCount => _pileCards.Count - RevealedCardCount;

        internal bool TryPlaceCard(CardKind card)
        {
            bool wasPlaced = _handCards.Remove(card);

            if (wasPlaced)
            {
                _pileCards.Add(card);
            }

            return wasPlaced;
        }

        internal CardKind RevealTopCard()
        {
            CardKind revealedCard = _pileCards[UnrevealedCardCount - LastIndexOffset];
            RevealedCardCount++;

            return revealedCard;
        }

        internal CardKind RemoveHandCardAt(int handIndex)
        {
            CardKind removedCard = _handCards[handIndex];
            _handCards.RemoveAt(handIndex);

            return removedCard;
        }

        internal void ReturnPileToHand()
        {
            _handCards.AddRange(_pileCards);
            _pileCards.Clear();
            RevealedCardCount = 0;
        }
    }
}
