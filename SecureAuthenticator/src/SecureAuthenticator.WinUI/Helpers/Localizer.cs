using Microsoft.Windows.ApplicationModel.Resources;

namespace SecureAuthenticator.WinUI.Helpers;

public static class Localizer
{
    private static ResourceManager? _resourceManager;

    public static string GetString(string key)
    {
        try
        {
            _resourceManager ??= new ResourceManager();
            var map = _resourceManager.MainResourceMap;
            var value = map.TryGetValue($"Resources/{key}");
            if (value != null)
            {
                var str = value.ValueAsString;
                return string.IsNullOrEmpty(str) ? key : str;
            }
            return key;
        }
        catch
        {
            return key;
        }
    }
}
