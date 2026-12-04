namespace TLMG.Client.Navigation
{
    public class ScreenEntry
    {
        public ScreenEntry(object view, object viewModel)
        {
            View = view;
            ViewModel = viewModel;
        }

        public object View { get; }

        public object ViewModel { get; }
    }
}