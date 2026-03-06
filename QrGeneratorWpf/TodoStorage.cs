using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace QrGeneratorWpf;

public static class TodoStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static string StorageFilePath
    {
        get
        {
            var basePath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var folderPath = Path.Combine(basePath, "dotnetQR", "QrGeneratorWpf");
            return Path.Combine(folderPath, "todos.json");
        }
    }

    public static List<TodoItem> Load()
    {
        try
        {
            var filePath = StorageFilePath;
            if (!File.Exists(filePath))
            {
                return new List<TodoItem>();
            }

            var json = File.ReadAllText(filePath);
            var items = JsonSerializer.Deserialize<List<TodoItem>>(json, JsonOptions);
            return items ?? new List<TodoItem>();
        }
        catch
        {
            return new List<TodoItem>();
        }
    }

    public static void Save(IEnumerable<TodoItem> items)
    {
        var filePath = StorageFilePath;
        var folder = Path.GetDirectoryName(filePath);
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        Directory.CreateDirectory(folder);
        var json = JsonSerializer.Serialize(items, JsonOptions);
        File.WriteAllText(filePath, json);
    }
}
