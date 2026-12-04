using System;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    public class PlayerExitTests
    {
        private const int GraceSeconds = 15;

        private static readonly DateTime _startedAtUtc = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime _effectiveAtUtc = _startedAtUtc.AddSeconds(GraceSeconds);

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
            DateTime startedAtUtc = _startedAtUtc;

            Assert.True(PlayerExit.TryCreateDisconnection(startedAtUtc, _effectiveAtUtc, out PlayerExit exit));

            Assert.Equal(PlayerExitCause.Disconnection, exit.Cause);
            Assert.Equal(_startedAtUtc, exit.StartedAtUtc);
            Assert.Equal(_effectiveAtUtc, exit.EffectiveAtUtc);
        }

        [Fact]
        public void CreateVoluntary_WithUtcTime_UsesSameStartAndEffectiveTime()
        {
            DateTime atUtc = _effectiveAtUtc;

            Assert.True(PlayerExit.TryCreateVoluntary(atUtc, out PlayerExit exit));

            Assert.Equal(PlayerExitCause.Voluntary, exit.Cause);
            Assert.Equal(atUtc, exit.StartedAtUtc);
            Assert.Equal(atUtc, exit.EffectiveAtUtc);
        }

        [Fact]
        public void PlayerExit_WithStartAfterEffective_RejectsInput()
        {
            DateTime startedAtUtc = _effectiveAtUtc;

            Assert.False(PlayerExit.TryCreateDisconnection(startedAtUtc, _startedAtUtc, out PlayerExit exit));
            Assert.Null(exit);
        }

        [Theory]
        [InlineData(DateTimeKind.Local)]
        [InlineData(DateTimeKind.Unspecified)]
        public void PlayerExit_WithStartThatIsNotUtc_RejectsInput(DateTimeKind timeKind)
        {
            DateTime startedAt = DateTime.SpecifyKind(_startedAtUtc, timeKind);

            Assert.False(PlayerExit.TryCreateDisconnection(startedAt, _effectiveAtUtc, out PlayerExit exit));
            Assert.Null(exit);
        }

        [Theory]
        [InlineData(DateTimeKind.Local)]
        [InlineData(DateTimeKind.Unspecified)]
        public void PlayerExit_WithEffectiveTimeThatIsNotUtc_RejectsInput(DateTimeKind timeKind)
        {
            DateTime effectiveAt = DateTime.SpecifyKind(_effectiveAtUtc, timeKind);

            Assert.False(PlayerExit.TryCreateDisconnection(_startedAtUtc, effectiveAt, out PlayerExit exit));
            Assert.Null(exit);
        }

        [Theory]
        [InlineData(DateTimeKind.Local)]
        [InlineData(DateTimeKind.Unspecified)]
        public void CreateVoluntary_WithTimeThatIsNotUtc_RejectsInput(DateTimeKind timeKind)
        {
            DateTime at = DateTime.SpecifyKind(_startedAtUtc, timeKind);

            Assert.False(PlayerExit.TryCreateVoluntary(at, out PlayerExit exit));
            Assert.Null(exit);
        }
    }
}
