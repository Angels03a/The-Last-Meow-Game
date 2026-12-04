using System;
using System.Linq;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Domain.Engine;
using TLMG.Domain.Repositories;
using TLMG.Services.Moderation;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public sealed class ReportServiceTests
    {
        private readonly SessionRegistry _registry = new SessionRegistry();

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ReportPlayer_WithControlledClock_VerifiesWriteAndSanction(bool isInitiallyUtc)
        {
            const int PlayerCount = 3;
            MatchPlayScenario scenario = new MatchPlayScenario(PlayerCount);
            scenario.SubscribeAll();
            int reporter = scenario.CreatorUserId;
            int target = scenario.UserIds[1];
            DateTime operationTime = scenario.Clock.NowUtc;
            string token = scenario.TokenOf(target);
            LoginReportRepository repository = new LoginReportRepository(new PlayerRepositoryStub());
            repository.WriteReport = RecordSanction;
            ReportService service = new ReportService(repository, scenario.Registry, scenario.MatchStart);
            ReportSubmission submission = new ReportSubmission { TargetUserId = target, ReasonCode = "Cheating" };
            if (!isInitiallyUtc)
            {
                scenario.Clock.SetKind(DateTimeKind.Unspecified);
            }

            ResultWithNotification<OperationResult> result = service.ReportPlayer(
                scenario.TokenOf(reporter),
                submission);
            Assert.Equal(isInitiallyUtc, result.OperationResult.IsSuccess);
            foreach (Action notify in result.Notifications)
            {
                notify();
            }

            MatchState match = SessionRegistryFugitiveKittenTests.ReadMatchStateByReflection(scenario);
            PlayerExit exit = match.Players.Single(player => player.PlayerId == target).Exit;
            if (isInitiallyUtc)
            {
                Assert.Equal(1, repository.WriteCount);
                Assert.False(scenario.Registry.TryFindSessionByToken(token, out _));
                Assert.Equal(PlayerExitCause.Sanctioned, exit.Cause);
                Assert.Equal(operationTime, exit.EffectiveAtUtc);
                Assert.Equal(DateTimeKind.Utc, exit.EffectiveAtUtc.Kind);
                foreach (int userId in scenario.UserIds.Where(id => id != target))
                {
                    Assert.DoesNotContain(scenario.LobbyCallbackOf(userId).LastLobbyRoom.Players,
                        player => player.UserId == target);
                    Assert.True(scenario.CallbackOf(userId).LastView.Players.Single(player => player.UserId == target)
                        .HasLeftMatch);
                }
            }
            else
            {
                Assert.Equal(ErrorKeys.Common.Unexpected, result.OperationResult.ErrorKey);
                Assert.Equal(0, repository.WriteCount);
                Assert.Empty(result.Notifications);
                Assert.Null(exit);
                scenario.Clock.SetKind(DateTimeKind.Utc);
                foreach (int userId in scenario.UserIds)
                {
                    Assert.Equal(scenario.RoomId, scenario.Registry.GetRecoveryContext(scenario.TokenOf(userId))
                        .OperationResult.RoomId);
                }
            }

            ReportWriteStatus RecordSanction(PlayerReport report)
            {
                Assert.Equal(target, report.ReportedUserId);
                Assert.Equal(reporter, report.ReporterUserId);
                scenario.Clock.Advance(TimeSpan.FromMinutes(1));
                scenario.Clock.SetKind(DateTimeKind.Local);
                return ReportWriteStatus.Suspended;
            }
        }

        [Fact]
        public void ReportPlayer_WithUnknownSession_ReturnsInvalidSession()
        {
            ReportService service = new ReportService(new LoginReportRepository(new PlayerRepositoryStub()),
                _registry, MatchHistoryStub.CreateCoordinator(_registry));
            string token = "unknown";

            OperationResult result = service.ReportPlayer(token, new ReportSubmission()).OperationResult;

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.InvalidSession, result.ErrorKey);
        }

        [Fact]
        public void ReportPlayer_WithGuestSession_ReturnsPermissionDenied()
        {
            ReportService service = new ReportService(new LoginReportRepository(new PlayerRepositoryStub()),
                _registry, MatchHistoryStub.CreateCoordinator(_registry));
            string token = _registry.StartGuestSession().SessionToken;

            OperationResult result = service.ReportPlayer(token, new ReportSubmission()).OperationResult;

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorKeys.Common.PermissionDenied, result.ErrorKey);
        }
    }
}
