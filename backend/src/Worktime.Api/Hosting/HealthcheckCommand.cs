namespace Worktime.Api.Hosting;

public static class HealthcheckCommand
{
    public const string Name = "healthcheck";

    public static async Task<int> Run()
    {
        var port = Environment.GetEnvironmentVariable("PORT");
        if (string.IsNullOrEmpty(port))
        {
            port = AppConfig.DefaultPort;
        }
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        try
        {
            using var response = await client.GetAsync($"http://127.0.0.1:{port}/healthz");
            return response.IsSuccessStatusCode && (int)response.StatusCode == 200 ? 0 : 1;
        }
        catch (Exception)
        {
            return 1;
        }
    }
}
