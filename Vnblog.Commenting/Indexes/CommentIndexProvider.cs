using OrchardCore.ContentManagement;
using YesSql.Indexes;

namespace Vnblog.Commenting.Indexes;

public sealed class CommentIndexProvider
    : IndexProvider<ContentItem>
{
    public override void Describe(
        DescribeContext<ContentItem> context)
    {
        context.For<CommentIndex>()
            .When(item => item.ContentType == "Comment")
            .Map(item =>
            {
                var part = item.GetOrCreate<CommentPart>();

                var blogPostId = part?.RelatedBlogPost?
                    .ContentItemIds?
                    .FirstOrDefault();

                if (string.IsNullOrWhiteSpace(blogPostId))
                {
                    return null;
                }

                return new CommentIndex
                {
                    BlogPostId = blogPostId,
                    IsApproved = part?.IsApproved?.Value == true,
                    Published = item.Published,
                    CreatedUtc = item.CreatedUtc
                };
            });
    }
}