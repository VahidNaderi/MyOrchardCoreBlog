using System.ComponentModel.DataAnnotations;

namespace Vnblog.Commenting
{
    public class CommentModel
    {
        [Required]
        [StringLength(100)]
        public string AuthorName { get; set; } = string.Empty;
        [Required]
        [StringLength(3000)]
        public string CommentBody { get; set; } = string.Empty;
        [Required]
        public string RelatedBlogPostId { get; set; } = string.Empty;
    }
}
