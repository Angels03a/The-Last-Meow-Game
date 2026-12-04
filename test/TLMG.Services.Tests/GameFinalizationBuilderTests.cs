using System;
using System.Collections.Generic;
using System.Linq;

using Xunit;

using TLMG.Domain.Engine;
using TLMG.Domain.Repositories;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class GameFinalizationBuilderTests
    {
        [Fact]
        public void FinishedMatch_UsesDomainStandingsAndOmitsOnlyTheGuest()
        {
            MatchState match = MatchStateScenarios.ReachMatchFinished();
            int[] guests = { MatchStateScenarios.SecondPlayerId };
            FinalStandings expected = FinalStandings.CalculateFromMatch(match, guests);
            GameFinalization finalization = new GameFinalization();

            Assert.True(GameFinalizationBuilder.TryPopulateParticipantRecords(match, guests, finalization));
            Assert.Equal(new[] { MatchStateScenarios.FirstPlayerId, MatchStateScenarios.ThirdPlayerId },
                finalization.Participants.Select(record => record.UserId));
            Assert.Equal(GameParticipantFinalStatus.Winner, finalization.Participants.First().FinalStatus);
            Assert.Equal(GameParticipantFinalStatus.Survivor, finalization.Participants.Last().FinalStatus);
            foreach (GameParticipantRecord record in finalization.Participants)
            {
                PlayerStanding standing = expected.Standings.Single(row => row.PlayerId == record.UserId);
                Assert.Equal(standing.Position, record.Position);
                Assert.Equal(standing.Points, record.Points);
                Assert.Null(record.LeftAtUtc);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void RemovedPlayers_KeepExitCauseEffectiveTimeAndZeroPoints(bool isAbandoned)
        {
            MatchState match = MatchStateScenarios.CreateStarted();
            ScriptedRandom random = new ScriptedRandom();
            DateTime started = MatchStateScenarios._startUtc;
            DateTime effective = started.AddTicks(1);
            Assert.True(PlayerExit.TryCreateDisconnection(started, effective, out PlayerExit kicked));
            Assert.True(PlayerExit.TryCreateVoluntary(effective, out PlayerExit voluntary));
            if (isAbandoned)
            {
                Dictionary<int, PlayerExit> exits = new Dictionary<int, PlayerExit>
                {
                    { MatchStateScenarios.FirstPlayerId, voluntary },
                    { MatchStateScenarios.SecondPlayerId, kicked },
                    { MatchStateScenarios.ThirdPlayerId, voluntary }
                };
                match.RemoveSimultaneousPlayers(exits, random.PickIndex);
            }
            else
            {
                match.RemovePlayer(MatchStateScenarios.SecondPlayerId, kicked, random.PickIndex);
                match.RemovePlayer(MatchStateScenarios.ThirdPlayerId, voluntary, random.PickIndex);
            }

            Assert.Equal(RoundPhase.MatchFinished, match.Phase);
            Assert.Equal(isAbandoned, match.HasEndedByCollectiveAbandonment);
            GameFinalization finalization = new GameFinalization { IsAbandoned = isAbandoned };

            Assert.True(GameFinalizationBuilder.TryPopulateParticipantRecords(
                match, Array.Empty<int>(), finalization));
            GameParticipantRecord removed = finalization.Participants.Single(
                record => record.UserId == MatchStateScenarios.SecondPlayerId);
            GameParticipantRecord left = finalization.Participants.Single(
                record => record.UserId == MatchStateScenarios.ThirdPlayerId);
            Assert.Equal(GameParticipantFinalStatus.Kicked, removed.FinalStatus);
            Assert.Equal(GameParticipantFinalStatus.Abandoned, left.FinalStatus);
            Assert.Equal(effective, removed.LeftAtUtc);
            Assert.Equal(effective, left.LeftAtUtc);
            Assert.Equal(0, removed.Points);
            Assert.Equal(0, left.Points);
            Assert.Equal(!isAbandoned, removed.Position.HasValue);
            Assert.Equal(!isAbandoned, left.Position.HasValue);
        }

        [Fact]
        public void UnfinishedRankedMatch_LeavesOriginalParticipantCollectionIntact()
        {
            GameParticipantRecord[] original = { new GameParticipantRecord() };
            GameFinalization finalization = new GameFinalization { Participants = original };

            Assert.False(GameFinalizationBuilder.TryPopulateParticipantRecords(
                MatchStateScenarios.CreateStarted(), Array.Empty<int>(), finalization));
            Assert.Same(original, finalization.Participants);
        }

        [Fact]
        public void FinishedMatchWithGuestOutsideMatch_RejectsAndLeavesParticipantsIntact()
        {
            const int UnknownUserId = 99;
            GameParticipantRecord[] original = { new GameParticipantRecord() };
            GameFinalization finalization = new GameFinalization { Participants = original };

            Assert.False(GameFinalizationBuilder.TryPopulateParticipantRecords(
                MatchStateScenarios.ReachMatchFinished(), new[] { UnknownUserId }, finalization));
            Assert.Same(original, finalization.Participants);
        }
    }
}
