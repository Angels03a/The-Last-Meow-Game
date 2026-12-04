using System;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    /// <summary>Tests UTC exit times, start at or before effective exit and immediate exits.</summary>
    public class PlayerExitTests
    {
        private const int GraceSeconds = 15;

        private static readonly DateTime _startedAtUtc = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime _effectiveAtUtc = _startedAtUtc.AddSeconds(GraceSeconds);

        /// <summary>Checks PlayerExit_WithStartBeforeEffective_KeepsBothTimes.</summary>
        [Theory]
        [InlineData(DateTimeKind.Utc)]
        [InlineData(DateTimeKind.Local)]
        [InlineData(DateTimeKind.Unspecified)]
        public void TryCreateImmediateExits_RequiresUtcAndPreservesCause(DateTimeKind kind)
        {
            DateTime time = DateTime.SpecifyKind(_startedAtUtc, kind);
            bool isUtc = kind == DateTimeKind.Utc;
            Assert.Equal(isUtc, PlayerExit.TryCreateVotedOut(time, out PlayerExit voted));
            Assert.Equal(isUtc, PlayerExit.TryCreateSanctioned(time, out PlayerExit sanctioned));
            if (isUtc)
            {
                Assert.Equal(PlayerExitCause.VotedOut, voted.Cause);
                Assert.Equal(PlayerExitCause.Sanctioned, sanctioned.Cause);
                Assert.All(new[] { voted, sanctioned }, exit =>
                {
                    Assert.Equal(time, exit.StartedAtUtc);
                    Assert.Equal(time, exit.EffectiveAtUtc);
                });
            }
            else
            {
                Assert.Null(voted);
                Assert.Null(sanctioned);
            }
        }

        [Fact]
        public void PlayerExit_WithStartBeforeEffective_KeepsBothTimes()
        {
            // Arrange
            DateTime startedAtUtc = _startedAtUtc;

            // Act
            Assert.True(PlayerExit.TryCreateDisconnection(startedAtUtc, _effectiveAtUtc, out PlayerExit exit));

            // Assert
            Assert.Equal(PlayerExitCause.Disconnection, exit.Cause);
            Assert.Equal(_startedAtUtc, exit.StartedAtUtc);
            Assert.Equal(_effectiveAtUtc, exit.EffectiveAtUtc);
        }

        /// <summary>Checks CreateVoluntary_WithUtcTime_UsesSameStartAndEffectiveTime.</summary>
        [Fact]
        public void CreateVoluntary_WithUtcTime_UsesSameStartAndEffectiveTime()
        {
            // Arrange
            DateTime atUtc = _effectiveAtUtc;

            // Act
            Assert.True(PlayerExit.TryCreateVoluntary(atUtc, out PlayerExit exit));

            // Assert
            Assert.Equal(PlayerExitCause.Voluntary, exit.Cause);
            Assert.Equal(atUtc, exit.StartedAtUtc);
            Assert.Equal(atUtc, exit.EffectiveAtUtc);
        }

        [Fact]
        public void PlayerExit_WithStartAfterEffective_RejectsInput()
        {
            // Arrange
            DateTime startedAtUtc = _effectiveAtUtc;

            // Act
            Assert.False(PlayerExit.TryCreateDisconnection(startedAtUtc, _startedAtUtc, out PlayerExit exit));
            Assert.Null(exit);
        }

        [Theory]
        [InlineData(DateTimeKind.Local)]
        [InlineData(DateTimeKind.Unspecified)]
        public void PlayerExit_WithStartThatIsNotUtc_RejectsInput(DateTimeKind timeKind)
        {
            // Arrange
            DateTime startedAt = DateTime.SpecifyKind(_startedAtUtc, timeKind);

            // Act
            Assert.False(PlayerExit.TryCreateDisconnection(startedAt, _effectiveAtUtc, out PlayerExit exit));
            Assert.Null(exit);
        }

        [Theory]
        [InlineData(DateTimeKind.Local)]
        [InlineData(DateTimeKind.Unspecified)]
        public void PlayerExit_WithEffectiveTimeThatIsNotUtc_RejectsInput(DateTimeKind timeKind)
        {
            // Arrange
            DateTime effectiveAt = DateTime.SpecifyKind(_effectiveAtUtc, timeKind);

            // Act
            Assert.False(PlayerExit.TryCreateDisconnection(_startedAtUtc, effectiveAt, out PlayerExit exit));
            Assert.Null(exit);
        }

        [Theory]
        [InlineData(DateTimeKind.Local)]
        [InlineData(DateTimeKind.Unspecified)]
        public void CreateVoluntary_WithTimeThatIsNotUtc_RejectsInput(DateTimeKind timeKind)
        {
            // Arrange
            DateTime at = DateTime.SpecifyKind(_startedAtUtc, timeKind);

            // Act
            Assert.False(PlayerExit.TryCreateVoluntary(at, out PlayerExit exit));
            Assert.Null(exit);
        }
    }
}
