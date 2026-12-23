using System.ComponentModel.DataAnnotations;
using MailingSystem.Core.DTOs;
using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Workflows.Models;
using MailingSystem.Infrastructure.Workflows.Parsing;
using MailingSystem.Infrastructure.Workflows.Validation;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Services;

public class WorkflowService(IWorkflowRepository repository, BpmnParser parser) : IWorkflowService
{
    public async Task<Guid> CreateAsync(Guid userId, CreateWorkflowDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name) || dto.Name.Trim().Length > 200)
            throw new ValidationException("Invalid workflow name.");
        if (dto.Description?.Length > 1000)
            throw new ValidationException("Description is too long.");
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
        repository.Add(definition);
        await repository.SaveChangesAsync();
        return definition.Id;
    }

    public Task<IReadOnlyList<WorkflowDefinitionDto>> GetAllAsync() => repository.GetAllAsync();

    public async Task<IReadOnlyList<PublishedWorkflowDto>> GetPublishedAsync()
    {
        var versions = await repository.GetPublishedAsync();
        return versions
            .Where(v => parser.Validate(v.BpmnXml, out _).IsValid)
            .Select(v => v.Template)
            .ToList();
    }

    public Task<WorkflowDefinitionDto?> GetByIdAsync(Guid definitionId) =>
        repository.GetByIdAsync(definitionId);

    public Task<WorkflowVersionDto?> GetVersionAsync(Guid versionId) =>
        repository.GetVersionAsync(versionId);

    public async Task<Guid> SaveDraftAsync(Guid versionId, SaveWorkflowDraftDto dto)
    {
        var version = await GetDraftAsync(versionId);
        if (version.Version != dto.Version)
            throw new DbUpdateConcurrencyException("The workflow has been modified.");
        BpmnValidator.Parse(dto.BpmnXml);
        version.BpmnXml = dto.BpmnXml;
        version.UpdatedAt = DateTime.UtcNow;
        version.Version = Guid.NewGuid();
        await repository.SaveChangesAsync();
        return version.Version;
    }

    public async Task<Guid> CreateVersionAsync(Guid definitionId, Guid userId)
    {
        await ValidateCreatorAsync(userId);
        var definition = await repository.GetDefinitionWithVersionsAsync(definitionId)
            ?? throw new KeyNotFoundException("Workflow not found.");
        if (definition.Versions.Any(v => v.Status == WorkflowVersionStatus.Draft))
            throw new ValidationException("A draft version already exists.");
        var latest = definition.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault()
            ?? throw new ValidationException("No existing version was found.");
        var version = new WorkflowVersion
        {
            WorkflowDefinitionId = definitionId,
            VersionNumber = latest.VersionNumber + 1,
            BpmnXml = latest.BpmnXml,
            Status = WorkflowVersionStatus.Draft,
            CreatedById = userId,
        };
        repository.AddVersion(version);
        await repository.SaveChangesAsync();
        return version.Id;
    }

    public async Task<WorkflowValidationResult> ValidateAsync(Guid versionId)
    {
        var version = await repository.GetVersionForValidationAsync(versionId)
            ?? throw new KeyNotFoundException("Workflow version not found.");
        return await ValidateForPublishingAsync(version.BpmnXml);
    }

    private async Task<WorkflowValidationResult> ValidateForPublishingAsync(string xml)
    {
        var result = parser.Validate(xml, out var graph);
        if (!result.IsValid)
            return result;
        var errors = new List<WorkflowValidationError>();
        foreach (
            var group in graph!
                .Nodes.Where(node => node.Assignment is not null)
                .GroupBy(node => node.Assignment!)
        )
        {
            var reason = await GetUnavailableAssignmentReasonAsync(group.Key);
            if (reason is not null)
                errors.AddRange(
                    group.Select(node => new WorkflowValidationError(
                        $"User task {node.Id} is assigned to {reason}.",
                        node.Id
                    ))
                );
        }
        return new WorkflowValidationResult(errors);
    }

    private async Task<string?> GetUnavailableAssignmentReasonAsync(TaskAssignment assignment)
    {
        if (
            await repository.HasEligibleAssigneeAsync(
                assignment.Type,
                assignment.UserId,
                assignment.DepartmentId,
                assignment.RoleId
            )
        )
            return null;
        if (
            assignment.DepartmentId is Guid departmentId
            && !await repository.DepartmentExistsAsync(departmentId)
        )
            return "a missing department";
        if (assignment.RoleId is Guid roleId && !await repository.ActiveRoleExistsAsync(roleId))
            return "a missing or inactive role";
        return assignment.Type switch
        {
            AssignmentType.User => "a missing or inactive user",
            AssignmentType.Department => "a department with no active manager",
            AssignmentType.Role when assignment.UserId is not null =>
                "a user ineligible for the selected department and role",
            _ => "a departmental role with no eligible employees",
        };
    }

    public async Task<WorkflowValidationResult> PublishAsync(Guid versionId, Guid expectedVersion)
    {
        using var transaction = await repository.BeginTransactionAsync();
        var draft = await GetDraftAsync(versionId);
        if (draft.Version != expectedVersion)
            throw new DbUpdateConcurrencyException("The workflow has been modified.");
        var validation = await ValidateForPublishingAsync(draft.BpmnXml);
        if (!validation.IsValid)
            return validation;
        var published = await repository.GetPublishedVersionAsync(draft.WorkflowDefinitionId);
        if (published is not null)
        {
            published.Status = WorkflowVersionStatus.Superseded;
            published.Version = Guid.NewGuid();
            await repository.SaveChangesAsync();
        }
        draft.Status = WorkflowVersionStatus.Published;
        draft.PublishedAt = DateTime.UtcNow;
        draft.Version = Guid.NewGuid();
        await repository.SaveChangesAsync();
        await repository.CommitAsync(transaction);
        return validation;
    }

    public async Task SetActiveAsync(Guid definitionId, bool isActive)
    {
        var definition = await repository.GetDefinitionAsync(definitionId)
            ?? throw new KeyNotFoundException("Workflow not found.");
        definition.IsActive = isActive;
        await repository.SaveChangesAsync();
    }

    private async Task<WorkflowVersion> GetDraftAsync(Guid versionId)
    {
        var version = await repository.GetDraftAsync(versionId)
            ?? throw new KeyNotFoundException("Workflow version not found.");
        if (version.Status != WorkflowVersionStatus.Draft)
            throw new ValidationException("Only draft versions can be modified.");
        return version;
    }

    private async Task ValidateCreatorAsync(Guid userId)
    {
        if (!await repository.IsActiveUserAsync(userId))
            throw new UnauthorizedAccessException("Invalid or inactive user.");
    }
}
