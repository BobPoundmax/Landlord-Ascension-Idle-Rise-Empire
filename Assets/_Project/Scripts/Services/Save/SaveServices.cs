using System;
using System.IO;
using Landlord.Core.Save;

namespace Landlord.Services.Save
{
    public enum LoadSource
    {
        None,
        Main,
        /// <summary>The main file was broken; the previous save was used.</summary>
        Backup,
    }

    public interface ISaveService
    {
        /// <summary>Loads the newest readable save. False when there is none (new player) or nothing could be read.</summary>
        bool TryLoad(out SaveData save, out LoadSource source, out string error);

        /// <summary>Writes atomically; the previous save is kept as a backup.</summary>
        void Save(SaveData save);

        void Delete();
    }

    /// <summary>In-memory saves for tests and the Editor's "no saves" mode.</summary>
    public sealed class MemorySaveService : ISaveService
    {
        private byte[] _main;
        private byte[] _backup;

        public int SaveCount { get; private set; }

        public bool TryLoad(out SaveData save, out LoadSource source, out string error)
        {
            save = null;
            source = LoadSource.None;
            error = null;
            if (_main == null) return false;
            try
            {
                save = SaveSerializer.Deserialize(_main);
                source = LoadSource.Main;
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                if (_backup == null) return false;
                save = SaveSerializer.Deserialize(_backup);
                source = LoadSource.Backup;
                return true;
            }
        }

        public void Save(SaveData save)
        {
            _backup = _main;
            _main = SaveSerializer.Serialize(save);
            SaveCount++;
        }

        public void Delete() => _main = _backup = null;

        /// <summary>Test hook: damage the main file.</summary>
        public void CorruptMain() => _main = new byte[] { 1, 2, 3 };
    }

    /// <summary>
    /// Save files in a folder (Application.persistentDataPath in the game), 08 §3:
    /// write save.tmp -> replace landlord.save, keeping the old one as landlord.bak; if the main file cannot be
    /// read, the backup is loaded and the caller logs it (Crashlytics later).
    /// </summary>
    public sealed class FileSaveService : ISaveService
    {
        public const string MainName = "landlord.save";
        public const string TempName = "landlord.tmp";
        public const string BackupName = "landlord.bak";

        private readonly string _folder;

        public FileSaveService(string folder)
        {
            _folder = folder ?? throw new ArgumentNullException(nameof(folder));
        }

        public string MainPath => Path.Combine(_folder, MainName);
        public string TempPath => Path.Combine(_folder, TempName);
        public string BackupPath => Path.Combine(_folder, BackupName);

        public bool TryLoad(out SaveData save, out LoadSource source, out string error)
        {
            save = null;
            source = LoadSource.None;
            error = null;

            if (TryRead(MainPath, out save, out error))
            {
                source = LoadSource.Main;
                return true;
            }

            var mainError = error;
            if (TryRead(BackupPath, out save, out error))
            {
                source = LoadSource.Backup;
                error = mainError;
                return true;
            }

            error = mainError ?? error;
            return false;
        }

        public void Save(SaveData save)
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllBytes(TempPath, SaveSerializer.Serialize(save));

            if (!File.Exists(MainPath))
            {
                File.Move(TempPath, MainPath);
                return;
            }

            try
            {
                File.Replace(TempPath, MainPath, BackupPath);
            }
            catch (Exception e) when (e is PlatformNotSupportedException || e is IOException)
            {
                // Fallback for file systems without an atomic replace: keep a backup, then swap.
                File.Copy(MainPath, BackupPath, true);
                File.Delete(MainPath);
                File.Move(TempPath, MainPath);
            }
        }

        public void Delete()
        {
            foreach (var path in new[] { MainPath, TempPath, BackupPath })
                if (File.Exists(path)) File.Delete(path);
        }

        private static bool TryRead(string path, out SaveData save, out string error)
        {
            save = null;
            error = null;
            if (!File.Exists(path)) return false;
            try
            {
                save = SaveSerializer.Deserialize(File.ReadAllBytes(path));
                return true;
            }
            catch (Exception e)
            {
                error = $"{Path.GetFileName(path)}: {e.Message}";
                return false;
            }
        }
    }
}
