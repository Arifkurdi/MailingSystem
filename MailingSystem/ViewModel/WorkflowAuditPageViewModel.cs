using MailingSystem.Core.DTOs;

namespace MailingSystem.ViewModel;

public record WorkflowAuditPageViewModel(Guid DefinitionId, string Name, PagedResult<WorkflowRequestDto> Requests);
