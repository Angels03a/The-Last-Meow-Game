using System;
using System.Collections.Generic;

using TLMG.Client.Models;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Presentation
{
    public static class MatchBoardMapper
    {
        private const string SafeCardSymbol = "✅";
        private const string FatalCatSymbol = "☠️";
        private const string FaceDownCardSymbol = "🎴";
        private const string PlacingCardsLabelKey = "Gameplay_PhasePlacingCardsLabel";
        private const string BettingLabelKey = "Gameplay_PhaseBiddingLabel";
        private const string ChallengeReadyLabelKey = "Gameplay_PhaseChallengeReadyLabel";
        private const string PunishmentPendingLabelKey = "Gameplay_PhasePunishmentPendingLabel";
        private const string MatchFinishedLabelKey = "Gameplay_PhaseMatchFinishedLabel";
        private const string UnknownPhaseLabelKey = "Common_UnexpectedError";
        private const int NoLocalPlayerIndex = -1;
        private const int FirstIndex = 0;
        private const int IndexOffset = 1;
        private const int NoCards = 0;

        private static readonly Dictionary<MatchRoundPhase, string> _labelKeysByPhase =
            new Dictionary<MatchRoundPhase, string>
            {
                { MatchRoundPhase.PlacingCards, PlacingCardsLabelKey },
                { MatchRoundPhase.Betting, BettingLabelKey },
                { MatchRoundPhase.ChallengeReady, ChallengeReadyLabelKey },
                { MatchRoundPhase.PunishmentPending, PunishmentPendingLabelKey },
                { MatchRoundPhase.MatchFinished, MatchFinishedLabelKey }
            };

        private static readonly OpponentSlot[][] _opponentLayouts =
        {
            new OpponentSlot[] { OpponentSlot.Top },
            new OpponentSlot[] { OpponentSlot.Left, OpponentSlot.Right },
            new OpponentSlot[] { OpponentSlot.Left, OpponentSlot.Top, OpponentSlot.Right },
            new OpponentSlot[] { OpponentSlot.Left, OpponentSlot.TopLeft, OpponentSlot.TopRight, OpponentSlot.Right },
            new OpponentSlot[]
            {
                OpponentSlot.Left, OpponentSlot.TopLeft, OpponentSlot.Top, OpponentSlot.TopRight, OpponentSlot.Right
            }
        };

        public static MatchBoard CreateEmptyBoard()
        {
            MatchBoard matchBoard = new MatchBoard
            {
                PhaseLabelKey = string.Empty,
                Players = new List<MatchPlayerEntry>().AsReadOnly(),
                HandCards = new List<HandCardEntry>().AsReadOnly(),
                OwnPileCards = new List<PileCardEntry>().AsReadOnly(),
                PunishmentCards = new List<HandCardEntry>().AsReadOnly()
            };

            return matchBoard;
        }

        public static MatchBoard CreateBoard(MatchView matchView, int localUserId, int cardsPerPlayer)
        {
            MatchBoard matchBoard = CreateEmptyBoard();
            List<MatchPlayerEntry> matchPlayers;

            bool hasPlayerList = matchView != null && matchView.Players != null;

            if (hasPlayerList
                && TryCreatePlayerEntries(matchView, cardsPerPlayer, out matchPlayers))
            {
                ApplyPlayers(matchBoard, matchPlayers, localUserId);

                if (matchBoard.LocalPlayer != null)
                {
                    ApplyRoundState(matchBoard, matchView);
                    ApplyChallenge(matchBoard, matchView);
                    ApplyPunishment(matchBoard, matchView);
                    AssignOpponents(matchBoard, matchPlayers, localUserId);
                }
                else
                {
                    matchBoard = CreateEmptyBoard();
                }
            }

            return matchBoard;
        }

        internal static int CountRevealedCards(MatchChallengeView challenge)
        {
            return challenge.RevealedCards?.Length ?? NoCards;
        }

        private static void ApplyPlayers(MatchBoard matchBoard, List<MatchPlayerEntry> matchPlayers, int localUserId)
        {
            matchBoard.Players = matchPlayers.AsReadOnly();

            foreach (MatchPlayerEntry matchPlayer in matchPlayers)
            {
                if (matchPlayer.UserId == localUserId)
                {
                    matchBoard.LocalPlayer = matchPlayer;
                    matchBoard.OwnPileCards = matchPlayer.PileCards;
                }
            }
        }

        private static void ApplyRoundState(MatchBoard matchBoard, MatchView matchView)
        {
            matchBoard.HasMatchView = true;
            matchBoard.RoundNumber = matchView.RoundNumber;
            matchBoard.PhaseLabelKey = FindPhaseLabelKey(matchView.Phase);
            matchBoard.IsLocalPlayerTurn = matchView.PlayerInTurnUserId == matchBoard.LocalPlayer.UserId;
            matchBoard.CanPlaceCards = matchView.CanPlaceCard;
            matchBoard.CanPlaceBet = matchView.CanPlaceBet;
            matchBoard.CanRevealCard = matchView.CanRevealCard;
            matchBoard.CanWithdrawFromBet = matchView.CanWithdrawFromBet;
            matchBoard.CurrentBet = matchView.CurrentBet;
            matchBoard.MinimumBetValue = matchView.MinimumBetValue;
            matchBoard.MaximumBetValue = matchView.MaximumBetValue;
            matchBoard.BetLeaderName = FindPlayerName(matchBoard.Players, matchView.BetLeaderUserId);
            matchBoard.HandCards = CreateHandCards(matchView.OwnHandCards);
        }

        private static void ApplyChallenge(MatchBoard matchBoard, MatchView matchView)
        {
            matchBoard.HasChallenge = matchView.Challenge != null;

            if (matchBoard.HasChallenge)
            {
                matchBoard.RevealedCount = CountRevealedCards(matchView.Challenge);
                matchBoard.PromisedCount = matchView.Challenge.PromisedCount;
                matchBoard.ChallengeOutcome = matchView.Challenge.ChallengeStatus;
            }
        }

        private static string FindPlayerName(IReadOnlyList<MatchPlayerEntry> matchPlayers, int userId)
        {
            string nickname = string.Empty;

            foreach (MatchPlayerEntry matchPlayer in matchPlayers)
            {
                if (matchPlayer.UserId == userId)
                {
                    nickname = matchPlayer.Nickname ?? string.Empty;
                }
            }

            return nickname;
        }

        public static MatchCardKind ConvertToServerCard(HandCardKind handCardKind)
        {
            MatchCardKind serverCardKind = MatchCardKind.Safe;

            if (handCardKind == HandCardKind.Skull)
            {
                serverCardKind = MatchCardKind.FatalCat;
            }

            return serverCardKind;
        }

        public static string FindPhaseLabelKey(MatchRoundPhase roundPhase)
        {
            string phaseLabelKey;

            if (!_labelKeysByPhase.TryGetValue(roundPhase, out phaseLabelKey))
            {
                phaseLabelKey = UnknownPhaseLabelKey;
            }

            return phaseLabelKey;
        }

        public static IReadOnlyList<HandCardEntry> CreateHandCards(IEnumerable<MatchCardKind> ownHandCards)
        {
            List<HandCardEntry> handCards = new List<HandCardEntry>();
            bool isNextSafeCardEgyptian = true;

            foreach (MatchCardKind cardKind in ownHandCards ?? Array.Empty<MatchCardKind>())
            {
                HandCardKind handCardKind = HandCardKind.Skull;

                if (cardKind == MatchCardKind.Safe)
                {
                    handCardKind = HandCardKind.Zombie;

                    if (isNextSafeCardEgyptian)
                    {
                        handCardKind = HandCardKind.Egyptian;
                    }
                    isNextSafeCardEgyptian = !isNextSafeCardEgyptian;
                }

                handCards.Add(new HandCardEntry { Kind = handCardKind });
            }

            IReadOnlyList<HandCardEntry> displayedHandCards = handCards.AsReadOnly();

            return displayedHandCards;
        }

        public static IReadOnlyList<KeyValuePair<OpponentSlot, MatchPlayerEntry>> ArrangeOpponents(
            IReadOnlyList<MatchPlayerEntry> players, int localUserId)
        {
            int localPlayerIndex = NoLocalPlayerIndex;
            List<KeyValuePair<OpponentSlot, MatchPlayerEntry>> opponentPlacements =
                new List<KeyValuePair<OpponentSlot, MatchPlayerEntry>>();

            for (int playerIndex = FirstIndex;
                playerIndex < players.Count && localPlayerIndex == NoLocalPlayerIndex;
                playerIndex++)
            {
                if (players[playerIndex].UserId == localUserId)
                {
                    localPlayerIndex = playerIndex;
                }
            }

            int opponentCount = players.Count - IndexOffset;

            bool hasOpponentsToArrange = localPlayerIndex != NoLocalPlayerIndex && opponentCount > FirstIndex;

            if (hasOpponentsToArrange
                && opponentCount <= _opponentLayouts.Length)
            {
                OpponentSlot[] opponentLayout = _opponentLayouts[opponentCount - IndexOffset];

                for (int opponentIndex = FirstIndex; opponentIndex < opponentCount; opponentIndex++)
                {
                    int playerIndex = (localPlayerIndex + opponentIndex + IndexOffset) % players.Count;
                    opponentPlacements.Add(new KeyValuePair<OpponentSlot, MatchPlayerEntry>(
                        opponentLayout[opponentIndex], players[playerIndex]));
                }
            }

            IReadOnlyList<KeyValuePair<OpponentSlot, MatchPlayerEntry>> displayedOpponents =
                opponentPlacements.AsReadOnly();

            return displayedOpponents;
        }

        private static bool TryCreatePlayerEntries(MatchView matchView, int cardsPerPlayer,
            out List<MatchPlayerEntry> matchPlayers)
        {
            matchPlayers = new List<MatchPlayerEntry>();
            bool hasValidPlayers = true;

            foreach (MatchPlayerView playerView in matchView.Players)
            {
                if (playerView == null)
                {
                    hasValidPlayers = false;
                }
                else if (hasValidPlayers)
                {
                    matchPlayers.Add(CreatePlayerEntry(playerView, matchView.PlayerInTurnUserId, cardsPerPlayer));
                }
            }

            if (!hasValidPlayers)
            {
                matchPlayers = null;
            }

            return hasValidPlayers;
        }

        private static MatchPlayerEntry CreatePlayerEntry(MatchPlayerView playerView, int playerInTurnUserId,
            int cardsPerPlayer)
        {
            MatchCardKind[] revealedCards = playerView.RevealedPileCards ?? Array.Empty<MatchCardKind>();
            int hiddenCardCount = Math.Max(NoCards, playerView.PileCardCount - revealedCards.Length);
            IReadOnlyList<PileCardEntry> pileCards = CreatePileCards(revealedCards, hiddenCardCount);
            MatchPlayerEntry matchPlayer = new MatchPlayerEntry
            {
                UserId = playerView.UserId,
                Nickname = DisplayNameHelper.Resolve(playerView.UserId, playerView.Nickname),
                AvatarEmoji = AvatarCatalog.FindEmoji(playerView.AvatarKey),
                HandCardCount = playerView.HandCardCount,
                PileCardCount = playerView.PileCardCount,
                HiddenPileCardCount = hiddenCardCount,
                LivesCount = playerView.HandCardCount + playerView.PileCardCount,
                MaximumLivesCount = cardsPerPlayer,
                IsEliminated = playerView.IsEliminated,
                IsInTurn = playerView.UserId == playerInTurnUserId,
                PileCards = pileCards
            };

            return matchPlayer;
        }

        private static IReadOnlyList<PileCardEntry> CreatePileCards(MatchCardKind[] revealedCards, int hiddenCardCount)
        {
            List<PileCardEntry> pileCards = new List<PileCardEntry>();

            for (int cardIndex = FirstIndex; cardIndex < hiddenCardCount; cardIndex++)
            {
                pileCards.Add(new PileCardEntry { Symbol = FaceDownCardSymbol });
            }

            foreach (MatchCardKind revealedCard in revealedCards)
            {
                string cardSymbol = SafeCardSymbol;

                if (revealedCard == MatchCardKind.FatalCat)
                {
                    cardSymbol = FatalCatSymbol;
                }

                pileCards.Add(new PileCardEntry { Symbol = cardSymbol });
            }

            return pileCards.AsReadOnly();
        }

        private static void ApplyPunishment(MatchBoard matchBoard, MatchView matchView)
        {
            if (matchView.Punishment != null)
            {
                matchBoard.HasPunishment = true;
                matchBoard.IsBlindPunishment = matchView.Punishment.IsBlindChoice;
                matchBoard.CanChoosePunishment = matchView.CanChoosePunishmentCard;
                matchBoard.PunishmentChooserName = FindPlayerName(
                    matchBoard.Players, matchView.Punishment.ChooserUserId);
                matchBoard.PunishedPlayerName = FindPlayerName(matchBoard.Players, matchView.Punishment.PunishedUserId);

                if (matchBoard.CanChoosePunishment)
                {
                    matchBoard.PunishmentCards = CreatePunishmentCards(matchBoard, matchView.Punishment.CardSlotCount);
                }
            }
        }

        private static IReadOnlyList<HandCardEntry> CreatePunishmentCards(MatchBoard matchBoard, int blindSlotCount)
        {
            List<HandCardEntry> punishmentCards = new List<HandCardEntry>();
            int punishmentCardCount = matchBoard.HandCards.Count;

            if (matchBoard.IsBlindPunishment)
            {
                punishmentCardCount = blindSlotCount;
            }

            for (int cardIndex = FirstIndex; cardIndex < punishmentCardCount; cardIndex++)
            {
                HandCardEntry punishmentCard = new HandCardEntry { Index = cardIndex };

                if (matchBoard.IsBlindPunishment)
                {
                    punishmentCard.IsBlind = true;
                }
                else
                {
                    punishmentCard.Kind = matchBoard.HandCards[cardIndex].Kind;
                }

                punishmentCards.Add(punishmentCard);
            }

            return punishmentCards.AsReadOnly();
        }

        private static void AssignOpponents(MatchBoard matchBoard, IReadOnlyList<MatchPlayerEntry> players,
            int localUserId)
        {
            foreach (KeyValuePair<OpponentSlot, MatchPlayerEntry> opponentPlacement
                in ArrangeOpponents(players, localUserId))
            {
                OpponentSlot opponentSlot = opponentPlacement.Key;
                MatchPlayerEntry opponent = opponentPlacement.Value;

                if (opponentSlot == OpponentSlot.Left)
                {
                    matchBoard.OpponentLeft = opponent;
                }
                else if (opponentSlot == OpponentSlot.TopLeft)
                {
                    matchBoard.OpponentTopLeft = opponent;
                }
                else if (opponentSlot == OpponentSlot.Top)
                {
                    matchBoard.OpponentTop = opponent;
                }
                else if (opponentSlot == OpponentSlot.TopRight)
                {
                    matchBoard.OpponentTopRight = opponent;
                }
                else
                {
                    matchBoard.OpponentRight = opponent;
                }
            }
        }
    }
}