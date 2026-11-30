
using OrchardCore.ContentManagement;
using OrchardCore.ContentManagement.Display.ContentDisplay;
using OrchardCore.ContentManagement.Display.Models;
using OrchardCore.DisplayManagement.Views;
using Vnblog.Commenting.Indexes;
using Vnblog.Commenting.ViewModels;
using YesSql;

namespace Vnblog.Commenting;

public sealed class CommentsPartDisplayDriver
    : ContentPartDisplayDriver<CommentsPart>
{
    private readonly ISession _session;

    public CommentsPartDisplayDriver(ISession session)
    {
        _session = session;
    }

    public override IDisplayResult Display(
        CommentsPart part,
        BuildPartDisplayContext context)
    {
        return Initialize<CommentsPartViewModel>(
            "CommentsPart",
            async model =>
            {
                var blogPostId = part.ContentItem.ContentItemId;

                var comments = await _session
                    .Query<ContentItem, CommentIndex>(index =>
                        index.BlogPostId == blogPostId &&
                        index.IsApproved &&
                        index.Published)
                    .OrderByDescending(index => index.CreatedUtc)
                    .Take(100)
                    .ListAsync();

                model.BlogPostId = blogPostId;

                model.Comments = comments
                    .Select(item =>
                    {
                        var comment = item.GetOrCreate<CommentPart>();

                        return new CommentDisplayViewModel
                        {
                            AuthorName =
                                comment?.AuthorName?.Text ?? "",

                            CommentBody =
                                comment?.CommentBody?.Text ?? "",

                            CreatedUtc = item.CreatedUtc
                        };
                    })
                    .ToList();
            })
            .Location("Detail", "Content:100");
    }
}
