using System.Collections;
using System.IO;
using Landlord.Bootstrap;
using Landlord.Core.Commands;
using Landlord.Core.Systems;
using Landlord.Services.Save;
using Landlord.Services.Timing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Landlord.PlayMode.Tests
{
    /// <summary>Smoke test of the Bootstrap scene: GameRoot boots, the UI is built and reacts to commands.</summary>
    public class GameScreenPlayTests
    {
        private GameRoot _root;

        private MemorySaveService _saves;

        [UnitySetUp]
        public IEnumerator LoadBootstrap()
        {
            // Never touch the developer's real save in persistentDataPath.
            _saves = new MemorySaveService();
            GameRoot.SaveServiceOverride = _saves;
            GameRoot.TimeServiceOverride = null;
            SceneManager.LoadScene("Bootstrap");
            yield return null;
            yield return null;
            _root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(_root, "GameRoot missing in Bootstrap scene");
        }

        [TearDown]
        public void ResetOverrides()
        {
            GameRoot.SaveServiceOverride = null;
            GameRoot.TimeServiceOverride = null;
        }

        private IEnumerator Reload()
        {
            SceneManager.LoadScene("Bootstrap");
            yield return null;
            yield return null;
            _root = Object.FindAnyObjectByType<GameRoot>();
        }

        [UnityTest]
        public IEnumerator Save_ThenTwoHoursAway_ShowsReportAndProgress()
        {
            var time = new MockTimeService(new System.DateTime(2026, 11, 17, 8, 0, 0, System.DateTimeKind.Utc));
            GameRoot.TimeServiceOverride = time;
            yield return Reload();

            var run = _root.State.Run;
            run.Cash = 500;
            run.Properties[1].Count = 20;           // garages
            run.Groups[0].AutomationStage = 1;      // bouncer
            _root.Save();
            var earnedBefore = run.RunEarned;

            time.Advance(2 * 3600);
            yield return Reload();                  // cold start: load + offline catch-up

            Assert.AreEqual(20, _root.State.Run.Properties[1].Count, "progress survived the restart");
            Assert.Greater(_root.State.Run.RunEarned, earnedBefore, "the bouncer collected while away");
            Assert.IsTrue(_root.View.IsOfflineReportOpen, "2 h away shows 'while you were away'");
            yield return RenderScreenshot("ui_offline.png");

            _root.View.CloseOfflineReport();
            Assert.IsFalse(_root.View.IsOfflineReportOpen);
        }

        [UnityTest]
        public IEnumerator ShortAbsence_NoReport()
        {
            var time = new MockTimeService(new System.DateTime(2026, 11, 17, 8, 0, 0, System.DateTimeKind.Utc));
            GameRoot.TimeServiceOverride = time;
            yield return Reload();
            _root.Save();
            time.Advance(10 * 60);
            yield return Reload();
            Assert.IsFalse(_root.View.IsOfflineReportOpen);
            Assert.AreEqual(600, _root.State.Run.Clock, 1, "the 10 minutes were still simulated");
        }

        [UnityTest]
        public IEnumerator Screen_IsBuiltWithAllCards()
        {
            yield return null;
            Assert.IsNotNull(_root.View);
            Assert.AreEqual(_root.Balance.PropertyCount, _root.View.Cards.Count);
        }

        [UnityTest]
        public IEnumerator Time_AdvancesStorages()
        {
            var start = _root.State.Run.Clock;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.Greater(_root.State.Run.Clock, start);
        }

        [UnityTest]
        public IEnumerator Knock_AndBuy_ThroughSession()
        {
            var r = _root.Knock();
            Assert.AreEqual(KnockPhase.Stash, r.Phase);
            Assert.Greater(_root.State.Run.Cash, 0);

            _root.State.Run.Cash = 1000; // test setup only
            Assert.IsTrue(_root.BuyProperty(1, BuyAmount.One).Success);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(1, _root.State.Run.Properties[1].Count);
        }

        [UnityTest]
        public IEnumerator BuyTier_ThroughSession_DoublesUnitRent()
        {
            const int garage = 1;
            var run = _root.State.Run;
            run.Cash = 5000;
            run.Properties[garage].Count = 1;
            Assert.AreEqual(TierError.None, _root.BuyTier(garage));
            Assert.AreEqual(1, run.Properties[garage].TiersBought);
            Assert.AreEqual(2, IncomeSystem.UnitRent(_root.Balance, run, garage), 1e-12);
            _root.View.Refresh();
            yield return null;
            Assert.AreEqual(TierError.Locked, _root.BuyTier(garage), "T2 needs 10 units");
        }

        [UnityTest]
        public IEnumerator Books_OpenFromCash_ShowsBreakdownAndJournal()
        {
            _root.State.Run.Cash = 5000;
            Assert.IsTrue(_root.BuyProperty(1, BuyAmount.One).Success);
            _root.Knock();
            Assert.Greater(_root.State.Ledger.Count, 0);

            _root.View.OpenBooks();
            Assert.IsTrue(_root.View.IsBooksOpen);
            _root.View.Refresh();
            yield return null;
            _root.View.CloseBooks();
            Assert.IsFalse(_root.View.IsBooksOpen);
        }

        [UnityTest]
        public IEnumerator DebugPanel_SpeedCashSkipAndReset()
        {
            Assert.AreEqual(1f, _root.SpeedScale);
            _root.ToggleSpeed();
            Assert.AreEqual(10f, _root.SpeedScale);

            var before = _root.State.Run.Cash;
            _root.DebugAddCash(Landlord.UI.DebugPanel.CashGrant);
            Assert.AreEqual(before + Landlord.UI.DebugPanel.CashGrant, _root.State.Run.Cash, 1e-6);

            _root.State.Run.Properties[1].Count = 20;
            _root.State.Run.Groups[0].AutomationStage = 1;
            _root.DebugSkipHours(8);
            Assert.IsTrue(_root.View.IsOfflineReportOpen, "+8 h should open the away report");
            _root.View.CloseOfflineReport();

            var exported = _root.DebugExportSave();
            Assert.IsFalse(string.IsNullOrEmpty(exported));

            _root.ResetProgress();
            Assert.AreEqual(1f, _root.SpeedScale);
            Assert.AreEqual(1, _root.State.Run.Properties[0].Count, "fresh run keeps the cardboard box");
            Assert.AreEqual(0, _root.State.Run.Properties[1].Count);

            Assert.IsTrue(_root.DebugImportSave(exported, out var err), err);
            Assert.AreEqual(20, _root.State.Run.Properties[1].Count, "paste restores the exported run");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Screenshot_ForReview()
        {
            // Populate a mid-game look, then render the main camera (Screen Space - Camera canvas) to a PNG.
            var run = _root.State.Run;
            run.Cash = 123456;
            run.Properties[0].Count = 12;
            run.Properties[0].TiersBought = 2; // ×4 on cardboard: shows tier button + mult on the card
            run.Properties[1].Count = 8;
            run.Properties[2].Count = 3;
            run.Groups[0].AutomationStage = 1; // bouncer in Slums: shows the group strip with the next step
            new Landlord.Core.Simulation(_root.Balance).Advance(_root.State, 400);
            _root.Knock();
            _root.View.Refresh();
            yield return null;

            yield return RenderScreenshot("ui_v0.png");
        }

        private static IEnumerator RenderScreenshot(string fileName)
        {
            yield return null;
            const int width = 1080, height = 1920;
            var camera = Camera.main;
            var rt = new RenderTexture(width, height, 24);
            camera.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            camera.targetTexture = null;
            RenderTexture.active = null;

            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, fileName), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
        }
    }
}
