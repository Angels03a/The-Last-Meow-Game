using System.Windows;

namespace TLMG.Client
{
    internal static class ErrorMessageHelper
    {
        internal const string UnexpectedErrorKey = "Common_UnexpectedError";

        public static string FindErrorMessage(FrameworkElement resourceOwner, string errorKey)
        {
            string errorMessage = resourceOwner.TryFindResource(errorKey ?? UnexpectedErrorKey) as string;

            if (errorMessage == null)
            {
                errorMessage = resourceOwner.TryFindResource(UnexpectedErrorKey) as string;
            }

            return errorMessage;
        }
    }
}