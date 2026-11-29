namespace HospitalManagement.DAL.Exceptions;

public sealed class ResourceConflictException : Exception
{
    public ResourceConflictException(string message) : base(message)
    {
    }
}
