using System;

namespace TLMG.Domain.Engine
{
    public sealed class PlayerExit
    {
        private PlayerExit(DateTime startedAtUtc, DateTime effectiveAtUtc, PlayerExitCause cause)
        {
            StartedAtUtc = startedAtUtc;
            EffectiveAtUtc = effectiveAtUtc;
            Cause = cause;
        }

        public DateTime StartedAtUtc { get; }

        public DateTime EffectiveAtUtc { get; }

        public PlayerExitCause Cause { get; }

        public static bool TryCreateVoluntary(DateTime atUtc, out PlayerExit exit)
        {
            bool isValid = IsUtc(atUtc);
            exit = null;

            if (isValid)
            {
                exit = new PlayerExit(atUtc, atUtc, PlayerExitCause.Voluntary);
            }

            return isValid;
        }

        public static bool TryCreateDisconnection(DateTime startedAtUtc, DateTime effectiveAtUtc, out PlayerExit exit)
        {
            bool isValid = IsUtc(startedAtUtc) && IsUtc(effectiveAtUtc) && startedAtUtc <= effectiveAtUtc;
            exit = null;

            if (isValid)
            {
                exit = new PlayerExit(startedAtUtc, effectiveAtUtc, PlayerExitCause.Disconnection);
            }

            return isValid;
        }

        public static bool TryCreateVotedOut(DateTime atUtc, out PlayerExit exit)
        {
            bool isValid = IsUtc(atUtc);
            exit = null;

            if (isValid)
            {
                exit = new PlayerExit(atUtc, atUtc, PlayerExitCause.VotedOut);
            }

            return isValid;
        }

        public static bool TryCreateSanctioned(DateTime atUtc, out PlayerExit exit)
        {
            bool isValid = IsUtc(atUtc);
            exit = null;

            if (isValid)
            {
                exit = new PlayerExit(atUtc, atUtc, PlayerExitCause.Sanctioned);
            }

            return isValid;
        }

        public static bool IsUtc(DateTime time)
        {
            return time.Kind == DateTimeKind.Utc;
        }
    }
}
