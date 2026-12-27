using System.Text.RegularExpressions;

namespace TARA.Common.Links;

public sealed record LinkUserAgentInfo(bool IsBot, string DeviceType, string Browser, string OperatingSystem);

/// <summary>Deterministic, privacy-preserving User-Agent classification (no fingerprinting).</summary>
public static partial class LinkUserAgentClassifier
{
    public static LinkUserAgentInfo Classify(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
            return new LinkUserAgentInfo(false, "Unknown", "Unknown", "Unknown");

        var ua = userAgent.Trim();
        var isBot = BotRegex().IsMatch(ua);

        var device = isBot
            ? "Bot"
            : TabletRegex().IsMatch(ua)
                ? "Tablet"
                : MobileRegex().IsMatch(ua)
                    ? "Mobile"
                    : DesktopRegex().IsMatch(ua)
                        ? "Desktop"
                        : "Unknown";

        var browser = EdgeRegex().IsMatch(ua)
            ? "Edge"
            : OperaRegex().IsMatch(ua)
                ? "Opera"
                : FirefoxRegex().IsMatch(ua)
                    ? "Firefox"
                    : ChromeRegex().IsMatch(ua)
                        ? "Chrome"
                        : SafariRegex().IsMatch(ua)
                            ? "Safari"
                            : isBot
                                ? "Bot"
                                : "Other";

        var os = WindowsRegex().IsMatch(ua)
            ? "Windows"
            : IosRegex().IsMatch(ua)
                ? "iOS"
                : MacOsRegex().IsMatch(ua)
                    ? "macOS"
                    : AndroidRegex().IsMatch(ua)
                        ? "Android"
                        : LinuxRegex().IsMatch(ua)
                            ? "Linux"
                            : isBot
                                ? "Bot"
                                : "Other";

        return new LinkUserAgentInfo(isBot, device, browser, os);
    }

    [GeneratedRegex(@"(?i)\b(bot|crawler|spider|slurp|preview|facebookexternalhit|slackbot|twitterbot|whatsapp|telegrambot|discordbot|linkpreview|curl|wget|python-requests|go-http-client|headlesschrome|phantomjs|ahrefs|semrush|bingpreview|applebot|googlebot)\b|bot/|crawler/", RegexOptions.CultureInvariant)]
    private static partial Regex BotRegex();

    [GeneratedRegex(@"(?i)(ipad|tablet|playbook|silk|kindle|android(?!.*mobile))", RegexOptions.CultureInvariant)]
    private static partial Regex TabletRegex();

    [GeneratedRegex(@"(?i)(mobi|iphone|ipod|android.*mobile|windows phone|blackberry)", RegexOptions.CultureInvariant)]
    private static partial Regex MobileRegex();

    [GeneratedRegex(@"(?i)(windows nt|macintosh|linux|x11|cros)", RegexOptions.CultureInvariant)]
    private static partial Regex DesktopRegex();

    [GeneratedRegex(@"(?i)edg/|edge/", RegexOptions.CultureInvariant)]
    private static partial Regex EdgeRegex();

    [GeneratedRegex(@"(?i)opr/|opera", RegexOptions.CultureInvariant)]
    private static partial Regex OperaRegex();

    [GeneratedRegex(@"(?i)firefox/|fxios/", RegexOptions.CultureInvariant)]
    private static partial Regex FirefoxRegex();

    [GeneratedRegex(@"(?i)chrome/|crios/", RegexOptions.CultureInvariant)]
    private static partial Regex ChromeRegex();

    [GeneratedRegex(@"(?i)safari/", RegexOptions.CultureInvariant)]
    private static partial Regex SafariRegex();

    [GeneratedRegex(@"(?i)windows", RegexOptions.CultureInvariant)]
    private static partial Regex WindowsRegex();

    [GeneratedRegex(@"(?i)(iphone|ipad|ipod)", RegexOptions.CultureInvariant)]
    private static partial Regex IosRegex();

    [GeneratedRegex(@"(?i)macintosh|mac os x", RegexOptions.CultureInvariant)]
    private static partial Regex MacOsRegex();

    [GeneratedRegex(@"(?i)android", RegexOptions.CultureInvariant)]
    private static partial Regex AndroidRegex();

    [GeneratedRegex(@"(?i)linux|x11|cros", RegexOptions.CultureInvariant)]
    private static partial Regex LinuxRegex();
}
