using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    public static class MatchViewVersionHelper
    {
        public static bool ShouldDisplay(MatchView displayedView, MatchView incomingView)
        {
            bool shouldDisplay = false;

            if (incomingView != null)
            {
                shouldDisplay = displayedView == null || incomingView.Version > displayedView.Version;
            }

            return shouldDisplay;
        }
    }
}
