using LinkShrink.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile(
    Path.Combine("Api", "Confidential.json"),
    optional: true,
    reloadOnChange: true);

builder.Services.AddLinkShrinkServices(builder.Configuration);

var app = builder.Build();

app.UseLinkShrinkPipeline();

app.Run();

public partial class Program;
