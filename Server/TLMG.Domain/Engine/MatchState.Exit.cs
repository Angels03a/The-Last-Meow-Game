using System;
using System.Collections.Generic;
using System.Linq;

namespace TLMG.Domain.Engine
{
    public sealed partial class MatchState
    {
        private const int LeavingPlayerCount = 1;
        private const int MinimumSimultaneousExitCount = 2;
        private const int NoRemainingPlayers = 0;
        private const int FirstLeavingPlayerIndex = 0;
        private const int SingleEffectiveTimeCount = 1;
        private const int NoSuccessfulChallenges = 0;
        private const int SingleLeaderCount = 1;
        private const int MinimumCancelledExitCount = 1;

        public bool HasEndedByCollectiveAbandonment => Phase == RoundPhase.MatchFinished && HasNoWinnerOrCancellation;

        private bool HasNoWinnerOrCancellation => Winner == null && !WasCancelledByDisconnections;

        public bool WasCancelledByDisconnections { get; private set; }

        public PlayerExitStatus RemovePlayer(int playerId, PlayerExit exit, Func<int, int> chooseRandomCardIndex)
        {
            PlayerExitStatus exitStatus = ValidateExitArguments(exit, chooseRandomCardIndex);

            if (exitStatus == PlayerExitStatus.RoundRestarted)
            {
                exitStatus = ValidateExit(playerId);
            }

            if (exitStatus == PlayerExitStatus.RoundRestarted)
            {
                MatchPlayer leavingPlayer = FindParticipant(playerId);
                bool isRandomCardRequired = !LeavesSinglePlayerInPlay() && IsActiveChooserOnly(leavingPlayer);
                int? randomCardIndex;
                bool canApplyExit = TryPrepareExitCardIndex(isRandomCardRequired, chooseRandomCardIndex,
                    out randomCardIndex);

                if (canApplyExit)
                {
                    leavingPlayer.Exit = exit;
                    exitStatus = ApplyExit(leavingPlayer, randomCardIndex);
                }
                else
                {
                    exitStatus = PlayerExitStatus.RandomIndexNotValid;
                }
            }

            return exitStatus;
        }

        public PlayerExitStatus RemoveSimultaneousPlayers(IReadOnlyDictionary<int, PlayerExit> exits,
            Func<int, int> chooseRandomCardIndex)
        {
            PlayerExitStatus exitStatus = ValidateSimultaneousExitArguments(exits, chooseRandomCardIndex);

            if (exitStatus == PlayerExitStatus.RoundRestarted)
            {
                exitStatus = ValidateSimultaneousExits(exits);
            }

            if (exitStatus == PlayerExitStatus.RoundRestarted)
            {
                exitStatus = ApplySimultaneousExits(exits, chooseRandomCardIndex);
            }

            return exitStatus;
        }

        public PlayerExitStatus CancelByCollectiveDisconnection(IReadOnlyDictionary<int, PlayerExit> exits)
        {
            PlayerExitStatus exitStatus = ValidateCancellationExits(exits);

            if (exitStatus == PlayerExitStatus.RoundRestarted)
            {
                exitStatus = ValidateSimultaneousExits(exits);
            }

            if (exitStatus == PlayerExitStatus.RoundRestarted)
            {
                foreach (MatchPlayer player in _players.Where(player => exits.ContainsKey(player.PlayerId)))
                {
                    player.Exit = exits[player.PlayerId];
                }

                exitStatus = FinishCollectiveCancellation();
            }

            return exitStatus;
        }

        public PlayerExitStatus CancelAfterCollectiveRecoveryFailure()
        {
            PlayerExitStatus status = PlayerExitStatus.MatchAlreadyFinished;
            if (Phase != RoundPhase.MatchFinished)
            {
                status = FinishCollectiveCancellation();
            }

            return status;
        }

        private PlayerExitStatus FinishCollectiveCancellation()
        {
            DiscardRoundAndPunishment();
            WasCancelledByDisconnections = true;
            Phase = RoundPhase.MatchFinished;
            return PlayerExitStatus.MatchFinished;
        }

        private static PlayerExitStatus ValidateCancellationExits(IReadOnlyDictionary<int, PlayerExit> exits)
        {
            PlayerExitStatus status = PlayerExitStatus.RoundRestarted;

            if (!HasEnoughExits(exits) || HasMissingExit(exits))
            {
                status = PlayerExitStatus.InvalidExit;
            }

            return status;
        }

        private static bool HasEnoughExits(IReadOnlyDictionary<int, PlayerExit> exits)
        {
            return exits != null && exits.Count >= MinimumCancelledExitCount;
        }

        private static bool HasMissingExit(IReadOnlyDictionary<int, PlayerExit> exits)
        {
            return exits.Values.Any(exit => exit == null);
        }

        private static PlayerExitStatus ValidateSimultaneousExitArguments(IReadOnlyDictionary<int, PlayerExit> exits,
            Func<int, int> chooseRandomCardIndex)
        {
            PlayerExitStatus status = PlayerExitStatus.RoundRestarted;

            if (exits == null)
            {
                status = PlayerExitStatus.InvalidSimultaneousExits;
            }
            else if (chooseRandomCardIndex == null)
            {
                status = PlayerExitStatus.MissingRandomSelector;
            }
            else if (HasInvalidSimultaneousExits(exits))
            {
                status = PlayerExitStatus.InvalidSimultaneousExits;
            }

            return status;
        }

        private static bool HasInvalidSimultaneousExits(IReadOnlyDictionary<int, PlayerExit> exits)
        {
            bool hasInvalidExits = exits.Count < MinimumSimultaneousExitCount
                || exits.Values.Any(exit => exit == null);

            if (!hasInvalidExits)
            {
                hasInvalidExits = exits.Values.Select(exit => exit.EffectiveAtUtc).Distinct().Count()
                    != SingleEffectiveTimeCount;
            }

            return hasInvalidExits;
        }

        private PlayerExitStatus ValidateSimultaneousExits(IReadOnlyDictionary<int, PlayerExit> exits)
        {
            PlayerExitStatus exitStatus = PlayerExitStatus.RoundRestarted;

            foreach (int playerId in exits.Keys)
            {
                if (exitStatus == PlayerExitStatus.RoundRestarted)
                {
                    exitStatus = ValidateExit(playerId);
                }
            }

            return exitStatus;
        }

        private PlayerExitStatus ApplySimultaneousExits(IReadOnlyDictionary<int, PlayerExit> exits,
            Func<int, int> chooseRandomCardIndex)
        {
            MatchPlayer[] leavingPlayers = _players.Where(player => exits.ContainsKey(player.PlayerId)).ToArray();
            int remainingPlayerCount = _players.Count(player => player.IsInPlay) - leavingPlayers.Length;
            MatchPlayer affectedPlayer = leavingPlayers[FirstLeavingPlayerIndex];
            bool isRandomCardRequired = false;

            if (remainingPlayerCount > LastSurvivorCount && PendingPunishment != null)
            {
                affectedPlayer = FindAffectedPlayer(leavingPlayers);
                isRandomCardRequired = IsActiveChooserOnly(affectedPlayer);
            }

            int? randomCardIndex;
            bool canApplyExits = TryPrepareExitCardIndex(isRandomCardRequired, chooseRandomCardIndex,
                out randomCardIndex);
            PlayerExitStatus exitStatus = PlayerExitStatus.RandomIndexNotValid;

            if (canApplyExits)
            {
                foreach (MatchPlayer player in leavingPlayers)
                {
                    player.Exit = exits[player.PlayerId];
                }

                if (remainingPlayerCount == NoRemainingPlayers)
                {
                    DiscardRoundAndPunishment();
                    Phase = RoundPhase.MatchFinished;
                    exitStatus = PlayerExitStatus.MatchFinished;
                }
                else
                {
                    exitStatus = ApplyExit(affectedPlayer, randomCardIndex);
                }
            }

            return exitStatus;
        }

        private bool TryPrepareExitCardIndex(bool isRandomCardRequired, Func<int, int> pickRandomIndex,
            out int? randomCardIndex)
        {
            randomCardIndex = null;
            bool canApplyExit = true;

            if (isRandomCardRequired)
            {
                int cardIndex;
                canApplyExit = TryPickRandomCardIndex(pickRandomIndex, out cardIndex);

                if (canApplyExit)
                {
                    randomCardIndex = cardIndex;
                }
            }

            return canApplyExit;
        }

        private MatchPlayer FindAffectedPlayer(IReadOnlyList<MatchPlayer> leavingPlayers)
        {
            MatchPlayer affectedPlayer = leavingPlayers.FirstOrDefault(player =>
                player.PlayerId == PendingPunishment.PunishedPlayerId)
                ?? leavingPlayers.FirstOrDefault(IsActiveChooserOnly)
                ?? leavingPlayers[FirstLeavingPlayerIndex];

            return affectedPlayer;
        }

        private PlayerExitStatus ApplyExit(MatchPlayer leavingPlayer, int? randomCardIndex)
        {
            PlayerExitStatus exitStatus = PlayerExitStatus.RoundRestarted;

            if (HasSinglePlayerInPlay())
            {
                DiscardRoundAndPunishment();
                FinishAfterLastExit(leavingPlayer);
                exitStatus = PlayerExitStatus.MatchFinished;
            }
            else if (Phase == RoundPhase.PunishmentPending)
            {
                exitStatus = ApplyExitDuringPunishment(leavingPlayer, randomCardIndex);
            }
            else
            {
                DiscardRoundInProgress();
                StartNextRound();
            }

            return exitStatus;
        }

        private PlayerExitStatus ApplyExitDuringPunishment(MatchPlayer leavingPlayer, int? randomCardIndex)
        {
            PlayerExitStatus exitStatus = PlayerExitStatus.ExitRecorded;

            if (leavingPlayer.PlayerId == PendingPunishment.PunishedPlayerId)
            {
                PendingPunishment = null;
                StartNextRound();
                exitStatus = PlayerExitStatus.PunishmentCancelled;
            }
            else if (randomCardIndex.HasValue)
            {
                ApplyPunishment(randomCardIndex.Value);
                exitStatus = PlayerExitStatus.PunishmentResolvedAtRandom;
            }

            if (Phase == RoundPhase.MatchFinished)
            {
                exitStatus = PlayerExitStatus.MatchFinished;
            }

            return exitStatus;
        }

        private void DiscardRoundAndPunishment()
        {
            PendingPunishment = null;
            DiscardRoundInProgress();
        }

        private void FinishAfterLastExit(MatchPlayer leavingPlayer)
        {
            if (leavingPlayer.Exit.Cause == PlayerExitCause.Disconnection)
            {
                FinishByCompetitiveProgress();
            }
            else
            {
                FinishWithLastPlayerInPlay();
            }
        }

        private void FinishByCompetitiveProgress()
        {
            MatchPlayer[] contenders = _players.Where(IsProgressContender).ToArray();
            int highestChallengeCount = contenders.Max(player => player.SuccessfulChallengeCount);
            MatchPlayer[] leaders = contenders
                .Where(player => player.SuccessfulChallengeCount == highestChallengeCount)
                .ToArray();
            bool hasSingleLeader = highestChallengeCount > NoSuccessfulChallenges
                && leaders.Length == SingleLeaderCount;

            if (hasSingleLeader)
            {
                Winner = leaders.Single();
            }

            WasCancelledByDisconnections = !hasSingleLeader;
            Phase = RoundPhase.MatchFinished;
        }

        private static bool IsProgressContender(MatchPlayer player)
        {
            bool isContender = player.IsInPlay
                || (player.HasLeftMatch && player.Exit.Cause == PlayerExitCause.Disconnection);

            return isContender;
        }

        private bool IsActiveChooserOnly(MatchPlayer leavingPlayer)
        {
            bool isChooserOnly = Phase == RoundPhase.PunishmentPending && IsChooserWithoutPunishment(leavingPlayer);
            bool isActiveChooserOnly = isChooserOnly && !PendingPunishment.IsSuspended;

            return isActiveChooserOnly;
        }

        private bool LeavesSinglePlayerInPlay()
        {
            bool hasSingleRemainingPlayer = _players.Count(player => player.IsInPlay) - LeavingPlayerCount
                == LastSurvivorCount;

            return hasSingleRemainingPlayer;
        }

        private static PlayerExitStatus ValidateExitArguments(PlayerExit exit, Func<int, int> chooseRandomCardIndex)
        {
            PlayerExitStatus status = PlayerExitStatus.RoundRestarted;

            if (exit == null)
            {
                status = PlayerExitStatus.InvalidExit;
            }
            else if (chooseRandomCardIndex == null)
            {
                status = PlayerExitStatus.MissingRandomSelector;
            }

            return status;
        }

        private PlayerExitStatus ValidateExit(int playerId)
        {
            PlayerExitStatus exitStatus = PlayerExitStatus.RoundRestarted;
            MatchPlayer participant = FindParticipant(playerId);

            if (Phase == RoundPhase.MatchFinished)
            {
                exitStatus = PlayerExitStatus.MatchAlreadyFinished;
            }
            else if (participant == null)
            {
                exitStatus = PlayerExitStatus.PlayerNotInMatch;
            }
            else if (participant.HasLeftMatch)
            {
                exitStatus = PlayerExitStatus.PlayerAlreadyLeft;
            }
            else if (participant.IsEliminated)
            {
                exitStatus = PlayerExitStatus.EliminatedPlayerLeft;
            }

            return exitStatus;
        }

        private void DiscardRoundInProgress()
        {
            foreach (MatchPlayer player in _players)
            {
                player.ReturnPileToHand();
            }

            Resolution = null;
            ResetBetting();
        }

        private MatchPlayer FindParticipant(int playerId)
        {
            MatchPlayer participant = _players.FirstOrDefault(player => player.PlayerId == playerId);

            return participant;
        }

        private bool IsChooserWithoutPunishment(MatchPlayer leavingPlayer)
        {
            return leavingPlayer.PlayerId == PendingPunishment.ChooserPlayerId
                && leavingPlayer.PlayerId != PendingPunishment.PunishedPlayerId;
        }
    }
}