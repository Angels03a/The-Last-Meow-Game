using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    public static class MatchViewVersionHelper
    {
        public static bool ShouldDisplay(MatchView displayedView, MatchView incomingView)
        {
            bool canDisplayView = false;

            if (incomingView != null)
            {
                canDisplayView = displayedView == null || incomingView.Version > displayedView.Version;
            }

            return canDisplayView;
        }
    }
}
