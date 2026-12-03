namespace GameBackend.Api.Data;

public class MongoOptions
{
    public string ConnectionString { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = string.Empty;
}

public class JwtOptions
{
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public int ExpireMinutes { get; set; } = 60;
}

public class ProgressionOptions
{
    public int XpPerLevel { get; set; } = 1000;
}

public class BattlePassOptions
{
    public int TotalTiers { get; set; } = 50;
    public int CurrentSeason { get; set; } = 1;
}

public class MatchmakingOptions
{
    public int DefaultPlayersPerMatch { get; set; } = 4;
    public string[] Maps { get; set; } = new[] { "Outer Edge", "Scorched Plains" };
}

public class DedicatedServerOptions
{
    public string ApiKey { get; set; } = string.Empty;
}

public class CorsOptions
{
    public string[] AllowedOrigins { get; set; } = Array.Empty<string>();
}

public class AdminOptions
{
    public string ApiKey { get; set; } = string.Empty;
}

public class GameServerOptions
{
    public string ExecutablePath { get; set; } = string.Empty;
    public string WorkingDirectory { get; set; } = string.Empty;
}

public class UnityMatchmakingOptions
{
    public string BaseUrl { get; set; } = "https://matchmaker.services.api.unity.com";
    public string ProjectId { get; set; } = string.Empty;
}

public class UnityAuthOptions
{
    public string KeyId { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public string ProjectId { get; set; } = string.Empty;
    public string EnvironmentId { get; set; } = "production";
    public string TokenExchangeUrl { get; set; } = "https://services.api.unity.com/auth/v2/token-exchange";
}
