namespace VelocityCredit.Domain.Enums;

/// <summary>Represents the parsing lifecycle of an uploaded bank statement.</summary>
public enum ParseStatus
{
    /// <summary>File uploaded, parsing not started.</summary>
    Pending = 0,

    /// <summary>Parser is processing.</summary>
    Parsing = 1,

    /// <summary>All rows parsed successfully.</summary>
    Parsed = 2,

    /// <summary>Some rows parsed, some failed.</summary>
    PartiallyParsed = 3,

    /// <summary>Parsing failed entirely.</summary>
    Failed = 4,
}
