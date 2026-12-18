namespace CampusMaintenance.Domain.Exceptions;

public class CampusMaintenanceDomainException : Exception
{
    public CampusMaintenanceDomainException(string message) : base(message) { }
    public CampusMaintenanceDomainException(string message, Exception innerException) : base(message, innerException) { }
}

public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException(string message) : base(message) { }
}

public sealed class EmergencyGuardrailException : Exception
{
    public IReadOnlyList<string> MatchedKeywords { get; }
    public string EmergencyHotline { get; }

    public EmergencyGuardrailException(string message, IReadOnlyList<string> matchedKeywords, string emergencyHotline)
        : base(message)
    {
        MatchedKeywords = matchedKeywords;
        EmergencyHotline = emergencyHotline;
    }
}
