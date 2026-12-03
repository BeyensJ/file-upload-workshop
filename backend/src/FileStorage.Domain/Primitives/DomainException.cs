namespace FileStorage.Domain.Primitives;

public enum DomainErrorType
{
    Validation,
    NotFound,
    Conflict
}

public sealed class DomainException : Exception
{
    public string Code { get; }
    public DomainErrorType ErrorType { get; }

    public DomainException(string code, string message, DomainErrorType errorType = DomainErrorType.Validation)
        : base(message)
    {
        Code = code;
        ErrorType = errorType;
    }
}
