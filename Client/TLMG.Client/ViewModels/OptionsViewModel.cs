using System;
using System.Globalization;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using TLMG.Client.Navigation;

namespace TLMG.Client.ViewModels
{
    public class OptionsViewModel : ViewModelBase
    {
        private const double DefaultMusicVolumeLevel = 50.0;
        private const double DefaultSoundEffectsVolumeLevel = 50.0;
        private const double VolumeScalePercentFactor = 100.0;
        private const string PercentFormat = "P0";
        private const string SpanishCultureCode = "es-MX";

        private readonly INavigationManager _navigationManager;

        private double _musicVolume = DefaultMusicVolumeLevel;
        private double _soundEffectsVolume = DefaultSoundEffectsVolumeLevel;
        private string _musicVolumeText = string.Empty;
        private string _soundEffectsVolumeText = string.Empty;
        private bool _isEnglishActive;

        public OptionsViewModel(INavigationManager navigationManager)
        {
            _navigationManager = navigationManager;

            BackCommand = new RelayCommand(ExecuteBack);
            ResetCommand = new RelayCommand(ExecuteReset);
            ChangeToEnglishCommand = new RelayCommand(ExecuteChangeToEnglish);
            ChangeToSpanishCommand = new RelayCommand(ExecuteChangeToSpanish);

            UpdateVolumeTexts();
            UpdateActiveLanguage();
        }

        public ICommand BackCommand { get; }

        public ICommand ResetCommand { get; }

        public ICommand ChangeToEnglishCommand { get; }

        public ICommand ChangeToSpanishCommand { get; }

        public double MusicVolume
        {
            get { return _musicVolume; }
            set
            {
                if (SetProperty(ref _musicVolume, value))
                {
                    UpdateVolumeTexts();
                }
            }
        }

        public double SoundEffectsVolume
        {
            get { return _soundEffectsVolume; }
            set
            {
                if (SetProperty(ref _soundEffectsVolume, value))
                {
                    UpdateVolumeTexts();
                }
            }
        }

        public string MusicVolumeText
        {
            get { return _musicVolumeText; }
            private set { SetProperty(ref _musicVolumeText, value); }
        }

        public string SoundEffectsVolumeText
        {
            get { return _soundEffectsVolumeText; }
            private set { SetProperty(ref _soundEffectsVolumeText, value); }
        }

        public bool IsEnglishActive
        {
            get { return _isEnglishActive; }
            private set { SetProperty(ref _isEnglishActive, value); }
        }

        public void Activate()
        {
            Deactivate();

            LanguageManager.LanguageChanged += OnLanguageChanged;
            UpdateVolumeTexts();
            UpdateActiveLanguage();
        }

        public void Deactivate()
        {
            LanguageManager.LanguageChanged -= OnLanguageChanged;
        }

        protected override void OnDisposed()
        {
            Deactivate();

            base.OnDisposed();
        }

        private void ExecuteBack()
        {
            _navigationManager.GoBack();
        }

        private void ExecuteReset()
        {
            MusicVolume = DefaultMusicVolumeLevel;
            SoundEffectsVolume = DefaultSoundEffectsVolumeLevel;
        }

        private void ExecuteChangeToEnglish()
        {
            LanguageManager.ChangeLanguage(LanguageManager.EnglishCultureCode);
            UpdateActiveLanguage();
        }

        private void ExecuteChangeToSpanish()
        {
            LanguageManager.ChangeLanguage(SpanishCultureCode);
            UpdateActiveLanguage();
        }

        private void OnLanguageChanged(object sender, EventArgs eventArguments)
        {
            UpdateVolumeTexts();
            UpdateActiveLanguage();
        }

        private void UpdateActiveLanguage()
        {
            IsEnglishActive = LanguageManager.CurrentCulture == LanguageManager.EnglishCultureCode;
        }

        private void UpdateVolumeTexts()
        {
            MusicVolumeText = FormatVolume(MusicVolume);
            SoundEffectsVolumeText = FormatVolume(SoundEffectsVolume);
        }

        private static string FormatVolume(double volumeLevel)
        {
            string volumeText = (volumeLevel / VolumeScalePercentFactor).ToString(
                PercentFormat,
                CultureInfo.CurrentCulture);

            return volumeText;
        }
    }
}
