using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Services.Lobby;
using TLMG.Services.Moderation;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    internal sealed class MatchPlayScenario
    {
        internal const int FirstUserId = 1;
        internal const int InitialVersion = 1;
        internal const int CardsPerPlayerCount = 4;
        internal const string LobbyChannelPrefix = "lobby";
        internal const string MatchChannelPrefix = "match";
        internal const string NicknamePrefix = "Player";
        private const int CountdownSeconds = 3;
        private const int FirstPulseSequence = 1;
        private const int SecondPulseSequence = 2;
        private const int NoConfirmedSequence = 0;
        internal const string FriendsChannelPrefix = "friends";
        private const int BlindPunishmentBet = 2;

        private readonly int _cardsPerPlayer;

        private readonly Dictionary<int, string> _tokensByUserId = new Dictionary<int, string>();
        private readonly Dictionary<int, MatchCallbackStub> _callbacksByUserId =
            new Dictionary<int, MatchCallbackStub>();
        private readonly Dictionary<int, LobbyCallbackStub> _lobbyCallbacksByUserId =
            new Dictionary<int, LobbyCallbackStub>();

        internal MatchPlayScenario(int playerCount)
            : this(playerCount, FirstUserId, new ManualUtcClock(), new ScriptedRandom(), null, CardsPerPlayerCount)
        {
        }

        internal MatchPlayScenario(int playerCount, int cardsPerPlayer)
            : this(playerCount, FirstUserId, new ManualUtcClock(), new ScriptedRandom(), null, cardsPerPlayer)
        {
        }

        private MatchPlayScenario(
            int playerCount,
            int firstUserId,
            ManualUtcClock clock,
            ScriptedRandom randomSource,
            MatchPlayScenario previousScenario,
            int cardsPerPlayer)
        {
            _cardsPerPlayer = cardsPerPlayer;
            Clock = clock;
            RandomSource = randomSource;
            if (previousScenario == null)
            {
                Registry = new SessionRegistry(clock.ReadUtcNow, randomSource.PickIndex);
                Registry.ConfigureBlockPolicy(new BlockPolicy(new NoBlocksRepository()));
                History = new MatchHistoryStub();
                MatchStart = History.CreateCoordinatorFor(Registry);
            }
            else
            {
                Registry = previousScenario.Registry;
                History = previousScenario.History;
                MatchStart = previousScenario.MatchStart;
            }
            UserIds = Enumerable.Range(firstUserId, playerCount).ToList().AsReadOnly();
            CreateRoomWithAllPlayers();
            StartMatch();
        }

        internal SessionRegistry Registry { get; }

        internal MatchStartCoordinator MatchStart { get; }

        internal MatchHistoryStub History { get; }

        internal ManualUtcClock Clock { get; }

        internal ScriptedRandom RandomSource { get; }

        internal IReadOnlyList<int> UserIds { get; }

        internal int RoomId { get; private set; }

        internal Guid MatchId { get; private set; }

        internal int CreatorUserId => UserIds[0];

        internal MatchPlayScenario CreateAnotherMatch(int playerCount, int firstUserId)
        {
            return new MatchPlayScenario(playerCount, firstUserId, Clock, RandomSource, this, CardsPerPlayerCount);
        }

        internal string TokenOf(int userId)
        {
            return _tokensByUserId[userId];
        }

        internal MatchCallbackStub CallbackOf(int userId)
        {
            MatchCallbackStub callback;

            if (!_callbacksByUserId.TryGetValue(userId, out callback))
            {
                callback = new MatchCallbackStub();
                _callbacksByUserId[userId] = callback;
            }

            return callback;
        }

        internal LobbyCallbackStub LobbyCallbackOf(int userId)
        {
            LobbyCallbackStub callback;

            if (!_lobbyCallbacksByUserId.TryGetValue(userId, out callback))
            {
                callback = new LobbyCallbackStub();
                _lobbyCallbacksByUserId[userId] = callback;
            }

            return callback;
        }

        internal SessionChannelCaller MatchCallerOf(int userId)
        {
            return new SessionChannelCaller(TokenOf(userId), MatchChannelPrefix + userId);
        }

        internal MatchDelivery Subscribe(int userId)
        {
            return Registry.SubscribeToMatch(MatchCallerOf(userId), MatchId, CallbackOf(userId));
        }

        internal void ConfirmMatchLinks(IEnumerable<SessionChannelCaller> callers, TimeSpan interval)
        {
            Dictionary<SessionChannelCaller, int> echoes = new Dictionary<SessionChannelCaller, int>();
            foreach (SessionChannelCaller caller in callers)
            {
                int echo = SendMatchPulse(caller, FirstPulseSequence, NoConfirmedSequence);
                echoes.Add(caller, echo);
            }

            Clock.Advance(interval);
            foreach (KeyValuePair<SessionChannelCaller, int> entry in echoes)
            {
                SendMatchPulse(entry.Key, SecondPulseSequence, entry.Value);
            }
        }

        private int SendMatchPulse(SessionChannelCaller caller, int sequence, int confirmedSequence)
        {
            int echo = NoConfirmedSequence;

            void RecordEcho(int echoedSequence, OperationResult result)
            {
                Assert.True(result.IsSuccess);
                Assert.Equal(string.Empty, result.ErrorKey);
                echo = echoedSequence;
            }

            HeartbeatPulse pulse = new HeartbeatPulse(HeartbeatChannel.Match, sequence, confirmedSequence);
            foreach (Action notification in Registry.ProcessHeartbeat(caller, pulse, RecordEcho))
            {
                notification();
            }

            Assert.Equal(sequence, echo);
            return echo;
        }

        internal void SubscribeAll()
        {
            foreach (int userId in UserIds)
            {
                Assert.True(Subscribe(userId).IsSuccess);
            }
        }

        internal MatchDelivery Place(int userId, MatchCardKind cardKind)
        {
            return Registry.PlaceCard(MatchCallerOf(userId), cardKind);
        }

        internal MatchDelivery PlaceBet(int userId, int betValue)
        {
            return Registry.PlaceBet(MatchCallerOf(userId), betValue);
        }

        internal MatchDelivery Withdraw(int userId)
        {
            return Registry.WithdrawFromBet(MatchCallerOf(userId));
        }

        internal MatchDelivery Reveal(int userId, int pileOwnerUserId)
        {
            return Registry.RevealCard(MatchCallerOf(userId), pileOwnerUserId);
        }

        internal MatchDelivery Choose(int userId, int cardIndex)
        {
            return Registry.ChoosePunishmentCard(MatchCallerOf(userId), cardIndex);
        }

        internal void ReachChallengeReady(MatchCardKind secondPlayerCard, int betValue)
        {
            Place(UserIds[0], MatchCardKind.Safe);
            Place(UserIds[1], secondPlayerCard);
            Place(UserIds[2], MatchCardKind.Safe);
            PlaceBet(UserIds[0], betValue);
            Withdraw(UserIds[1]);
            Withdraw(UserIds[2]);
        }

        internal void WinRoundWithABetOfOne()
        {
            ReachChallengeReady(MatchCardKind.Safe, 1);
            Reveal(UserIds[0], UserIds[0]);
        }

        internal void ReachBlindPunishment()
        {
            ReachChallengeReady(MatchCardKind.FatalCat, BlindPunishmentBet);
            Reveal(UserIds[0], UserIds[0]);
            Reveal(UserIds[0], UserIds[1]);
        }

        internal void ReachOwnPunishment()
        {
            Place(UserIds[0], MatchCardKind.FatalCat);
            Place(UserIds[1], MatchCardKind.Safe);
            Place(UserIds[2], MatchCardKind.Safe);
            PlaceBet(UserIds[0], 1);
            Withdraw(UserIds[1]);
            Withdraw(UserIds[2]);
            Reveal(UserIds[0], UserIds[0]);
        }

        internal void PlaceOneSafeCardEach()
        {
            foreach (int userId in UserIds)
            {
                Place(userId, MatchCardKind.Safe);
            }
        }

        internal MatchView ReadViewAs(int userId)
        {
            MatchDelivery result = Subscribe(userId);
            Assert.True(result.IsSuccess);
            MatchCallbackStub callback = CallbackOf(userId);
            MatchViewDelivery delivery = Assert.Single(result.ViewDeliveries.Where(
                entry => entry.Callback == callback));
            Assert.NotNull(delivery.MatchView);

            return delivery.MatchView;
        }

        internal int ReadVersionAs(int userId)
        {
            return ReadViewAs(userId).Version;
        }

        internal bool CloseMatchChannelOf(int userId)
        {
            return Registry.RemoveMatchChannel(MatchChannelPrefix + userId, CallbackOf(userId));
        }

        internal static IEnumerable<IMatchManagerCallback> RecipientsOf(MatchDelivery delivery)
        {
            return delivery.ViewDeliveries.Select(viewDelivery => viewDelivery.Callback);
        }

        internal static SessionChannelCaller CallerWithToken(string sessionToken)
        {
            return new SessionChannelCaller(sessionToken, MatchChannelPrefix + FirstUserId);
        }

        internal void LeaveAll()
        {
            foreach (int userId in UserIds)
            {
                Registry.LeaveRoom(TokenOf(userId), out _);
            }
        }

        private SessionChannelCaller LobbyCallerOf(int userId)
        {
            return new SessionChannelCaller(TokenOf(userId), LobbyChannelPrefix + userId);
        }

        private void CreateRoomWithAllPlayers()
        {
            _tokensByUserId[CreatorUserId] = StartSessionOf(CreatorUserId);
            LobbyMembershipChange room = Registry.CreateRoom(
                LobbyCallerOf(CreatorUserId), LobbyCallbackOf(CreatorUserId));
            Assert.Equal(LobbyChangeStatus.Applied, room.Status);
            RoomId = room.RoomId;

            foreach (int userId in UserIds.Skip(1))
            {
                string token = StartSessionOf(userId);
                _tokensByUserId[userId] = token;
                Registry.SubscribeFriendsChannel(
                    new SessionChannelCaller(token, FriendsChannelPrefix + userId),
                    null, Array.Empty<int>());
                RoomInvitationCreation invitation = Registry.CreateRoomInvitation(TokenOf(CreatorUserId), userId);
                Assert.Equal(FriendsChangeStatus.Applied, invitation.Status);
                RoomInvitationAcceptance acceptance = Registry.AcceptRoomInvitation(token, invitation.InvitationId);
                Assert.Equal(FriendsChangeStatus.Applied, acceptance.Status);
                LobbyMembershipChange entry = Registry.EnterRoom(
                    LobbyCallerOf(userId), RoomId, LobbyCallbackOf(userId));
                Assert.Equal(LobbyChangeStatus.Applied, entry.Status);
            }
        }

        private string StartSessionOf(int userId)
        {
            SessionEnd replacedSession;

            Assert.True(Registry.TryStartRegisteredSession(
                PlayerSession.CreateRegistered(userId, NicknamePrefix + userId),
                out string token, out replacedSession));
            return token;
        }

        private void StartMatch()
        {
            Registry.ChangeCardsPerPlayer(LobbyCallerOf(CreatorUserId), RoomId, _cardsPerPlayer);

            foreach (int userId in UserIds)
            {
                Registry.ChangePlayerReadiness(LobbyCallerOf(userId), RoomId, true);
            }

            Clock.Advance(TimeSpan.FromSeconds(CountdownSeconds));
            long countdownId = Registry.ChangePlayerReadiness(LobbyCallerOf(CreatorUserId), RoomId, true)
                .Room.Start.CountdownId;
            LobbyMembershipChange change =
                MatchStart.RequestMatchStart(LobbyCallerOf(CreatorUserId), RoomId, countdownId);
            Assert.Equal(LobbyChangeStatus.Applied, change.Status);
            MatchId = change.Room.Start.MatchId.Value;
        }
    }
}