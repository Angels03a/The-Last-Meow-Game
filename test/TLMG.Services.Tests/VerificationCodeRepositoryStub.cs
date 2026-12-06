using System;
using System.Collections.Generic;

using TLMG.Domain.Repositories;

namespace TLMG.Services.Tests
{
    internal sealed class VerificationCodeRepositoryStub : IVerificationCodeRepository
    {
        internal bool IsCodeSaveSuccessful { get; set; } = true;

        internal bool IsPendingSaveSuccessful { get; set; }

        internal int PendingIdToAssign { get; set; } = 1;

        internal PendingRegistrationRecord PendingRegistrationToReturn { get; set; }
        internal PlayerExistenceLookupStatus? PendingStatusToReturn { get; set; }

        internal VerificationCodeValidationResult ValidationResultToReturn { get; set; } =
            new VerificationCodeValidationResult { Status = VerificationCodeStatus.Valid };

        internal List<VerificationCodeRecord> SavedCodes { get; } = new List<VerificationCodeRecord>();

        internal List<VerificationCodeRecord> ValidatedCodes { get; } = new List<VerificationCodeRecord>();

        internal List<DateTime> ValidationTimesUtc { get; } = new List<DateTime>();

        internal List<PendingRegistrationRecord> SavedPendingRegistrations { get; } =
            new List<PendingRegistrationRecord>();

        internal List<int> DeletedPendingIds { get; } = new List<int>();

        public bool SavePendingRegistration(PendingRegistrationRecord pendingRegistration)
        {
            SavedPendingRegistrations.Add(pendingRegistration);

            if (IsPendingSaveSuccessful)
            {
                pendingRegistration.PendingId = PendingIdToAssign;
            }

            return IsPendingSaveSuccessful;
        }

        public PlayerExistenceLookupStatus FindPendingRegistrationByEmail(
            string email, out PendingRegistrationRecord record)
        {
            record = PendingRegistrationToReturn;
            PlayerExistenceLookupStatus status;

            if (PendingStatusToReturn.HasValue)
            {
                status = PendingStatusToReturn.Value;
            }
            else if (record == null)
            {
                status = PlayerExistenceLookupStatus.NotFound;
            }
            else
            {
                status = PlayerExistenceLookupStatus.Exists;
            }

            return status;
        }

        public void DeletePendingRegistration(int pendingId)
        {
            DeletedPendingIds.Add(pendingId);
        }

        public bool SaveCode(VerificationCodeRecord verificationCodeRecord)
        {
            SavedCodes.Add(verificationCodeRecord);

            return IsCodeSaveSuccessful;
        }

        public VerificationCodeValidationResult ValidateCode(VerificationCodeRecord verificationCode, DateTime nowUtc)
        {
            ValidatedCodes.Add(verificationCode);
            ValidationTimesUtc.Add(nowUtc);

            return ValidationResultToReturn;
        }
    }
}
