using System.Collections.Generic;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Leaderboard;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class LeaderboardServiceTests
    {
        private const int RequestedPersonalRank = 2;
        private const int RequestedPersonalPoints = 15;
        private const int RequestedPlayerLimit = 100;
        private const int ExpectedPlayerCount = 3;
        private const int ExpectedReceivedPlayerCount = 2;

        private readonly PlayerRepositoryStub _players = new PlayerRepositoryStub();

        [Fact]
        public void GetLeaderboard_WithSeveralPlayers_TranslatesEveryPropertyOfEachPlayer()
        {
            LeaderboardService service = CreateService();
            _players.Leaderboard = CreateSuccessfulLookup(
                CreateWhiskers(),
                CreateMittens(),
                CreateFelix());

            LeaderboardStandings result = service.GetLeaderboard(string.Empty);

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.Equal(ExpectedPlayerCount, result.Players.Count);
            AssertPlayer(result.Players[0], CreateWhiskers());
            AssertPlayer(result.Players[1], CreateMittens());
            AssertPlayer(result.Players[2], CreateFelix());
        }

        [Fact]
        public void GetLeaderboard_WithPlayersNotSortedByPoints_KeepsTheOrderOfTheRepository()
        {
            LeaderboardService service = CreateService();
            _players.Leaderboard = CreateSuccessfulLookup(
                new RankedPlayer
                {
                    Nickname = "Low",
                    ProfileImage = "AVATAR_CAT",
                    TotalPoints = 10,
                    TotalWins = 1,
                    TotalGamesPlayed = 2
                },
                new RankedPlayer
                {
                    Nickname = "High",
                    ProfileImage = "AVATAR_CAT",
                    TotalPoints = 90,
                    TotalWins = 5,
                    TotalGamesPlayed = 6
                },
                new RankedPlayer
                {
                    Nickname = "Middle",
                    ProfileImage = "AVATAR_CAT",
                    TotalPoints = 40,
                    TotalWins = 2,
                    TotalGamesPlayed = 4
                });

            LeaderboardStandings result = service.GetLeaderboard(string.Empty);

            Assert.Equal(new[] { "Low", "High", "Middle" }, NicknamesOf(result.Players));
        }

        [Fact]
        public void GetLeaderboard_WithPlayersTiedOnPoints_KeepsTheOrderOfTheRepository()
        {
            LeaderboardService service = CreateService();
            _players.Leaderboard = CreateSuccessfulLookup(
                new RankedPlayer
                {
                    Nickname = "Zed",
                    ProfileImage = "AVATAR_CAT",
                    TotalPoints = 40,
                    TotalWins = 2,
                    TotalGamesPlayed = 4
                },
                new RankedPlayer
                {
                    Nickname = "Amy",
                    ProfileImage = "AVATAR_CAT",
                    TotalPoints = 40,
                    TotalWins = 2,
                    TotalGamesPlayed = 4
                });

            LeaderboardStandings result = service.GetLeaderboard(string.Empty);

            Assert.Equal(new[] { "Zed", "Amy" }, NicknamesOf(result.Players));
        }

        [Fact]
        public void GetLeaderboard_WithNoPlayers_ReturnsSuccessWithAnEmptyList()
        {
            LeaderboardService service = CreateService();
            _players.Leaderboard = CreateSuccessfulLookup();

            LeaderboardStandings result = service.GetLeaderboard(string.Empty);

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.NotNull(result.Players);
            Assert.Empty(result.Players);
        }

        [Fact]
        public void GetLeaderboard_WhenTheQueryFails_ReturnsTheConnectionErrorWithoutPlayers()
        {
            LeaderboardService service = CreateService();
            _players.Leaderboard = new LeaderboardLookup
            {
                WasLeaderboardLookupSuccessful = false,
                Players = new List<RankedPlayer> { CreateWhiskers() }
            };

            LeaderboardStandings result = service.GetLeaderboard(string.Empty);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Leaderboard.ConnectionError, result.ErrorKey);
            Assert.Empty(result.Players);
        }

        [Fact]
        public void GetLeaderboard_WhenLookupIsNull_ReturnsFailure()
        {
            LeaderboardService service = CreateService();
            _players.Leaderboard = null;

            LeaderboardStandings result = service.GetLeaderboard(string.Empty);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Leaderboard.ConnectionError, result.ErrorKey);
            Assert.Empty(result.Players);
        }

        [Fact]
        public void GetLeaderboard_WhenPlayersAreNull_ReturnsFailure()
        {
            LeaderboardService service = CreateService();
            _players.Leaderboard = new LeaderboardLookup { WasLeaderboardLookupSuccessful = true, Players = null };

            LeaderboardStandings result = service.GetLeaderboard(string.Empty);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Leaderboard.ConnectionError, result.ErrorKey);
            Assert.Empty(result.Players);
        }

        [Fact]
        public void GetLeaderboard_WhenCalled_AsksTheRepositoryOnceForAtMostOneHundredPlayers()
        {
            LeaderboardService service = CreateService();
            _players.Leaderboard = CreateSuccessfulLookup();

            service.GetLeaderboard(string.Empty);

            Assert.Equal(new[] { RequestedPlayerLimit }, _players.RequestedLeaderboardLimits);
        }

        [Fact]
        public void GetLeaderboard_WithSeveralPlayers_DoesNotChangeTheDataReceivedFromTheRepository()
        {
            LeaderboardService service = CreateService();
            List<RankedPlayer> receivedPlayers = new List<RankedPlayer>
            {
                CreateWhiskers(),
                CreateMittens()
            };
            _players.Leaderboard = new LeaderboardLookup
            {
                WasLeaderboardLookupSuccessful = true,
                Players = receivedPlayers
            };

            service.GetLeaderboard(string.Empty);

            Assert.Equal(ExpectedReceivedPlayerCount, receivedPlayers.Count);
            AssertRankedPlayer(receivedPlayers[0], CreateWhiskers());
            AssertRankedPlayer(receivedPlayers[1], CreateMittens());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void GetLeaderboard_WithoutToken_QueriesOnlyGlobalStandings(string token)
        {
            _players.Leaderboard = CreateSuccessfulLookup();
            _players.Leaderboard.PersonalRank = RequestedPersonalRank;

            LeaderboardStandings result = CreateService().GetLeaderboard(token);

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.Null(Assert.Single(_players.RequestedLeaderboardUserIds));
            Assert.Null(result.PersonalRank);
            Assert.Null(result.PersonalPoints);
        }

        [Fact]
        public void GetLeaderboard_WithUnknownToken_RejectsBeforeQuerying()
        {
            LeaderboardStandings result = CreateService().GetLeaderboard("unknown");

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
            Assert.Empty(_players.RequestedLeaderboardUserIds);
        }

        [Fact]
        public void GetLeaderboard_WithRegisteredSession_RequestsPersonalStandings()
        {
            SessionRegistry registry = new SessionRegistry();
            Assert.True(registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(FriendsScenario.AlphaUserId, FriendsScenario.AlphaNickname),
                out string token, out _));
            _players.Leaderboard = CreateSuccessfulLookup();
            _players.Leaderboard.PersonalRank = RequestedPersonalRank;
            _players.Leaderboard.PersonalPoints = RequestedPersonalPoints;

            LeaderboardStandings result = new LeaderboardService(_players, registry).GetLeaderboard(token);

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.Equal(FriendsScenario.AlphaUserId, Assert.Single(_players.RequestedLeaderboardUserIds));
            Assert.Equal(RequestedPersonalRank, result.PersonalRank);
            Assert.Equal(RequestedPersonalPoints, result.PersonalPoints);
        }

        [Fact]
        public void GetLeaderboard_WithGuestSession_QueriesOnlyGlobalStandings()
        {
            SessionRegistry registry = new SessionRegistry();
            GuestSessionStart guest = registry.StartGuestSession();
            Assert.True(guest.IsStarted);
            _players.Leaderboard = CreateSuccessfulLookup();
            _players.Leaderboard.PersonalRank = RequestedPersonalRank;
            _players.Leaderboard.PersonalPoints = RequestedPersonalPoints;

            LeaderboardStandings result = new LeaderboardService(_players, registry).GetLeaderboard(guest.SessionToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.Null(Assert.Single(_players.RequestedLeaderboardUserIds));
            Assert.Null(result.PersonalRank);
            Assert.Null(result.PersonalPoints);
        }

        private LeaderboardService CreateService()
        {
            return new LeaderboardService(_players, new SessionRegistry());
        }

        private static LeaderboardLookup CreateSuccessfulLookup(params RankedPlayer[] rankedPlayers)
        {
            return new LeaderboardLookup
            {
                WasLeaderboardLookupSuccessful = true,
                Players = new List<RankedPlayer>(rankedPlayers)
            };
        }

        private static RankedPlayer CreateWhiskers()
        {
            return new RankedPlayer
            {
                Nickname = "Whiskers",
                ProfileImage = "AVATAR_LION",
                TotalPoints = 120,
                TotalWins = 8,
                TotalGamesPlayed = 20
            };
        }

        private static RankedPlayer CreateMittens()
        {
            return new RankedPlayer
            {
                Nickname = "Mittens",
                ProfileImage = null,
                TotalPoints = 0,
                TotalWins = 0,
                TotalGamesPlayed = 0
            };
        }

        private static RankedPlayer CreateFelix()
        {
            return new RankedPlayer
            {
                Nickname = "Felix",
                ProfileImage = string.Empty,
                TotalPoints = 45,
                TotalWins = 3,
                TotalGamesPlayed = 11
            };
        }

        private static List<string> NicknamesOf(List<LeaderboardPlayer> players)
        {
            List<string> nicknames = new List<string>();

            foreach (LeaderboardPlayer player in players)
            {
                nicknames.Add(player.Nickname);
            }

            return nicknames;
        }

        private static void AssertPlayer(
            LeaderboardPlayer player, RankedPlayer expected)
        {
            Assert.Equal(expected.Nickname, player.Nickname);
            Assert.Equal(expected.ProfileImage, player.ProfileImage);
            Assert.Equal(expected.TotalPoints, player.TotalPoints);
            Assert.Equal(expected.TotalWins, player.TotalWins);
            Assert.Equal(expected.TotalGamesPlayed, player.TotalGamesPlayed);
        }

        private static void AssertRankedPlayer(
            RankedPlayer player, RankedPlayer expected)
        {
            Assert.Equal(expected.Nickname, player.Nickname);
            Assert.Equal(expected.ProfileImage, player.ProfileImage);
            Assert.Equal(expected.TotalPoints, player.TotalPoints);
            Assert.Equal(expected.TotalWins, player.TotalWins);
            Assert.Equal(expected.TotalGamesPlayed, player.TotalGamesPlayed);
        }
    }
}
