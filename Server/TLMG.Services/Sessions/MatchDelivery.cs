using System.Collections.Generic;

namespace TLMG.Services.Sessions
{
    public sealed class MatchDelivery
    {
        private static readonly IReadOnlyList<MatchViewDelivery> _noViewDeliveries =
            new List<MatchViewDelivery>().AsReadOnly();

        private MatchDelivery(bool isSuccess, string errorKey, IReadOnlyList<MatchViewDelivery> viewDeliveries)
        {
            IsSuccess = isSuccess;
            ErrorKey = errorKey;
            ViewDeliveries = viewDeliveries;
        }

        public bool IsSuccess { get; }

        public string ErrorKey { get; }

        public IReadOnlyList<MatchViewDelivery> ViewDeliveries { get; }

        public static MatchDelivery CreateRejected(string errorKey)
        {
            MatchDelivery matchDelivery = CreateRejected(errorKey, _noViewDeliveries);

            return matchDelivery;
        }

        public static MatchDelivery CreateRejected(string errorKey, IReadOnlyList<MatchViewDelivery> viewDeliveries)
        {
            MatchDelivery matchDelivery = new MatchDelivery(false, errorKey, viewDeliveries);

            return matchDelivery;
        }

        public static MatchDelivery CreateAccepted(IReadOnlyList<MatchViewDelivery> viewDeliveries)
        {
            MatchDelivery matchDelivery = new MatchDelivery(true, null, viewDeliveries);

            return matchDelivery;
        }
    }
}