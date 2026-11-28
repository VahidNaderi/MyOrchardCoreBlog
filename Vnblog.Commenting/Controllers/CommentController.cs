using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OrchardCore.ContentManagement;
using OrchardCore.Email;
using OrchardCore.Users.Services;
using OrchardCore.Workflows.Services;

namespace Vnblog.Commenting.Controllers
{
    public class CommentController : Controller
    {
        private readonly IContentManager _contentManager;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IWorkflowManager _workflowManager;
        private readonly IEmailService _smtpService;
        private readonly IUserService _userService;

        public CommentController(
            IContentManager contentManager,
            IHttpContextAccessor httpContextAccessor,
            IWorkflowManager workflowManager,
            IEmailService smtpService,
            IUserService userService)
        {
            _contentManager = contentManager;
            _httpContextAccessor = httpContextAccessor;
            _workflowManager = workflowManager;
            _smtpService = smtpService;
            _userService = userService;
        }
        [IgnoreAntiforgeryToken]
        [HttpPost]
        public async Task<IActionResult> Submit(CommentModel model)
        {
            var comment = await _contentManager.NewAsync("Comment");
            comment.DisplayText = $"Comment by {model.AuthorName}";

            bool autoApprove = false;
            string ip = _httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString();

            // Simple trust rule: approve if user is signed in or known IP address
            if (_httpContextAccessor.HttpContext.User.Identity.IsAuthenticated || Regex.IsMatch(ip ?? "", @"^192\\.168\\."))
            {
                autoApprove = true;
            }

            comment.Alter<CommentPart>(part =>
            {
                part.ContentItem.Content.CommentPart.AuthorName.Text = model.AuthorName;
                part.ContentItem.Content.CommentPart.CommentBody.Text = model.CommentBody;
                part.ContentItem.Content.CommentPart.IsApproved.Value = autoApprove;
                part.ContentItem.Content.CommentPart.RelatedBlogPost.ContentItemIds = new[] { model.RelatedBlogPostId };
            });

            await _contentManager.CreateAsync(comment, VersionOptions.Draft);

            // Trigger a workflow if one is set up for comment submissions
            var httpContext = _httpContextAccessor.HttpContext;
            await _workflowManager.TriggerEventAsync("CommentSubmitted", new { ContentItem = comment });

            // Send email notification (example)
            await _smtpService.SendAsync(new MailMessage()
            {

                //To = "admin@yourdomain.com",
                Subject = "New Comment Submitted",
                Body = $"A new comment was submitted by {model.AuthorName}:\n{model.CommentBody}"
            });

            return RedirectToAction("Index", "Home");
        }
    }
}
