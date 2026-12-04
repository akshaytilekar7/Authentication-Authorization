namespace Demo.Worker;

public sealed class Worker(IHttpClientFactory httpClientFactory, ILogger<Worker> logger) : BackgroundService
{
    public const string DemoApiClientName = "demo-api";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var http = httpClientFactory.CreateClient(DemoApiClientName);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var response = await http.GetAsync("/cases", stoppingToken);
                logger.LogInformation("GET /cases -> {Status}", (int)response.StatusCode);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Call to Demo.Api failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}
