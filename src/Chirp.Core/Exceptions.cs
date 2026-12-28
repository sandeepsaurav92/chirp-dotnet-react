namespace Chirp.Core;

/// <summary>Thrown for invalid user input. Mapped to HTTP 400 { message } by the API layer.</summary>
public sealed class ChirpValidationException : Exception
{
    public ChirpValidationException(string message) : base(message)
    {
    }
}

/// <summary>Thrown on duplicate email/handle during registration. Mapped to HTTP 409 { message }.</summary>
public sealed class ChirpConflictException : Exception
{
    public ChirpConflictException(string message) : base(message)
    {
    }
}

/// <summary>Thrown when a requested post or user does not exist. Mapped to HTTP 404 { message }.</summary>
public sealed class ChirpNotFoundException : Exception
{
    public ChirpNotFoundException(string message) : base(message)
    {
    }
}

/// <summary>Thrown when the user lacks the role for an action. Mapped to HTTP 403 { message }.</summary>
public sealed class ChirpForbiddenException : Exception
{
    public ChirpForbiddenException(string message) : base(message)
    {
    }
}
