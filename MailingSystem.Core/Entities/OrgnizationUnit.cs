namespace MailingSystem.Core.Entities;

public class OrganizationalUnit
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public Guid? ParentId { get; set; }

    public OrganizationalUnit? Parent { get; set; }

    public ICollection<OrganizationalUnit> Children { get; set; } = new List<OrganizationalUnit>();

    public ICollection<User> Users { get; set; } = new List<User>();
}
