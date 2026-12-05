using System;
using System.Collections.Generic;

using Xunit;

using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    internal static class MatchStateScenarios
    {
        internal const int FirstPlayerId = 1;
        internal const int SecondPlayerId = 2;
        internal const int ThirdPlayerId = 3;
        internal const int CardsPerPlayerCount = 4;
        internal const string FirstAvatarKey = "AVATAR_LION";
        internal const string SecondAvatarKey = "AVATAR_ROCKET";

        private const int OneCardBet = 1;
        private const int TwoCardBet = 2;
        private const int RoundsToWin = 2;
        private const int GraceSeconds = 15;
        private const int FirstDisconnectionSeconds = 60;
        private const int SecondDisconnectionSeconds = 120;
        private const int FirstIndex = 0;
        private const string NicknamePrefix = "Jugador";

        internal static readonly DateTime _startUtc = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

        internal static MatchState CreateStarted()
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                CardsPerPlayerCount,
                out MatchModeRules modeRules));

            Assert.True(MatchState.TryCreate(modeRules,
                new List<int> { FirstPlayerId, SecondPlayerId, ThirdPlayerId }, out MatchState matchState));

            return matchState;
        }

        internal static MatchViewContext CreateContext(MatchState matchState, MatchChallengeRecord lastChallenge,
            IReadOnlyList<int> guestUserIds = null)
        {
            Dictionary<int, string> nicknames = new Dictionary<int, string>
            {
                { FirstPlayerId, NicknamePrefix + FirstPlayerId },
                { SecondPlayerId, NicknamePrefix + SecondPlayerId },
                { ThirdPlayerId, NicknamePrefix + ThirdPlayerId }
            };

            const int InitialMatchVersion = 1;
            Dictionary<int, string> avatarKeys = new Dictionary<int, string>
            {
                { FirstPlayerId, FirstAvatarKey },
                { SecondPlayerId, SecondAvatarKey },
                { ThirdPlayerId, AvatarCatalog.DefaultAvatarKey }
            };
            MatchViewContext context = new MatchViewContext(Guid.NewGuid(), InitialMatchVersion,
                matchState, nicknames, avatarKeys, lastChallenge, guestUserIds);

            return context;
        }

        internal static MatchState PlaceOneCardEach(CardKind secondPlayerCard)
        {
            MatchState matchState = CreateStarted();
            matchState.PlaceCard(FirstPlayerId, CardKind.Safe);
            matchState.PlaceCard(SecondPlayerId, secondPlayerCard);
            matchState.PlaceCard(ThirdPlayerId, CardKind.Safe);

            return matchState;
        }

        internal static MatchState ReachChallengeReady(CardKind secondPlayerCard)
        {
            MatchState matchState = PlaceOneCardEach(secondPlayerCard);
            matchState.OpenBet(FirstPlayerId, TwoCardBet);
            matchState.WithdrawFromBet(SecondPlayerId);
            matchState.WithdrawFromBet(ThirdPlayerId);

            return matchState;
        }

        internal static MatchState ReachBlindPunishment()
        {
            MatchState matchState = ReachChallengeReady(CardKind.FatalCat);
            matchState.RevealCard(FirstPlayerId, FirstPlayerId, _startUtc);
            matchState.RevealCard(FirstPlayerId, SecondPlayerId, _startUtc);

            return matchState;
        }

        internal static MatchState ReachOwnPunishment()
        {
            MatchState matchState = CreateStarted();
            matchState.PlaceCard(FirstPlayerId, CardKind.FatalCat);
            matchState.PlaceCard(SecondPlayerId, CardKind.Safe);
            matchState.PlaceCard(ThirdPlayerId, CardKind.Safe);
            matchState.OpenBet(FirstPlayerId, OneCardBet);
            matchState.WithdrawFromBet(SecondPlayerId);
            matchState.WithdrawFromBet(ThirdPlayerId);
            matchState.RevealCard(FirstPlayerId, FirstPlayerId, _startUtc);

            return matchState;
        }

        internal static MatchState ReachMatchFinished()
        {
            MatchState matchState = CreateStarted();

            for (int roundNumber = 0; roundNumber < RoundsToWin; roundNumber++)
            {
                matchState.PlaceCard(FirstPlayerId, CardKind.Safe);
                matchState.PlaceCard(SecondPlayerId, CardKind.Safe);
                matchState.PlaceCard(ThirdPlayerId, CardKind.Safe);
                matchState.OpenBet(FirstPlayerId, OneCardBet);
                matchState.WithdrawFromBet(SecondPlayerId);
                matchState.WithdrawFromBet(ThirdPlayerId);
                matchState.RevealCard(FirstPlayerId, FirstPlayerId, _startUtc);
            }

            return matchState;
        }

        internal static MatchState ReachDisconnectionFinish(params int[] challengeWinnerIds)
        {
            MatchState matchState = CreateStarted();

            foreach (int playerId in challengeWinnerIds)
            {
                WinChallenge(matchState, playerId);
            }

            matchState.RemovePlayer(FirstPlayerId, CreateDefinitiveDisconnection(FirstDisconnectionSeconds),
                PickFirstIndex);
            matchState.RemovePlayer(SecondPlayerId, CreateDefinitiveDisconnection(SecondDisconnectionSeconds),
                PickFirstIndex);

            return matchState;
        }

        internal static void WinChallenge(MatchState matchState, int playerId)
        {
            PlaceSafeCardsUntilTurnOf(matchState, playerId);
            Assert.Equal(CardPlacementStatus.Placed, matchState.PlaceCard(playerId, CardKind.Safe));
            PlaceSafeCardsUntilTurnOf(matchState, playerId);
            Assert.Equal(BetActionStatus.Accepted, matchState.OpenBet(playerId, OneCardBet));

            while (matchState.Phase == RoundPhase.Betting)
            {
                Assert.Equal(BetActionStatus.Accepted, matchState.WithdrawFromBet(matchState.PlayerInTurn.PlayerId));
            }

            Assert.Equal(ChallengeRevealStatus.ChallengeSucceeded,
                matchState.RevealCard(playerId, playerId, _startUtc));
        }

        private static void PlaceSafeCardsUntilTurnOf(MatchState matchState, int playerId)
        {
            while (matchState.PlayerInTurn.PlayerId != playerId)
            {
                Assert.Equal(CardPlacementStatus.Placed,
                    matchState.PlaceCard(matchState.PlayerInTurn.PlayerId, CardKind.Safe));
            }
        }

        private static PlayerExit CreateDefinitiveDisconnection(int startedAfterSeconds)
        {
            DateTime startedAtUtc = _startUtc.AddSeconds(startedAfterSeconds);
            Assert.True(PlayerExit.TryCreateDisconnection(startedAtUtc, startedAtUtc.AddSeconds(GraceSeconds),
                out PlayerExit exit));

            return exit;
        }

        private static int PickFirstIndex(int count)
        {
            return FirstIndex;
        }
    }
}