using System.Collections.Generic;
using System.Linq;
using System.Windows;

using TLMG.Client.Models;
using TLMG.Client.Views;

namespace TLMG.Client.Navigation
{
    public class DialogManager : IDialogManager
    {
        private const string ErrorTitleKey = "Common_ErrorTitle";
        private const string MessageTitleKey = "MainWindow_Title";

        public void ShowError(string errorKey)
        {
            ShowDialog(GameDialogFactory.CreateNotice(errorKey, ErrorTitleKey));
        }

        public void ShowMessage(string messageKey)
        {
            ShowDialog(GameDialogFactory.CreateNotice(messageKey, MessageTitleKey));
        }

        public DialogResult ConfirmWithResult(string messageKey, string titleKey)
        {
            DialogResult result = ShowDialog(GameDialogFactory.CreateConfirmation(messageKey, titleKey));

            return result;
        }

        public bool Confirm(string messageKey, string titleKey)
        {
            bool hasConfirmed = ConfirmWithResult(messageKey, titleKey) == DialogResult.Yes;

            return hasConfirmed;
        }

        internal static void CloseOpenDialogs()
        {
            if (Application.Current != null)
            {
                List<GameDialogWindow> openDialogs = Application.Current.Windows.OfType<GameDialogWindow>().ToList();

                foreach (GameDialogWindow openDialog in openDialogs)
                {
                    openDialog.Close();
                }
            }
        }

        internal static DialogResult ShowDialog(GameDialog dialog)
        {
            GameDialogWindow window = new GameDialogWindow(dialog);
            Window owner = Application.Current?.MainWindow;

            if (Application.Current != null)
            {
                foreach (Window activeWindow in Application.Current.Windows)
                {
                    if (activeWindow.IsActive && activeWindow.IsVisible)
                    {
                        owner = activeWindow;
                    }
                }
            }

            if (owner != null && owner.IsVisible)
            {
                window.Owner = owner;
            }
            else
            {
                window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            window.ShowDialog();
            DialogResult result = window.Result;

            return result;
        }
    }
}