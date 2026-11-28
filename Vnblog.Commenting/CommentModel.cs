namespace Vnblog.Commenting
{
    public class CommentModel
    {
        public string AuthorName { get; set; }
        public string CommentBody { get; set; }
        public string RelatedBlogPostId { get; set; }
    }
}
