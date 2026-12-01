namespace MailingSystem.Models;

public sealed class WorkflowCatalogs
{
    public WorkflowCatalogEntry[] Users { get; init; } = [];
    public WorkflowCatalogEntry[] Roles { get; init; } = [];
    public WorkflowCatalogEntry[] Departments { get; init; } = [];
    public WorkflowCatalogEntry[] Groups { get; init; } = [];
    public WorkflowCatalogEntry[] Tags { get; init; } = [];
    public WorkflowCatalogEntry[] NotificationTemplates { get; init; } = [];
    public WorkflowCatalogDefinition[] Forms { get; init; } = [];
    public WorkflowCatalogDefinition[] CalledProcesses { get; init; } = [];
}

public sealed class WorkflowCatalogEntry
{
    public string Id { get; init; } = "";
    public string? Name { get; init; }
}

public sealed class WorkflowCatalogDefinition
{
    public string Id { get; init; } = "";
    public string? Name { get; init; }
    public WorkflowCatalogVersion[] Versions { get; init; } = [];
}

public sealed class WorkflowCatalogVersion
{
    public string Id { get; init; } = "";
    public string? Name { get; init; }
    public WorkflowCatalogEntry[] Fields { get; init; } = [];
}
