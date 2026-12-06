using System;

namespace TLMG.Domain.Repositories
{
    /// <summary>
    /// Stores pending registrations and verification codes and reports verification outcomes at the supplied UTC time.
    /// </summary>
    public interface IVerificationCodeRepository
    {
        /// <summary>Stores a registration that awaits email verification.</summary>
        /// <param name="pendingRegistration">Pending registration data; its identifier is assigned when stored.</param>
        /// <returns>True when the registration was confirmed as stored.</returns>
        bool SavePendingRegistration(PendingRegistrationRecord pendingRegistration);
        /// <summary>Finds the pending registration of an email address.</summary>
        /// <param name="email">Email address of the registration.</param>
        /// <param name="record">Pending registration when it exists.</param>
        /// <returns>Lookup status of the registration.</returns>
        PlayerExistenceLookupStatus FindPendingRegistrationByEmail(string email, out PendingRegistrationRecord record);
        /// <summary>Deletes a pending registration.</summary>
        /// <param name="pendingId">Identifier of the pending registration.</param>
        void DeletePendingRegistration(int pendingId);
        /// <summary>Stores a verification code.</summary>
        /// <param name="verificationCodeRecord">Code, its owner and its expiration.</param>
        /// <returns>True when the code was stored.</returns>
        bool SaveCode(VerificationCodeRecord verificationCodeRecord);
        /// <summary>Validates a verification code at the supplied UTC time.</summary>
        /// <param name="verificationCode">Code to validate with its owner.</param>
        /// <param name="nowUtc">Current UTC instant used to check the expiration.</param>
        /// <returns>Validation outcome.</returns>
        VerificationCodeValidationResult ValidateCode(VerificationCodeRecord verificationCode, DateTime nowUtc);
    }
}
