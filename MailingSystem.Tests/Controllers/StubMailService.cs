using MailingSystem.Core.DTOs;
using MailingSystem.Core.Enums;
using MailingSystem.Core.Interfaces;

namespace MailingSystem.Tests.Controllers;

internal sealed class StubMailService : IMailService
{
    public PagedResult<MailListItemDto> PageResult { get; init; } = new([], 0, 1, 15);
    public MailDetailsDto? MailResult { get; init; }
    public MailboxQueryDto? RequestedMailbox { get; private set; }
    public Guid? RequestedId { get; private set; }
    public Guid? RequestedUserId { get; private set; }

    public Task<PagedResult<MailListItemDto>> GetMailboxAsync(Guid userId, MailboxQueryDto query)
    {
        RequestedUserId = userId;
        RequestedMailbox = query;
        return Task.FromResult(PageResult);
    }

    public Task<MailDetailsDto?> GetByIdAsync(Guid mailId, Guid userId)
    {
        RequestedUserId = userId;
        RequestedId = mailId;
        return Task.FromResult(MailResult);
    }

    public Task<Guid> CreateDraftAsync(Guid senderId, ComposeMailDto dto) => throw new NotSupportedException();
    public Task UpdateDraftAsync(Guid mailId, Guid senderId, ComposeMailDto dto) => throw new NotSupportedException();
    public Task<Guid> SendAsync(Guid senderId, ComposeMailDto dto) => throw new NotSupportedException();
    public Task SendDraftAsync(Guid mailId, Guid senderId, ComposeMailDto dto) => throw new NotSupportedException();
    public Task DeleteDraftAsync(Guid mailId, Guid senderId) => throw new NotSupportedException();
    public Task SetReadStatusAsync(Guid mailId, Guid userId, bool isRead) => throw new NotSupportedException();
    public Task ArchiveAsync(Guid mailId, Guid userId, MailboxSide side) => throw new NotSupportedException();
    public Task RestoreAsync(Guid mailId, Guid userId, MailboxSide side) => throw new NotSupportedException();
    public Task<int> GetUnreadCountAsync(Guid userId) => throw new NotSupportedException();
}

internal sealed class StubCurrentUser : ICurrentUser
{
    public Guid UserId { get; } = Guid.NewGuid();
}

internal sealed class StubUserDirectory(UserDto? user = null) : IUserService
{
    public Task<bool> IsActiveAsync(Guid id) => Task.FromResult(user?.Id == id);
    public Task<UserDto?> GetByIdAsync(Guid id) => Task.FromResult(user?.Id == id ? user : null);
    public Task<UserDto?> GetActiveByIdAsync(Guid id, Guid? departmentId = null, Guid? roleId = null) => throw new NotSupportedException();
    public Task<IReadOnlyList<UserDto>> SearchAsync(
        string? searchTerm, Guid? departmentId = null, Guid? roleId = null) => throw new NotSupportedException();
    public Task<IReadOnlyList<UserDto>> GetByOrganizationalUnitAsync(Guid unitId) => throw new NotSupportedException();
}
