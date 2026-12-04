using TLMG.Client.ViewModels;

namespace TLMG.Client.Views
{
    public partial class MatchClosedScreen : LocalizableScreen
    {
        private const string InactivityMessageFormatKey = "MatchClosed_InactivityMessageFormat";
        private const string DefaultFormat = "{0}";
        private readonly MatchClosedViewModel _viewModel;

        public MatchClosedScreen(MatchClosedViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        protected override void UpdateDynamicLabels()
        {
            string inactivityMessageFormat = TryFindResource(InactivityMessageFormatKey) as string ?? DefaultFormat;
            lblInactivityMessage.Text = string.Format(inactivityMessageFormat, _viewModel.InactivityTimeoutMinutes);
        }

    }
}
