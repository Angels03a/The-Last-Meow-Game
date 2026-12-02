using System;
using System.Collections.Generic;
using System.Linq;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Engine;
using TLMG.Services.Sessions;

namespace TLMG.Services.Helpers
{
    internal static class MatchViewHelper
    {
        private const int NoUserId = 0;

        private static readonly Dictionary<CardKind, MatchCardKind> _contractCardsByEngineCard =
            new Dictionary<CardKind, MatchCardKind>
            {
                { CardKind.Safe, MatchCardKind.Safe },
                { CardKind.FatalCat, MatchCardKind.FatalCat }
            };

        private static readonly Dictionary<MatchCardKind, CardKind> _engineCardsByContractCard =
            new Dictionary<MatchCardKind, CardKind>
            {
                { MatchCardKind.Safe, CardKind.Safe },
                { MatchCardKind.FatalCat, CardKind.FatalCat }
            };

        private static readonly Dictionary<RoundPhase, MatchRoundPhase> _contractPhasesByEnginePhase =
            new Dictionary<RoundPhase, MatchRoundPhase>
            {
                { RoundPhase.PlacingCards, MatchRoundPhase.PlacingCards },
                { RoundPhase.Betting, MatchRoundPhase.Betting },
                { RoundPhase.ChallengeReady, MatchRoundPhase.ChallengeReady },
                { RoundPhase.PunishmentPending, MatchRoundPhase.PunishmentPending },
                { RoundPhase.MatchFinished, MatchRoundPhase.MatchFinished }
            };

        internal static MatchView CreateMatchView(MatchViewContext context, int viewerUserId)
        {
            MatchState matchState = context.MatchState;
            MatchPlayer viewer = (from player in matchState.Players
                                  where player.PlayerId == viewerUserId
                                  select player).FirstOrDefault();
            int playerInTurnUserId = matchState.PlayerInTurn.PlayerId;

            if (matchState.Phase == RoundPhase.PunishmentPending)
            {
                playerInTurnUserId = matchState.PendingPunishment.ChooserPlayerId;
            }
            else if (matchState.Phase == RoundPhase.MatchFinished)
            {
                playerInTurnUserId = NoUserId;
            }

            MatchView matchView = new MatchView
            {
                MatchId = context.MatchId,
                Version = context.Version,
                RoundNumber = matchState.RoundNumber,
                Phase = ConvertToContractPhase(matchState.Phase),
                PlayerInTurnUserId = playerInTurnUserId,
                Players = CreatePlayerViews(context),
                OwnHandCards = ConvertToContractCards(viewer?.HandCards),
                OwnPileCards = ConvertToContractCards(viewer?.PileCards),
                CurrentBet = matchState.CurrentBet,
                BetLeaderUserId = matchState.BetLeader?.PlayerId ?? NoUserId,
                ChallengesToWin = matchState.ModeRules.SuccessfulChallengesToWin,
                WinnerUserId = matchState.Winner?.PlayerId ?? NoUserId,
                FinalStandings = CreateFinalStandings(context),
                CardsOnTable = matchState.CardsOnTable,
                Challenge = CreateChallengeView(context.LastChallenge),
                Punishment = CreatePunishmentView(matchState)
            };
            MatchActionAvailabilityHelper.ApplyAvailability(matchView, matchState, viewer);

            return matchView;
        }

        internal static MatchRoundPhase ConvertToContractPhase(RoundPhase enginePhase)
        {
            MatchRoundPhase contractPhase = _contractPhasesByEnginePhase[enginePhase];

            return contractPhase;
        }

        internal static MatchCardKind ConvertToContractCard(CardKind engineCard)
        {
            MatchCardKind contractCard = _contractCardsByEngineCard[engineCard];

            return contractCard;
        }

        internal static bool TryConvertToEngineCard(MatchCardKind contractCard, out CardKind engineCard)
        {
            bool isValid = _engineCardsByContractCard.TryGetValue(contractCard, out engineCard);

            return isValid;
        }

        private static List<MatchStandingView> CreateFinalStandings(MatchViewContext context)
        {
            List<MatchStandingView> standingViews = null;

            if (context.MatchState.Phase == RoundPhase.MatchFinished && context.GuestUserIds != null)
            {
                FinalStandings finalStandings =
                    FinalStandings.CalculateFromMatch(context.MatchState, context.GuestUserIds);

                if (finalStandings.Status == FinalStandingsStatus.Calculated)
                {
                    standingViews = new List<MatchStandingView>();

                    foreach (PlayerStanding standing in finalStandings.Standings)
                    {
                        string nickname;

                        if (!context.NicknamesByUserId.TryGetValue(standing.PlayerId, out nickname))
                        {
                            nickname = string.Empty;
                        }

                        standingViews.Add(new MatchStandingView
                        {
                            UserId = standing.PlayerId,
                            Nickname = nickname,
                            AvatarKey = context.AvatarKeysByUserId[standing.PlayerId],
                            Position = standing.Position,
                            Points = standing.Points
                        });
                    }
                }
            }

            return standingViews;
        }

        private static List<MatchPlayerView> CreatePlayerViews(MatchViewContext context)
        {
            List<MatchPlayerView> playerViews = new List<MatchPlayerView>();

            foreach (MatchPlayer player in context.MatchState.Players)
            {
                playerViews.Add(new MatchPlayerView
                {
                    UserId = player.PlayerId,
                    Nickname = context.NicknamesByUserId[player.PlayerId],
                    AvatarKey = context.AvatarKeysByUserId[player.PlayerId],
                    HandCardCount = player.HandCards.Count,
                    PileCardCount = player.PileCards.Count,
                    IsEliminated = player.IsEliminated,
                    SuccessfulChallengeCount = player.SuccessfulChallengeCount,
                    HasWithdrawnFromBet = player.HasWithdrawnFromBet,
                    HasLeftMatch = player.HasLeftMatch,
                    RevealedPileCards = player.PileCards.Reverse()
                        .Take(player.RevealedCardCount)
                        .Select(ConvertToContractCard)
                        .ToList()
                });
            }

            return playerViews;
        }

        private static MatchChallengeView CreateChallengeView(MatchChallengeRecord challengeRecord)
        {
            MatchChallengeView challengeView = null;

            if (challengeRecord != null)
            {
                challengeView = new MatchChallengeView
                {
                    BettorUserId = challengeRecord.BettorUserId,
                    PromisedCount = challengeRecord.PromisedCount,
                    ChallengeStatus = challengeRecord.ChallengeStatus,
                    RevealedCards = (from card in challengeRecord.RevealedCards
                                     select new MatchRevealedCardView
                                     {
                                         PileOwnerUserId = card.PileOwnerUserId,
                                         Card = card.Card
                                     }).ToList(),
                    PunishedUserId = challengeRecord.PunishedUserId,
                    PunishmentChooserUserId = challengeRecord.PunishmentChooserUserId,
                    PunishmentResolution = challengeRecord.PunishmentResolution
                };
            }

            return challengeView;
        }

        private static MatchPunishmentView CreatePunishmentView(MatchState matchState)
        {
            MatchPunishmentView punishmentView = null;
            PendingPunishment pendingPunishment = matchState.PendingPunishment;

            if (pendingPunishment != null)
            {
                MatchPlayer punishedPlayer = (from player in matchState.Players
                                              where player.PlayerId == pendingPunishment.PunishedPlayerId
                                              select player).First();
                punishmentView = new MatchPunishmentView
                {
                    ChooserUserId = pendingPunishment.ChooserPlayerId,
                    PunishedUserId = pendingPunishment.PunishedPlayerId,
                    IsBlindChoice = pendingPunishment.IsBlindChoice,
                    CardSlotCount = punishedPlayer.HandCards.Count
                };
            }

            return punishmentView;
        }

        private static List<MatchCardKind> ConvertToContractCards(IReadOnlyList<CardKind> engineCards)
        {
            List<MatchCardKind> contractCards = new List<MatchCardKind>();

            if (engineCards != null)
            {
                contractCards.AddRange(engineCards.Select(ConvertToContractCard));
            }

            return contractCards;
        }
    }
}