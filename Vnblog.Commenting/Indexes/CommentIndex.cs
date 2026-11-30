using YesSql.Indexes;

namespace Vnblog.Commenting.Indexes;

public sealed class CommentIndex : MapIndex
{
    public string BlogPostId { get; set; } = string.Empty;

    public bool IsApproved { get; set; }

    public bool Published { get; set; }

    public DateTime? CreatedUtc { get; set; }
}
