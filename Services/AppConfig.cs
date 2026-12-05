namespace StackLyra_ERP_WinUI.Services;

/// <summary>
/// Central application configuration.
/// Change <see cref="ApiBaseUrl"/> here if you need to point the Windows client
/// at a different environment (e.g. local dev http://localhost:3000 or staging).
/// </summary>
public static class AppConfig
{
    public const string ApiBaseUrl = "https://app.stacklyra.com";
    public const string AppVersion = "0.9.1";
    public const string ReleaseStage = "Release Candidate";
}
