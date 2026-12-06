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
        private const int First = MatchStateScenarios.FirstPlayerId;
        private const int Second = MatchStateScenarios.SecondPlayerId;
        private const int Third = MatchStateScenarios.ThirdPlayerId;
        private const int FirstPosition = 1;
        private const int SecondPosition = 2;
        private const int ThirdPosition = 3;
        private const int WinnerPoints = 3;
        private const int SecondPlacePoints = 1;
        private const int NoPoints = 0;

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

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DisconnectedLeader_IsRecordedAsWinnerWithExitDateAndWinnerPoints(bool isLeaderGuest)
        {
            MatchState match = MatchStateScenarios.ReachDisconnectionFinish(First);
            List<int> guests = new List<int>();
            if (isLeaderGuest)
            {
                guests.Add(First);
            }

            GameFinalization finalization = new GameFinalization { IsAbandoned = match.Winner == null };
            FinalStandings standings = FinalStandings.CalculateFromMatch(match, guests);

            Assert.True(GameFinalizationBuilder.TryPopulateParticipantRecords(match, guests, finalization));
            Assert.False(finalization.IsAbandoned);
            Assert.Equal(First, match.Winner.PlayerId);
            Assert.Equal(First, standings.Standings.First().PlayerId);
            AssertRecord(FindRecord(finalization, Third), GameParticipantFinalStatus.Survivor, SecondPosition);
            Assert.Equal(SecondPlacePoints, FindRecord(finalization, Third).Points);
            AssertRecord(FindRecord(finalization, Second), GameParticipantFinalStatus.Kicked, ThirdPosition);
            Assert.Equal(NoPoints, FindRecord(finalization, Second).Points);
            Assert.Null(FindRecord(finalization, Third).LeftAtUtc);
            Assert.Equal(ExitOf(match, Second).EffectiveAtUtc, FindRecord(finalization, Second).LeftAtUtc);
            Assert.Equal(!isLeaderGuest, finalization.Participants.Any(record => record.UserId == First));
            if (!isLeaderGuest)
            {
                GameParticipantRecord winnerRecord = finalization.Participants.Single(
                    record => record.FinalStatus == GameParticipantFinalStatus.Winner);
                AssertRecord(winnerRecord, GameParticipantFinalStatus.Winner, FirstPosition);
                Assert.Equal(WinnerPoints, winnerRecord.Points);
                Assert.Equal(match.Winner.PlayerId, winnerRecord.UserId);
                Assert.Equal(ExitOf(match, First).EffectiveAtUtc, winnerRecord.LeftAtUtc);
                Assert.Equal(PlayerExitCause.Disconnection, ExitOf(match, First).Cause);
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void CancelledByDisconnections_RecordsNoWinnerPositionsOrPoints(bool isTopProgressTied)
        {
            int[] challengeWinnerIds = Array.Empty<int>();
            if (isTopProgressTied)
            {
                challengeWinnerIds = new[] { First, Second };
            }

            MatchState match = MatchStateScenarios.ReachDisconnectionFinish(challengeWinnerIds);
            GameFinalization finalization = new GameFinalization { IsAbandoned = match.Winner == null };

            Assert.True(GameFinalizationBuilder.TryPopulateParticipantRecords(
                match, Array.Empty<int>(), finalization));
            Assert.Null(match.Winner);
            Assert.True(match.WasCancelledByDisconnections);
            Assert.True(finalization.IsAbandoned);
            Assert.Equal(new[] { First, Second, Third }, finalization.Participants.Select(record => record.UserId)
                .OrderBy(userId => userId));
            Assert.All(finalization.Participants, record => Assert.Null(record.Position));
            Assert.All(finalization.Participants, record => Assert.Equal(NoPoints, record.Points));
            Assert.DoesNotContain(finalization.Participants,
                record => record.FinalStatus == GameParticipantFinalStatus.Winner);
            Assert.Equal(GameParticipantFinalStatus.Kicked, FindRecord(finalization, First).FinalStatus);
            Assert.Equal(GameParticipantFinalStatus.Kicked, FindRecord(finalization, Second).FinalStatus);
            Assert.Equal(ExitOf(match, First).EffectiveAtUtc, FindRecord(finalization, First).LeftAtUtc);
            Assert.Equal(GameParticipantFinalStatus.Unclassified, FindRecord(finalization, Third).FinalStatus);
            Assert.Null(FindRecord(finalization, Third).LeftAtUtc);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AbandonedFinalization_WithExistingWinner_DoesNotRecordWinner(bool isWinnerDisconnected)
        {
            MatchState match = MatchStateScenarios.ReachMatchFinished();
            if (isWinnerDisconnected)
            {
                match = MatchStateScenarios.ReachDisconnectionFinish(First);
            }

            GameFinalization finalization = new GameFinalization { IsAbandoned = true };

            Assert.NotNull(match.Winner);
            Assert.Equal(isWinnerDisconnected, match.Winner.HasLeftMatch);
            Assert.True(GameFinalizationBuilder.TryPopulateParticipantRecords(
                match, Array.Empty<int>(), finalization));
            Assert.DoesNotContain(finalization.Participants,
                record => record.FinalStatus == GameParticipantFinalStatus.Winner);
            Assert.Equal(new[] { First, Second, Third }, finalization.Participants.Select(record => record.UserId)
                .OrderBy(userId => userId));
            Assert.All(finalization.Participants, record => Assert.Null(record.Position));
            Assert.All(finalization.Participants, record => Assert.Equal(NoPoints, record.Points));
            if (isWinnerDisconnected)
            {
                Assert.Equal(GameParticipantFinalStatus.Kicked,
                    FindRecord(finalization, match.Winner.PlayerId).FinalStatus);
            }
            else
            {
                Assert.Equal(GameParticipantFinalStatus.Unclassified,
                    FindRecord(finalization, match.Winner.PlayerId).FinalStatus);
            }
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

        private static GameParticipantRecord FindRecord(GameFinalization finalization, int userId)
        {
            return finalization.Participants.Single(record => record.UserId == userId);
        }

        private static PlayerExit ExitOf(MatchState match, int playerId)
        {
            return match.Players.Single(player => player.PlayerId == playerId).Exit;
        }

        private static void AssertRecord(GameParticipantRecord record, GameParticipantFinalStatus finalStatus,
            int position)
        {
            Assert.Equal(finalStatus, record.FinalStatus);
            Assert.Equal(position, record.Position);
        }
    }
}
