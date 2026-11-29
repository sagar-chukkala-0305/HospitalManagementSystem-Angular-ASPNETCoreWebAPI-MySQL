namespace HospitalManagement.DAL.Security;

public static class BcryptHasher
{
    public static string HashPassword(string password)
        => BCrypt.Net.BCrypt.HashPassword(password);

    public static bool VerifyPassword(string password, string storedHash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, storedHash);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}