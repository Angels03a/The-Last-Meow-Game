using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;

using Xunit;

using TLMG.Contracts.DataContracts;
using TLMG.Domain.Engine;
using TLMG.Services.Helpers;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class MatchViewVisibilityTests
    {
        private const int First = MatchStateScenarios.FirstPlayerId;
        private const int Second = MatchStateScenarios.SecondPlayerId;
        private const int Third = MatchStateScenarios.ThirdPlayerId;
        private const int NoUserId = 0;
        private const int PromisedTwoCards = 2;
        private const int ChallengesToWin = 2;
        private const int CardsInHand = 4;
        private const int OneCard = 1;
        private const int ThreeCardsOnTable = 3;
        private const int ExitGapSeconds = 1;
        private const int UnknownUserId = 99;
        private const int StandingPoints = 3;

        [Fact]
        public void CreateMatchView_AtMatchStart_ShowsEmptyTableAndFirstPlayerTurn()
        {
            MatchState matchState = MatchStateScenarios.CreateStarted();

            MatchView view = ViewOf(matchState, First);

            Assert.Equal(NoUserId, view.BetLeaderUserId);
            Assert.Equal(NoUserId, view.WinnerUserId);
            Assert.Equal(ChallengesToWin, view.ChallengesToWin);
            Assert.Equal(0, view.CurrentBet);
            Assert.Equal(0, view.CardsOnTable);
            Assert.Null(view.Challenge);
            Assert.Null(view.Punishment);
            Assert.Equal(First, view.PlayerInTurnUserId);
            Assert.Equal(new[] { First, Second, Third }, view.Players.Select(player => player.UserId));
            Assert.All(view.Players, player => Assert.Empty(player.RevealedPileCards));
        }

        [Fact]
        public void CreateMatchView_AtMatchStart_OnlyTheFirstPlayerCanPlaceACard()
        {
            MatchState matchState = MatchStateScenarios.CreateStarted();

            MatchView firstView = ViewOf(matchState, First);
            MatchView secondView = ViewOf(matchState, Second);

            Assert.True(firstView.CanPlaceCard);
            Assert.False(firstView.CanPlaceBet);
            Assert.False(secondView.CanPlaceCard);
        }

        [Fact]
        public void CreateMatchView_AfterEachPlayerPlacedACard_AllowsOpeningUpToTableCards()
        {
            MatchState matchState = MatchStateScenarios.PlaceOneCardEach(CardKind.Safe);

            MatchView view = ViewOf(matchState, First);

            Assert.True(view.CanPlaceBet);
            Assert.Equal(1, view.MinimumBetValue);
            Assert.Equal(ThreeCardsOnTable, view.MaximumBetValue);
            Assert.Equal(ThreeCardsOnTable, view.CardsOnTable);
        }

        [Fact]
        public void CreateMatchView_WithEmptyHand_AllowsOnlyABetOfOne()
        {
            MatchState matchState = MatchStateScenarios.CreateStarted();
            PlaceFullLaps(matchState);

            MatchView view = ViewOf(matchState, First);

            Assert.False(view.CanPlaceCard);
            Assert.True(view.CanPlaceBet);
            Assert.Equal(1, view.MinimumBetValue);
            Assert.Equal(1, view.MaximumBetValue);
        }

        [Fact]
        public void CreateMatchView_WhileBetting_ShowsBetToEveryoneAndRaiseRangeToTheOneInTurn()
        {
            MatchState matchState = MatchStateScenarios.PlaceOneCardEach(CardKind.Safe);
            matchState.OpenBet(First, 1);

            MatchView inTurnView = ViewOf(matchState, Second);
            MatchView leaderView = ViewOf(matchState, First);

            Assert.Equal(MatchRoundPhase.Betting, inTurnView.Phase);
            Assert.Equal(1, inTurnView.CurrentBet);
            Assert.Equal(First, inTurnView.BetLeaderUserId);
            Assert.True(inTurnView.CanWithdrawFromBet);
            Assert.True(inTurnView.CanPlaceBet);
            Assert.Equal(PromisedTwoCards, inTurnView.MinimumBetValue);
            Assert.False(leaderView.CanWithdrawFromBet);
            Assert.False(leaderView.CanPlaceBet);
        }

        [Fact]
        public void CreateMatchView_WhenSomeoneWithdraws_MarksOnlyThatPlayerAsWithdrawn()
        {
            MatchState matchState = MatchStateScenarios.PlaceOneCardEach(CardKind.Safe);
            matchState.OpenBet(First, 1);
            matchState.WithdrawFromBet(Second);

            MatchView view = ViewOf(matchState, Third);

            Assert.Equal(new[] { Second }, view.Players.Where(player => player.HasWithdrawnFromBet)
                .Select(player => player.UserId).ToArray());
        }

        [Fact]
        public void CreateMatchView_WithChallengeReady_OnlyTheBettorCanReveal()
        {
            MatchState matchState = MatchStateScenarios.ReachChallengeReady(CardKind.Safe);

            MatchView bettorView = ViewOf(matchState, First);
            MatchView otherView = ViewOf(matchState, Second);

            Assert.Equal(MatchRoundPhase.ChallengeReady, bettorView.Phase);
            Assert.True(bettorView.CanRevealCard);
            Assert.False(otherView.CanRevealCard);
            Assert.Equal(First, otherView.PlayerInTurnUserId);
            Assert.False(bettorView.CanPlaceBet);
            Assert.False(bettorView.CanPlaceCard);
        }

        [Fact]
        public void CreateMatchView_AfterAReveal_ShowsRevealedCardsToEveryoneButNotHiddenOnes()
        {
            MatchState matchState = MatchStateScenarios.ReachChallengeReady(CardKind.FatalCat);
            matchState.RevealCard(First, First, MatchStateScenarios._startUtc);

            MatchView otherView = ViewOf(matchState, Third);

            MatchPlayerView firstPlayer = otherView.Players.Single(player => player.UserId == First);
            MatchPlayerView secondPlayer = otherView.Players.Single(player => player.UserId == Second);
            Assert.Equal(new[] { MatchCardKind.Safe }, firstPlayer.RevealedPileCards);
            Assert.Empty(secondPlayer.RevealedPileCards);
            Assert.Equal(OneCard, secondPlayer.PileCardCount);
            Assert.Equal(new[] { MatchCardKind.Safe }, otherView.OwnPileCards);
        }

        [Fact]
        public void CreateMatchView_WithBlindPunishment_ExposesNoCardKindsToTheChooserNorOthers()
        {
            MatchState matchState = MatchStateScenarios.ReachBlindPunishment();

            MatchView chooserView = ViewOf(matchState, Second);
            MatchView otherView = ViewOf(matchState, Third);

            Assert.Equal(MatchRoundPhase.PunishmentPending, chooserView.Phase);
            Assert.Equal(Second, chooserView.Punishment.ChooserUserId);
            Assert.Equal(First, chooserView.Punishment.PunishedUserId);
            Assert.True(chooserView.Punishment.IsBlindChoice);
            Assert.Equal(CardsInHand, chooserView.Punishment.CardSlotCount);
            Assert.True(chooserView.CanChoosePunishmentCard);
            Assert.False(otherView.CanChoosePunishmentCard);
            Assert.Equal(Second, otherView.PlayerInTurnUserId);
            Assert.Equal(CardsInHand, chooserView.OwnHandCards.Count);
            Assert.DoesNotContain(
                typeof(MatchPunishmentView).GetProperties(),
                property => property.PropertyType.IsGenericType || property.PropertyType == typeof(MatchCardKind));
        }

        [Fact]
        public void CreateMatchView_WithBlindPunishment_PunishedPlayerSeesOnlyHisOwnHand()
        {
            MatchState matchState = MatchStateScenarios.ReachBlindPunishment();

            MatchView punishedView = ViewOf(matchState, First);
            MatchView chooserView = ViewOf(matchState, Second);

            Assert.Equal(CardsInHand, punishedView.OwnHandCards.Count);
            Assert.False(punishedView.CanChoosePunishmentCard);
            Assert.Empty(chooserView.OwnPileCards);
            Assert.Equal(
                CardsInHand,
                chooserView.Players.Single(player => player.UserId == First).HandCardCount);
        }

        [Fact]
        public void CreateMatchView_WithOwnPunishment_TheBettorChoosesSeeingHisHand()
        {
            MatchState matchState = MatchStateScenarios.ReachOwnPunishment();

            MatchView bettorView = ViewOf(matchState, First);

            Assert.False(bettorView.Punishment.IsBlindChoice);
            Assert.Equal(First, bettorView.Punishment.ChooserUserId);
            Assert.True(bettorView.CanChoosePunishmentCard);
            Assert.Contains(MatchCardKind.FatalCat, bettorView.OwnHandCards);
        }

        [Fact]
        public void CreateMatchView_AfterTwoSuccessfulChallenges_ShowsWinnerAndNoActions()
        {
            MatchState matchState = MatchStateScenarios.ReachMatchFinished();

            MatchView winnerView = ViewOf(matchState, First);

            Assert.Equal(MatchRoundPhase.MatchFinished, winnerView.Phase);
            Assert.Equal(First, winnerView.WinnerUserId);
            Assert.Equal(NoUserId, winnerView.PlayerInTurnUserId);
            Assert.False(winnerView.CanPlaceCard);
            Assert.False(winnerView.CanPlaceBet);
            Assert.False(winnerView.CanRevealCard);
            Assert.Equal(
                ChallengesToWin,
                winnerView.Players.Single(player => player.UserId == First).SuccessfulChallengeCount);
        }

        [Fact]
        public void CreateMatchView_ForAPlayerWhoLeft_ShowsHimAsLeftWithNoActions()
        {
            MatchState matchState = MatchStateScenarios.CreateStarted();
            matchState.RemovePlayer(
                Second,
                CreateVoluntaryExit(MatchStateScenarios._startUtc),
                SelectFirstCard);

            MatchView leaverView = ViewOf(matchState, Second);
            MatchView otherView = ViewOf(matchState, First);

            Assert.True(otherView.Players.Single(player => player.UserId == Second).HasLeftMatch);
            Assert.False(otherView.Players.Single(player => player.UserId == First).HasLeftMatch);
            Assert.False(leaverView.CanPlaceCard);
            Assert.False(leaverView.CanPlaceBet);
        }

        [Fact]
        public void CreateMatchView_ForUnknownViewer_HasNoHandNorActions()
        {
            MatchState matchState = MatchStateScenarios.PlaceOneCardEach(CardKind.Safe);

            MatchView view = ViewOf(matchState, UnknownUserId);

            Assert.Empty(view.OwnHandCards);
            Assert.Empty(view.OwnPileCards);
            Assert.False(view.CanPlaceCard);
            Assert.False(view.CanPlaceBet);
            Assert.False(view.CanWithdrawFromBet);
        }

        [Fact]
        public void CreateMatchView_WithChallengeRecord_ProjectsItWithoutExtraInformation()
        {
            MatchChallengeRecord record = MatchChallengeRecord.Begin(First, PromisedTwoCards);
            record.RecordReveal(First, MatchCardKind.Safe);
            record.RecordReveal(Second, MatchCardKind.FatalCat);
            record.MarkFailed(Second, First, MatchPunishmentResolution.Pending);
            MatchState matchState = MatchStateScenarios.CreateStarted();

            MatchChallengeView challenge = MatchViewHelper
                .CreateMatchView(MatchStateScenarios.CreateContext(matchState, record), Third).Challenge;

            Assert.Equal(First, challenge.BettorUserId);
            Assert.Equal(PromisedTwoCards, challenge.PromisedCount);
            Assert.Equal(MatchChallengeStatus.Failed, challenge.ChallengeStatus);
            Assert.Equal(
                new[] { First, Second },
                challenge.RevealedCards.Select(card => card.PileOwnerUserId).ToArray());
            Assert.Equal(MatchCardKind.FatalCat, challenge.RevealedCards.Last().Card);
            Assert.Equal(Second, challenge.PunishmentChooserUserId);
            Assert.Equal(First, challenge.PunishedUserId);
            Assert.Equal(MatchPunishmentResolution.Pending, challenge.PunishmentResolution);
        }

        [Fact]
        public void CreateMatchView_WithRegisteredParticipants_ProjectsFinalStandings()
        {
            MatchState match = MatchStateScenarios.ReachMatchFinished();
            MatchViewContext context = MatchStateScenarios.CreateContext(match, null, System.Array.Empty<int>());
            MatchView view = MatchViewHelper.CreateMatchView(context, First);
            FinalStandings expected = FinalStandings.CalculateFromMatch(match, new int[0]);

            Assert.Equal(expected.Standings.Count, view.FinalStandings.Count);
            Assert.Equal(First, view.WinnerUserId);
            for (int index = 0; index < expected.Standings.Count; index++)
            {
                Assert.Equal(expected.Standings[index].PlayerId, view.FinalStandings[index].UserId);
                Assert.Equal(expected.Standings[index].Position, view.FinalStandings[index].Position);
                Assert.Equal(expected.Standings[index].Points, view.FinalStandings[index].Points);
                Assert.False(string.IsNullOrWhiteSpace(view.FinalStandings[index].Nickname));
            }
        }

        [Fact]
        public void CreateMatchView_WithUnknownIdentity_DoesNotPublishStandings()
        {
            MatchState match = MatchStateScenarios.ReachMatchFinished();
            Assert.Null(ViewOf(match, First).FinalStandings);
        }

        [Fact]
        public void CreateMatchView_WithGuestOutsideMatch_DoesNotPublishStandings()
        {
            MatchState match = MatchStateScenarios.ReachMatchFinished();
            MatchViewContext context = MatchStateScenarios.CreateContext(match, null, new[] { UnknownUserId });

            Assert.Null(MatchViewHelper.CreateMatchView(context, First).FinalStandings);
        }

        [Fact]
        public void CreateMatchView_LastActivePlayer_ProjectsWinnerAndDepartures()
        {
            MatchState match = MatchStateScenarios.CreateStarted();
            PlayerExit firstExit = CreateVoluntaryExit(MatchStateScenarios._startUtc);
            PlayerExit lastExit = CreateVoluntaryExit(MatchStateScenarios._startUtc.AddSeconds(ExitGapSeconds));
            Assert.Equal(PlayerExitStatus.RoundRestarted, match.RemovePlayer(Second, firstExit, SelectFirstCard));
            Assert.Equal(PlayerExitStatus.MatchFinished, match.RemovePlayer(Third, lastExit, SelectFirstCard));
            MatchViewContext context = MatchStateScenarios.CreateContext(match, null, System.Array.Empty<int>());
            MatchView view = MatchViewHelper.CreateMatchView(context, First);

            Assert.Equal(First, view.WinnerUserId);
            Assert.Equal(First, view.FinalStandings[0].UserId);
            Assert.Equal(new[] { First, Second, Third },
                view.FinalStandings.Select(row => row.UserId).OrderBy(id => id));
            Assert.All(view.FinalStandings.Where(row => row.UserId != First), row => Assert.Equal(0, row.Points));
        }

        [Fact]
        public void CreateMatchView_AfterDisconnectionsWithUniqueLeader_ProjectsLeaderFirst()
        {
            MatchState match = MatchStateScenarios.ReachDisconnectionFinish(First);
            MatchViewContext context = MatchStateScenarios.CreateContext(match, null, Array.Empty<int>());

            MatchView view = MatchViewHelper.CreateMatchView(context, Third);

            Assert.Equal(MatchRoundPhase.MatchFinished, view.Phase);
            Assert.Equal(First, view.WinnerUserId);
            Assert.Equal(new[] { First, Third, Second }, view.FinalStandings.Select(row => row.UserId));
            Assert.Equal(new[] { 3, 1, 0 }, view.FinalStandings.Select(row => row.Points));
            Assert.True(view.Players.Single(player => player.UserId == First).HasLeftMatch);
        }

        [Fact]
        public void CreateMatchView_AfterDisconnectionsWithoutProgress_ProjectsNoWinnerNorStandings()
        {
            MatchState match = MatchStateScenarios.ReachDisconnectionFinish();
            MatchViewContext context = MatchStateScenarios.CreateContext(match, null, Array.Empty<int>());

            MatchView view = MatchViewHelper.CreateMatchView(context, Third);

            Assert.Equal(MatchRoundPhase.MatchFinished, view.Phase);
            Assert.Equal(NoUserId, view.WinnerUserId);
            Assert.Null(view.FinalStandings);
            Assert.False(view.CanPlaceCard);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void MatchViewSerialization_PreservesUnavailableAndEmptyStandings(bool isAvailable)
        {
            System.Collections.Generic.List<MatchStandingView> finalStandings = null;

            if (isAvailable)
            {
                finalStandings = new System.Collections.Generic.List<MatchStandingView>();
            }

            MatchView source = new MatchView
            {
                FinalStandings = finalStandings
            };
            DataContractSerializer serializer = new DataContractSerializer(typeof(MatchView));
            using (MemoryStream stream = new MemoryStream())
            {
                serializer.WriteObject(stream, source);
                stream.Position = 0;
                MatchView result = (MatchView)serializer.ReadObject(stream);
                if (isAvailable)
                {
                    Assert.Empty(result.FinalStandings);
                }
                else
                {
                    Assert.Null(result.FinalStandings);
                }
            }
        }

        [Fact]
        public void MatchStandingSerialization_ContainsOnlyPublicFields()
        {
            MatchStandingView standing = new MatchStandingView { UserId = First, Nickname = "Player", Position = 1,
                Points = StandingPoints };
            DataContractSerializer serializer = new DataContractSerializer(typeof(MatchStandingView));
            using (MemoryStream stream = new MemoryStream())
            {
                serializer.WriteObject(stream, standing);
                string xml = System.Text.Encoding.UTF8.GetString(stream.ToArray());
                Assert.Contains("Nickname", xml);
                Assert.Contains("Points", xml);
                Assert.DoesNotContain("Token", xml);
                Assert.DoesNotContain("Hand", xml);
                stream.Position = 0;
                MatchStandingView result = (MatchStandingView)serializer.ReadObject(stream);
                Assert.Equal(standing.UserId, result.UserId);
                Assert.Equal(standing.Position, result.Position);
                Assert.Equal(standing.Points, result.Points);
                Assert.Equal(standing.Nickname, result.Nickname);
            }
        }

        private static MatchView ViewOf(MatchState matchState, int viewerUserId)
        {
            MatchViewContext context = MatchStateScenarios.CreateContext(matchState, null);

            return MatchViewHelper.CreateMatchView(context, viewerUserId);
        }

        private static void PlaceFullLaps(MatchState matchState)
        {
            for (int lapNumber = 0; lapNumber < CardsInHand; lapNumber++)
            {
                CardKind card = CardKind.Safe;

                if (lapNumber == CardsInHand - 1)
                {
                    card = CardKind.FatalCat;
                }

                matchState.PlaceCard(First, card);
                matchState.PlaceCard(Second, card);
                matchState.PlaceCard(Third, card);
            }
        }

        private static PlayerExit CreateVoluntaryExit(DateTime atUtc)
        {
            Assert.True(PlayerExit.TryCreateVoluntary(atUtc, out PlayerExit exit));
            return exit;
        }

        private static int SelectFirstCard(int cardCount) => 0;
    }
}
