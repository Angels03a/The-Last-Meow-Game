using System;
using System.Collections.Generic;

using TLMG.Client.Communication;
using TLMG.Client.Models;
using TLMG.Client.UsersManagerReference;
using TLMG.Client.Views;

namespace TLMG.Client.Navigation
{
    internal sealed class MatchScreenNavigation
    {
        private readonly ServerConnectionManager _connection;
        private readonly NavigationManager _navigation;
        private readonly HashSet<Guid> _enteredMatchIds = new HashSet<Guid>();
        private Guid? _displayedMatchId;

        internal MatchScreenNavigation(ServerConnectionManager connection, NavigationManager navigation)
        {
            _connection = connection;
            _navigation = navigation;
        }

        internal void Reset()
        {
            _enteredMatchIds.Clear();
            _displayedMatchId = null;
        }

        internal void EndMatchContext()
        {
            _displayedMatchId = null;
            _navigation.ClearHistory();
            _navigation.NavigateToWithoutHistory(ScreenId.MainMenu);
        }

        internal void OnMatchContextEnded(object sender, EventArgs eventArguments)
        {
            EndMatchContext();
        }

        internal void OnAuthorizedRoomChanged(object sender, ServerEventArgs<LobbyRoom> eventArguments)
        {
            LobbyRoom room = eventArguments?.Payload;
            bool isRecoveryFree = !_connection.IsMatchRecoveryPending && !_connection.IsMatchRecoveryExhausted;
            bool canNavigate = _connection.HasSession && isRecoveryFree;

            if (canNavigate && IsAuthorizedMatch(room) && _enteredMatchIds.Add(room.MatchId.Value))
            {
                NavigateToAuthorizedMatch(room);
            }
        }

        private static bool IsAuthorizedMatch(LobbyRoom room)
        {
            bool isAuthorized = room != null && room.MatchId.HasValue && room.InGame;
            bool hasSupportedMode = isAuthorized && IsSupportedCardsPerPlayer(room.CardsPerPlayerCount);

            return hasSupportedMode;
        }

        private void NavigateToAuthorizedMatch(LobbyRoom room)
        {
            _displayedMatchId = room.MatchId;
            _navigation.ClearHistory();

            if (room.CardsPerPlayerCount == MatchModeSettings.EightCardsPerPlayer)
            {
                _navigation.NavigateToWithoutHistory(ScreenId.FugitiveKitten, room.MatchId.Value);
            }
            else
            {
                _navigation.NavigateToWithoutHistory(ScreenId.Gameplay);
            }
        }

        internal void OnMatchRecoveryReady(object sender, ServerEventArgs<MatchView> eventArguments)
        {
            MatchView view = eventArguments?.Payload;
            bool canRestoreMatch = _connection.HasSession && IsViewOfConnectionMatch(view)
                && _connection.IsMatchSubscribed;

            if (canRestoreMatch)
            {
                bool isSameMatch = _displayedMatchId == view.MatchId;
                _enteredMatchIds.Add(view.MatchId);
                _displayedMatchId = view.MatchId;
                _navigation.ClearHistory();

                if (view.Phase == MatchRoundPhase.MatchFinished)
                {
                    if (!IsMatchScreenDisplayed<GameOverScreen>(isSameMatch))
                    {
                        _navigation.NavigateToWithoutHistory(ScreenId.GameOver, view);
                    }
                }
                else
                {
                    NavigateToRecoveredMatch(view, isSameMatch);
                }
            }
        }

        private void NavigateToRecoveredMatch(MatchView view, bool isSameMatch)
        {
            bool isKittenVisible = !IsSpectator(view)
                && view.FugitiveKitten?.KittenPhase == FugitiveKittenPhase.InProgress;

            if (isKittenVisible)
            {
                if (!IsMatchScreenDisplayed<FugitiveKittenScreen>(isSameMatch))
                {
                    _navigation.NavigateToWithoutHistory(ScreenId.FugitiveKitten, view.MatchId);
                }
            }
            else if (!IsMatchScreenDisplayed<GameplayScreen>(isSameMatch))
            {
                _navigation.NavigateToWithoutHistory(ScreenId.Gameplay);
            }
        }

        private bool IsMatchScreenDisplayed<TScreen>(bool isSameMatch)
        {
            return isSameMatch && _navigation.CurrentView is TScreen;
        }

        private bool IsSpectator(MatchView view)
        {
            bool isSpectator = false;

            foreach (MatchPlayerView player in view.Players ?? Array.Empty<MatchPlayerView>())
            {
                bool isLocalPlayer = player != null && player.UserId == _connection.PlayerUserId;

                if (isLocalPlayer && player.IsEliminated)
                {
                    isSpectator = true;
                }
            }

            return isSpectator;
        }

        private static bool IsSupportedCardsPerPlayer(int cardsPerPlayerCount)
        {
            return IsFourOrSixCards(cardsPerPlayerCount)
                || cardsPerPlayerCount == MatchModeSettings.EightCardsPerPlayer;
        }

        private static bool IsFourOrSixCards(int cardsPerPlayerCount)
        {
            return cardsPerPlayerCount == MatchModeSettings.FourCardsPerPlayer
                || cardsPerPlayerCount == MatchModeSettings.SixCardsPerPlayer;
        }

        private bool IsViewOfConnectionMatch(MatchView view)
        {
            return view != null && _connection.CurrentRoom?.MatchId == view.MatchId;
        }
    }
}