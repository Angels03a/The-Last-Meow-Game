using TLMG.Contracts;
using TLMG.Contracts.DataContracts;

namespace TLMG.Services.Sessions
{
    public sealed class MatchViewDelivery
    {
        public MatchViewDelivery(IMatchManagerCallback callback, MatchView matchView)
        {
            Callback = callback;
            MatchView = matchView;
        }

        public IMatchManagerCallback Callback { get; }

        public MatchView MatchView { get; }
    }
}
