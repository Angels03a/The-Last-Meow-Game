using System;
using System.Collections.Generic;

using TLMG.Services.Friends;
using TLMG.Services.Sessions;

using TLMG.Services.Moderation;

namespace TLMG.Services.Tests
{
    internal sealed class FriendsScenario
    {
        internal const int AlphaUserId = 1;

        internal const int BravoUserId = 2;

        internal const int CharlieUserId = 3;

        internal const string AlphaNickname = "Alpha";

        internal const string BravoNickname = "Bravo";

        internal const string CharlieNickname = "Charlie";

        internal FriendsScenario(bool isBravoOnline = true)
        {
            Repository.AddUser(AlphaUserId, AlphaNickname);
            Repository.AddUser(BravoUserId, BravoNickname);
            Repository.AddUser(CharlieUserId, CharlieNickname);
            BlockPolicy blockPolicy = new BlockPolicy(Blocks);
            Registry.ConfigureBlockPolicy(blockPolicy);
            Service = new FriendsService(Repository, Registry, Registry, blockPolicy);
            AlphaToken = StartRegisteredSession(AlphaUserId, AlphaNickname, AlphaCallback);

            if (isBravoOnline)
            {
                BravoToken = StartRegisteredSession(BravoUserId, BravoNickname, BravoCallback);
            }
            else
            {
                BravoToken = Registry.StartRegisteredSession(BravoUserId, BravoNickname, out SessionEnd replacedBravo);
            }

            CharlieToken = Registry.StartRegisteredSession(
                CharlieUserId, CharlieNickname, out SessionEnd replacedCharlie);
        }

        internal NoBlocksRepository Blocks { get; } = new NoBlocksRepository();

        internal SessionRegistry Registry { get; } = new SessionRegistry();

        internal FriendshipRepositoryStub Repository { get; } = new FriendshipRepositoryStub();

        internal FriendsService Service { get; }

        internal FriendsCallbackStub AlphaCallback { get; } = new FriendsCallbackStub();

        internal FriendsCallbackStub BravoCallback { get; } = new FriendsCallbackStub();

        internal string AlphaToken { get; }

        internal string BravoToken { get; }

        internal string CharlieToken { get; }

        internal static void Deliver(IReadOnlyList<Action> notifications)
        {
            foreach (Action notification in notifications)
            {
                notification();
            }
        }

        private string StartRegisteredSession(int userId, string nickname, FriendsCallbackStub callback)
        {
            string token = Registry.StartRegisteredSession(userId, nickname, out SessionEnd replacedSession);
            Registry.SubscribeFriendsChannel(
                new SessionChannelCaller(token, "friends" + userId),
                callback, Array.Empty<int>());

            return token;
        }
    }
}