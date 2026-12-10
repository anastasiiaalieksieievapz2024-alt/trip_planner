using System;

namespace TripPlanner.Avalonia.Services;

internal static class WorkspaceLinks
{
    public static string For(string path)
    {
        var configured = Environment.GetEnvironmentVariable("TRIPPLANNER_WEB_URL") ?? "http://localhost:4200/";
        if (!Uri.TryCreate(configured.TrimEnd('/') + "/", UriKind.Absolute, out var root)
            || root.Scheme is not ("http" or "https") || root.UserInfo.Length != 0)
        {
            throw new InvalidOperationException("Перевірте адресу Angular у TRIPPLANNER_WEB_URL.");
        }

        return new Uri(root, path).AbsoluteUri;
    }
}
