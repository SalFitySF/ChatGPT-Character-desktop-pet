using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Windows;

namespace DragonPet;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        using var instance = new Mutex(true, "Local\\DragonPet.Desktop.v1", out bool first);
        if (!first) return;

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.Run(new PetWindow(PetSettings.Load()));
    }
}

internal sealed class PetSettings
{
    private static readonly string DefaultFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DragonPet", "settings.json");
    private string filePath = DefaultFile;

    public double Scale { get; set; } = 1;
    public double MenuOpacity { get; set; } = .96;
    public bool ShowQuota { get; set; } = true;
    public bool ShowReset { get; set; } = true;
    public int FrameRate { get; set; } = 120;
    public bool HeadFollowsCursor { get; set; } = true;
    public int? X { get; set; }
    public int? Y { get; set; }

    public static PetSettings Load(string? path = null)
    {
        string file = path ?? DefaultFile;
        try
        {
            var settings = JsonSerializer.Deserialize<PetSettings>(File.ReadAllText(file)) ?? new();
            settings.filePath = file;
            settings.Scale = Math.Clamp(settings.Scale, .65, 1.65);
            settings.MenuOpacity = Math.Clamp(settings.MenuOpacity, .45, 1);
            if (settings.FrameRate is not (0 or 120)) settings.FrameRate = 120;
            return settings;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new() { filePath = file };
        }
    }

    public bool Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            string temporary = filePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, filePath, true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
