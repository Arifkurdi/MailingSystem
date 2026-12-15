using MailingSystem.Core.Interfaces;
using MailingSystem.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;

namespace MailingSystem.ViewComponents;

public sealed class SidebarViewComponent(SidebarQuery sidebar, IWebHostEnvironment environment) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = HttpContext.RequestServices.GetService<ICurrentUser>()?.UserId;
        var state = await sidebar.GetAsync(userId, environment.IsDevelopment());
        return View("~/Views/Shared/Sidebar/_Sidebar.cshtml", state);
    }
}
