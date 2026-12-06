using System;
using System.Collections.Generic;

namespace TLMG.Domain.Engine
{
    public sealed class FugitiveKittenRoute
    {
        public const int WindowMilliseconds = 15000;
        public const int CatchToleranceMilliseconds = 150;
        private const int StartDurationMilliseconds = 900;
        private const int HalfLaneMilliseconds = 900;
        private const int FullLaneMilliseconds = 1800;
        private const int HiddenMilliseconds = 1000;
        private const int RouteStartMilliseconds = 0;
        private const string StartKind = "Start";
        private const string RunKind = "Run";
        private const string HideKind = "Hide";
        private const string TunnelKind = "Tunnel";
        private const string EscapeKind = "Escape";
        private readonly IReadOnlyList<KittenRouteSegment> _segments;

        public FugitiveKittenRoute()
        {
            List<KittenRouteSegment> segments = new List<KittenRouteSegment>();

            int FindNextStartMilliseconds()
            {
                int startMilliseconds = RouteStartMilliseconds;

                if (segments.Count > 0)
                {
                    startMilliseconds = segments[segments.Count - 1].EndMilliseconds;
                }

                return startMilliseconds;
            }

            void AddStop(string kind, string point, int durationMilliseconds)
            {
                int startMilliseconds = FindNextStartMilliseconds();
                segments.Add(new KittenRouteSegment(kind, point, point, startMilliseconds,
                    startMilliseconds + durationMilliseconds, false));
            }

            void AddRun(string origin, string destination, int durationMilliseconds)
            {
                int startMilliseconds = FindNextStartMilliseconds();
                segments.Add(new KittenRouteSegment(RunKind, origin, destination, startMilliseconds,
                    startMilliseconds + durationMilliseconds, true));
            }

            void AddTunnel(string origin, string destination)
            {
                int startMilliseconds = FindNextStartMilliseconds();
                segments.Add(new KittenRouteSegment(TunnelKind, origin, destination, startMilliseconds,
                    startMilliseconds + HiddenMilliseconds, false));
            }

            AddStop(StartKind, "P1", StartDurationMilliseconds);
            AddRun("P1", "E1", HalfLaneMilliseconds);
            AddStop(HideKind, "E1", HiddenMilliseconds);
            AddRun("E1", "P2", HalfLaneMilliseconds);
            AddTunnel("P2", "P3");
            AddRun("P3", "P4", FullLaneMilliseconds);
            AddTunnel("P4", "P2");
            AddRun("P2", "E1", HalfLaneMilliseconds);
            AddStop(HideKind, "E1", HiddenMilliseconds);
            AddRun("E1", "P1", HalfLaneMilliseconds);
            AddTunnel("P1", "P4");
            AddRun("P4", "E2", HalfLaneMilliseconds);
            AddStop(HideKind, "E2", HiddenMilliseconds);
            AddRun("E2", "P3", HalfLaneMilliseconds);
            AddStop(EscapeKind, "P3", WindowMilliseconds - FindNextStartMilliseconds());
            _segments = segments.AsReadOnly();
        }

        public IReadOnlyList<KittenRouteSegment> Segments => _segments;

        public bool CanCatchAt(TimeSpan elapsed)
        {
            bool canCatch = false;
            double elapsedMilliseconds = elapsed.TotalMilliseconds;
            if (elapsedMilliseconds >= 0 && elapsedMilliseconds < WindowMilliseconds)
            {
                for (int segmentIndex = 0; !canCatch && segmentIndex < _segments.Count; segmentIndex++)
                {
                    KittenRouteSegment segment = _segments[segmentIndex];
                    bool isCatchableAfterStart = segment.IsCatchable
                        && elapsedMilliseconds >= segment.StartMilliseconds;
                    canCatch = isCatchableAfterStart
                        && elapsedMilliseconds <= segment.EndMilliseconds + CatchToleranceMilliseconds;
                }
            }
            return canCatch;
        }
    }
}
