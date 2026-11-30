using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using OrchardCore.ContentManagement;
using OrchardCore.ContentManagement.Display.ContentDisplay;
using OrchardCore.Data;
using OrchardCore.Data.Migration;
using OrchardCore.Modules;
using Vnblog.Commenting.Controllers;
using Vnblog.Commenting.Filters;
using Vnblog.Commenting.Indexes;
using Vnblog.Commenting.Services;

namespace Vnblog.Commenting;

public sealed class Startup : StartupBase
{
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddContentPart<CommentPart>()
            .UseDisplayDriver<CommentPartDisplayDriver>();

        services.AddContentPart<CommentsPart>()
            .UseDisplayDriver<CommentsPartDisplayDriver>();

        services.AddIndexProvider<CommentIndexProvider>();

        services.AddScoped<IDataMigration, Migrations>();
        services.AddScoped<CommentController>();
        services.AddScoped<AdminCommentController>();

        // Comment submission rate limiting
        services.AddSingleton<CommentRateLimiter>();
        services.AddScoped<CommentRateLimitFilter>();
    }

    public override void Configure(IApplicationBuilder builder, IEndpointRouteBuilder routes, IServiceProvider serviceProvider)
    {
        routes.MapAreaControllerRoute(
            name: "Home",
            areaName: "Vnblog.Commenting",
            pattern: "Home/Index",
            defaults: new { controller = "Home", action = "Index" }
        );
        routes.MapAreaControllerRoute(
    name: "Vnblog.Commenting.Submit",
    areaName: "Vnblog.Commenting",
    pattern: "comments/submit",
    defaults: new
    {
        controller = "Comment",
        action = "Submit"
    });
    }
}

