using System.Windows;

using TLMG.Client.Models;

namespace TLMG.Client.Views
{
    public partial class GameDialogWindow : Window
    {
        public GameDialogWindow(GameDialog dialog)
        {
            InitializeComponent();
            Title = LanguageManager.FindText(dialog.TitleKey);
            string message = LanguageManager.FindText(dialog.MessageKey);

            if (dialog.MessageArgument != null)
            {
                message = string.Format(message, dialog.MessageArgument);
            }

            txtMessage.Text = message;
            Result = Models.DialogResult.Cancel;

            if (dialog.IsConfirmation)
            {
                btnAccept.Visibility = Visibility.Collapsed;
                btnNo.IsCancel = true;
                btnNo.IsDefault = true;
            }
            else
            {
                btnNo.Visibility = Visibility.Collapsed;
                btnYes.Visibility = Visibility.Collapsed;
                btnAccept.IsDefault = true;
                btnAccept.IsCancel = true;
            }
        }

        public Models.DialogResult Result { get; private set; }

        private void OnYesClick(object sender, RoutedEventArgs eventArguments)
        {
            Result = Models.DialogResult.Yes;
            Close();
        }

        private void OnNoClick(object sender, RoutedEventArgs eventArguments)
        {
            Result = Models.DialogResult.No;
            Close();
        }

        private void OnAcceptClick(object sender, RoutedEventArgs eventArguments)
        {
            Result = Models.DialogResult.Accept;
            Close();
        }
    }
}