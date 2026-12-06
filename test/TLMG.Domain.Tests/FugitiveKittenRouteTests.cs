using System;
using System.Linq;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    public class FugitiveKittenRouteTests
    {
        private const int LastSegmentDurationMilliseconds = 900;
        private const int CatchableSegmentCount = 7;

        [Fact]
        public void Route_HasApprovedContinuousSegments()
        {
            FugitiveKittenRoute route = new FugitiveKittenRoute();
            int[] ends = { 900, 1800, 2800, 3700, 4700, 6500, 7500, 8400, 9400, 10300, 11300,
                12200, 13200, 14100, 15000 };
            Assert.Equal(ends.Length, route.Segments.Count);
            int start = 0;
            for (int index = 0; index < ends.Length; index++)
            {
                Assert.Equal(start, route.Segments[index].StartMilliseconds);
                Assert.Equal(ends[index], route.Segments[index].EndMilliseconds);
                start = ends[index];
            }
            KittenRouteSegment lastSegment = route.Segments[14];
            Assert.Equal(LastSegmentDurationMilliseconds,
                lastSegment.EndMilliseconds - lastSegment.StartMilliseconds);
        }

        [Theory]
        [InlineData(-1, false)]
        [InlineData(899, false)]
        [InlineData(900, true)]
        [InlineData(1800, true)]
        [InlineData(1950, true)]
        [InlineData(1951, false)]
        [InlineData(2799, false)]
        [InlineData(2800, true)]
        [InlineData(14250, true)]
        [InlineData(14251, false)]
        [InlineData(15000, false)]
        public void Catch_UsesInclusiveServerTolerance(int milliseconds, bool isCatchExpected)
        {
            FugitiveKittenRoute route = new FugitiveKittenRoute();
            Assert.Equal(isCatchExpected, route.CanCatchAt(TimeSpan.FromMilliseconds(milliseconds)));
        }

        [Fact]
        public void Route_MatchesApprovedSegmentTable()
        {
            string[] expectedSegments =
            {
                "Start|P1|P1|0|900|False",
                "Run|P1|E1|900|1800|True",
                "Hide|E1|E1|1800|2800|False",
                "Run|E1|P2|2800|3700|True",
                "Tunnel|P2|P3|3700|4700|False",
                "Run|P3|P4|4700|6500|True",
                "Tunnel|P4|P2|6500|7500|False",
                "Run|P2|E1|7500|8400|True",
                "Hide|E1|E1|8400|9400|False",
                "Run|E1|P1|9400|10300|True",
                "Tunnel|P1|P4|10300|11300|False",
                "Run|P4|E2|11300|12200|True",
                "Hide|E2|E2|12200|13200|False",
                "Run|E2|P3|13200|14100|True",
                "Escape|P3|P3|14100|15000|False"
            };
            FugitiveKittenRoute route = new FugitiveKittenRoute();

            string[] actualSegments = route.Segments
                .Select(segment => string.Join("|", segment.Kind, segment.Origin, segment.Destination,
                    segment.StartMilliseconds, segment.EndMilliseconds, segment.IsCatchable))
                .ToArray();

            Assert.Equal(expectedSegments, actualSegments);
            Assert.Equal(CatchableSegmentCount, route.Segments.Count(segment => segment.IsCatchable));
            Assert.Equal(FugitiveKittenRoute.WindowMilliseconds, route.Segments.Last().EndMilliseconds);
        }

        [Fact]
        public void Catch_FollowsEachSegmentToleranceBoundary()
        {
            FugitiveKittenRoute route = new FugitiveKittenRoute();
            int tolerance = FugitiveKittenRoute.CatchToleranceMilliseconds;

            foreach (KittenRouteSegment segment in route.Segments.Where(routeSegment => routeSegment.IsCatchable))
            {
                Assert.True(route.CanCatchAt(TimeSpan.FromMilliseconds(segment.StartMilliseconds)));
                Assert.True(route.CanCatchAt(TimeSpan.FromMilliseconds(segment.EndMilliseconds + tolerance)));
                Assert.False(route.CanCatchAt(TimeSpan.FromMilliseconds(segment.EndMilliseconds + tolerance + 1)));
            }

            foreach (KittenRouteSegment segment in route.Segments.Where(routeSegment => !routeSegment.IsCatchable))
            {
                Assert.False(route.CanCatchAt(TimeSpan.FromMilliseconds(segment.StartMilliseconds + tolerance + 1)));
            }
        }

        [Theory]
        [InlineData(-1L, false)]
        [InlineData(0L, false)]
        [InlineData(9000000L, true)]
        [InlineData(8999999L, false)]
        [InlineData(19500000L, true)]
        [InlineData(19500001L, false)]
        [InlineData(142500000L, true)]
        [InlineData(142500001L, false)]
        [InlineData(149999999L, false)]
        [InlineData(150000000L, false)]
        [InlineData(600000000L, false)]
        public void Catch_UsesExactTickBoundariesAndExpiration(long ticks, bool isCatchExpected)
        {
            FugitiveKittenRoute route = new FugitiveKittenRoute();

            Assert.Equal(isCatchExpected, route.CanCatchAt(TimeSpan.FromTicks(ticks)));
        }
    }
}
