using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>Checks a save before adoption and keeps the previous successful write.</summary>
public static class CampaignSaveStore
{
    public static DemoSave Load(string path, DemoContent content)
    {
        if (!File.Exists(path)) return null;
        try { return Read(path, content); }
        catch (Exception first)
        {
            if (File.Exists(path + ".bak"))
            {
                try { return Read(path + ".bak", content); }
                catch (Exception) { }
            }
            throw new FormatException("Сохранение не принято. " + first.Message);
        }
    }

    private static DemoSave Read(string path, DemoContent content)
    {
        var save = JsonUtility.FromJson<DemoSave>(File.ReadAllText(path));
        if (save == null || save.flags == null || save.results == null)
            throw new FormatException("Отсутствуют flags или results.");
        int index = string.IsNullOrEmpty(save.beat) ? save.step : Array.IndexOf(content.flow, save.beat);
        if (index < 0 || index >= content.flow.Length)
            throw new FormatException("Этап сохранения отсутствует в текущей кампании.");
        foreach (string result in save.results)
        {
            int split = result == null ? -1 : result.IndexOf('=');
            if (split <= 0 || split == result.Length - 1)
                throw new FormatException("Неверный формат результата заказа.");
            string key = result.Substring(0, split), value = result.Substring(split + 1);
            string orderId = key == "burial_choice" ? "burial" : key;
            var order = content.orders.FirstOrDefault(x => x.id == orderId);
            if (order == null || (value != "typo" && !order.options.Any(x => x.id == value)))
                throw new FormatException("Неизвестный исход " + result);
        }
        if (save.flags.Any(string.IsNullOrEmpty))
            throw new FormatException("Пустой флаг.");
        if (save.errors != null && save.errors.Any(x => x == null || string.IsNullOrEmpty(x.id) ||
            (x.storage != "board" && x.storage != "archive") ||
            (!x.id.StartsWith("error_", StringComparison.Ordinal) && !content.documents.Any(d => d.id == x.id))))
            throw new FormatException("Неизвестная изменённая бумага.");
        save.step = index;
        return save;
    }

    public static void Write(string path, DemoSave save)
    {
        string directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        string temporary = path + ".tmp";
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(save));
            using (var file = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes, 0, bytes.Length);
                file.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
