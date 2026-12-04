namespace TLMG.Services.Accounts
{
    /// <summary>Provides server-side password hashing and verification (D-44).</summary>
    public interface IPasswordHasher
    {
        /// <summary>Hashes a password with a newly generated random salt.</summary>
        /// <param name="password">Plaintext password.</param>
        /// <returns>The value to store in the versioned v1$salt$hash format.</returns>
        string HashPassword(string password);

        /// <summary>Verifies a password against the stored hash.</summary>
        /// <param name="password">Plaintext password.</param>
        /// <param name="storedHash">Value stored in the database.</param>
        /// <returns>True on a match. False on a mismatch or when the stored value is outside the v1 format.</returns>
        bool VerifyPassword(string password, string storedHash);
    }
}