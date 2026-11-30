using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;
using log4net;

using TLMG.Client.Communication;
using TLMG.Client.Models;
using TLMG.Client.Navigation;
using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.ViewModels
{
    public class LeaderboardViewModel : ViewModelBase
    {
        private const string DefaultPlayerName = "---";
        private const string PointsFormatKey = "Leaderboard_PointsFormat";
        private const string ConnectionErrorKey = "Leaderboard_ConnectionErrorMessage";
        private const string UnexpectedErrorKey = "Common_UnexpectedError";
        private const string PlainPointsFormat = "{0}";
        private const string PersonalRankFormat = "#{0}";
        private const string ScoreNumberFormat = "N0";
        private const int RankIndexOffset = 1;
        private const int NotFoundIndex = -1;
        private const int ZeroGamesPlayed = 0;
        private const int ZeroWinRate = 0;
        private const int PercentageMultiplier = 100;
        private const int DefaultEmptyScore = 0;
        private const int DefaultEmptyWins = 0;
        private const int PodiumCapacity = 3;
        private const int FirstPlaceIndex = 0;
        private const int SecondPlaceIndex = 1;
        private const int ThirdPlaceIndex = 2;
        private static readonly ILog _log = LogManager.GetLogger(typeof(LeaderboardViewModel));

        private readonly ILeaderboardConnection _leaderboardConnection;
        private readonly INavigationManager _navigationManager;
        private readonly IDialogManager _dialogManager;
        private readonly IProfileConnection _profileConnection;

        private PlayerRankEntry _firstPlace;
        private PlayerRankEntry _secondPlace;
        private PlayerRankEntry _thirdPlace;
        private string _firstPlaceScoreLabel;
        private string _secondPlaceScoreLabel;
        private string _thirdPlaceScoreLabel;
        private string _userStandingRankLabel;
        private string _userStandingPointsLabel;
        private string _avatarEmoji = AvatarCatalog.FindEmoji(AvatarCatalog.DefaultAvatarKey);
        private int? _personalRank;
        private int? _personalPoints;

        public LeaderboardViewModel(ILeaderboardConnection leaderboardConnection,
            INavigationManager navigationManager, IDialogManager dialogManager, IProfileConnection profileConnection)
        {
            _leaderboardConnection = leaderboardConnection;
            _navigationManager = navigationManager;
            _dialogManager = dialogManager;
            _profileConnection = profileConnection;

            RankedPlayers = new ObservableCollection<PlayerRankEntry>();
            FilterAllTimeCommand = new RelayCommand(RequestLeaderboardData);
            BackCommand = new RelayCommand(_navigationManager.GoBack);
            UpdateLeaderboard(Array.Empty<LeaderboardPlayer>(), null, null);
        }

        public ICommand FilterAllTimeCommand { get; }

        public ICommand BackCommand { get; }

        public ObservableCollection<PlayerRankEntry> RankedPlayers { get; }

        public PlayerRankEntry FirstPlace
        {
            get { return _firstPlace; }
            private set { SetProperty(ref _firstPlace, value); }
        }

        public PlayerRankEntry SecondPlace
        {
            get { return _secondPlace; }
            private set { SetProperty(ref _secondPlace, value); }
        }

        public PlayerRankEntry ThirdPlace
        {
            get { return _thirdPlace; }
            private set { SetProperty(ref _thirdPlace, value); }
        }

        public string FirstPlaceScoreLabel
        {
            get { return _firstPlaceScoreLabel; }
            private set { SetProperty(ref _firstPlaceScoreLabel, value); }
        }

        public string SecondPlaceScoreLabel
        {
            get { return _secondPlaceScoreLabel; }
            private set { SetProperty(ref _secondPlaceScoreLabel, value); }
        }

        public string ThirdPlaceScoreLabel
        {
            get { return _thirdPlaceScoreLabel; }
            private set { SetProperty(ref _thirdPlaceScoreLabel, value); }
        }

        public string UserStandingRankLabel
        {
            get { return _userStandingRankLabel; }
            private set { SetProperty(ref _userStandingRankLabel, value); }
        }

        public string UserStandingPointsLabel
        {
            get { return _userStandingPointsLabel; }
            private set { SetProperty(ref _userStandingPointsLabel, value); }
        }

        public string AvatarEmoji
        {
            get { return _avatarEmoji; }
            private set { SetProperty(ref _avatarEmoji, value); }
        }

        public void Activate()
        {
            Deactivate();
            _leaderboardConnection.LeaderboardResultReceived += OnLeaderboardResultReceived;
            LanguageManager.LanguageChanged += OnLanguageChanged;
            UpdateLabels();
            AvatarEmoji = AvatarCatalog.FindEmoji(AvatarCatalog.DefaultAvatarKey);

            if (!_profileConnection.IsGuestSession)
            {
                OperationPlayerProfileResult profileResult = _profileConnection.GetPlayerProfile();
                if (profileResult.IsSuccess)
                {
                    AvatarEmoji = AvatarCatalog.FindEmoji(profileResult.AvatarKey);
                }
                else
                {
                    _log.Warn("No se pudo obtener el avatar personal de la tabla de posiciones.");
                }
            }

            RequestLeaderboardData();
        }

        public void Deactivate()
        {
            _leaderboardConnection.LeaderboardResultReceived -= OnLeaderboardResultReceived;
            LanguageManager.LanguageChanged -= OnLanguageChanged;
            _leaderboardConnection.CloseLeaderboardChannel();
        }

        protected override void OnDisposed()
        {
            Deactivate();
            base.OnDisposed();
        }

        private void RequestLeaderboardData()
        {
            bool wasRequestSent = _leaderboardConnection.RequestLeaderboard();
            if (!wasRequestSent)
            {
                ShowLeaderboardError(ConnectionErrorKey);
            }
        }

        private void OnLeaderboardResultReceived(object sender,
            ServerEventArgs<OperationGetLeaderboardResult> eventArguments)
        {
            OperationGetLeaderboardResult result = eventArguments?.Payload;
            if (result != null && result.IsSuccess)
            {
                if (result.Players != null && Array.IndexOf(result.Players, null) == NotFoundIndex)
                {
                    UpdateLeaderboard(result.Players, result.PersonalRank, result.PersonalPoints);
                }
                else
                {
                    _log.Warn("El servidor devolvió una lista de posiciones inválida.");
                    ShowLeaderboardError(UnexpectedErrorKey);
                }
            }
            else
            {
                ShowLeaderboardError(result?.ErrorKey ?? ConnectionErrorKey);
            }
        }

        private void OnLanguageChanged(object sender, EventArgs eventArguments)
        {
            UpdateLabels();
        }

        private void ShowLeaderboardError(string errorKey)
        {
            _dialogManager.ShowError(errorKey);
            UpdateLeaderboard(Array.Empty<LeaderboardPlayer>(), null, null);
        }

        private void UpdateLeaderboard(LeaderboardPlayer[] players, int? personalRank, int? personalPoints)
        {
            List<PlayerRankEntry> entries = new List<PlayerRankEntry>();
            foreach (LeaderboardPlayer player in players)
            {
                int winRate = ZeroWinRate;
                if (player.TotalGamesPlayed != ZeroGamesPlayed)
                {
                    winRate = (int)Math.Round(
                        (double)player.TotalWins / player.TotalGamesPlayed * PercentageMultiplier);
                }
                entries.Add(new PlayerRankEntry
                {
                    Rank = entries.Count + RankIndexOffset,
                    AvatarEmoji = AvatarCatalog.FindEmoji(player.ProfileImage),
                    PlayerName = player.Nickname,
                    Score = player.TotalPoints,
                    Wins = player.TotalWins,
                    WinRatePercentage = winRate
                });
            }
            while (entries.Count < PodiumCapacity)
            {
                entries.Add(new PlayerRankEntry
                {
                    Rank = entries.Count + RankIndexOffset,
                    AvatarEmoji = AvatarCatalog.FindEmoji(AvatarCatalog.DefaultAvatarKey),
                    PlayerName = DefaultPlayerName,
                    Score = DefaultEmptyScore,
                    Wins = DefaultEmptyWins,
                    WinRatePercentage = ZeroWinRate
                });
            }
            FirstPlace = entries[FirstPlaceIndex];
            SecondPlace = entries[SecondPlaceIndex];
            ThirdPlace = entries[ThirdPlaceIndex];
            RankedPlayers.Clear();
            for (int index = PodiumCapacity; index < entries.Count; index++)
            {
                RankedPlayers.Add(entries[index]);
            }
            _personalRank = personalRank;
            _personalPoints = personalPoints;
            UpdateLabels();
        }

        private void UpdateLabels()
        {
            string pointsFormat = LanguageManager.FindText(PointsFormatKey);
            if (string.IsNullOrEmpty(pointsFormat))
            {
                pointsFormat = PlainPointsFormat;
            }

            FirstPlaceScoreLabel = FormatPoints(FirstPlace.Score);
            SecondPlaceScoreLabel = FormatPoints(SecondPlace.Score);
            ThirdPlaceScoreLabel = FormatPoints(ThirdPlace.Score);
            UserStandingRankLabel = DefaultPlayerName;
            UserStandingPointsLabel = DefaultPlayerName;

            if (_personalRank.HasValue)
            {
                UserStandingRankLabel = string.Format(CultureInfo.CurrentCulture, PersonalRankFormat,
                    _personalRank.Value);
            }
            if (_personalPoints.HasValue)
            {
                UserStandingPointsLabel = FormatPoints(_personalPoints.Value);
            }

            string FormatPoints(int points)
            {
                string label = string.Format(pointsFormat,
                    points.ToString(ScoreNumberFormat, CultureInfo.CurrentCulture));

                return label;
            }
        }
    }
}