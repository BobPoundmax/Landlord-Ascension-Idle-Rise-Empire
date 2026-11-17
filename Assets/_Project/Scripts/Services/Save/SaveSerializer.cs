using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Landlord.Core.Save;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Landlord.Services.Save
{
    /// <summary>One upgrade step of the save format, applied to the raw JSON before it is mapped to SaveData.</summary>
    public interface ISaveMigration
    {
        /// <summary>The version this migration reads; it must leave the object at FromVersion + 1.</summary>
        int FromVersion { get; }
        void Apply(JObject save);
    }

    /// <summary>
    /// SaveData &lt;-&gt; bytes: JSON, then GZip (08 §3). Reading runs the migration chain v1 -&gt; v2 -&gt; ... up to
    /// <see cref="SaveData.CurrentVersion"/>; a file from a newer game version is refused rather than damaged.
    /// </summary>
    public static class SaveSerializer
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            FloatFormatHandling = FloatFormatHandling.DefaultValue,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            NullValueHandling = NullValueHandling.Include,
        };

        /// <summary>Registered migrations, by FromVersion. Add new ones here when bumping SaveData.CurrentVersion.</summary>
        public static readonly List<ISaveMigration> Migrations = new List<ISaveMigration>();

        public static string ToJson(SaveData save) => JsonConvert.SerializeObject(save, Settings);

        public static byte[] Serialize(SaveData save)
        {
            var json = Encoding.UTF8.GetBytes(ToJson(save));
            using (var output = new MemoryStream())
            {
                using (var gzip = new GZipStream(output, CompressionMode.Compress))
                    gzip.Write(json, 0, json.Length);
                return output.ToArray();
            }
        }

        public static SaveData Deserialize(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) throw new InvalidDataException("Empty save");
            string json;
            using (var input = new MemoryStream(bytes))
            using (var gzip = new GZipStream(input, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                json = reader.ReadToEnd();
            return FromJson(json);
        }

        public static SaveData FromJson(string json)
        {
            var obj = JObject.Parse(json);
            var version = obj.Value<int?>("Version") ?? 1;
            if (version > SaveData.CurrentVersion)
                throw new InvalidDataException($"Save version {version} is newer than this game ({SaveData.CurrentVersion})");

            while (version < SaveData.CurrentVersion)
            {
                var migration = Migrations.Find(m => m.FromVersion == version)
                                ?? throw new InvalidDataException($"No migration from save version {version}");
                migration.Apply(obj);
                version++;
                obj["Version"] = version;
            }

            var save = obj.ToObject<SaveData>(JsonSerializer.Create(Settings));
            if (save == null) throw new InvalidDataException("Save is empty");
            return save;
        }

        /// <summary>"Copy save" string for player support (08 §3): Base64 of the compressed file.</summary>
        public static string ToExportString(SaveData save) => Convert.ToBase64String(Serialize(save));

        public static SaveData FromExportString(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new InvalidDataException("Empty save string");
            return Deserialize(Convert.FromBase64String(text.Trim()));
        }
    }
}
