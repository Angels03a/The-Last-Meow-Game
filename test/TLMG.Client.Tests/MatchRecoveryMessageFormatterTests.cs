using System;

using TLMG.Client.Presentation;
using Xunit;

namespace TLMG.Client.Tests
{
    public class MatchRecoveryMessageFormatterTests
    {
        private const int GraceSeconds = 15;
        private const int NoRemainingSeconds = 0;
        private const int OneSecond = 1;
        private const int SixteenSeconds = 16;
        private const double QuarterSecond = 0.25;
        private const double JustOverFourteenSeconds = 14.001;
        private const double JustUnderFifteenSeconds = 14.999;
        private const long OneTick = 1L;

        private static readonly DateTime _referenceUtc = new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void CalculateRemainingSeconds_WithTheFullGraceAndNoElapsedTime_ReturnsFifteen()
        {
            int remainingSeconds = MatchRecoveryMessageFormatter.CalculateRemainingSeconds(
                _referenceUtc.AddSeconds(GraceSeconds), _referenceUtc, TimeSpan.Zero);

            Assert.Equal(GraceSeconds, remainingSeconds);
        }

        [Theory]
        [InlineData(QuarterSecond, GraceSeconds)]
        [InlineData(JustOverFourteenSeconds, OneSecond)]
        [InlineData(JustUnderFifteenSeconds, OneSecond)]
        public void CalculateRemainingSeconds_WithAFractionalElapsedTime_RoundsUp(
            double elapsedSeconds, int expectedSeconds)
        {
            int remainingSeconds = MatchRecoveryMessageFormatter.CalculateRemainingSeconds(
                _referenceUtc.AddSeconds(GraceSeconds), _referenceUtc, TimeSpan.FromSeconds(elapsedSeconds));

            Assert.Equal(expectedSeconds, remainingSeconds);
        }

        [Fact]
        public void CalculateRemainingSeconds_OneTickBeforeTheDeadline_ReturnsOneSecond()
        {
            TimeSpan elapsed = TimeSpan.FromSeconds(GraceSeconds) - TimeSpan.FromTicks(OneTick);

            int remainingSeconds = MatchRecoveryMessageFormatter.CalculateRemainingSeconds(
                _referenceUtc.AddSeconds(GraceSeconds), _referenceUtc, elapsed);

            Assert.Equal(OneSecond, remainingSeconds);
        }

        [Theory]
        [InlineData(GraceSeconds)]
        [InlineData(SixteenSeconds)]
        public void CalculateRemainingSeconds_AtOrAfterTheDeadline_ReturnsZeroToAwaitTheServer(int elapsedSeconds)
        {
            int remainingSeconds = MatchRecoveryMessageFormatter.CalculateRemainingSeconds(
                _referenceUtc.AddSeconds(GraceSeconds), _referenceUtc, TimeSpan.FromSeconds(elapsedSeconds));

            Assert.Equal(NoRemainingSeconds, remainingSeconds);
        }

        [Fact]
        public void CalculateRemainingSeconds_WithADeadlineBeforeTheReference_ReturnsZero()
        {
            int remainingSeconds = MatchRecoveryMessageFormatter.CalculateRemainingSeconds(
                _referenceUtc.AddSeconds(-GraceSeconds), _referenceUtc, TimeSpan.Zero);

            Assert.Equal(NoRemainingSeconds, remainingSeconds);
        }

        [Fact]
        public void CalculateRemainingSeconds_WithANegativeElapsedTime_ReturnsZero()
        {
            int remainingSeconds = MatchRecoveryMessageFormatter.CalculateRemainingSeconds(
                _referenceUtc.AddSeconds(GraceSeconds), _referenceUtc, TimeSpan.FromSeconds(-OneSecond));

            Assert.Equal(NoRemainingSeconds, remainingSeconds);
        }

        [Fact]
        public void CalculateRemainingSeconds_WithTheMaximumElapsedTime_ReturnsZeroWithoutOverflow()
        {
            int remainingSeconds = MatchRecoveryMessageFormatter.CalculateRemainingSeconds(
                _referenceUtc.AddSeconds(GraceSeconds), _referenceUtc, TimeSpan.MaxValue);

            Assert.Equal(NoRemainingSeconds, remainingSeconds);
        }

        [Fact]
        public void CalculateRemainingSeconds_WithTheMaximumReferenceAndElapsedTime_ReturnsZeroWithoutOverflow()
        {
            int remainingSeconds = MatchRecoveryMessageFormatter.CalculateRemainingSeconds(
                DateTime.MaxValue, DateTime.MaxValue, TimeSpan.MaxValue);

            Assert.Equal(NoRemainingSeconds, remainingSeconds);
        }

        [Fact]
        public void CalculateRemainingSeconds_WithTheWidestDateRange_CapsAtTheMaximumInteger()
        {
            int remainingSeconds = MatchRecoveryMessageFormatter.CalculateRemainingSeconds(
                DateTime.MaxValue, DateTime.MinValue, TimeSpan.Zero);

            Assert.Equal(int.MaxValue, remainingSeconds);
        }

        [Fact]
        public void CalculateRemainingSeconds_WithTheReversedWidestDateRange_ReturnsZero()
        {
            int remainingSeconds = MatchRecoveryMessageFormatter.CalculateRemainingSeconds(
                DateTime.MinValue, DateTime.MaxValue, TimeSpan.Zero);

            Assert.Equal(NoRemainingSeconds, remainingSeconds);
        }
    }
}
