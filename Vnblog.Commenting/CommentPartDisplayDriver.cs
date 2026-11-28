using OrchardCore.ContentManagement;
using OrchardCore.ContentManagement.Display.ContentDisplay;
using OrchardCore.ContentManagement.Display.Models;
using OrchardCore.DisplayManagement.Views;

namespace Vnblog.Commenting
{
    // A basic DisplayDriver (for the admin UI)
    public class CommentPartDisplayDriver : ContentPartDisplayDriver<CommentPart>
    {
        public override IDisplayResult Display(CommentPart part, BuildPartDisplayContext context)
        {
            return Initialize<ContentPart>("CommentPart", m => { }).Location("Detail");
        }
    }
}
