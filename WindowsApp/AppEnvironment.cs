using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace HydrateMe.Desktop
{
    public static class AppEnvironment
    {
        public static string LocalFolderPath { get; }

        public static LocalSettingsContainer LocalSettings { get; } = new LocalSettingsContainer();

        static AppEnvironment()
        {
            LocalFolderPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HydrateMe"
            );

            try
            {
                if (!Directory.Exists(LocalFolderPath))
                {
                    Directory.CreateDirectory(LocalFolderPath);
                }
            }
            catch { }
        }
    }

    public class LocalSettingsContainer
    {
        private static readonly string SettingsFile = Path.Combine(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HydrateMe"),
            "settings.json"
        );

        private static readonly Dictionary<string, object> _cache = new Dictionary<string, object>();

        static LocalSettingsContainer()
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    string json = File.ReadAllText(SettingsFile);
                    var dict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
                    if (dict != null)
                    {
                        foreach (var kvp in dict)
                        {
                            switch (kvp.Value.ValueKind)
                            {
                                case JsonValueKind.True:
                                    _cache[kvp.Key] = true;
                                    break;
                                case JsonValueKind.False:
                                    _cache[kvp.Key] = false;
                                    break;
                                case JsonValueKind.Number:
                                    if (kvp.Value.TryGetInt32(out int i))
                                        _cache[kvp.Key] = i;
                                    else if (kvp.Value.TryGetInt64(out long l))
                                        _cache[kvp.Key] = l;
                                    else
                                        _cache[kvp.Key] = kvp.Value.GetDouble();
                                    break;
                                case JsonValueKind.String:
                                    string s = kvp.Value.GetString() ?? "";
                                    if (TimeSpan.TryParse(s, out TimeSpan ts))
                                        _cache[kvp.Key] = ts;
                                    else
                                        _cache[kvp.Key] = s;
                                    break;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        public class SettingsValuesCollection
        {
            public object? this[string key]
            {
                get
                {
                    lock (_cache)
                    {
                        return _cache.TryGetValue(key, out var val) ? val : null;
                    }
                }
                set
                {
                    lock (_cache)
                    {
                        if (value == null)
                            _cache.Remove(key);
                        else
                            _cache[key] = value;
                        Save();
                    }
                }
            }

            private void Save()
            {
                try
                {
                    var folder = Path.GetDirectoryName(SettingsFile);
                    if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                    {
                        Directory.CreateDirectory(folder);
                    }

                    var toSerialize = new Dictionary<string, object>();
                    foreach (var kvp in _cache)
                    {
                        if (kvp.Value is TimeSpan ts)
                            toSerialize[kvp.Key] = ts.ToString();
                        else
                            toSerialize[kvp.Key] = kvp.Value;
                    }

                    string json = JsonSerializer.Serialize(toSerialize, new JsonSerializerOptions { WriteIndented = true });
                    File.WriteAllText(SettingsFile, json);
                }
                catch { }
            }
        }

        public SettingsValuesCollection Values { get; } = new SettingsValuesCollection();
    }
}
