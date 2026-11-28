using OrchardCore.ContentFields.Fields;
using OrchardCore.ContentManagement;

namespace Vnblog.Commenting
{
    // The Part class
    public class CommentPart : ContentPart
    {
        public TextField AuthorName { get; set; }
        public TextField CommentBody { get; set; }
        public BooleanField IsApproved { get; set; }
        public ContentPickerField RelatedBlogPost { get; set; }
    }
}
