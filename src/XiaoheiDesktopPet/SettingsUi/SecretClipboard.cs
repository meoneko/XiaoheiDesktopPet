using System.IO;

namespace XiaoheiDesktopPet.SettingsUi;

// For text holding a token: asks Windows, and clipboard managers that listen, not to keep or sync it.
public static class SecretClipboard
{
    // Each holds a DWORD, and zero means "no".
    public static readonly string[] KeepOut =
    {
        "ExcludeClipboardContentFromMonitorProcessing",
        "CanIncludeInClipboardHistory",
        "CanUploadToCloudClipboard"
    };

    public static void SetText(string text) => Clipboard.SetDataObject(DataFor(text), copy: true);

    public static DataObject DataFor(string text)
    {
        var data = new DataObject();
        data.SetText(text);
        foreach (string format in KeepOut)
        {
            data.SetData(format, new MemoryStream(new byte[sizeof(int)]));
        }

        return data;
    }
}
