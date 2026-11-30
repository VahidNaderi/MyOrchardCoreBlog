using OrchardCore.ContentFields.Fields;
using OrchardCore.ContentManagement;

namespace Vnblog.Commenting
{
    // The Part class
    public class CommentPart : ContentPart
    {
        public TextField AuthorName { get; set; } = new();
        public TextField CommentBody { get; set; } = new();
        public BooleanField IsApproved { get; set; } = new();
        public ContentPickerField RelatedBlogPost { get; set; } = new();
    }
}
