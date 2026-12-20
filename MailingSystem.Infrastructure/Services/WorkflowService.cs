using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Data;
using MailingSystem.Infrastructure.Workflows;
using MailingSystem.Infrastructure.Workflows.Models;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Services;

public class WorkflowService : IWorkflowService
{
    private readonly AppDbContext _context;
    private readonly BpmnParser _parser;
    private readonly WorkflowTaskAccess _taskAccess;

    public WorkflowService(AppDbContext context, BpmnParser parser, WorkflowTaskAccess? taskAccess = null)
    {
        _context = context;
        _parser = parser;
        _taskAccess = taskAccess ?? new WorkflowTaskAccess(context);
    }

    public async Task<Guid> CreateAsync(Guid userId, CreateWorkflowDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name) || dto.Name.Trim().Length > 200)
        {
            throw new ValidationException("Invalid workflow name.");
        }

        if (dto.Description?.Length > 1000)
        {
            throw new ValidationException("Description is too long.");
        }

        await ValidateCreatorAsync(userId);

        BpmnValidator.Parse(dto.BpmnXml);

        var definition = new WorkflowDefinition
        {
            Name = dto.Name.Trim(),
            Description = dto.Description,
            CreatedById = userId,
        };

        definition.Versions.Add(
            new WorkflowVersion
            {
                WorkflowDefinitionId = definition.Id,
                VersionNumber = 1,
                BpmnXml = dto.BpmnXml,
                CreatedById = userId,
                Status = WorkflowVersionStatus.Draft,
            }
        );

        _context.WorkflowDefinitions.Add(definition);
        await _context.SaveChangesAsync();
        return definition.Id;
    }

    public async Task<IReadOnlyList<WorkflowDefinitionDto>> GetAllAsync()
    {
        return await _context
            .WorkflowDefinitions.AsNoTracking()
            .OrderByDescending(w => w.CreatedAt)
            .Select(w => new WorkflowDefinitionDto(
                w.Id,
                w.Name,
                w.Description,
                w.IsActive,
                w.CreatedBy.FullName,
                w.CreatedAt,
                w.Versions.OrderByDescending(v => v.VersionNumber)
                    .Select(v => new WorkflowVersionSummaryDto(
                        v.Id,
                        v.VersionNumber,
                        v.Status,
                        v.CreatedAt,
                        v.UpdatedAt,
                        v.PublishedAt
                    ))
                    .ToList()
            ))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<PublishedWorkflowDto>> GetPublishedAsync()
    {
        var versions = await _context.WorkflowVersions.AsNoTracking()
            .Where(version => version.Status == WorkflowVersionStatus.Published && version.WorkflowDefinition.IsActive)
            .OrderBy(version => version.WorkflowDefinition.Name)
            .ThenBy(version => version.WorkflowDefinitionId)
            .Select(version => new
            {
                Template = new PublishedWorkflowDto(version.WorkflowDefinitionId, version.Id,
                    version.WorkflowDefinition.Name, version.WorkflowDefinition.Description, version.VersionNumber),
                version.BpmnXml,
            })
            .ToListAsync();

        return versions.Where(version => _parser.Validate(version.BpmnXml, out _).IsValid)
            .Select(version => version.Template)
            .ToList();
    }

    public async Task<WorkflowDefinitionDto?> GetByIdAsync(Guid definitionId)
    {
        return await _context
            .WorkflowDefinitions.AsNoTracking()
            .Where(w => w.Id == definitionId)
            .Select(w => new WorkflowDefinitionDto(
                w.Id,
                w.Name,
                w.Description,
                w.IsActive,
                w.CreatedBy.FullName,
                w.CreatedAt,
                w.Versions.OrderByDescending(v => v.VersionNumber)
                    .Select(v => new WorkflowVersionSummaryDto(
                        v.Id,
                        v.VersionNumber,
                        v.Status,
                        v.CreatedAt,
                        v.UpdatedAt,
                        v.PublishedAt
                    ))
                    .ToList()
            ))
            .FirstOrDefaultAsync();
    }

    public async Task<WorkflowVersionDto?> GetVersionAsync(Guid versionId)
    {
        return await _context
            .WorkflowVersions.AsNoTracking()
            .Where(v => v.Id == versionId)
            .Select(v => new WorkflowVersionDto(
                v.Id,
                v.WorkflowDefinitionId,
                v.VersionNumber,
                v.BpmnXml,
                v.Status,
                v.Version
            ))
            .FirstOrDefaultAsync();
    }

    public async Task<Guid> SaveDraftAsync(Guid versionId, SaveWorkflowDraftDto dto)
    {
        var version = await GetDraftAsync(versionId);

        if (version.Version != dto.Version)
        {
            throw new DbUpdateConcurrencyException("The workflow has been modified.");
        }

        BpmnValidator.Parse(dto.BpmnXml);
        version.BpmnXml = dto.BpmnXml;
        version.UpdatedAt = DateTime.UtcNow;
        version.Version = Guid.NewGuid();

        await _context.SaveChangesAsync();

        return version.Version;
    }

    public async Task<Guid> CreateVersionAsync(Guid definitionId, Guid userId)
    {
        await ValidateCreatorAsync(userId);

        var definition = await _context
            .WorkflowDefinitions.Include(w => w.Versions)
            .FirstOrDefaultAsync(w => w.Id == definitionId);

        if (definition is null)
        {
            throw new KeyNotFoundException("Workflow not found.");
        }

        if (definition.Versions.Any(v => v.Status == WorkflowVersionStatus.Draft))
        {
            throw new ValidationException("A draft version already exists.");
        }

        var latest = definition.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault();

        if (latest is null)
        {
            throw new ValidationException("No existing version was found.");
        }

        var version = new WorkflowVersion
        {
            WorkflowDefinitionId = definitionId,
            VersionNumber = latest.VersionNumber + 1,
            BpmnXml = latest.BpmnXml,
            Status = WorkflowVersionStatus.Draft,
            CreatedById = userId,
        };

        _context.WorkflowVersions.Add(version);
        await _context.SaveChangesAsync();

        return version.Id;
    }

    public async Task<WorkflowValidationResult> ValidateAsync(Guid versionId)
    {
        var version = await _context
            .WorkflowVersions.AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == versionId);

        if (version is null)
        {
            throw new KeyNotFoundException("Workflow version not found.");
        }

        return await ValidateForPublishingAsync(version.BpmnXml);
    }

    private async Task<WorkflowValidationResult> ValidateForPublishingAsync(string xml)
    {
        var result = _parser.Validate(xml, out var graph);
        if (!result.IsValid)
            return result;

        var errors = new List<WorkflowValidationError>();
        foreach (var tasks in graph!.Nodes.Where(node => node.Assignment is not null).GroupBy(node => node.Assignment!))
        {
            var reason = await GetUnavailableAssignmentReasonAsync(tasks.Key);
            if (reason is not null)
                errors.AddRange(tasks.Select(task => new WorkflowValidationError(
                    $"User task {task.Id} is assigned to {reason}.", task.Id)));
        }

        return new WorkflowValidationResult(errors);
    }

    private async Task<string?> GetUnavailableAssignmentReasonAsync(TaskAssignment assignment)
    {
        if (await _taskAccess.EligibleUsers(assignment).AnyAsync())
            return null;

        if (assignment.DepartmentId is Guid departmentId &&
            !await _context.OrganizationalUnits.AnyAsync(unit => unit.Id == departmentId))
            return "a missing department";

        if (assignment.RoleId is Guid roleId &&
            !await _context.Roles.AnyAsync(role => role.Id == roleId && role.IsActive))
            return "a missing or inactive role";

        return assignment.Type switch
        {
            AssignmentType.User => "a missing or inactive user",
            AssignmentType.Department => "a department with no active manager",
            AssignmentType.Role when assignment.UserId is not null => "a user ineligible for the selected department and role",
            _ => "a departmental role with no eligible employees",
        };
    }

    public async Task<WorkflowValidationResult> PublishAsync(Guid versionId, Guid expectedVersion)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var draft = await GetDraftAsync(versionId);

        if (draft.Version != expectedVersion)
        {
            throw new DbUpdateConcurrencyException("The workflow has been modified.");
        }

        var validation = await ValidateForPublishingAsync(draft.BpmnXml);
        if (!validation.IsValid)
            return validation;

        var published = await _context.WorkflowVersions.FirstOrDefaultAsync(v =>
            v.WorkflowDefinitionId == draft.WorkflowDefinitionId
            && v.Status == WorkflowVersionStatus.Published
        );

        if (published is not null)
        {
            published.Status = WorkflowVersionStatus.Superseded;
            published.Version = Guid.NewGuid();
            await _context.SaveChangesAsync();
        }

        draft.Status = WorkflowVersionStatus.Published;
        draft.PublishedAt = DateTime.UtcNow;
        draft.Version = Guid.NewGuid();

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return validation;
    }

    public async Task SetActiveAsync(Guid definitionId, bool isActive)
    {
        var definition = await _context.WorkflowDefinitions.FirstOrDefaultAsync(w =>
            w.Id == definitionId
        );

        if (definition is null)
        {
            throw new KeyNotFoundException("Workflow not found.");
        }

        definition.IsActive = isActive;
        await _context.SaveChangesAsync();
    }

    private async Task<WorkflowVersion> GetDraftAsync(Guid versionId)
    {
        var version = await _context.WorkflowVersions.FirstOrDefaultAsync(v => v.Id == versionId);

        if (version is null)
        {
            throw new KeyNotFoundException("Workflow version not found.");
        }

        if (version.Status != WorkflowVersionStatus.Draft)
        {
            throw new ValidationException("Only draft versions can be modified.");
        }

        return version;
    }

    private async Task ValidateCreatorAsync(Guid userId)
    {
        var exists = await _context.Users.AnyAsync(u => u.Id == userId && u.IsActive);
        if (!exists)
        {
            throw new UnauthorizedAccessException("Invalid or inactive user.");
        }
    }
}
