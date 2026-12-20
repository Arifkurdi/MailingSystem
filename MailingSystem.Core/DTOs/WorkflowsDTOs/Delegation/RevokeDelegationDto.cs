using System.Text.Json.Serialization;

namespace MailingSystem.Core.DTOs;

public record RevokeDelegationDto([property: JsonRequired] Guid Version);
