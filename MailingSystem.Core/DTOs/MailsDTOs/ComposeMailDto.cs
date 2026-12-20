namespace MailingSystem.Core.DTOs;

public class ComposeMailDto
{
    public Guid? WorkflowVersionId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Subject { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public List<Guid> To { get; set; } = new();

    public List<Guid> Cc { get; set; } = new();
}
