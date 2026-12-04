using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;

namespace TLMG.Client
{
    internal static class LanguageManager
    {
        private const string DefaultCultureCode = "es-MX";

        public const string EnglishCultureCode = "en-US";
        private const string EnglishCulturePrefix = "en";
        private const int NotFoundIndex = -1;
        private const int FirstIndex = 0;
        private const string UnexpectedErrorKey = "Common_UnexpectedError";

        private static readonly Regex _languageDictionaryRegex = new Regex(
            @"Languages[/\\]Strings\.[a-zA-Z]{2}-[a-zA-Z]{2}\.xaml",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static event EventHandler LanguageChanged;

        public static string CurrentCulture { get; private set; } = DefaultCultureCode;

        public static void InitializeLanguage()
        {
            string systemCulture = CultureInfo.CurrentUICulture.Name;
            bool isEnglishSystemCulture = systemCulture.StartsWith(
                EnglishCulturePrefix,
                StringComparison.OrdinalIgnoreCase);

            string normalizedCulture = DefaultCultureCode;

            if (isEnglishSystemCulture)
            {
                normalizedCulture = EnglishCultureCode;
            }

            ApplyCulture(normalizedCulture);
            UpdateResourceDictionary(normalizedCulture);
        }

        public static void ChangeLanguage(string cultureCode)
        {
            bool isCultureCodeProvided = !string.IsNullOrWhiteSpace(cultureCode);
            bool isDifferentFromCurrent =
                !string.Equals(CurrentCulture, cultureCode, StringComparison.OrdinalIgnoreCase);

            if (isCultureCodeProvided && isDifferentFromCurrent)
            {
                ApplyCulture(cultureCode);
                UpdateResourceDictionary(cultureCode);
                RefreshActiveWindows();
                LanguageChanged?.Invoke(null, EventArgs.Empty);
            }
        }

        public static string FindText(string resourceKey)
        {
            string text = null;

            if (Application.Current != null)
            {
                text = Application.Current.TryFindResource(resourceKey ?? UnexpectedErrorKey) as string;

                if (text == null)
                {
                    text = Application.Current.TryFindResource(UnexpectedErrorKey) as string;
                }
            }

            return text ?? string.Empty;
        }

        private static void ApplyCulture(string cultureCode)
        {
            CultureInfo targetCulture = new CultureInfo(cultureCode);
            CultureInfo.CurrentCulture = targetCulture;
            CultureInfo.CurrentUICulture = targetCulture;
            CurrentCulture = cultureCode;
        }

        private static void UpdateResourceDictionary(string cultureCode)
        {
            if (Application.Current != null)
            {
                Collection<ResourceDictionary> mergedDictionaries = Application.Current.Resources.MergedDictionaries;
                ResourceDictionary newDictionary = new ResourceDictionary
                {
                    Source = new Uri(
                        $"pack://application:,,,/TLMG.Client;component/Languages/Strings.{cultureCode}.xaml")
                };

                int targetIndex = NotFoundIndex;
                for (int dictionaryIndex = FirstIndex;
                    targetIndex == NotFoundIndex && dictionaryIndex < mergedDictionaries.Count;
                    dictionaryIndex++)
                {
                    ResourceDictionary currentDictionary = mergedDictionaries[dictionaryIndex];
                    if (currentDictionary.Source != null &&
                        _languageDictionaryRegex.IsMatch(currentDictionary.Source.OriginalString))
                    {
                        targetIndex = dictionaryIndex;
                    }
                }

                if (targetIndex != NotFoundIndex)
                {
                    mergedDictionaries[targetIndex] = newDictionary;
                }
                else
                {
                    mergedDictionaries.Add(newDictionary);
                }
            }
        }

        private static void RefreshActiveWindows()
        {
            if (Application.Current != null)
            {
                foreach (Window activeWindow in Application.Current.Windows)
                {
                    object currentContent = activeWindow.Content;
                    activeWindow.Content = null;
                    activeWindow.Content = currentContent;
                }
            }
        }
    }
}