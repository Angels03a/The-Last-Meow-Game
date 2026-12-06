using System;
using System.Collections.Generic;
using System.Linq;

using TLMG.Domain.Constants;

namespace TLMG.Domain.Engine
{
    public sealed partial class MatchState
    {
        private const int NoBetValue = 0;
        private const int FirstRoundNumber = 1;
        private const int LastSurvivorCount = 1;

        private readonly List<MatchPlayer> _players = new List<MatchPlayer>();
        private int _playerInTurnIndex;
        private readonly List<MatchPlayer> _eliminatedPlayers = new List<MatchPlayer>();
        private bool _hasExtraLifeBeenGranted;
        private bool _hasAnyCardBeenPlaced;
        private int _successfulChallengeSequence;

        private MatchState(MatchModeRules modeRules, IReadOnlyList<int> playerIdsInJoinOrder)
        {
            foreach (int playerId in playerIdsInJoinOrder)
            {
                _players.Add(new MatchPlayer(playerId, modeRules));
            }

            ModeRules = modeRules;
            Players = _players.AsReadOnly();
            EliminatedPlayers = _eliminatedPlayers.AsReadOnly();
        }

        public MatchModeRules ModeRules { get; }

        public IReadOnlyList<MatchPlayer> Players { get; }

        public MatchPlayer PlayerInTurn => _players[_playerInTurnIndex];

        public int RoundNumber { get; private set; } = FirstRoundNumber;

        public RoundPhase Phase { get; private set; }

        public int CurrentBet { get; private set; }

        public MatchPlayer BetLeader { get; private set; }

        public ChallengeResolution Resolution { get; private set; }

        public PendingPunishment PendingPunishment { get; private set; }

        public MatchPlayer Winner { get; private set; }

        public int CardsOnTable => _players.Sum(player => player.PileCards.Count);

        public CardPlacementStatus PlaceCard(int playerId, CardKind card)
        {
            CardPlacementStatus placementStatus;
            MatchPlayer player = FindPlayer(playerId);

            if (player == null)
            {
                placementStatus = CardPlacementStatus.PlayerNotInMatch;
            }
            else if (Phase == RoundPhase.PunishmentPending)
            {
                placementStatus = CardPlacementStatus.PunishmentPending;
            }
            else if (Phase == RoundPhase.MatchFinished)
            {
                placementStatus = CardPlacementStatus.MatchFinished;
            }
            else if (Phase != RoundPhase.PlacingCards)
            {
                placementStatus = CardPlacementStatus.BetInProgress;
            }
            else if (!ReferenceEquals(player, PlayerInTurn))
            {
                placementStatus = CardPlacementStatus.NotPlayersTurn;
            }
            else if (player.HandCards.Count == 0)
            {
                placementStatus = CardPlacementStatus.HandEmpty;
            }
            else if (!player.TryPlaceCard(card))
            {
                placementStatus = CardPlacementStatus.CardNotInHand;
            }
            else
            {
                _hasAnyCardBeenPlaced = true;
                MoveToNextActivePlayer();
                placementStatus = CardPlacementStatus.Placed;
            }

            return placementStatus;
        }

        public ExtraLifeStatus GrantExtraLife(int playerId)
        {
            ExtraLifeStatus extraLifeStatus = ExtraLifeStatus.Granted;
            MatchPlayer player = FindPlayer(playerId);

            if (player == null)
            {
                extraLifeStatus = ExtraLifeStatus.PlayerNotInMatch;
            }
            else if (!ModeRules.CanGrantExtraLife)
            {
                extraLifeStatus = ExtraLifeStatus.ModeDoesNotAllowExtraLife;
            }
            else if (_hasExtraLifeBeenGranted)
            {
                extraLifeStatus = ExtraLifeStatus.ExtraLifeAlreadyGranted;
            }
            else if (_hasAnyCardBeenPlaced)
            {
                extraLifeStatus = ExtraLifeStatus.CardAlreadyPlaced;
            }
            else
            {
                player.HasExtraLife = true;
                _hasExtraLifeBeenGranted = true;
            }

            return extraLifeStatus;
        }

        public static bool TryCreate(
            MatchModeRules modeRules,
            IReadOnlyList<int> playerIdsInJoinOrder,
            out MatchState match)
        {
            match = null;
            int[] playerIds = playerIdsInJoinOrder?.ToArray();
            bool isValid = HasModeAndPlayers(modeRules, playerIds) && HasValidPlayerCount(playerIds)
                && HasUniquePlayers(playerIds);

            if (isValid)
            {
                match = new MatchState(modeRules, playerIds);
            }

            return isValid;
        }

        private void StartNextRound()
        {
            RoundNumber++;
            ResetBetting();
            Phase = RoundPhase.PlacingCards;
            _playerInTurnIndex = _players.FindIndex(player => player.IsInPlay);
        }

        private void ResetBetting()
        {
            ClearWithdrawals();
            CurrentBet = NoBetValue;
            BetLeader = null;
        }

        private bool HasSinglePlayerInPlay() => _players.Count(player => player.IsInPlay) == LastSurvivorCount;

        private void FinishWithLastPlayerInPlay()
        {
            Winner = _players.First(player => player.IsInPlay);
            Phase = RoundPhase.MatchFinished;
        }

        private void ClearWithdrawals()
        {
            foreach (MatchPlayer player in _players)
            {
                player.HasWithdrawnFromBet = false;
            }
        }

        private void MoveToNextActivePlayer()
        {
            do
            {
                _playerInTurnIndex = (_playerInTurnIndex + 1) % _players.Count;
            }
            while (!PlayerInTurn.IsInPlay);
        }

        private MatchPlayer FindPlayer(int playerId)
        {
            MatchPlayer participant = FindParticipant(playerId);
            MatchPlayer player = null;

            if (participant != null && !participant.HasLeftMatch)
            {
                player = participant;
            }

            return player;
        }

        private static bool HasModeAndPlayers(MatchModeRules modeRules, int[] playerIds)
        {
            return modeRules != null && playerIds != null;
        }

        private static bool HasValidPlayerCount(int[] playerIds)
        {
            return playerIds.Length >= ValidationRules.MinimumPlayersPerMatchCount
                && playerIds.Length <= ValidationRules.MaximumPlayersPerMatchCount;
        }

        private static bool HasUniquePlayers(int[] playerIds)
        {
            return new HashSet<int>(playerIds).Count == playerIds.Length;
        }
    }
}
