using System;

namespace TLMG.Domain.Repositories
{
    /// <summary>
    /// Stores pending registrations and verification codes and reports verification outcomes at the supplied UTC time.
    /// </summary>
    public interface IVerificationCodeRepository
    {
        int? SavePendingRegistration(PendingRegistrationRecord pendingRegistration);
        PlayerExistenceLookupStatus FindPendingRegistrationByEmail(string email, out PendingRegistrationRecord record);
        void DeletePendingRegistration(int pendingId);
        bool SaveCode(VerificationCodeRecord verificationCodeRecord);
        VerificationCodeValidationResult ValidateCode(VerificationCodeRecord verificationCode, DateTime nowUtc);
    }
}
