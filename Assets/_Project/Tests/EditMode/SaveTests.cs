using System;
using System.Collections.Generic;
using System.IO;
using Landlord.Core.Config;
using Landlord.Core.Save;
using Landlord.Core.State;
using Landlord.Services.Save;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Landlord.Core.Tests
{
    public class SaveTests
    {
        private BalanceData _balance;
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _balance = BalancePresets.Tuned();
            _folder = Path.Combine(Path.GetTempPath(), "landlord_save_tests_" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private GameState MidGame()
        {
            var s = GameStateFactory.NewGame(_balance, 1000);
            s.Meta.LifetimeEarned = 5e9;
            s.Meta.RecordDonation = 1e12;
            s.Meta.AdStreakDays = 4;
            s.Run.Cash = -1234.5;
            s.Run.RunEarned = 777;
            s.Run.Clock = 3600.4;
            s.Run.PeakGross = 55;
            s.Run.Properties[0].Count = 12;
            s.Run.Properties[0].PeakCount = 12;
            s.Run.Properties[1].Count = 8;
            s.Run.Properties[1].TiersBought = 2;
            s.Run.Properties[1].Storage = 240;
            s.Run.Properties[1].Ticks = 8;
            s.Run.Properties[1].TickProgress = 12.5;
            s.Run.Properties[1].AutomationCarry = 0.5;
            s.Run.Properties[1].PeakCount = 9;
            s.Run.Groups[0].AutomationStage = 1;
            s.Run.Groups[0].StaffHired = 1;
            s.Run.Knock.UpgradesBought = 3;
            s.Run.Knock.Persistence = 2.4;
            s.Run.Knock.Fatigue = 7;
            s.Run.Knock.LastKnockTime = 3599;
            return s;
        }

        private static void AssertSame(GameState a, GameState b)
        {
            Assert.AreEqual(a.Meta.LifetimeEarned, b.Meta.LifetimeEarned);
            Assert.AreEqual(a.Meta.RecordDonation, b.Meta.RecordDonation);
            Assert.AreEqual(a.Meta.AdStreakDays, b.Meta.AdStreakDays);
            Assert.AreEqual(a.Run.Cash, b.Run.Cash);
            Assert.AreEqual(a.Run.RunEarned, b.Run.RunEarned);
            Assert.AreEqual(a.Run.Clock, b.Run.Clock);
            Assert.AreEqual(a.Run.PeakGross, b.Run.PeakGross);
            Assert.AreEqual(a.Run.Knock.UpgradesBought, b.Run.Knock.UpgradesBought);
            Assert.AreEqual(a.Run.Knock.Persistence, b.Run.Knock.Persistence);
            Assert.AreEqual(a.Run.Knock.Fatigue, b.Run.Knock.Fatigue);
            Assert.AreEqual(a.Run.Knock.LastKnockTime, b.Run.Knock.LastKnockTime);
            Assert.AreEqual(a.Run.Knock.ExhaustedUntil, b.Run.Knock.ExhaustedUntil);
            for (var i = 0; i < a.Run.Properties.Count; i++)
            {
                var x = a.Run.Properties[i];
                var y = b.Run.Properties[i];
                Assert.AreEqual(x.Count, y.Count, "Count " + i);
                Assert.AreEqual(x.TiersBought, y.TiersBought);
                Assert.AreEqual(x.Storage, y.Storage);
                Assert.AreEqual(x.Ticks, y.Ticks);
                Assert.AreEqual(x.TickProgress, y.TickProgress);
                Assert.AreEqual(x.AutomationCarry, y.AutomationCarry);
                Assert.AreEqual(x.PeakCount, y.PeakCount);
            }
            for (var g = 0; g < a.Run.Groups.Count; g++)
            {
                Assert.AreEqual(a.Run.Groups[g].AutomationStage, b.Run.Groups[g].AutomationStage);
                Assert.AreEqual(a.Run.Groups[g].StaffHired, b.Run.Groups[g].StaffHired);
            }
        }

        // ---------------------------------------------------------------- mapper + serializer

        [Test]
        public void RoundTrip_ThroughBytes_IsLossless()
        {
            var state = MidGame();
            var bytes = SaveSerializer.Serialize(SaveMapper.ToSave(state, _balance, 42));
            var loaded = SaveMapper.FromSave(SaveSerializer.Deserialize(bytes), _balance);

            AssertSame(state, loaded);
            Assert.AreEqual(42, loaded.LastSaveUtcTicks);
        }

        [Test]
        public void Serialized_IsGzip()
        {
            var bytes = SaveSerializer.Serialize(SaveMapper.ToSave(MidGame(), _balance, 1));
            Assert.AreEqual(0x1f, bytes[0]);
            Assert.AreEqual(0x8b, bytes[1]);
        }

        [Test]
        public void ExportString_RoundTrip()
        {
            var state = MidGame();
            var text = SaveSerializer.ToExportString(SaveMapper.ToSave(state, _balance, 5));
            AssertSame(state, SaveMapper.FromSave(SaveSerializer.FromExportString(text), _balance));
        }

        [Test]
        public void Load_StoresPropertiesById()
        {
            var json = SaveSerializer.ToJson(SaveMapper.ToSave(MidGame(), _balance, 1));
            StringAssert.Contains("\"Id\":\"garage\"", json);
        }

        [Test]
        public void Load_UnknownIdsSkipped_IronFloorRestored()
        {
            var save = SaveMapper.ToSave(MidGame(), _balance, 1);
            save.Run.Properties.RemoveAll(p => p.Id == "box");
            save.Run.Properties.Add(new PropertySave { Id = "castle", Count = 5 });
            save.Run.Groups.Add(new GroupSave { Id = "moon", AutomationStage = 2 });

            var warnings = new List<string>();
            var state = SaveMapper.FromSave(save, _balance, warnings);

            Assert.AreEqual(1, state.Run.Properties[0].Count);
            Assert.AreEqual(8, state.Run.Properties[1].Count);
            Assert.That(warnings, Has.Some.Contains("castle"));
            Assert.That(warnings, Has.Some.Contains("moon"));
            Assert.That(warnings, Has.Some.Contains("Iron-floor"));
        }

        [Test]
        public void Load_ClampsBrokenValues()
        {
            var save = SaveMapper.ToSave(MidGame(), _balance, 1);
            save.Run.Cash = double.NaN;
            save.Run.Properties[1].Ticks = 5000;
            save.Run.Properties[1].TiersBought = 99;
            save.Run.Groups[0].AutomationStage = 42;
            save.Run.Knock.Persistence = 50;

            var state = SaveMapper.FromSave(save, _balance);

            Assert.AreEqual(0, state.Run.Cash);
            Assert.AreEqual(100, state.Run.Properties[1].Ticks);
            Assert.AreEqual(8, state.Run.Properties[1].TiersBought);
            Assert.AreEqual(4, state.Run.Groups[0].AutomationStage);
            Assert.AreEqual(5, state.Run.Knock.Persistence);
        }

        [Test]
        public void Load_NewerVersion_IsRefused()
        {
            var json = SaveSerializer.ToJson(new SaveData { Version = SaveData.CurrentVersion + 1 });
            Assert.Throws<InvalidDataException>(() => SaveSerializer.FromJson(json));
        }

        private sealed class RenameCashMigration : ISaveMigration
        {
            public int FromVersion => 0;
            public void Apply(JObject save) => save["Run"]["Cash"] = save["Run"]["Money"];
        }

        [Test]
        public void Load_RunsMigrationChain()
        {
            // Simulates an old file (v0) where cash was called "Money".
            var json = "{\"Version\":0,\"SavedAtUtcTicks\":7,\"Run\":{\"Money\":99.5}}";
            Assert.Throws<InvalidDataException>(() => SaveSerializer.FromJson(json), "no migration registered yet");

            var migration = new RenameCashMigration();
            SaveSerializer.Migrations.Add(migration);
            try
            {
                var save = SaveSerializer.FromJson(json);
                Assert.AreEqual(SaveData.CurrentVersion, save.Version);
                Assert.AreEqual(99.5, save.Run.Cash);
            }
            finally
            {
                SaveSerializer.Migrations.Remove(migration);
            }
        }

        // ---------------------------------------------------------------- files

        [Test]
        public void FileService_NoSave_IsNewPlayer()
        {
            var service = new FileSaveService(_folder);
            Assert.IsFalse(service.TryLoad(out _, out var source, out var error));
            Assert.AreEqual(LoadSource.None, source);
            Assert.IsNull(error);
        }

        [Test]
        public void FileService_SaveLoad_KeepsBackupAndNoTemp()
        {
            var service = new FileSaveService(_folder);
            var first = MidGame();
            service.Save(SaveMapper.ToSave(first, _balance, 1));
            first.Run.Cash = 50;
            service.Save(SaveMapper.ToSave(first, _balance, 2));

            Assert.IsTrue(File.Exists(service.MainPath));
            Assert.IsTrue(File.Exists(service.BackupPath));
            Assert.IsFalse(File.Exists(service.TempPath));

            Assert.IsTrue(service.TryLoad(out var save, out var source, out _));
            Assert.AreEqual(LoadSource.Main, source);
            Assert.AreEqual(50, save.Run.Cash);
        }

        [Test]
        public void FileService_CorruptMain_LoadsBackup()
        {
            var service = new FileSaveService(_folder);
            var state = MidGame();
            service.Save(SaveMapper.ToSave(state, _balance, 1));
            service.Save(SaveMapper.ToSave(state, _balance, 2));
            File.WriteAllBytes(service.MainPath, new byte[] { 0x1f, 0x8b, 1, 2, 3 });

            Assert.IsTrue(service.TryLoad(out var save, out var source, out var error));
            Assert.AreEqual(LoadSource.Backup, source);
            Assert.IsNotNull(error);
            Assert.AreEqual(1, save.SavedAtUtcTicks);
        }

        [Test]
        public void FileService_Delete_RemovesEverything()
        {
            var service = new FileSaveService(_folder);
            service.Save(SaveMapper.ToSave(MidGame(), _balance, 1));
            service.Save(SaveMapper.ToSave(MidGame(), _balance, 2));
            service.Delete();
            Assert.IsFalse(service.TryLoad(out _, out _, out _));
        }

        [Test]
        public void MemoryService_CorruptMain_LoadsBackup()
        {
            var service = new MemorySaveService();
            service.Save(SaveMapper.ToSave(MidGame(), _balance, 1));
            service.Save(SaveMapper.ToSave(MidGame(), _balance, 2));
            service.CorruptMain();
            Assert.IsTrue(service.TryLoad(out var save, out var source, out _));
            Assert.AreEqual(LoadSource.Backup, source);
            Assert.AreEqual(1, save.SavedAtUtcTicks);
        }
    }
}
