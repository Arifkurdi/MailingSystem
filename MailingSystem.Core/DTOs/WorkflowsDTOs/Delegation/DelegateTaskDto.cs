using System.Text.Json.Serialization;

namespace MailingSystem.Core.DTOs;

public record DelegateTaskDto(
    [property: JsonRequired] Guid DelegateUserId,
    string? Reason,
    [property: JsonRequired] Guid Version
);
