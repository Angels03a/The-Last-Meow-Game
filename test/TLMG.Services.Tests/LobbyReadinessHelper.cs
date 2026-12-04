using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    internal static class LobbyReadinessHelper
    {
        internal const string CreatorChannelId = "creator";

        internal static LobbyMembershipChange MarkReady(LobbyScenario scenario, string token, string channelId)
        {
            SessionChannelCaller caller = new SessionChannelCaller(token, channelId);
            LobbyMembershipChange change = scenario.Registry.ChangePlayerReadiness(
                caller, scenario.RoomId, true);

            return change;
        }
    }
}