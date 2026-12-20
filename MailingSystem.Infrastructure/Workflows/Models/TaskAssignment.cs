using MailingSystem.Core.Enums;

namespace MailingSystem.Infrastructure.Workflows.Models;

public record TaskAssignment(
    AssignmentType Type,
    Guid? UserId = null,
    Guid? DepartmentId = null,
    Guid? RoleId = null
);
