using System.Text.Json.Serialization;
using MailingSystem.Core.Enums;

namespace MailingSystem.Core.DTOs;

public record CompleteWorkflowTaskDto(
    [property: JsonRequired] WorkflowTaskOutcome Outcome,
    string? Comment,
    [property: JsonRequired] Guid Version
);
