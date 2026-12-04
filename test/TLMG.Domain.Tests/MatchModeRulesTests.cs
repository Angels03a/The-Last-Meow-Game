using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Xunit;

using TLMG.Domain.Engine;

namespace TLMG.Domain.Tests
{
    public class MatchModeRulesTests
    {
        private const BindingFlags PublicInstanceMembers = BindingFlags.Instance | BindingFlags.Public;

        [Theory]
        [InlineData(4, 1, 3, 2)]
        [InlineData(6, 1, 5, 2)]
        [InlineData(8, 2, 6, 4)]
        public void TryCreateFromCardsPerPlayerCount_WithSupportedCount_ReturnsModeData(
            int cardsPerPlayerCount,
            int expectedFatalCatCount,
            int expectedSafeCardCount,
            int expectedSuccessfulChallengesToWin)
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                cardsPerPlayerCount,
                out MatchModeRules modeRules));

            Assert.Equal(cardsPerPlayerCount, modeRules.CardsPerPlayerCount);
            Assert.Equal(expectedFatalCatCount, modeRules.FatalCatCount);
            Assert.Equal(expectedSafeCardCount, modeRules.SafeCardCount);
            Assert.Equal(expectedSuccessfulChallengesToWin, modeRules.SuccessfulChallengesToWin);
        }

        [Theory]
        [InlineData(4, false)]
        [InlineData(6, false)]
        [InlineData(8, true)]
        public void TryCreateFromCardsPerPlayerCount_WithSupportedCount_AllowsExtraLifeOnlyInEightMode(
            int cardsPerPlayerCount,
            bool expectedAllowsExtraLife)
        {
            Assert.True(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                cardsPerPlayerCount,
                out MatchModeRules modeRules));

            Assert.Equal(expectedAllowsExtraLife, modeRules.AllowsExtraLife);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(5)]
        [InlineData(7)]
        [InlineData(9)]
        [InlineData(-4)]
        public void TryCreateFromCardsPerPlayerCount_WithUnsupportedCount_RejectsInput(int cardsPerPlayerCount)
        {
            Assert.False(MatchModeRules.TryCreateFromCardsPerPlayerCount(
                cardsPerPlayerCount,
                out MatchModeRules rules));
            Assert.Null(rules);
        }

        [Fact]
        public void Properties_Always_HaveNoPublicSetter()
        {
            PropertyInfo[] publicProperties = typeof(MatchModeRules).GetProperties(PublicInstanceMembers);

            IEnumerable<MethodInfo> publicSetters = publicProperties
                .Select(property => property.GetSetMethod(false))
                .Where(setter => setter != null);

            Assert.Empty(publicSetters);
        }

        [Fact]
        public void Methods_Always_ContainNoPublicInstanceMethodBesidesAccessors()
        {
            MethodInfo[] declaredMethods = typeof(MatchModeRules).GetMethods(
                PublicInstanceMembers | BindingFlags.DeclaredOnly);

            IEnumerable<MethodInfo> modeChangingMethods = declaredMethods.Where(method => !method.IsSpecialName);

            Assert.Empty(modeChangingMethods);
        }

        [Fact]
        public void Fields_Always_ContainNoPublicInstanceField()
        {
            FieldInfo[] publicFields = typeof(MatchModeRules).GetFields(PublicInstanceMembers);

            Assert.Empty(publicFields);
        }
    }
}
