using Microsoft.AspNetCore.Mvc;

public class WorkflowController : Controller
{
    [HttpGet]
    public IActionResult Designer()
    {
        return View();
    }
}