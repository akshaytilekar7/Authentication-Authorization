using Demo.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<ServiceAuthOptions>(builder.Configuration.GetSection(ServiceAuthOptions.SectionName));

// Token endpoint client: plain, no handler (otherwise the handler would call itself).
builder.Services.AddHttpClient(ServiceTokenProvider.HttpClientName);
builder.Services.AddSingleton<ServiceTokenProvider>();

// Demo.Api client: every request gets the Bearer token via the handler.
builder.Services.AddTransient<BearerTokenHandler>();
builder.Services.AddHttpClient(Worker.DemoApiClientName, client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["DemoApi:BaseUrl"]!);
    })
    .AddHttpMessageHandler<BearerTokenHandler>();

builder.Services.AddHostedService<Worker>();

builder.Build().Run();
