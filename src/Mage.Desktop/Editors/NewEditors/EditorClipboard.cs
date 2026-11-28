using Avalonia.Input;
using Avalonia.Input.Platform;
using mage.UI;
using System;
using System.Text;
using System.Text.Json;

namespace mage.Editors.NewEditors;

/// <summary>
/// JSON payloads in a custom clipboard format (replacement for <c>Clipboard.SetDataAsJson / TryGetData</c> used by the
/// graphics and palette editors to copy pixels / colours between instances).
/// </summary>
internal static class EditorClipboard
{
    public static bool SetJson<T>(string format, T value)
    {
        var clipboard = ClipboardService.GetClipboard();
        if (clipboard == null) return false;

        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value));
        var item = new DataTransferItem();
        item.Set(DataFormat.CreateBytesPlatformFormat(format), bytes);
        var data = new DataTransfer();
        data.Add(item);
        SyncHelper.Wait(clipboard.SetDataAsync(data));
        return true;
    }

    /// <summary>The value stored by <see cref="SetJson{T}"/>, or <c>default</c> if the clipboard holds no data in that format.</summary>
    public static T TryGetJson<T>(string format) where T : class
    {
        var clipboard = ClipboardService.GetClipboard();
        if (clipboard == null) return null;
        byte[] bytes = SyncHelper.Wait(clipboard.TryGetValueAsync(DataFormat.CreateBytesPlatformFormat(format)));
        if (bytes == null) return null;
        try { return JsonSerializer.Deserialize<T>(Encoding.UTF8.GetString(bytes)); }
        catch (JsonException) { return null; }
    }
}
