
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrchardCore.ContentFields.Fields;
using OrchardCore.ContentManagement;
using OrchardCore.ContentManagement.Metadata;
using Vnblog.Commenting.Filters;

namespace Vnblog.Commenting.Controllers;

public class CommentController : Controller
{
    private readonly IContentManager _contentManager;
    private readonly IContentDefinitionManager _definitionManager;

    public CommentController(
        IContentManager contentManager,
        IContentDefinitionManager definitionManager)
    {
        _contentManager = contentManager;
        _definitionManager = definitionManager;
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [ServiceFilter(typeof(CommentRateLimitFilter))]
    public async Task<IActionResult> Submit(CommentModel model)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var blogPost = await _contentManager.GetAsync(
            model.RelatedBlogPostId,
            VersionOptions.Published);

        if (blogPost is null ||
            blogPost.ContentType != "BlogPost")
        {
            return BadRequest("Invalid blog post.");
        }

        var definition = await _definitionManager
            .GetTypeDefinitionAsync(blogPost.ContentType);

        if (definition is null ||
            !definition.Parts.Any(part =>
                part.PartDefinition.Name == nameof(CommentsPart)))
        {
            return BadRequest(
                "Comments are disabled for this content.");
        }

        var comment = await _contentManager.NewAsync("Comment");

        comment.DisplayText = $"Comment by {model.AuthorName}";

        comment.Alter<CommentPart>(part =>
        {
            part.AuthorName = new TextField
            {
                Text = model.AuthorName.Trim()
            };

            part.CommentBody = new TextField
            {
                Text = model.CommentBody.Trim()
            };

            part.IsApproved = new BooleanField
            {
                Value = false
            };

            part.RelatedBlogPost = new ContentPickerField
            {
                ContentItemIds = [blogPost.ContentItemId]
            };
        });

        await _contentManager.CreateAsync(
            comment,
            VersionOptions.Draft);

        TempData["CommentSubmitted"] = true;

        return RedirectToAction(
            actionName: "Display",
            controllerName: "Item",
            routeValues: new
            {
                area = "OrchardCore.Contents",
                contentItemId = blogPost.ContentItemId
            },
            fragment: "comments");
    }
}
