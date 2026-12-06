using LinkShrink.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddLinkShrinkServices(builder.Configuration);

var app = builder.Build();

app.UseLinkShrinkPipeline();

app.Run();

public partial class Program;
