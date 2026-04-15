using VelocityCredit.Domain.Enums;

namespace VelocityCredit.Contracts.Admin;

/// <summary>
/// Decision for batch application review.
/// </summary>
public enum ApplicationReviewDecision
{
    /// <summary>Approve the application.</summary>
    Approve,

    /// <summary>Approve with conditions that must be met before disbursement.</summary>
    ApproveWithConditions,

    /// <summary>Reject the application.</summary>
    Reject
}

/// <summary>
/// Request to review multiple applications in a single batch operation.
/// </summary>
public record BatchReviewRequest
{
    /// <summary>Identifiers of the applications to review.</summary>
    public List<Guid> ApplicationIds { get; init; } = [];

    /// <summary>Review decision to apply to all applications.</summary>
    public ApplicationReviewDecision Decision { get; init; }

    /// <summary>Optional notes for the review.</summary>
    public string? Notes { get; init; }

    /// <summary>Conditions to attach when decision is ApproveWithConditions.</summary>
    public List<string>? Conditions { get; init; }
}

/// <summary>
/// Result of a batch review operation.
/// </summary>
public record BatchReviewResultDto
{
    /// <summary>Total number of applications requested for review.</summary>
    public int TotalRequested { get; init; }

    /// <summary>Number of applications successfully reviewed.</summary>
    public int Succeeded { get; init; }

    /// <summary>Number of applications that failed review.</summary>
    public int Failed { get; init; }

    /// <summary>Individual results for each application.</summary>
    public List<BatchReviewItemResultDto> Results { get; init; } = [];
}

/// <summary>
/// Result of reviewing a single application within a batch.
/// </summary>
public record BatchReviewItemResultDto
{
    /// <summary>Application identifier.</summary>
    public Guid ApplicationId { get; init; }

    /// <summary>Whether the review was successful.</summary>
    public bool Success { get; init; }

    /// <summary>Error message if the review failed.</summary>
    public string? ErrorMessage { get; init; }
}

/// <summary>
/// Request to assign an application to an admin reviewer.
/// </summary>
public record AssignApplicationRequest
{
    /// <summary>Identifier of the admin user to assign.</summary>
    public Guid AdminUserId { get; init; }

    /// <summary>Optional notes about the assignment.</summary>
    public string? Notes { get; init; }
}

/// <summary>
/// Result of assigning an application to a reviewer.
/// </summary>
public record ApplicationAssignmentDto
{
    /// <summary>Application identifier.</summary>
    public Guid ApplicationId { get; init; }

    /// <summary>Identifier of the newly assigned admin.</summary>
    public Guid AssignedToAdminId { get; init; }

    /// <summary>Display name of the newly assigned admin.</summary>
    public string AssignedToAdminName { get; init; } = null!;

    /// <summary>Timestamp when the assignment was made.</summary>
    public DateTime AssignedAt { get; init; }

    /// <summary>Identifier of the previous assignee, if any.</summary>
    public Guid? PreviousAssigneeId { get; init; }
}

/// <summary>
/// Request to ask the applicant for additional information or documents.
/// </summary>
public record RequestInfoRequest
{
    /// <summary>Types of documents being requested.</summary>
    public List<string> RequestedDocumentTypes { get; init; } = [];

    /// <summary>Optional message to the applicant.</summary>
    public string? Message { get; init; }

    /// <summary>Number of days the applicant has to respond.</summary>
    public int ResponseDeadlineDays { get; init; } = 7;
}

/// <summary>
/// Result of requesting additional information from an applicant.
/// </summary>
public record RequestInfoResultDto
{
    /// <summary>Application identifier.</summary>
    public Guid ApplicationId { get; init; }

    /// <summary>New status of the application after the request.</summary>
    public ApplicationStatus NewStatus { get; init; }

    /// <summary>Types of documents that were requested.</summary>
    public List<string> RequestedDocuments { get; init; } = [];

    /// <summary>Deadline for the applicant to respond.</summary>
    public DateTime ResponseDeadline { get; init; }

    /// <summary>Whether a notification was sent to the applicant.</summary>
    public bool NotificationSent { get; init; }
}
