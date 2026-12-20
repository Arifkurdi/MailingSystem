namespace MailingSystem.Core.Entities;

public class Role
{
    private string _code = string.Empty;

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public string Code
    {
        get => _code;
        set => _code = value.Trim().ToUpperInvariant();
    }

    public bool IsActive { get; set; } = true;

    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
}
