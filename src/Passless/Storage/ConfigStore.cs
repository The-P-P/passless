using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Passless;

/// <summary>
/// Persistência da configuração em %AppData%\Passless\config.json.
/// </summary>
public sealed class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly string _configPath;
    private readonly object _sync = new();

    public ConfigStore()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Passless");
        Directory.CreateDirectory(dir);
        _configPath = Path.Combine(dir, "config.json");
    }

    public string ConfigPath => _configPath;

    public AppConfig Load()
    {
        lock (_sync)
        {
            if (!File.Exists(_configPath))
                return new AppConfig();

            try
            {
                var json = File.ReadAllText(_configPath);
                return JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
            }
            catch
            {
                return new AppConfig();
            }
        }
    }

    public void Save(AppConfig config)
    {
        lock (_sync)
        {
            // Normaliza nomes de executáveis (lowercase + .exe quando fizer sentido).
            config.BlockedExecutables = config.BlockedExecutables
                .Select(NormalizeExecutableName)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var json = JsonSerializer.Serialize(config, JsonOptions);
            File.WriteAllText(_configPath, json);
        }
    }

    public bool VerifyPin(string pin)
    {
        var config = Load();
        if (!config.HasPinConfigured)
            return false;

        var salt = Convert.FromBase64String(config.PinSaltBase64!);
        var hash = Convert.FromBase64String(config.PinHashBase64!);
        return PinHasher.VerifyPin(pin, salt, hash, config.PinIterations);
    }

    public void SetPin(string pin)
    {
        var (salt, hash, iterations) = PinHasher.HashPin(pin);
        var config = Load();
        config.PinSaltBase64 = Convert.ToBase64String(salt);
        config.PinHashBase64 = Convert.ToBase64String(hash);
        config.PinIterations = iterations;
        Save(config);
    }

    public static string NormalizeExecutableName(string name)
    {
        name = name.Trim();
        if (string.IsNullOrEmpty(name))
            return string.Empty;

        // Aceita caminho completo; extrai só o nome do arquivo.
        try
        {
            name = Path.GetFileName(name);
        }
        catch
        {
            // Mantém o valor informado.
        }

        name = name.ToLowerInvariant();
        if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name += ".exe";

        return name;
    }
}
