namespace TLMG.Client.Models
{
    public enum DialogResult
    {
        Cancel,
        Accept,
        Yes,
        No
    }

    public sealed class GameDialog
    {
        public string MessageKey { get; set; }

        public string TitleKey { get; set; }

        public string MessageArgument { get; set; }

        public bool IsConfirmation { get; set; } = true;
    }

    public static class GameDialogFactory
    {
        public static GameDialog CreateConfirmation(string messageKey, string titleKey)
        {
            GameDialog dialog = new GameDialog
            {
                MessageKey = messageKey,
                TitleKey = titleKey,
                IsConfirmation = true
            };

            return dialog;
        }

        public static GameDialog CreateNotice(string messageKey, string titleKey)
        {
            GameDialog dialog = new GameDialog
            {
                MessageKey = messageKey,
                TitleKey = titleKey,
                IsConfirmation = false
            };

            return dialog;
        }
    }
}