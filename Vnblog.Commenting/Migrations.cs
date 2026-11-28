using OrchardCore.ContentFields.Settings;
using OrchardCore.ContentManagement.Metadata;
using OrchardCore.ContentManagement.Metadata.Settings;
using OrchardCore.Data.Migration;

namespace Vnblog.Commenting
{
    public class Migrations : DataMigration
    {
        private readonly IContentDefinitionManager _contentDefinitionManager;

        public Migrations(IContentDefinitionManager contentDefinitionManager)
        {
            _contentDefinitionManager = contentDefinitionManager;
        }

        public async Task<int> CreateAsync()
        {
            await _contentDefinitionManager
                .AlterPartDefinitionAsync("CommentPart", part => part
                    .WithField("AuthorName", field => field
                        .OfType("TextField")
                        .WithDisplayName("Author Name")
                        .WithSettings(new TextFieldSettings
                        {
                            Required = true
                        }))
                    .WithField("CommentBody", field => field
                        .OfType("TextField")
                        .WithDisplayName("Comment Body")
                        .WithSettings(new TextFieldSettings
                        {
                            Required = true,
                            Hint = "Leave your thoughts here."
                        }))
                    .WithField("IsApproved", field => field
                        .OfType("BooleanField")
                        .WithDisplayName("Is Approved")
                        .WithSettings(new BooleanFieldSettings
                        {
                            DefaultValue = false
                        }))
                    .WithField("RelatedBlogPost", field => field
                        .OfType("ContentPickerField")
                        .WithDisplayName("Related Blog Post")
                        .WithSettings(new ContentPickerFieldSettings
                        {
                            Multiple = false,
                            DisplayedContentTypes = new[] { "BlogPost" }
                        })));

            await _contentDefinitionManager
                .AlterTypeDefinitionAsync("Comment", type => type
                    .Creatable()
                    .Listable()
                    .WithDisplayName("Comment")
                    .WithPart("TitlePart")
                    .WithPart("CommentPart")
                    .WithPart("CommonPart"));

            return 1;
        }
    }
}
