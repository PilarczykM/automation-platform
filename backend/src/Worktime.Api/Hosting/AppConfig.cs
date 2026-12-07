namespace Worktime.Api.Hosting;

public sealed class ConfigurationException(string message) : Exception(message);

public sealed record AppConfig(string Port, string DatabaseUrl, bool TrainingMode)
{
    public const string DefaultPort = "8080";

    public static AppConfig Load(Func<string, string?> getEnvironmentVariable)
    {
        var port = getEnvironmentVariable("PORT");
        if (string.IsNullOrEmpty(port))
        {
            port = DefaultPort;
        }
        var databaseUrl = getEnvironmentVariable("DATABASE_URL");
        if (string.IsNullOrEmpty(databaseUrl))
        {
            throw new ConfigurationException("DATABASE_URL is required");
        }
        var trainingMode = false;
        var rawTrainingMode = getEnvironmentVariable("TRAINING_MODE");
        if (!string.IsNullOrEmpty(rawTrainingMode) && !GoBool.TryParse(rawTrainingMode, out trainingMode))
        {
            throw new ConfigurationException($"TRAINING_MODE: invalid syntax \"{rawTrainingMode}\"");
        }
        return new AppConfig(port, databaseUrl, trainingMode);
    }
}
