using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Localization;
using OrchardCore.Admin;
using OrchardCore.ContentManagement;
using OrchardCore.ContentManagement.Records;
using OrchardCore.DisplayManagement.Notify;
using YesSql;

namespace Vnblog.Commenting.Controllers;

[Admin]
[Authorize]
public class AdminCommentController : Controller
{
    private readonly IContentManager _contentManager;
    internal readonly IHtmlLocalizer H;

    private readonly INotifier _notifier;
    private readonly ISession _session;
    private const int MaxItemsInNode = 100;

    public AdminCommentController(IContentManager contentManager, IHtmlLocalizer<AdminCommentController> htmlLocalizer, INotifier notifier, ISession session)
    {
        _contentManager = contentManager;
        H = htmlLocalizer;
        _notifier = notifier;
        _session = session;
    }

    public async Task<IActionResult> Index()
    {
        var comments = (await _session.Query<ContentItem, ContentItemIndex>()
            .With<ContentItemIndex>(x => x.Latest && x.ContentType == "Comment")
            .Take(MaxItemsInNode)
            .ListAsync())
            .OrderBy(x => x.DisplayText)
            .ToList();
        return View(comments);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(string id)
    {
        var comment = await _contentManager.GetAsync(id, VersionOptions.Latest);
        if (comment is null || comment.ContentType != "Comment")
        {
            return NotFound();
        }

        comment.Alter<CommentPart>(part =>
        {
            part.ContentItem.Content.CommentPart.IsApproved.Value = true;
        });

        await _contentManager.PublishAsync(comment);
        await _notifier.SuccessAsync(H["Comment approved."]);
        return RedirectToAction("Index");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        var comment = await _contentManager.GetAsync(id, VersionOptions.Latest);
        if (comment is null || comment.ContentType != "Comment")
        {
            return NotFound();
        }

        await _contentManager.RemoveAsync(comment);
        await _notifier.SuccessAsync(H["Comment deleted."]);
        return RedirectToAction("Index");
    }
}
