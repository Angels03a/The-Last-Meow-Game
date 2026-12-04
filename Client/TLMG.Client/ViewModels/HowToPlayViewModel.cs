using System.Globalization;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

using TLMG.Client.Navigation;

namespace TLMG.Client.ViewModels
{
    public class HowToPlayViewModel : ViewModelBase
    {
        private const int FirstStepNumber = 1;
        private const int LastStepNumber = 5;

        private readonly INavigationManager _navigationManager;
        private readonly RelayCommand _nextCommand;
        private readonly RelayCommand _previousCommand;

        private int _currentStep = FirstStepNumber;

        public HowToPlayViewModel(INavigationManager navigationManager)
        {
            _navigationManager = navigationManager;

            BackCommand = new RelayCommand(ExecuteBack);
            _nextCommand = new RelayCommand(ExecuteNext);
            _previousCommand = new RelayCommand(ExecutePrevious, CanExecutePrevious);
            GoToStepCommand = new RelayCommand<string>(ExecuteGoToStep);
        }

        public ICommand BackCommand { get; }

        public ICommand NextCommand => _nextCommand;

        public ICommand PreviousCommand => _previousCommand;

        public ICommand GoToStepCommand { get; }

        public int CurrentStep
        {
            get { return _currentStep; }
            private set
            {
                if (SetProperty(ref _currentStep, value))
                {
                    OnPropertyChanged(nameof(IsFirstStep));
                    OnPropertyChanged(nameof(IsLastStep));
                    _previousCommand.NotifyCanExecuteChanged();
                }
            }
        }

        public int StepCount
        {
            get { return LastStepNumber; }
        }

        public bool IsFirstStep
        {
            get { return _currentStep == FirstStepNumber; }
        }

        public bool IsLastStep
        {
            get { return _currentStep == LastStepNumber; }
        }

        private void ExecuteBack()
        {
            _navigationManager.GoBack();
        }

        private void ExecuteNext()
        {
            if (IsLastStep)
            {
                _navigationManager.GoBack();
            }
            else
            {
                CurrentStep = CurrentStep + 1;
            }
        }

        private void ExecutePrevious()
        {
            CurrentStep = CurrentStep - 1;
        }

        private bool CanExecutePrevious()
        {
            bool canGoToPrevious = !IsFirstStep;
            return canGoToPrevious;
        }

        private void ExecuteGoToStep(string stepText)
        {
            int stepNumber;
            bool isNumber = int.TryParse(stepText, NumberStyles.None, CultureInfo.InvariantCulture, out stepNumber);

            bool hasMinimumStepNumber = isNumber && stepNumber >= FirstStepNumber;

            if (hasMinimumStepNumber && stepNumber <= LastStepNumber)
            {
                CurrentStep = stepNumber;
            }
        }
    }
}
