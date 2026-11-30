using OrchardCore.ContentFields.Settings;
using OrchardCore.ContentManagement.Metadata;
using OrchardCore.ContentManagement.Metadata.Settings;
using OrchardCore.Data.Migration;
using Vnblog.Commenting.Indexes;
using YesSql.Sql;

namespace Vnblog.Commenting;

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

    public async Task<int> UpdateFrom1Async()
    {
        await _contentDefinitionManager
            .AlterPartDefinitionAsync(nameof(CommentsPart), part => part
                .Attachable()
                .WithDescription(
                    "Displays approved comments and a comment submission form."));

        await _contentDefinitionManager
            .AlterTypeDefinitionAsync("BlogPost", type => type
                .WithPart(nameof(CommentsPart)));

        await SchemaBuilder.CreateMapIndexTableAsync<CommentIndex>(
            table => table
                .Column<string>(
                    nameof(CommentIndex.BlogPostId),
                    column => column.WithLength(26))
                .Column<bool>(nameof(CommentIndex.IsApproved))
                .Column<bool>(nameof(CommentIndex.Published))
                .Column<DateTime>(nameof(CommentIndex.CreatedUtc))
        );

        await SchemaBuilder.AlterIndexTableAsync<CommentIndex>(
            table => table.CreateIndex(
                "IDX_CommentIndex_BlogPost",
                nameof(CommentIndex.BlogPostId),
                nameof(CommentIndex.Published),
                nameof(CommentIndex.IsApproved))
        );

        return 2;
    }

}
