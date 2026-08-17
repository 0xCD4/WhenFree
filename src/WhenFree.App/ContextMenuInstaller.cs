using Microsoft.Win32;

namespace WhenFree.App;

/// <summary>
/// Registers a cascading "WhenFree" entry in the Explorer context menu for
/// files and folders, under HKCU (no admin rights needed). On Windows 11 the
/// entry appears under "Show more options" (Shift+F10).
/// </summary>
internal static class ContextMenuInstaller
{
    private static readonly string[] Roots =
    {
        @"Software\Classes\*\shell\WhenFree",
        @"Software\Classes\Directory\shell\WhenFree",
    };

    public static void Install()
    {
        string exe = AppPaths.ExecutablePath;
        foreach (string root in Roots)
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(root);
            key.SetValue("MUIVerb", "WhenFree");
            key.SetValue("Icon", $"\"{exe}\"");
            key.SetValue("SubCommands", "");
            CreateItem(key, "010delete", "Delete when free", $"\"{exe}\" delete \"%1\"");
            CreateItem(key, "020move", "Move when free...", $"\"{exe}\" move \"%1\"");
            CreateItem(key, "030rename", "Rename when free...", $"\"{exe}\" rename \"%1\"");
        }
    }

    public static void Uninstall()
    {
        foreach (string root in Roots)
            Registry.CurrentUser.DeleteSubKeyTree(root, throwOnMissingSubKey: false);
    }

    private static void CreateItem(RegistryKey parent, string keyName, string label, string command)
    {
        using RegistryKey item = parent.CreateSubKey(@"shell\" + keyName);
        item.SetValue("MUIVerb", label);
        using RegistryKey cmd = item.CreateSubKey("command");
        cmd.SetValue("", command);
    }
}
