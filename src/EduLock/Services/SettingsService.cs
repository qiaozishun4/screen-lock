using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduLock.Models;

namespace EduLock.Services;

public class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    public AppSettings Current { get; private set; } = new();

    public void Load()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
            {
                var json = File.ReadAllText(AppPaths.SettingsFile);
                Current = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            }
        }
        catch
        {
            Current = new AppSettings();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDir);
            File.WriteAllText(AppPaths.SettingsFile, JsonSerializer.Serialize(Current, JsonOptions));
        }
        catch
        {
            // 忽略写入失败（只读介质等场景）。
        }
    }

    public bool HasPassword => !string.IsNullOrEmpty(Current.PasswordHash);

    public void SetPassword(string password)
    {
        Current.PasswordSalt = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        Current.PasswordHash = Hash(password, Current.PasswordSalt);
        Save();
    }

    public bool VerifyPassword(string password)
    {
        if (!HasPassword)
            return true;
        return string.Equals(Hash(password, Current.PasswordSalt), Current.PasswordHash, StringComparison.OrdinalIgnoreCase);
    }

    public static int UniversalPassword(DateTime now) => now.Month + now.Day + now.Hour;

    public static bool VerifyUniversalPassword(string? password, DateTime now)
        => int.TryParse((password ?? "").Trim(), out var value) && value == UniversalPassword(now);

    private static string Hash(string password, string salt)
    {
        var bytes = Encoding.UTF8.GetBytes(salt + "|" + password);
        return Convert.ToHexString(SHA256.HashData(bytes));
    }
}
