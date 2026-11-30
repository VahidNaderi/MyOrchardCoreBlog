namespace Vnblog.Commenting.ViewModels;

public class CommentsPartViewModel
{
    public string BlogPostId { get; set; } = string.Empty;

    public IReadOnlyList<CommentDisplayViewModel> Comments
    { get; set; } = [];
}

public sealed class CommentDisplayViewModel
{
    public string AuthorName { get; set; } = string.Empty;

    public string CommentBody { get; set; } = string.Empty;

    public DateTime? CreatedUtc { get; set; }
}