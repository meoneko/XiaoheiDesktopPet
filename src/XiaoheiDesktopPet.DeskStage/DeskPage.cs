using System;

namespace XiaoheiDesktopPet.DeskStage;

public static class DeskPage
{
    public const string FolderName = "DeskStage";
    public const string EntryFile = "index.html";
    public const string UserDataFolderName = "WebView2";
    // A reserved name that never resolves; a .local one can stall on a network lookup.
    public const string HostName = "deskstage.example";
    public const string Url = "https://" + HostName + "/" + EntryFile;

    public static bool IsOwnOrigin(string source)
        => Uri.TryCreate(source, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttps)
            && string.Equals(uri.Host, HostName, StringComparison.OrdinalIgnoreCase)
            && uri.IsDefaultPort
            && (uri.UserInfo.Length == 0);
}
