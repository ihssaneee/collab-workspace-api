namespace CollabWorkspace.Domain.Exceptions;

public class UniqueConstraintViolationException : Exception
{
    public string? ConstraintName { get; }

    public UniqueConstraintViolationException(string? constraintName, Exception innerException)
        : base("A unique constraint violation occurred.", innerException)
    {
        ConstraintName = constraintName;
    }
}
