using MailingSystem.Models;
using Microsoft.AspNetCore.Mvc;

public class WorkflowController(IConfiguration configuration) : Controller
{
    [HttpGet]
    public IActionResult Designer()
    {
        var catalogs = configuration.GetSection("WorkflowCatalogs").Get<WorkflowCatalogs>()
                       ?? new WorkflowCatalogs();
        return View(catalogs);
    }
}
