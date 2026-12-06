namespace LinkShrink.Api.Extensions;

public static class WebApplicationExtensions
{
    public static WebApplication UseLinkShrinkPipeline(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseExceptionHandler();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.MapControllers();
        app.MapHealthChecks("/health/live");

        return app;
    }
}
