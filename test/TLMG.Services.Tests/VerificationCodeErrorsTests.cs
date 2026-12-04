using Xunit;

using TLMG.Domain.Constants;
using TLMG.Domain.Repositories;
using TLMG.Services.Accounts;

namespace TLMG.Services.Tests
{
    public class VerificationCodeErrorsTests
    {
        private const string DataFailureKey = ErrorKeys.CreateAccount.DataModel;

        [Theory]
        [InlineData(VerificationCodeStatus.Valid, "")]
        [InlineData(VerificationCodeStatus.Invalid, ErrorKeys.Verification.IncorrectCode)]
        [InlineData(VerificationCodeStatus.TooManyAttempts, ErrorKeys.Verification.AttemptsExhausted)]
        [InlineData(VerificationCodeStatus.Expired, ErrorKeys.Verification.ExpiredCode)]
        [InlineData(VerificationCodeStatus.NoActiveCode, ErrorKeys.Verification.ExpiredCode)]
        public void TryResolve_WithRecognizedStatus_ReturnsTrueAndStatusKey(
            VerificationCodeStatus status, string expectedErrorKey)
        {
            bool isRecognized = VerificationCodeErrors.TryResolve(status, DataFailureKey, out string errorKey);

            Assert.True(isRecognized);
            Assert.Equal(expectedErrorKey, errorKey);
            Assert.Equal(expectedErrorKey, VerificationCodeErrors.Resolve(status, DataFailureKey));
        }

        [Theory]
        [InlineData(VerificationCodeStatus.UnexpectedError)]
        [InlineData((VerificationCodeStatus)999)]
        public void TryResolve_WithUnrecognizedStatus_ReturnsFalseAndDataFailureKey(VerificationCodeStatus status)
        {
            bool isRecognized = VerificationCodeErrors.TryResolve(status, DataFailureKey, out string errorKey);

            Assert.False(isRecognized);
            Assert.Equal(DataFailureKey, errorKey);
            Assert.Equal(DataFailureKey, VerificationCodeErrors.Resolve(status, DataFailureKey));
        }
    }
}
